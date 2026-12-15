namespace ConfigMind.Application.Configuration.Engine;

/// <summary>Turns positions into 1-based lines and columns.</summary>
internal sealed class LineIndex
{
    private readonly List<int> _starts = [0];

    public LineIndex(string text)
    {
        foreach (var line in TextLines.Enumerate(text))
        {
            if (line.HasBreak)
            {
                _starts.Add(line.End);
            }
        }
    }

    public (int Line, int Column) Locate(int position)
    {
        var index = _starts.BinarySearch(position);
        if (index < 0)
        {
            index = ~index - 1;
        }

        return (index + 1, position - _starts[index] + 1);
    }

    public int LineStart(int position) => _starts[Locate(position).Line - 1];
}
