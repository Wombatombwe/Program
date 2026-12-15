using System.Text;
using ConfigMind.Domain.Configuration;

namespace ConfigMind.Application.Configuration;

/// <summary>
/// Scores how likely a file is to hold game settings. Pure logic; the scoring table is documented in
/// docs/Research/Config-Locations.md. One signal alone (such as the extension) only reaches Low confidence.
/// </summary>
public static class ConfigFileClassifier
{
    public const int HighThreshold = 70;
    public const int MediumThreshold = 50;
    public const int LowThreshold = 25;

    private static readonly Dictionary<string, ConfigFormat> ConfigExtensions = new(StringComparer.Ordinal)
    {
        [".ini"] = ConfigFormat.Ini,
        [".cfg"] = ConfigFormat.Cfg,
        [".conf"] = ConfigFormat.Cfg,
        [".json"] = ConfigFormat.Json,
        [".jsonc"] = ConfigFormat.Json,
        [".xml"] = ConfigFormat.Xml,
        [".config"] = ConfigFormat.Xml,
        [".toml"] = ConfigFormat.Toml,
        [".yaml"] = ConfigFormat.Yaml,
        [".yml"] = ConfigFormat.Yaml,
        [".properties"] = ConfigFormat.Properties,
    };

    /// <summary>Extensions that are never settings: skipped without reading the file.</summary>
    private static readonly HashSet<string> NeverConfigExtensions = new(StringComparer.Ordinal)
    {
        ".exe", ".dll", ".pdb", ".sys", ".msi", ".pak", ".bsa", ".ba2", ".esm", ".esp", ".esl", ".archive", ".bundle",
        ".assets", ".resource", ".ucas", ".utoc", ".bk2", ".bik", ".mp4", ".webm", ".wav", ".ogg", ".mp3", ".wem",
        ".png", ".jpg", ".jpeg", ".dds", ".tga", ".bmp", ".gif", ".ico", ".ttf", ".otf", ".zip", ".7z", ".rar",
        ".log", ".dmp", ".mdmp", ".tmp", ".bak", ".lock", ".jar", ".class", ".pyc",
    };

    private static readonly string[] SettingsNameHints =
    [
        "config", "setting", "pref", "option", "user", "graphic", "video", "display", "input", "control",
        "keybind", "binding", "launcher", "engine", "game", "custom", "profile",
    ];

    private static readonly HashSet<string> SettingsFolderHints = new(StringComparer.OrdinalIgnoreCase)
    {
        "config", "configs", "configuration", "cfg", "settings", "prefs", "preferences", "saved", "options",
    };

    /// <summary>Cheap check before any file is opened.</summary>
    public static bool IsWorthReading(ScannedFile file)
    {
        ArgumentNullException.ThrowIfNull(file);
        return !NeverConfigExtensions.Contains(file.Extension);
    }

    /// <summary>Returns null when the file does not reach <see cref="LowThreshold"/>.</summary>
    public static DiscoveredConfigFile? Classify(ScannedFile file, ReadOnlySpan<byte> head)
    {
        ArgumentNullException.ThrowIfNull(file);

        var reasons = new List<string>();
        var score = 0;
        var nameHint = HasSettingsName(file.FileName);

        var utf16 = DetectUtf16(head);
        if (head.IndexOf((byte)0) >= 0 && utf16 is null)
        {
            // Binary: listed only when the name clearly says settings, and never as editable.
            if (!nameHint)
            {
                return null;
            }

            return new DiscoveredConfigFile(file.Path, file.SizeBytes, file.LastModified, ConfigFormat.Binary,
                LowThreshold, DiscoveryConfidence.Low,
                ["Имя похоже на файл настроек", "Двоичный формат: только просмотр"], file.Location);
        }

        var text = Decode(head, utf16);
        var format = ConfigExtensions.GetValueOrDefault(file.Extension, ConfigFormat.Unknown);

        if (format != ConfigFormat.Unknown)
        {
            score += 35;
            reasons.Add($"Расширение {file.Extension}");
        }
        else if (file.Extension is ".txt" or "" && LooksLikeKeyValue(text))
        {
            format = ConfigFormat.KeyValueText;
            score += 25;
            reasons.Add("Текст из строк вида ключ=значение");
        }
        else
        {
            return null;
        }

        if (nameHint)
        {
            score += 25;
            reasons.Add("Имя похоже на файл настроек");
        }

        if (SettingsFolderHints.Contains(file.ParentFolderName))
        {
            score += 15;
            reasons.Add($"Лежит в папке «{file.ParentFolderName}»");
        }

        if (file.Location.IsUserProfileLocation)
        {
            score += 15;
            reasons.Add("Найден в папке игры в профиле пользователя");
        }

        if (ContentMatches(format, text))
        {
            // A JSON or XML file starting with { or < says little: data files look the same as settings.
            score += format is ConfigFormat.Json or ConfigFormat.Xml ? 10 : 20;
            reasons.Add("Содержимое соответствует формату");
        }

        if (score < LowThreshold)
        {
            return null;
        }

        var confidence = score >= HighThreshold ? DiscoveryConfidence.High
            : score >= MediumThreshold ? DiscoveryConfidence.Medium
            : DiscoveryConfidence.Low;

        return new DiscoveredConfigFile(file.Path, file.SizeBytes, file.LastModified, format, score, confidence, reasons, file.Location);
    }

