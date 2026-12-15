using ConfigMind.Application.Configuration.Engine;
using ConfigMind.Domain.Configuration;

namespace ConfigMind.Application.Configuration.Formats.KeyValue;

/// <summary>The line-based key-value formats the engine edits.</summary>
public static class KeyValueFormats
{
    /// <summary>
    /// .cfg / .conf: Source and Quake console files (<c>sensitivity "2.5"</c>, <c>bind "w" "+forward"</c>,
    /// <c>seta r_mode "3"</c>, <c>// comment</c>) and plain <c>key=value</c> files. Names ignore case, as the
    /// Source console does.
    /// </summary>
    public static readonly KeyValueSyntax CfgSyntax = new()
    {
        Format = ConfigFormat.Cfg,
        DisplayName = "CFG",
        KeyComparer = StringComparer.OrdinalIgnoreCase,
        CommentPrefixes = ["//", "#", ";"],
        Separators = "=",
        WhitespaceSeparates = true,
        SlashCommentsAfterValue = true,
        CompoundCommands = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "bind", "unbind", "alias", "set", "seta", "sets", "setu" },
        RepeatableKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "exec", "echo", "say", "wait", "unbindall", "clear" },
        DefaultSeparator = " ",
    };

    /// <summary>.txt settings such as Minecraft options.txt: <c>key:value</c> or <c>key=value</c>. Names are case-sensitive.</summary>
    public static readonly KeyValueSyntax TextSyntax = new()
    {
        Format = ConfigFormat.KeyValueText,
        DisplayName = "TXT (ключ:значение)",
        KeyComparer = StringComparer.Ordinal,
        CommentPrefixes = ["#", ";", "//"],
        Separators = "=:",
        DefaultSeparator = "=",
    };

    /// <summary>
    /// Java .properties, such as Minecraft server.properties: <c>key=value</c> or <c>key:value</c>,
    /// comments with <c>#</c> or <c>!</c>. Escapes (<c>§</c>) are shown and edited as written.
    /// </summary>
    public static readonly KeyValueSyntax PropertiesSyntax = new()
    {
        Format = ConfigFormat.Properties,
        DisplayName = "properties",
        KeyComparer = StringComparer.Ordinal,
        CommentPrefixes = ["#", "!"],
        Separators = "=:",
        BackslashContinues = true,
        WhitespaceEndsKey = true,
        DefaultSeparator = "=",
    };

    public static ConfigurationFormatDefinition Cfg() => Create(CfgSyntax);

    public static ConfigurationFormatDefinition Text() => Create(TextSyntax);

    public static ConfigurationFormatDefinition Properties() => Create(PropertiesSyntax);

    private static ConfigurationFormatDefinition Create(KeyValueSyntax syntax) =>
        new(syntax.Format, syntax.DisplayName, syntax.KeyComparer,
            new KeyValueParser(syntax), new KeyValueWriter(syntax), new KeyValueValidator(syntax));
}
