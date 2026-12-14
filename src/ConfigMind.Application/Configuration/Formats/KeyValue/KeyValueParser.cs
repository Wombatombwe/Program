using ConfigMind.Application.Configuration.Engine;
using ConfigMind.Domain.Configuration.Documents;

namespace ConfigMind.Application.Configuration.Formats.KeyValue;

/// <summary>Reads one key and value per line. Never throws on bad input: problems become diagnostics; unknown lines are kept.</summary>
public sealed class KeyValueParser(KeyValueSyntax syntax) : IConfigurationParser
{
    public ParsedConfiguration Parse(string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        var diagnostics = new List<ConfigurationDiagnostic>();
        var global = new ConfigurationSection(string.Empty, 0, null);
        var firstKey = new Dictionary<string, ConfigurationEntry>(syntax.KeyComparer);

        foreach (var line in TextLines.Enumerate(text))
        {
            var content = text.AsSpan(line.Start, line.ContentLength);

            if (content.IndexOf('\0') is var nul and >= 0)
            {
                diagnostics.Add(ConfigurationDiagnostic.Critical(line.Number, nul + 1, "В строке есть нулевой символ: похоже, файл двоичный или повреждён."));
                continue;
            }

            var indent = content.Length - content.TrimStart().Length;
            if (indent == content.Length || IsComment(content[indent..]))
            {
                continue;
            }

            if (syntax.BackslashContinues && EndsWithOddBackslashes(content))
            {
                diagnostics.Add(ConfigurationDiagnostic.Critical(line.Number, content.Length,
                    "Значение продолжается на следующей строке (\\ в конце строки): такие файлы пока только просматриваются."));
                continue;
            }

            if (syntax.BackslashContinues && EndsWithOddBackslashes(content.TrimEnd()))
            {
                // "key=value\   " is not a continuation: the backslash escapes a space, so the value ends in
                // significant blanks. Values are read trimmed and could not keep them, so the file is view-only.
                diagnostics.Add(ConfigurationDiagnostic.Critical(line.Number, content.TrimEnd().Length,
                    "Значение заканчивается экранированным пробелом (\\ и пробелы в конце строки): такие файлы пока только просматриваются."));
                continue;
            }

            var parsed = syntax.WhitespaceSeparates ? ParseCommandLine(content, indent) : ParseSeparatedLine(content, indent);
            if (parsed is not { } found)
            {
                diagnostics.Add(ConfigurationDiagnostic.Warning(line.Number, indent + 1, "Строка не похожа на «ключ значение»; она сохранится без изменений."));
                continue;
            }

            var valueSpan = new TextSpan(line.Start + found.ValueStart, found.ValueEnd - found.ValueStart);
            var entry = new ConfigurationEntry(found.Key, text.Substring(valueSpan.Start, valueSpan.Length), line.Number, valueSpan,
                new TextSpan(line.Start, line.ContentLength + line.BreakLength));

            if (!syntax.RepeatableKeys.Contains(found.Key))
            {
                if (firstKey.TryGetValue(found.Key, out var first))
                {
                    first.IsDuplicate = true;
                    entry.IsDuplicate = true;
                    diagnostics.Add(ConfigurationDiagnostic.Warning(line.Number, indent + 1,
                        $"Ключ «{found.Key}» повторяется (впервые в строке {first.Line}); действует последнее значение."));
                }
                else
                {
                    firstKey[found.Key] = entry;
                }
            }

            global.AddParsed(entry);
        }

        return new ParsedConfiguration([global], diagnostics);
    }

