namespace ConfigMind.Domain.Configuration.Documents;

/// <summary>A range of characters in the original text of a configuration file.</summary>
public readonly record struct TextSpan(int Start, int Length)
{
    public int End => Start + Length;
}
