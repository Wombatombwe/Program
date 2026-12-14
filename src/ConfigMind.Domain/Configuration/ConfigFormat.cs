namespace ConfigMind.Domain.Configuration;

/// <summary>The format a discovered file probably has. Detection is a guess until a parser confirms it.</summary>
public enum ConfigFormat
{
    Unknown,
    Ini,
    Json,
    Xml,
    Cfg,
    Toml,
    Yaml,
    Properties,
    KeyValueText,

    /// <summary>Binary data: can be shown, not edited (Master Plan §2.3).</summary>
    Binary,
}