    private bool IsComment(ReadOnlySpan<char> line)
    {
        foreach (var prefix in syntax.CommentPrefixes)
        {
            if (line.StartsWith(prefix, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    private static bool EndsWithOddBackslashes(ReadOnlySpan<char> content)
    {
        var count = 0;
        for (var i = content.Length - 1; i >= 0 && content[i] == '\\'; i--)
        {
            count++;
        }

        return count % 2 == 1;
    }

    /// <summary>"key=value" or "key: value": the key runs to the first separator.</summary>
    private Found? ParseSeparatedLine(ReadOnlySpan<char> content, int indent)
    {
        if (syntax.WhitespaceEndsKey)
        {
            return ParseJavaPropertiesLine(content, indent);
        }

        var separator = FirstSeparator(content);
        if (separator < 0)
        {
            return null;
        }

        var key = content[..separator].Trim();
        if (key.IsEmpty)
        {
            return null;
        }

        var (valueStart, valueEnd) = TrimRange(content, separator + 1, content.Length);
        return new Found(key.ToString(), valueStart, valueEnd);
    }

    /// <summary>
    /// Java properties: the key ends at the first unescaped <c>=</c>, <c>:</c> or whitespace; then optional
    /// spaces, at most one <c>=</c> or <c>:</c>, and more spaces come before the value
    /// (<c>key=value</c>, <c>key = value</c>, <c>key value</c>).
    /// </summary>
    private Found? ParseJavaPropertiesLine(ReadOnlySpan<char> content, int indent)
    {
        var keyEnd = indent;
        while (keyEnd < content.Length && !char.IsWhiteSpace(content[keyEnd]) && !syntax.Separators.Contains(content[keyEnd], StringComparison.Ordinal))
        {
            keyEnd += content[keyEnd] == '\\' ? 2 : 1;
        }

        keyEnd = Math.Min(keyEnd, content.Length);
        if (keyEnd == indent)
        {
            return null;
        }

        var position = SkipSpaces(content, keyEnd);
        if (position < content.Length && syntax.Separators.Contains(content[position], StringComparison.Ordinal))
        {
            position++;
        }

        var (valueStart, valueEnd) = TrimRange(content, position, content.Length);
        return new Found(content[indent..keyEnd].ToString(), valueStart, valueEnd);
    }

    /// <summary>The first separator; in properties, <c>\:</c> and <c>\=</c> are part of the key, not separators.</summary>
    private int FirstSeparator(ReadOnlySpan<char> content)
    {
        for (var i = 0; i < content.Length; i++)
        {
            if (syntax.BackslashContinues && content[i] == '\\')
            {
                i++; // skip the escaped character
                continue;
            }

            if (syntax.Separators.Contains(content[i], StringComparison.Ordinal))
            {
                return i;
            }
        }

        return -1;
    }

    /// <summary>
    /// Source/Quake console line: <c>key value</c>, <c>key "value"</c> or <c>key = value</c>;
    /// <c>bind "w" "+forward"</c> keeps the bound key in the key. A <c>// comment</c> may follow a
    /// whitespace-separated value only: in <c>key = value</c> lines <c>//</c> stays in the value, because
    /// those files hold URLs and paths (<c>url=http://...</c>).
    /// </summary>
    private Found? ParseCommandLine(ReadOnlySpan<char> content, int indent)
    {
        if (ReadToken(content, indent) is not { } first || first.End == indent)
        {
            return null;
        }

        var key = content[indent..first.End].ToString();
        var position = SkipSpaces(content, first.End);

        var separatorStyle = position < content.Length && syntax.Separators.Contains(content[position], StringComparison.Ordinal);
        if (separatorStyle)
        {
            position = SkipSpaces(content, position + 1);
        }
        else if (syntax.CompoundCommands.Contains(key) && ReadToken(content, position) is { } argument && argument.End > position)
        {
            key = key + " " + content[position..argument.End].ToString();
            position = SkipSpaces(content, argument.End);
        }

        var end = content.Length;
        if (!separatorStyle && syntax.SlashCommentsAfterValue)
        {
            end = SlashCommentStart(content, position) ?? end;
        }

        var (valueStart, valueEnd) = TrimRange(content, position, end);
        return new Found(key, valueStart, valueEnd);
    }

    /// <summary>A quoted token, or a run of characters up to whitespace or a separator.</summary>
    private (int Start, int End)? ReadToken(ReadOnlySpan<char> content, int start)
    {
        if (start >= content.Length)
        {
            return (start, start);
        }

        if (content[start] == '"')
        {
            var close = content[(start + 1)..].IndexOf('"');
            return close < 0 ? null : (start, start + close + 2);
        }

        var end = start;
        while (end < content.Length && !char.IsWhiteSpace(content[end]) && !syntax.Separators.Contains(content[end], StringComparison.Ordinal)
            && !content[end..].StartsWith("//", StringComparison.Ordinal))
        {
            end++;
        }

        return (start, end);
    }

    /// <summary>Position of <c>//</c> outside double quotes, if any.</summary>
    internal static int? SlashCommentStart(ReadOnlySpan<char> content, int from)
    {
        var quoted = false;
        for (var i = from; i < content.Length; i++)
        {
            if (content[i] == '"')
            {
                quoted = !quoted;
            }
            else if (!quoted && content[i] == '/' && i + 1 < content.Length && content[i + 1] == '/')
            {
                return i;
            }
        }

        return null;
    }

    private static int SkipSpaces(ReadOnlySpan<char> content, int position)
    {
        while (position < content.Length && char.IsWhiteSpace(content[position]))
        {
            position++;
        }

        return position;
    }

    private static (int Start, int End) TrimRange(ReadOnlySpan<char> content, int start, int end)
    {
        start = SkipSpaces(content, start);
        if (start > end)
        {
            start = end;
        }

        while (end > start && char.IsWhiteSpace(content[end - 1]))
        {
            end--;
        }

        return (start, end);
    }

    private readonly record struct Found(string Key, int ValueStart, int ValueEnd);
}
