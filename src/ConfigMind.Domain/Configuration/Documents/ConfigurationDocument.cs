namespace ConfigMind.Domain.Configuration.Documents;

/// <summary>
/// A configuration file read into sections and entries. It keeps the original text, so writing an
/// unchanged document gives back the file exactly, and an edit changes only the edited values.
/// </summary>
public sealed class ConfigurationDocument
{
    private readonly List<ConfigurationSection> _sections;

    public ConfigurationDocument(
        ConfigFormat format,
        string originalText,
        TextLayout layout,
        IReadOnlyList<ConfigurationSection> sections,
        IReadOnlyList<ConfigurationDiagnostic> diagnostics,
        StringComparer nameComparer)
    {
        ArgumentNullException.ThrowIfNull(originalText);
        ArgumentNullException.ThrowIfNull(layout);
        ArgumentNullException.ThrowIfNull(sections);
        ArgumentNullException.ThrowIfNull(diagnostics);
        ArgumentNullException.ThrowIfNull(nameComparer);

        if (sections.Count == 0 || !sections[0].IsGlobal || sections.Skip(1).Any(s => s.IsGlobal))
        {
            throw new ArgumentException("The first section, and only the first, must be the global one.", nameof(sections));
        }

        Format = format;
        OriginalText = originalText;
        Layout = layout;
        _sections = [.. sections];
        Sections = _sections.AsReadOnly();
        Diagnostics = [.. diagnostics]; // a copy: HasCriticalErrors must not change behind the document's back
        NameComparer = nameComparer;
    }

    public ConfigFormat Format { get; }

    public string OriginalText { get; }

    public TextLayout Layout { get; }

    /// <summary>The global section first, then the sections in file order, then new ones.</summary>
    public IReadOnlyList<ConfigurationSection> Sections { get; }

    public IReadOnlyList<ConfigurationDiagnostic> Diagnostics { get; }

    /// <summary>How section names and keys compare (INI names ignore case).</summary>
    public StringComparer NameComparer { get; }

    public ConfigurationSection Global => _sections[0];

    /// <summary>A critical problem was found while reading: the file must not be written.</summary>
    public bool HasCriticalErrors => Diagnostics.Any(d => d.IsCritical);

    public bool IsModified => _sections.Any(s => s.IsNew || s.Entries.Any(e => e.IsModified));

    /// <summary>A snapshot, so a loop over it may add keys or sections.</summary>
    public IReadOnlyList<ConfigurationEntry> AllEntries => [.. _sections.SelectMany(s => s.Entries)];

    /// <summary>The first section with this name (a repeated header has more than one).</summary>
    public ConfigurationSection? FindSection(string name) =>
        _sections.FirstOrDefault(s => NameComparer.Equals(s.Name, name));

    /// <summary>
    /// The entry that takes effect for <paramref name="key"/>: the last one, across repeated sections,
    /// as most games read INI files.
    /// </summary>
    public ConfigurationEntry? Find(string section, string key) =>
        _sections.Where(s => NameComparer.Equals(s.Name, section))
            .SelectMany(s => s.Entries)
            .LastOrDefault(e => NameComparer.Equals(e.Key, key));

    public ConfigurationSection GetOrAddSection(string name)
    {
        ArgumentNullException.ThrowIfNull(name);

        // "" finds the global section, so a second global section is never created.
        if (FindSection(name) is { } existing)
        {
            return existing;
        }

        var section = ConfigurationSection.CreateNew(name);
        _sections.Add(section);
        return section;
    }

    /// <summary>Changes the effective entry, or adds the key to the section when it is missing.</summary>
    public ConfigurationEntry SetValue(string section, string key, string value)
    {
        ArgumentNullException.ThrowIfNull(key);
        ArgumentNullException.ThrowIfNull(value);

        if (Find(section, key) is { } entry)
        {
            entry.SetValue(value);
            return entry;
        }

        // Add to the last section with this name, so the new key is read after the earlier ones.
        var target = _sections.LastOrDefault(s => NameComparer.Equals(s.Name, section)) ?? GetOrAddSection(section);
        return target.AddNew(key, value);
    }
}
