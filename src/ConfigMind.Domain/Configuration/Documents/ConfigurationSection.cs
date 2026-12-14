namespace ConfigMind.Domain.Configuration.Documents;

/// <summary>A named group of entries. The entries before the first header belong to the unnamed global section.</summary>
public sealed class ConfigurationSection
{
    private readonly List<ConfigurationEntry> _entries = [];
    private readonly System.Collections.ObjectModel.ReadOnlyCollection<ConfigurationEntry> _readOnlyEntries;

    /// <summary>A section read from the file.</summary>
    public ConfigurationSection(string name, int line, TextSpan? headerLineSpan)
    {
        ArgumentNullException.ThrowIfNull(name);

        Name = name;
        Line = line;
        HeaderLineSpan = headerLineSpan;
        _readOnlyEntries = _entries.AsReadOnly();
    }

    /// <summary>A section the user adds.</summary>
    public static ConfigurationSection CreateNew(string name)
    {
        // An empty name is the global section, which every document already has.
        ArgumentException.ThrowIfNullOrEmpty(name);
        return new(name, 0, null) { IsNew = true };
    }

    /// <summary>Empty for the global section.</summary>
    public string Name { get; }

    public bool IsGlobal => Name.Length == 0;

    /// <summary>1-based line of the header; 0 for the global section or a new one.</summary>
    public int Line { get; }

    /// <summary>The header line, including its line break; null for the global section or a new one.</summary>
    public TextSpan? HeaderLineSpan { get; }

    public bool IsNew { get; private init; }

    /// <summary>This header appears more than once in the file.</summary>
    public bool IsDuplicate { get; set; }

    /// <summary>A read-only view: entries change only through <see cref="AddParsed"/> and <see cref="AddNew"/>.</summary>
    public IReadOnlyList<ConfigurationEntry> Entries => _readOnlyEntries;

    /// <summary>Adds an entry read from the file (used by parsers).</summary>
    public void AddParsed(ConfigurationEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        if (entry.IsNew)
        {
            throw new ArgumentException("A parsed entry must have a place in the file.", nameof(entry));
        }

        _entries.Add(entry);
    }

    /// <summary>Adds a new key at the end of the section.</summary>
    public ConfigurationEntry AddNew(string key, string value)
    {
        var entry = ConfigurationEntry.CreateNew(key, value);
        _entries.Add(entry);
        return entry;
    }
}