    private static bool HasSettingsName(string fileName)
    {
        var name = Path.GetFileNameWithoutExtension(fileName).ToLowerInvariant();
        return SettingsNameHints.Any(h => name.Contains(h, StringComparison.Ordinal));
    }

    private static bool HasUtf16Bom(ReadOnlySpan<byte> head) =>
        head.Length >= 2 && ((head[0] == 0xFF && head[1] == 0xFE) || (head[0] == 0xFE && head[1] == 0xFF));

    /// <summary>
    /// UTF-16 with a byte-order mark, or without one when the bytes decode as plain text in one byte order,
    /// as some Windows games write their .ini files. Non-Latin text (Cyrillic, CJK) has non-zero high bytes,
    /// so the check relies on line breaks and ASCII keys giving zero high bytes and on the decoded text
    /// containing no control characters.
    /// </summary>
    internal static Encoding? DetectUtf16(ReadOnlySpan<byte> head)
    {
        if (HasUtf16Bom(head))
        {
            return head[0] == 0xFF ? Encoding.Unicode : Encoding.BigEndianUnicode;
        }

        var bytes = head[..(head.Length & ~1)];
        if (bytes.Length < 8)
        {
            return null;
        }

        if (IsPlausibleUtf16(bytes, littleEndian: true))
        {
            return Encoding.Unicode;
        }

        return IsPlausibleUtf16(bytes, littleEndian: false) ? Encoding.BigEndianUnicode : null;
    }

    private static bool IsPlausibleUtf16(ReadOnlySpan<byte> bytes, bool littleEndian)
    {
        var pairs = bytes.Length / 2;
        var zeroHigh = 0;
        for (var i = 0; i < bytes.Length; i += 2)
        {
            var low = littleEndian ? bytes[i] : bytes[i + 1];
            var high = littleEndian ? bytes[i + 1] : bytes[i];
            if (high == 0)
            {
                if (low == 0)
                {
                    return false; // U+0000 never appears in a text file
                }

                zeroHigh++;
            }
        }

        // ASCII keys, spaces and line breaks: a settings file always has some.
        if (zeroHigh * 10 < pairs)
        {
            return false;
        }

        // The head may end in the middle of a surrogate pair.
        var lastUnit = littleEndian ? (bytes[^1] << 8) | bytes[^2] : (bytes[^2] << 8) | bytes[^1];
        if (char.IsHighSurrogate((char)lastUnit))
        {
            bytes = bytes[..^2];
        }

        // Unpaired surrogates decode as U+FFFD.
        var text = (littleEndian ? Encoding.Unicode : Encoding.BigEndianUnicode).GetString(bytes);
        foreach (var c in text)
        {
            if (c == '\uFFFD' || (char.IsControl(c) && c is not ('\t' or '\r' or '\n')))
            {
                return false;
            }
        }

        return true;
    }

