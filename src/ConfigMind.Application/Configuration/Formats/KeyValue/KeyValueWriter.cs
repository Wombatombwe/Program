using ConfigMind.Application.Configuration.Engine;
using ConfigMind.Domain.Configuration.Documents;

namespace ConfigMind.Application.Configuration.Formats.KeyValue;

/// <summary>
/// Writes a key-value document by editing its original text: changed values replace only the old value,
/// new keys go after the last key in the file, in the file's own separator style.
/// </summary>
public sealed class KeyValueWriter(KeyValueSyntax syntax) : IConfigurationWriter
{
    public string Write(ConfigurationDocument document, ICollection<string> notes)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(notes);

        var text = document.OriginalText;
        var eol = document.Layout.LineEnding;
        var edits = new List<TextEdit>();

        foreach (var entry in document.AllEntries.Where(e => !e.IsNew && e.IsModified))
        {
            var span = entry.ValueSpan!.Value;
            edits.Add(new TextEdit(span.Start, span.Length, entry.Value, edits.Count));
        }

        var separator = syntax.SeparatorForNewKeys(document);
        var added = document.Global.Entries.Where(e => e.IsNew).Select(e => e.Key + separator + e.Value).ToArray();
        if (added.Length > 0)
        {
            var anchor = document.Global.Entries.LastOrDefault(e => !e.IsNew)?.LineSpan;
            var position = anchor?.End ?? text.Length;
            // After a line that has a break: new lines end with one. After a last line without a break:
            // start with one, so the file still ends the way it did.
            var hasBreak = position == 0 || TextEdits.EndsWithBreak(text, position);
            var insertion = hasBreak ? string.Join(eol, added) + eol : eol + string.Join(eol, added);

            edits.Add(new TextEdit(position, 0, insertion, edits.Count));
            notes.Add(anchor is null
                ? "Новые параметры добавлены в конец файла."
                : "Новые параметры добавлены после последнего параметра файла.");
        }

        return TextEdits.Apply(text, edits);
    }
}
