namespace ConfigMind.Infrastructure.Steam.KeyValues;

/// <summary>
/// A node of a Valve text KeyValues document: either a string value or a block of child nodes.
/// Keys compare case-insensitively; duplicate keys are kept in order.
/// </summary>
public sealed class KeyValueNode
{
    private static readonly IReadOnlyList<KeyValueNode> NoChildren = [];

    private KeyValueNode(string key, string? value, IReadOnlyList<KeyValueNode> children, int line)
    {
        Key = key;
        Value = value;
        Children = children;
        Line = line;
    }

    public string Key { get; }

    /// <summary>The string value, or null when this node is a block.</summary>
    public string? Value { get; }

    public IReadOnlyList<KeyValueNode> Children { get; }

    /// <summary>1-based line where the key appeared, for error messages.</summary>
    public int Line { get; }

    public bool IsBlock => Value is null;

    public static KeyValueNode CreateValue(string key, string value, int line) => new(key, value, NoChildren, line);

    public static KeyValueNode CreateBlock(string key, IReadOnlyList<KeyValueNode> children, int line) => new(key, null, children, line);

    /// <summary>First child with the given key, or null.</summary>
    public KeyValueNode? this[string key] =>
        Children.FirstOrDefault(c => string.Equals(c.Key, key, StringComparison.OrdinalIgnoreCase));

    /// <summary>String value of the first child with the given key, or null if missing or a block.</summary>
    public string? GetString(string key) => this[key]?.Value;
}
