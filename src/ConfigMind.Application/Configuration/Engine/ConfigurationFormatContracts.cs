using ConfigMind.Domain.Configuration;
using ConfigMind.Domain.Configuration.Documents;

namespace ConfigMind.Application.Configuration.Engine;

/// <summary>What a parser found in a text.</summary>
public sealed record ParsedConfiguration(IReadOnlyList<ConfigurationSection> Sections, IReadOnlyList<ConfigurationDiagnostic> Diagnostics);

/// <summary>Reads text into sections and entries. Never throws on bad input: problems become diagnostics.</summary>
public interface IConfigurationParser
{
    ParsedConfiguration Parse(string text);
}

/// <summary>Produces the text of a document, changing only what was edited.</summary>
public interface IConfigurationWriter
{
    /// <param name="notes">Formatting choices the user should know about (for example where new keys go).</param>
    string Write(ConfigurationDocument document, ICollection<string> notes);
}

/// <summary>Checks that the edits in a document can be written without breaking the file.</summary>
public interface IConfigurationValidator
{
    IReadOnlyList<ConfigurationDiagnostic> Validate(ConfigurationDocument document);
}

/// <summary>Everything the engine needs for one format.</summary>
public sealed record ConfigurationFormatDefinition(
    ConfigFormat Format,
    string DisplayName,
    StringComparer NameComparer,
    IConfigurationParser Parser,
    IConfigurationWriter Writer,
    IConfigurationValidator Validator);

public interface IConfigurationFormatRegistry
{
    IReadOnlyCollection<ConfigFormat> SupportedFormats { get; }

    ConfigurationFormatDefinition? Find(ConfigFormat format);
}

/// <summary>The formats the engine can edit. Binary and unknown formats are never registered.</summary>
public sealed class ConfigurationFormatRegistry : IConfigurationFormatRegistry
{
    private readonly Dictionary<ConfigFormat, ConfigurationFormatDefinition> _formats = [];

    public ConfigurationFormatRegistry(IEnumerable<ConfigurationFormatDefinition> definitions)
    {
        ArgumentNullException.ThrowIfNull(definitions);

        foreach (var definition in definitions)
        {
            if (definition.Format is ConfigFormat.Binary or ConfigFormat.Unknown)
            {
                throw new ArgumentException($"Формат {definition.Format} нельзя редактировать.", nameof(definitions));
            }

            if (!_formats.TryAdd(definition.Format, definition))
            {
                throw new ArgumentException($"Формат {definition.Format} зарегистрирован дважды.", nameof(definitions));
            }
        }
    }

    public IReadOnlyCollection<ConfigFormat> SupportedFormats => _formats.Keys;

    public ConfigurationFormatDefinition? Find(ConfigFormat format) => _formats.GetValueOrDefault(format);
}
