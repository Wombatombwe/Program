using System.Text;
using ConfigMind.Domain.Configuration.Documents;

namespace ConfigMind.Application.Configuration.Engine;

/// <summary>The text of a file and how it was stored.</summary>
public sealed record DecodedText(string Text, TextLayout Layout, IReadOnlyList<ConfigurationDiagnostic> Diagnostics);

/// <summary>
/// Turns file bytes into text and back without changing anything: the encoding, the byte-order mark
/// and the line endings found on reading are used again on writing.
/// </summary>
public static class ConfigurationTextCodec
{
    private static readonly Encoding Utf8 = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);
    private static readonly Encoding Utf16Le = new UnicodeEncoding(bigEndian: false, byteOrderMark: false, throwOnInvalidBytes: true);
    private static readonly Encoding Utf16Be = new UnicodeEncoding(bigEndian: true, byteOrderMark: false, throwOnInvalidBytes: true);
    private static readonly Encoding Latin1 = Encoding.GetEncoding("iso-8859-1", EncoderFallback.ExceptionFallback, DecoderFallback.ExceptionFallback);

    public static DecodedText Decode(ReadOnlySpan<byte> bytes)
    {
        var diagnostics = new List<ConfigurationDiagnostic>();
        Encoding encoding;
        var bomLength = 0;

        if (bytes.Length >= 4 && ((bytes[0] == 0xFF && bytes[1] == 0xFE && bytes[2] == 0 && bytes[3] == 0)
            || (bytes[0] == 0 && bytes[1] == 0 && bytes[2] == 0xFE && bytes[3] == 0xFF)))
        {
            return Failed(bytes, "Файл в кодировке UTF-32: такие файлы пока только просматриваются.");
        }

        if (bytes.StartsWith((ReadOnlySpan<byte>)[0xEF, 0xBB, 0xBF]))
        {
            (encoding, bomLength) = (Utf8, 3);
        }
        else if (bytes.StartsWith((ReadOnlySpan<byte>)[0xFF, 0xFE]))
        {
            (encoding, bomLength) = (Utf16Le, 2);
        }
        else if (bytes.StartsWith((ReadOnlySpan<byte>)[0xFE, 0xFF]))
        {
            (encoding, bomLength) = (Utf16Be, 2);
        }
        else if (ConfigFileClassifier.DetectUtf16(bytes) is { } utf16)
        {
            encoding = utf16.Equals(Encoding.BigEndianUnicode) ? Utf16Be : Utf16Le;
        }
        else
        {
            encoding = Utf8;
        }

        string text;
        try
        {
            text = encoding.GetString(bytes[bomLength..]);
        }
        catch (DecoderFallbackException) when (ReferenceEquals(encoding, Utf8) && bomLength == 0)
        {
            // Not UTF-8: older games write in a single-byte code page. Latin-1 maps every byte to one
            // character and back, so the file is kept byte for byte.
            encoding = Latin1;
            text = Latin1.GetString(bytes);
            diagnostics.Add(ConfigurationDiagnostic.Warning(0, 0,
                "Файл не в UTF-8; прочитан побайтно как Latin-1. Буквы не из латиницы могут отображаться неверно, но сохранятся как были."));
        }
        catch (DecoderFallbackException)
        {
            return Failed(bytes, "Файл повреждён: байты не соответствуют его кодировке.");
        }

        return new DecodedText(text, DetectLayout(text, encoding, bomLength > 0), diagnostics);
    }

    public static byte[] Encode(string text, TextLayout layout)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(layout);

        var body = layout.Encoding.GetBytes(text);
        if (!layout.HasBom)
        {
            return body;
        }

        byte[] bom = layout.Encoding.CodePage switch
        {
            65001 => [0xEF, 0xBB, 0xBF],
            1200 => [0xFF, 0xFE],
            1201 => [0xFE, 0xFF],
            _ => [],
        };
        return [.. bom, .. body];
    }

    /// <summary>True when <paramref name="value"/> can be stored in the file's encoding without loss.</summary>
    public static bool CanEncode(string value, TextLayout layout)
    {
        ArgumentNullException.ThrowIfNull(value);
        ArgumentNullException.ThrowIfNull(layout);

        try
        {
            _ = layout.Encoding.GetByteCount(value);
            return true;
        }
        catch (EncoderFallbackException)
        {
            return false;
        }
    }

    internal static TextLayout DetectLayout(string text, Encoding encoding, bool hasBom)
    {
        int crlf = 0, lf = 0, cr = 0;
        for (var i = 0; i < text.Length; i++)
        {
            if (text[i] == '\r')
            {
                if (i + 1 < text.Length && text[i + 1] == '\n')
                {
                    crlf++;
                    i++;
                }
                else
                {
                    cr++;
                }
            }
            else if (text[i] == '\n')
            {
                lf++;
            }
        }

        // Windows games: CRLF unless the file says otherwise.
        var ending = crlf >= lf && crlf >= cr ? "\r\n" : lf >= cr ? "\n" : "\r";
        if (crlf + lf + cr == 0)
        {
            ending = "\r\n";
        }

        var kinds = (crlf > 0 ? 1 : 0) + (lf > 0 ? 1 : 0) + (cr > 0 ? 1 : 0);
        var endsWithNewline = text.Length > 0 && text[^1] is '\n' or '\r';
        return new TextLayout(encoding, hasBom, ending, kinds > 1, endsWithNewline);
    }

    private static DecodedText Failed(ReadOnlySpan<byte> bytes, string message)
    {
        // Show something readable, but the critical diagnostic forbids writing it back.
        var text = Encoding.Latin1.GetString(bytes);
        return new DecodedText(text, DetectLayout(text, Latin1, hasBom: false), [ConfigurationDiagnostic.Critical(0, 0, message)]);
    }
}
