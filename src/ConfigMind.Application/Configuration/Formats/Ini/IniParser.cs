using ConfigMind.Application.Configuration.Engine;
using ConfigMind.Domain.Configuration.Documents;

namespace ConfigMind.Application.Configuration.Formats.Ini;

/// <summary>
/// Reads INI files as games write them: <c>[Section]</c> headers, <c>key=value</c> lines, whole-line
/// comments starting with <c>;</c> or <c>#</c>. Names ignore case, as in the Windows profile API.
/// There are no inline comments: everything after <c>=</c> is the value, because game values often
/// contain <c>;</c> or <c>#</c>. Unrecognised lines are kept as they are.
/// </summary>
public sealed class IniParser : IConfigurationParser
{
    /// <summary>Unreal Engine array operations (<c>+Key</c>, <c>-Key</c>, <c>.Key</c>, <c>!Key</c>) repeat keys on purpose.</summary>
    internal static bool IsArrayOperation(string key) => key.Length > 1 && key[0] is '+' or '-' or '.' or '!';

    public ParsedConfiguration Parse(string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        var diagnostics = new List<ConfigurationDiagnostic>();
        var global = new ConfigurationSection(string.Empty, 0, null);
        var sections = new List<ConfigurationSection> { global };
        var current = global;
        var firstSection = new Dictionary<string, ConfigurationSection>(StringComparer.OrdinalIgnoreCase);
        var firstKey = new Dictionary<(string Section, string Key), ConfigurationEntry>(SectionKeyComparer.Instance);

        foreach (var line in TextLines.Enumerate(text))
        {
            var content = text.AsSpan(line.Start, line.ContentLength);
            var lineSpan = new TextSpan(line.Start, line.ContentLength + line.BreakLength);

            if (content.IndexOf('\0') is var nul and >= 0)
            {
                diagnostics.Add(ConfigurationDiagnostic.Critical(line.Number, nul + 1, "В строке есть нулевой символ: похоже, файл двоичный или повреждён."));
                continue;
            }

            var indent = content.Length - content.TrimStart().Length;
            if (indent == content.Length || content[indent] is ';' or '#')
            {
                continue; // blank line or comment
            }

            if (content[indent] == '[')
            {
                var close = content.IndexOf(']');
                if (close < 0)
                {
                    diagnostics.Add(ConfigurationDiagnostic.Critical(line.Number, indent + 1, "Заголовок секции не закрыт: нет «]»."));
                    continue;
                }

                var rest = content[(close + 1)..].Trim();
                if (!rest.IsEmpty && rest[0] is not (';' or '#'))
                {
                    diagnostics.Add(ConfigurationDiagnostic.Warning(line.Number, close + 2, "После заголовка секции есть лишний текст; он сохранится как есть."));
                }

                var name = content[(indent + 1)..close].Trim().ToString();
                if (name.Length == 0)
                {
                    // "[]" would make a second unnamed section, indistinguishable from the global one.
                    diagnostics.Add(ConfigurationDiagnostic.Critical(line.Number, indent + 1, "У секции пустое имя: «[]»."));
                    continue;
                }

                var section = new ConfigurationSection(name, line.Number, lineSpan);
                if (firstSection.TryGetValue(section.Name, out var earlier))
                {
                    earlier.IsDuplicate = true;
                    section.IsDuplicate = true;
                    diagnostics.Add(ConfigurationDiagnostic.Warning(line.Number, indent + 1,
                        $"Секция [{section.Name}] повторяется (впервые в строке {earlier.Line}); параметры читаются из всех её копий."));
                }
                else
                {
                    firstSection[section.Name] = section;
                }

                sections.Add(section);
                current = section;
                continue;
            }

            var equals = content.IndexOf('=');
            if (equals < 0)
            {
                diagnostics.Add(ConfigurationDiagnostic.Warning(line.Number, indent + 1, "Строка не похожа на «ключ=значение»; она сохранится без изменений."));
                continue;
            }

            var key = content[..equals].Trim().ToString();
            if (key.Length == 0)
            {
                diagnostics.Add(ConfigurationDiagnostic.Warning(line.Number, indent + 1, "Пустой ключ перед «=»; строка сохранится без изменений."));
                continue;
            }

            var valueStart = equals + 1;
            while (valueStart < content.Length && char.IsWhiteSpace(content[valueStart]))
            {
                valueStart++;
            }

            var valueEnd = content.Length;
            while (valueEnd > valueStart && char.IsWhiteSpace(content[valueEnd - 1]))
            {
                valueEnd--;
            }

            var valueSpan = new TextSpan(line.Start + valueStart, valueEnd - valueStart);
            var entry = new ConfigurationEntry(key, text.Substring(valueSpan.Start, valueSpan.Length), line.Number, valueSpan, lineSpan);

            if (!IsArrayOperation(key))
            {
                if (firstKey.TryGetValue((current.Name, key), out var first))
                {
                    first.IsDuplicate = true;
                    entry.IsDuplicate = true;
                    diagnostics.Add(ConfigurationDiagnostic.Warning(line.Number, indent + 1,
                        $"Ключ «{key}» повторяется (впервые в строке {first.Line}); действует последнее значение."));
                }
                else
                {
                    firstKey[(current.Name, key)] = entry;
                }
            }

            current.AddParsed(entry);
        }

        return new ParsedConfiguration(sections, diagnostics);
    }

    private sealed class SectionKeyComparer : IEqualityComparer<(string Section, string Key)>
    {
        public static readonly SectionKeyComparer Instance = new();

        public bool Equals((string Section, string Key) x, (string Section, string Key) y) =>
            StringComparer.OrdinalIgnoreCase.Equals(x.Section, y.Section) && StringComparer.OrdinalIgnoreCase.Equals(x.Key, y.Key);

        public int GetHashCode((string Section, string Key) obj) =>
            HashCode.Combine(StringComparer.OrdinalIgnoreCase.GetHashCode(obj.Section), StringComparer.OrdinalIgnoreCase.GetHashCode(obj.Key));
    }
}
