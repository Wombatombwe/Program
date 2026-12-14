namespace ConfigMind.Domain.Configuration.Documents;

/// <summary>
/// One key and its value. Entries read from a file remember where their value was, so a writer can
/// replace only that value and keep everything else in the file as it was.
/// </summary>
public sealed class ConfigurationEntry
{
    /// <summary>An entry read from the file.</summary>
    public ConfigurationEntry(string key, string value, int line, TextSpan valueSpan, TextSpan lineSpan)
        : this(key, value, line, (TextSpan?)valueSpan, lineSpan)
    {
    }

    private ConfigurationEntry(string key, string value, int line, TextSpan? valueSpan, TextSpan? lineSpan)
    {
        ArgumentNullException.ThrowIfNull(key);
        ArgumentNullException.ThrowIfNull(value);

        Key = key;
        Value = value;
        OriginalValue = value;
        Line = line;
        ValueSpan = valueSpan;
        LineSpan = lineSpan;
    }

    /// <summary>An entry the user adds; it has no place in the original file yet.</summary>
    public static ConfigurationEntry CreateNew(string key, string value) => new(key, value, 0, null, null);

    public string Key { get; }

    public string Value { get; private set; }

    public string OriginalValue { get; }

    /// <summary>1-based line in the original file; 0 for a new entry.</summary>
    public int Line { get; }

    /// <summary>Where the value is in the original text; null for a new entry.</summary>
    public TextSpan? ValueSpan { get; }

    /// <summary>The whole line, including its line break; null for a new entry.</summary>
    public TextSpan? LineSpan { get; }

    /// <summary>The same key appears more than once in its section.</summary>
    public bool IsDuplicate { get; set; }

    public bool IsNew => ValueSpan is null;

    public bool IsModified => IsNew || !string.Equals(Value, OriginalValue, StringComparison.Ordinal);

    public void SetValue(string value)
    {
        ArgumentNullException.ThrowIfNull(value);
        Value = value;
    }
}
