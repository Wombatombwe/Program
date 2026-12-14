using System.Text;
using ConfigMind.Application.Configuration.Engine;
using ConfigMind.Domain.Configuration.Documents;

namespace ConfigMind.Application.Configuration.Formats.Ini;

/// <summary>
/// Writes an INI document by editing its original text: a changed value replaces only the old value,
/// new keys go after the last key of their section, new sections go at the end. Comments, blank lines,
/// spacing, unknown lines and line endings stay as they were.
/// </summary>
public sealed class IniWriter : IConfigurationWriter
{
    public string Write(ConfigurationDocument document, ICollection<string> notes)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(notes);

        var text = document.OriginalText;
        var eol = document.Layout.LineEnding;
        var separator = SeparatorStyle(document);
        var edits = new List<Edit>();

        foreach (var section in document.Sections.Where(s => !s.IsNew))
        {
            foreach (var entry in section.Entries.Where(e => !e.IsNew && e.IsModified))
            {
                var span = entry.ValueSpan!.Value;
                edits.Add(new Edit(span.Start, span.Length, entry.Value, edits.Count));
            }

            var added = section.Entries.Where(e => e.IsNew).Select(e => e.Key + separator + e.Value).ToArray();
            if (added.Length == 0)
            {
                continue;
            }

            var anchor = section.Entries.LastOrDefault(e => !e.IsNew)?.LineSpan ?? section.HeaderLineSpan;
            if (anchor is null)
            {
                // Global section with no keys yet: new keys go at the very top, before any header.
                edits.Add(new Edit(0, 0, string.Join(eol, added) + eol, edits.Count));
            }
            else
            {
                var position = anchor.Value.End;
                var anchorHasBreak = position > 0 && text[position - 1] is '\n' or '\r';
                var insertion = anchorHasBreak
                    ? string.Join(eol, added) + eol
                    : eol + string.Join(eol, added);
                edits.Add(new Edit(position, 0, insertion, edits.Count));
            }

            notes.Add((section.IsGlobal, anchor is null) switch
            {
                (true, true) => "Новые параметры без секции добавлены в начало файла.",
                (true, false) => "Новые параметры без секции добавлены после последнего такого параметра, до первой секции.",
                _ => $"Новые параметры добавлены после последнего параметра секции [{section.Name}].",
            });
        }

        // One forward pass: copy the text between edits, so many edits on a large file stay linear.
        var result = new StringBuilder(text.Length + 64);
        var copied = 0;
        foreach (var edit in edits.OrderBy(e => e.Position).ThenBy(e => e.Order))
        {
            result.Append(text, copied, edit.Position - copied).Append(edit.Text);
            copied = edit.Position + edit.Length;
        }

        result.Append(text, copied, text.Length - copied);

        AppendNewSections(document, result, eol, separator, notes);
        return result.ToString();
    }

    private static void AppendNewSections(ConfigurationDocument document, StringBuilder result, string eol, string separator, ICollection<string> notes)
    {
        var newSections = document.Sections.Where(s => s.IsNew).ToArray();
        if (newSections.Length == 0)
        {
            return;
        }

        var lines = new List<string>();
        foreach (var section in newSections)
        {
            lines.Add($"[{section.Name}]");
            lines.AddRange(section.Entries.Select(e => e.Key + separator + e.Value));
            notes.Add($"Новая секция [{section.Name}] добавлена в конец файла.");
        }

        var block = string.Join(eol, lines);
        if (result.Length == 0)
        {
            result.Append(block);
        }
        else
        {
            var endsWithBreak = result[^1] is '\n' or '\r';
            result.Append(endsWithBreak ? eol : eol + eol).Append(block);
        }

        if (document.Layout.EndsWithNewline || document.OriginalText.Length == 0)
        {
            result.Append(eol);
        }
    }

    /// <summary>"=" or " = ", copied from the first key in the file so new lines look like the old ones.</summary>
    private static string SeparatorStyle(ConfigurationDocument document)
    {
        var first = document.AllEntries.FirstOrDefault(e => !e.IsNew);
        if (first is null)
        {
            return "=";
        }

        var line = document.OriginalText.AsSpan(first.LineSpan!.Value.Start, first.ValueSpan!.Value.Start - first.LineSpan.Value.Start);
        var equals = line.IndexOf('=');
        var before = line[..equals];
        var spacesBefore = before.Length - before.TrimEnd().Length;
        return line[(equals - spacesBefore)..].ToString();
    }

    private readonly record struct Edit(int Position, int Length, string Text, int Order);
}
