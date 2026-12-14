using ConfigMind.Domain.Configuration;
using ConfigMind.Domain.Configuration.Documents;

namespace ConfigMind.Application.Configuration.Engine;

/// <summary>Result of reading a file. <see cref="Document"/> is null when the format is not supported.</summary>
public sealed record ConfigurationLoadResult(ConfigurationDocument? Document, string? UnsupportedReason)
{
    public bool IsSupported => Document is not null;
}

/// <summary>
/// Result of preparing a document for writing. Bytes are null when writing is refused; the
/// diagnostics then say why and where.
/// </summary>
public sealed record ConfigurationSaveResult(byte[]? Bytes, IReadOnlyList<ConfigurationDiagnostic> Diagnostics, IReadOnlyList<string> FormattingNotes)
{
    public bool CanWrite => Bytes is not null;
}

public interface IConfigurationEngine
{
    bool Supports(ConfigFormat format);

    ConfigurationLoadResult Load(ReadOnlySpan<byte> bytes, ConfigFormat format);

    /// <summary>Validates, writes and checks the result by reading it back. Writes nothing to disk.</summary>
    ConfigurationSaveResult Save(ConfigurationDocument document);
}

/// <summary>
/// Reading, validating and writing configuration files through the format registry. Writing is
/// refused when reading found a critical problem, when an edit would break the file, or when the
/// written text does not read back to the same values.
/// </summary>
public sealed class ConfigurationEngine(IConfigurationFormatRegistry registry) : IConfigurationEngine
{
    public bool Supports(ConfigFormat format) => registry.Find(format) is not null;

    public ConfigurationLoadResult Load(ReadOnlySpan<byte> bytes, ConfigFormat format)
    {
        if (registry.Find(format) is not { } definition)
        {
            return new ConfigurationLoadResult(null, format == ConfigFormat.Binary
                ? "Двоичный файл: доступен только просмотр."
                : $"Формат «{format}» пока не поддерживается редактором.");
        }

        var decoded = ConfigurationTextCodec.Decode(bytes);
        var parsed = definition.Parser.Parse(decoded.Text);
        var document = new ConfigurationDocument(
            format,
            decoded.Text,
            decoded.Layout,
            parsed.Sections,
            [.. decoded.Diagnostics, .. parsed.Diagnostics],
            definition.NameComparer);
        return new ConfigurationLoadResult(document, null);
    }

    public ConfigurationSaveResult Save(ConfigurationDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);

        var definition = registry.Find(document.Format)
            ?? throw new InvalidOperationException($"Формат «{document.Format}» не поддерживается.");

        if (document.HasCriticalErrors)
        {
            return Refused([.. document.Diagnostics.Where(d => d.IsCritical)]);
        }

        var problems = definition.Validator.Validate(document)
            .Concat(EncodingProblems(document))
            .ToArray();
        if (problems.Any(p => p.IsCritical))
        {
            return Refused(problems);
        }

        var notes = new List<string>();
        var text = definition.Writer.Write(document, notes);

        var verification = Verify(definition, document, text);
        if (verification is not null)
        {
            return Refused([.. problems, verification]);
        }

        var addsLines = document.Sections.Any(s => s.IsNew || s.Entries.Any(e => e.IsNew));
        if (document.Layout.HasMixedLineEndings && addsLines)
        {
            var ending = document.Layout.LineEnding switch { "\r\n" => "CRLF", "\n" => "LF", _ => "CR" };
            notes.Add($"В файле смешанные окончания строк; новые строки записаны с окончанием {ending}, как в большинстве строк.");
        }

        return new ConfigurationSaveResult(ConfigurationTextCodec.Encode(text, document.Layout), problems, notes);
    }

    private static IEnumerable<ConfigurationDiagnostic> EncodingProblems(ConfigurationDocument document)
    {
        foreach (var section in document.Sections.Where(s => s.IsNew && !ConfigurationTextCodec.CanEncode(s.Name, document.Layout)))
        {
            yield return ConfigurationDiagnostic.Critical(0, 0,
                $"Название секции «{section.Name}» нельзя сохранить в кодировке файла ({document.Layout.Describe()}).");
        }

        foreach (var entry in document.AllEntries.Where(e => e.IsModified))
        {
            if (!ConfigurationTextCodec.CanEncode(entry.Key, document.Layout) || !ConfigurationTextCodec.CanEncode(entry.Value, document.Layout))
            {
                yield return ConfigurationDiagnostic.Critical(entry.Line, 0,
                    $"Значение «{entry.Key}» содержит символы, которые нельзя сохранить в кодировке файла ({document.Layout.Describe()}).");
            }
        }
    }

    /// <summary>Reads the written text back: it must parse cleanly and give every key the value the document has.</summary>
    private static ConfigurationDiagnostic? Verify(ConfigurationFormatDefinition definition, ConfigurationDocument document, string text)
    {
        var parsed = definition.Parser.Parse(text);
        if (parsed.Diagnostics.Any(d => d.IsCritical))
        {
            return ConfigurationDiagnostic.Critical(0, 0, "Проверка не прошла: записанный текст не читается без ошибок. Файл не изменён.");
        }

        var reread = new ConfigurationDocument(document.Format, text, document.Layout, parsed.Sections, parsed.Diagnostics, document.NameComparer);
        foreach (var section in document.Sections)
        {
            foreach (var entry in section.Entries)
            {
                var effective = document.Find(section.Name, entry.Key);
                var readBack = reread.Find(section.Name, entry.Key);
                if (effective is not null && !string.Equals(readBack?.Value, effective.Value, StringComparison.Ordinal))
                {
                    return ConfigurationDiagnostic.Critical(entry.Line, 0,
                        $"Проверка не прошла: после записи «{entry.Key}» читается иначе. Файл не изменён.");
                }
            }
        }

        return null;
    }

    private static ConfigurationSaveResult Refused(IReadOnlyList<ConfigurationDiagnostic> diagnostics) => new(null, diagnostics, []);
}
