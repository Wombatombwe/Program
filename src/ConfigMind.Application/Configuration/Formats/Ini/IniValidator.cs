using ConfigMind.Application.Configuration.Engine;
using ConfigMind.Domain.Configuration.Documents;

namespace ConfigMind.Application.Configuration.Formats.Ini;

/// <summary>Refuses edits that INI cannot hold: line breaks, keys that would read as something else, values with edge spaces.</summary>
public sealed class IniValidator : IConfigurationValidator
{
    public IReadOnlyList<ConfigurationDiagnostic> Validate(ConfigurationDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);

        var problems = new List<ConfigurationDiagnostic>();
        foreach (var section in document.Sections)
        {
            // New keys have no line yet: point at their section's header (0 for a new section).
            var place = section.Line;
            if (section.IsNew && (section.Name.Trim().Length == 0 || section.Name != section.Name.Trim()
                || section.Name.IndexOfAny(['[', ']', '\r', '\n']) >= 0))
            {
                problems.Add(ConfigurationDiagnostic.Critical(0, 0,
                    $"Название секции «{section.Name}» не подходит для INI: оно не должно быть пустым, начинаться или заканчиваться пробелом, содержать [ ] или перенос строки."));
            }

            foreach (var entry in section.Entries.Where(e => e.IsModified))
            {
                if (entry.IsNew && !IsValidKey(entry.Key))
                {
                    problems.Add(ConfigurationDiagnostic.Critical(place, 0,
                        $"Ключ «{entry.Key}» в секции {SectionLabel(section)} не подходит для INI: он не должен быть пустым, начинаться с ; # [ или пробела, содержать = или перенос строки."));
                }

                if (entry.Value.IndexOfAny(['\r', '\n', '\0']) >= 0)
                {
                    problems.Add(ConfigurationDiagnostic.Critical(entry.IsNew ? place : entry.Line, 0,
                        $"Значение «{entry.Key}» содержит перенос строки или нулевой символ: в INI значение занимает одну строку."));
                }
                else if (entry.Value.Length > 0 && (char.IsWhiteSpace(entry.Value[0]) || char.IsWhiteSpace(entry.Value[^1])))
                {
                    problems.Add(ConfigurationDiagnostic.Critical(entry.IsNew ? place : entry.Line, 0,
                        $"Значение «{entry.Key}» начинается или заканчивается пробелом: при чтении INI такие пробелы теряются."));
                }
            }
        }

        return problems;
    }

    private static string SectionLabel(ConfigurationSection section) =>
        section.IsGlobal ? "без имени (начало файла)" : $"[{section.Name}]";

    private static bool IsValidKey(string key) =>
        key.Length > 0
        && key == key.Trim()
        && key[0] is not (';' or '#' or '[')
        && key.IndexOfAny(['=', '\r', '\n', '\0']) < 0;
}