    private static string Decode(ReadOnlySpan<byte> head, Encoding? utf16)
    {
        if (utf16 is not null)
        {
            var skip = HasUtf16Bom(head) ? 2 : 0;
            return utf16.GetString(head[skip..(head.Length & ~1)]);
        }

        if (head.Length >= 3 && head[0] == 0xEF && head[1] == 0xBB && head[2] == 0xBF)
        {
            head = head[3..];
        }

        return Encoding.UTF8.GetString(head);
    }

    internal static bool ContentMatches(ConfigFormat format, string text)
    {
        var trimmed = text.TrimStart();
        return format switch
        {
            ConfigFormat.Json => trimmed.StartsWith('{') || trimmed.StartsWith('['),
            ConfigFormat.Xml => trimmed.StartsWith("<?xml", StringComparison.OrdinalIgnoreCase) || trimmed.StartsWith('<'),
            ConfigFormat.Ini => HasIniSection(text) && LooksLikeKeyValue(text),
            ConfigFormat.Toml => LooksLikeKeyValue(text),
            ConfigFormat.Cfg or ConfigFormat.Properties or ConfigFormat.KeyValueText or ConfigFormat.Yaml => LooksLikeKeyValue(text),
            _ => false,
        };
    }

    private static bool HasIniSection(string text) =>
        Lines(text).Any(l => l.StartsWith('[') && l.EndsWith(']') && l.Length > 2);

    /// <summary>At least two lines and most meaningful lines look like key=value, key:value or "key value".</summary>
    internal static bool LooksLikeKeyValue(string text)
    {
        var meaningful = 0;
        var pairs = 0;
        foreach (var line in Lines(text))
        {
            if (line.StartsWith('#') || line.StartsWith(';') || line.StartsWith("//", StringComparison.Ordinal)
                || (line.StartsWith('[') && line.EndsWith(']')))
            {
                continue;
            }

            meaningful++;
            var separator = line.IndexOfAny(['=', ':']);
            if (separator > 0 && separator < 128)
            {
                // Keys are short: at most three words ("bFull Screen" in Skyrim.ini has a space).
                if (line[..separator].Split(' ', StringSplitOptions.RemoveEmptyEntries).Length <= 3)
                {
                    pairs++;
                }
            }
            else if (IsSpaceSeparatedPair(line))
            {
                pairs++; // "key value" as in Source engine .cfg files
            }
        }

        return pairs >= 2 && pairs * 10 >= meaningful * 7;
    }

    /// <summary>
    /// "sensitivity 2.5", "cl_showfps 1" or "bind w +forward": an identifier followed by one or two values.
    /// Short prose ("Thanks everyone") is not a pair: either the key must look like code or the value like a value.
    /// </summary>
    private static bool IsSpaceSeparatedPair(string line)
    {
        var tokens = line.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        if (tokens.Length is not (2 or 3) || line.Length >= 256
            || !tokens[0].All(c => char.IsLetterOrDigit(c) || c is '_' or '.' or '-' or '+'))
        {
            return false;
        }

        return LooksLikeCodeKey(tokens[0]) || LooksLikeValue(tokens[^1]);
    }

    private static readonly HashSet<string> ConsoleCommands = new(StringComparer.OrdinalIgnoreCase)
    {
        "bind", "alias", "set", "seta", "sets", "exec", "unbind",
    };

    /// <summary>cl_showfps, r.ScreenPercentage, bFullScreen, fps_max, iSize2: not an ordinary word.</summary>
    private static bool LooksLikeCodeKey(string key) =>
        ConsoleCommands.Contains(key)
        || key.Any(c => c is '_' or '.' || char.IsDigit(c))
        || key.Skip(1).Any(char.IsUpper);

    /// <summary>A number, boolean, quoted string or +command.</summary>
    private static bool LooksLikeValue(string value) =>
        double.TryParse(value, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out _)
        || value is "true" or "false" or "on" or "off" or "yes" or "no"
        || (value.Length >= 2 && value[0] == '"' && value[^1] == '"')
        || value.StartsWith('+') || value.StartsWith('-');

    private static IEnumerable<string> Lines(string text) =>
        text.Split(['\r', '\n']).Select(l => l.Trim()).Where(l => l.Length > 0);
}
