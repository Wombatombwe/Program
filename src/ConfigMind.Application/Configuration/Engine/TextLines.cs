namespace ConfigMind.Application.Configuration.Engine;

/// <summary>One line of a text: where it starts, its content without the line break, and the line break.</summary>
public readonly record struct TextLine(int Number, int Start, int ContentLength, int BreakLength)
{
    public int End => Start + ContentLength + BreakLength;

    public bool HasBreak => BreakLength > 0;
}

/// <summary>Splits text into lines on CRLF, LF or a lone CR, keeping exact positions.</summary>
public static class TextLines
{
    public static IEnumerable<TextLine> Enumerate(string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        var start = 0;
        var number = 1;
        while (start < text.Length)
        {
            var end = start;
            while (end < text.Length && text[end] is not ('\r' or '\n'))
            {
                end++;
            }

            var breakLength = end >= text.Length ? 0
                : text[end] == '\r' && end + 1 < text.Length && text[end + 1] == '\n' ? 2
                : 1;
            yield return new TextLine(number++, start, end - start, breakLength);
            start = end + breakLength;
        }
    }
}
