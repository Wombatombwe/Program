using System.Text;

namespace ConfigMind.Domain.Configuration.Documents;

/// <summary>
/// How a configuration file is stored on disk: encoding, byte-order mark and line endings.
/// Writing uses the same layout so an unchanged document gives back the same bytes.
/// </summary>
public sealed record TextLayout(Encoding Encoding, bool HasBom, string LineEnding, bool HasMixedLineEndings, bool EndsWithNewline)
{
    /// <summary>A short human-readable description, for example "UTF-8 с BOM, CRLF".</summary>
    public string Describe()
    {
        var name = Encoding.WebName switch
        {
            "utf-8" => "UTF-8",
            "utf-16" => "UTF-16 LE",
            "utf-16BE" or "unicodeFFFE" => "UTF-16 BE",
            "iso-8859-1" => "Latin-1",
            var other => other,
        };
        var ending = LineEnding switch
        {
            "\r\n" => "CRLF",
            "\n" => "LF",
            "\r" => "CR",
            _ => "?",
        };
        return $"{name}{(HasBom ? " с BOM" : string.Empty)}, {ending}{(HasMixedLineEndings ? " (смешанные)" : string.Empty)}";
    }
}
