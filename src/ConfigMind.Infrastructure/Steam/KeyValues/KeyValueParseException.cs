namespace ConfigMind.Infrastructure.Steam.KeyValues;

public sealed class KeyValueParseException : FormatException
{
    public KeyValueParseException()
    {
    }

    public KeyValueParseException(string message)
        : base(message)
    {
    }

    public KeyValueParseException(string message, Exception innerException)
        : base(message, innerException)
    {
    }

    public KeyValueParseException(string message, int line, int column)
        : base($"{message} (line {line}, column {column})")
    {
        Line = line;
        Column = column;
    }

    public int Line { get; }

    public int Column { get; }
}
