using System.Text;

namespace ConfigMind.Application.Configuration.Engine;

/// <summary>
/// A replacement or insertion in the original text. At the same position, insertions come before a
/// replacement, and edits of the same kind apply in <see cref="Order"/>.
/// </summary>
public readonly record struct TextEdit(int Position, int Length, string Text, int Order);

public static class TextEdits
{
    /// <summary>Applies non-overlapping edits in one forward pass, so many edits on a large file stay linear.</summary>
    public static string Apply(string text, IEnumerable<TextEdit> edits)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(edits);

        var result = new StringBuilder(text.Length + 64);
        var copied = 0;
        foreach (var edit in edits.OrderBy(e => e.Position).ThenBy(e => e.Length > 0).ThenBy(e => e.Order))
        {
            if (edit.Position < copied)
            {
                throw new InvalidOperationException("Text edits overlap.");
            }

            result.Append(text, copied, edit.Position - copied).Append(edit.Text);
            copied = edit.Position + edit.Length;
        }

        return result.Append(text, copied, text.Length - copied).ToString();
    }

    /// <summary>True when the line ending at <paramref name="end"/> (exclusive) already has a line break.</summary>
    public static bool EndsWithBreak(string text, int end) => end > 0 && text[end - 1] is '\n' or '\r';
}
