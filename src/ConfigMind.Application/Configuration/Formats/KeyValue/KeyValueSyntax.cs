using ConfigMind.Domain.Configuration;
using ConfigMind.Domain.Configuration.Documents;

namespace ConfigMind.Application.Configuration.Formats.KeyValue;

/// <summary>
/// The rules of one line-based "key value" format. These formats have no sections: every key is in the
/// global section.
/// </summary>
public sealed record KeyValueSyntax
{
    public required ConfigFormat Format { get; init; }

    public required string DisplayName { get; init; }

    public required StringComparer KeyComparer { get; init; }

    /// <summary>Whole-line comment starts, checked after leading spaces.</summary>
    public required IReadOnlyList<string> CommentPrefixes { get; init; }

    /// <summary>Characters that separate a key from its value, for example "=" or "=:".</summary>
    public required string Separators { get; init; }

    /// <summary>Source/Quake style: a key, then whitespace, then the value ("sensitivity 2.5").</summary>
    public bool WhitespaceSeparates { get; init; }

    /// <summary>In whitespace-separated lines, <c>//</c> outside quotes starts a comment.</summary>
    public bool SlashCommentsAfterValue { get; init; }

    /// <summary>Java properties: the key also ends at whitespace (<c>server-port 25565</c>).</summary>
    public bool WhitespaceEndsKey { get; init; }

    /// <summary>Java properties: a line ending in an odd number of backslashes continues on the next line.</summary>
    public bool BackslashContinues { get; init; }

    /// <summary>Commands whose first argument is part of the key: <c>bind "w" "+forward"</c> has key <c>bind "w"</c>.</summary>
    public IReadOnlySet<string> CompoundCommands { get; init; } = new HashSet<string>();

    /// <summary>Commands that are normally repeated (<c>exec</c>, <c>echo</c>): no duplicate warning.</summary>
    public IReadOnlySet<string> RepeatableKeys { get; init; } = new HashSet<string>();

    /// <summary>Used for new keys when the file has no key to copy the style from.</summary>
    public required string DefaultSeparator { get; init; }

    /// <summary>
    /// The text between the key and the value of an entry read from the file (" ", " = ", ":"),
    /// or null when it cannot be told.
    /// </summary>
    internal string? SeparatorOf(ConfigurationDocument document, ConfigurationEntry entry)
    {
        if (entry.IsNew)
        {
            return null;
        }

        var text = document.OriginalText;
        var lineStart = entry.LineSpan!.Value.Start;
        var valueStart = entry.ValueSpan!.Value.Start;
        var start = valueStart;
        while (start > lineStart && (char.IsWhiteSpace(text[start - 1]) || Separators.Contains(text[start - 1], StringComparison.Ordinal)))
        {
            start--;
        }

        return start < valueStart && start > lineStart ? text[start..valueStart] : null;
    }

    /// <summary>The separator new keys get: copied from the first key in the file, so new lines look like old ones.</summary>
    internal string SeparatorForNewKeys(ConfigurationDocument document) =>
        document.AllEntries
            .Where(e => !e.IsNew)
            .Select(e => SeparatorOf(document, e))
            .FirstOrDefault(s => s is not null)
        ?? DefaultSeparator;

    /// <summary>True when the separator contains one of <see cref="Separators"/> ("key = value" rather than "key value").</summary>
    internal bool UsesSeparatorCharacter(string separator) => separator.AsSpan().IndexOfAny(Separators) >= 0;
}
