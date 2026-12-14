using ConfigMind.Application.Configuration.Engine;
using ConfigMind.Domain.Configuration.Documents;

namespace ConfigMind.Application.Configuration.Formats.KeyValue;

/// <summary>Refuses edits a key-value line cannot hold.</summary>
public sealed class KeyValueValidator(KeyValueSyntax syntax) : IConfigurationValidator
{
    public IReadOnlyList<ConfigurationDiagnostic> Validate(ConfigurationDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);

        var problems = new List<ConfigurationDiagnostic>();
        foreach (var section in document.Sections.Where(s => !s.IsGlobal))
        {
            problems.Add(ConfigurationDiagnostic.Critical(0, 0,
                $"В формате {syntax.DisplayName} нет секций: секцию «{section.Name}» добавить нельзя."));
        }

        var newKeySeparator = syntax.SeparatorForNewKeys(document);
        foreach (var entry in document.Global.Entries.Where(e => e.IsModified))
        {
            if (entry.IsNew && !IsValidKey(entry.Key))
            {
                problems.Add(ConfigurationDiagnostic.Critical(0, 0,
                    $"Ключ «{entry.Key}» не подходит для формата {syntax.DisplayName}: он не должен быть пустым, начинаться с комментария, содержать разделитель, пробелы по краям или перенос строки."));
            }

            var value = entry.Value;
            if (value.AsSpan().IndexOfAny('\r', '\n', '\0') >= 0)
            {
                problems.Add(ConfigurationDiagnostic.Critical(entry.Line, 0,
                    $"Значение «{entry.Key}» содержит перенос строки или нулевой символ: значение занимает одну строку."));
                continue;
            }

            if (value.Length > 0 && (char.IsWhiteSpace(value[0]) || char.IsWhiteSpace(value[^1])))
            {
                problems.Add(ConfigurationDiagnostic.Critical(entry.Line, 0,
                    $"Значение «{entry.Key}» начинается или заканчивается пробелом: при чтении такие пробелы теряются."));
            }

            var separator = entry.IsNew ? newKeySeparator : syntax.SeparatorOf(document, entry) ?? newKeySeparator;
            if (syntax.SlashCommentsAfterValue && !syntax.UsesSeparatorCharacter(separator)
                && KeyValueParser.SlashCommentStart(value, 0) is not null)
            {
                problems.Add(ConfigurationDiagnostic.Critical(entry.Line, 0,
                    $"Значение «{entry.Key}» содержит // вне кавычек: в {syntax.DisplayName} это начало комментария. Возьмите значение в кавычки."));
            }

            if (syntax.BackslashContinues && value.EndsWith('\\') && (value.Length - value.TrimEnd('\\').Length) % 2 == 1)
            {
                problems.Add(ConfigurationDiagnostic.Critical(entry.Line, 0,
                    $"Значение «{entry.Key}» заканчивается обратной косой чертой: в {syntax.DisplayName} она переносит значение на следующую строку."));
            }
        }

        return problems;
    }

    private bool IsValidKey(string key)
    {
        if (key.Length == 0 || key != key.Trim() || key.AsSpan().IndexOfAny('\r', '\n', '\0') >= 0
            || key.AsSpan().IndexOfAny(syntax.Separators) >= 0
            || syntax.CommentPrefixes.Any(p => key.StartsWith(p, StringComparison.Ordinal)))
        {
            return false;
        }

        if (syntax.WhitespaceEndsKey)
        {
            return !key.Any(char.IsWhiteSpace);
        }

        if (!syntax.WhitespaceSeparates)
        {
            return true;
        }

        // "cl_showfps", or a compound key such as "bind w" / "bind \"w\"".
        var words = key.Split(' ');
        return words.Length == 1
            ? !key.Contains('"', StringComparison.Ordinal)
            : words.Length == 2 && syntax.CompoundCommands.Contains(words[0]) && words[1].Length > 0
              && !key.Contains('\t', StringComparison.Ordinal);
    }
}
