using System.Globalization;
using System.Text;

namespace ConfigMind.Application.Configuration.Formats.Json;

internal enum JsonNodeKind
{
    Object,
    Array,
    String,
    Number,
    True,
    False,
    Null,
}

/// <summary>A JSON value and where it is in the text. <see cref="End"/> is exclusive.</summary>
internal sealed class JsonNode(JsonNodeKind kind, int start)
{
    public JsonNodeKind Kind { get; } = kind;

    /// <summary>The first character: the opening quote, brace or bracket, or the first character of a literal.</summary>
    public int Start { get; } = start;

    public int End { get; set; }

    /// <summary>The unescaped text of a string.</summary>
    public string? Text { get; set; }

    public List<JsonMember> Members { get; } = [];

    public List<JsonNode> Items { get; } = [];

    /// <summary>The comma after the last member or item, if the file uses trailing commas (JSONC).</summary>
    public int? TrailingComma { get; set; }

    public bool IsScalar => Kind is not (JsonNodeKind.Object or JsonNodeKind.Array);

    /// <summary>An array of objects is shown as sections ("list[0]", "list[1]"), not as one value.</summary>
    public bool IsArrayOfObjects => Kind == JsonNodeKind.Array && Items.Count > 0 && Items.All(i => i.Kind == JsonNodeKind.Object);
}

/// <summary>"name": value. <see cref="NameStart"/> is the opening quote; <see cref="NameEnd"/> is after the closing quote.</summary>
internal sealed record JsonMember(string Name, int NameStart, int NameEnd, JsonNode Value);

internal sealed record JsonReadError(int Position, string Message);

/// <summary>
/// A JSON reader that keeps positions. It accepts what game and editor settings files use beyond strict
/// JSON (// and /* */ comments, trailing commas) and nothing else; it never throws on bad input.
/// </summary>
internal sealed class JsonTreeReader
{
    public const int MaxDepth = 256;

    private readonly string _text;
    private int _position;

    private JsonTreeReader(string text) => _text = text;

    public static (JsonNode? Root, JsonReadError? Error) Read(string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        var reader = new JsonTreeReader(text);
        try
        {
            reader.SkipBlanks();
            if (reader._position >= text.Length)
            {
                return (null, new JsonReadError(0, "Файл пуст: в нём нет значения JSON."));
            }

            var root = reader.ReadValue(0);
            reader.SkipBlanks();
            return reader._position < text.Length
                ? (null, new JsonReadError(reader._position, "После корневого значения есть лишний текст."))
                : (root, null);
        }
        catch (JsonSyntaxException e)
        {
            return (null, new JsonReadError(e.Position, e.Message));
        }
    }

    /// <summary>True when the text is exactly one JSON value (comments and blanks around it are allowed).</summary>
    public static JsonNode? TryReadValue(string text) => Read(text) is ({ } root, null) ? root : null;

    private JsonNode ReadValue(int depth)
    {
        if (depth >= MaxDepth)
        {
            throw Error($"Вложенность глубже {MaxDepth} уровней.");
        }

        if (_position >= _text.Length)
        {
            throw Error("Файл обрывается: ожидалось значение.");
        }

        return _text[_position] switch
        {
            '{' => ReadObject(depth),
            '[' => ReadArray(depth),
            '"' => ReadString(),
            't' => ReadLiteral("true", JsonNodeKind.True),
            'f' => ReadLiteral("false", JsonNodeKind.False),
            'n' => ReadLiteral("null", JsonNodeKind.Null),
            '-' or (>= '0' and <= '9') => ReadNumber(),
            '\'' => throw Error("Строки в JSON берутся в двойные кавычки, а не в одинарные."),
            _ => throw Error($"Неожиданный символ «{_text[_position]}»: ожидалось значение."),
        };
    }

    private JsonNode ReadObject(int depth)
    {
        var node = new JsonNode(JsonNodeKind.Object, _position);
        _position++;
        SkipBlanks();
        while (true)
        {
            if (Peek() == '}')
            {
                break;
            }

            if (Peek() != '"')
            {
                throw Error(Peek() is { } c ? $"Неожиданный символ «{c}»: ожидалось имя в кавычках или «}}»." : "Файл обрывается внутри объекта.");
            }

            var name = ReadString();
            SkipBlanks();
            if (Peek() != ':')
            {
                throw Error("После имени ожидалось «:».");
            }

            _position++;
            SkipBlanks();
            node.Members.Add(new JsonMember(name.Text!, name.Start, name.End, ReadValue(depth + 1)));
            SkipBlanks();
            if (Peek() == ',')
            {
                var comma = _position++;
                SkipBlanks();
                if (Peek() == '}')
                {
                    node.TrailingComma = comma;
                    break;
                }

                continue;
            }

            if (Peek() != '}')
            {
                throw Error(Peek() is null ? "Файл обрывается внутри объекта." : "Между параметрами ожидалась запятая или «}».");
            }
        }

        _position++;
        node.End = _position;
        return node;
    }

    private JsonNode ReadArray(int depth)
    {
        var node = new JsonNode(JsonNodeKind.Array, _position);
        _position++;
        SkipBlanks();
        while (Peek() != ']')
        {
            if (Peek() is null)
            {
                throw Error("Файл обрывается внутри массива.");
            }

            node.Items.Add(ReadValue(depth + 1));
            SkipBlanks();
            if (Peek() == ',')
            {
                var comma = _position++;
                SkipBlanks();
                if (Peek() == ']')
                {
                    node.TrailingComma = comma;
                }

                continue;
            }

            if (Peek() != ']')
            {
                throw Error(Peek() is null ? "Файл обрывается внутри массива." : "Между элементами ожидалась запятая или «]».");
            }
        }

        _position++;
        node.End = _position;
        return node;
    }

    private JsonNode ReadString()
    {
        var node = new JsonNode(JsonNodeKind.String, _position);
        _position++;
        var builder = new StringBuilder();
        while (true)
        {
            if (_position >= _text.Length)
            {
                throw new JsonSyntaxException(node.Start, "Строка не закрыта кавычкой.");
            }

            var c = _text[_position];
            if (c == '"')
            {
                break;
            }

            if (c < ' ')
            {
                throw Error(c is '\r' or '\n' ? "Строка не закрыта кавычкой до конца строки." : "В строке есть управляющий символ без экранирования.");
            }

            if (c != '\\')
            {
                builder.Append(c);
                _position++;
                continue;
            }

            if (_position + 1 >= _text.Length)
            {
                throw new JsonSyntaxException(node.Start, "Строка не закрыта кавычкой.");
            }

            var escaped = _text[_position + 1];
            _position += 2;
            switch (escaped)
            {
                case '"': builder.Append('"'); break;
                case '\\': builder.Append('\\'); break;
                case '/': builder.Append('/'); break;
                case 'b': builder.Append('\b'); break;
                case 'f': builder.Append('\f'); break;
                case 'n': builder.Append('\n'); break;
                case 'r': builder.Append('\r'); break;
                case 't': builder.Append('\t'); break;
                case 'u' when _position + 4 <= _text.Length
                    && ushort.TryParse(_text.AsSpan(_position, 4), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out var code):
                    builder.Append((char)code);
                    _position += 4;
                    break;
                default:
                    _position -= 2;
                    throw Error($"Неизвестная escape-последовательность «\\{escaped}».");
            }
        }

        _position++;
        node.End = _position;
        node.Text = builder.ToString();
        return node;
    }

    private JsonNode ReadLiteral(string literal, JsonNodeKind kind)
    {
        if (string.CompareOrdinal(_text, _position, literal, 0, literal.Length) != 0
            || (_position + literal.Length < _text.Length && IsWordChar(_text[_position + literal.Length])))
        {
            throw Error("Неизвестное слово: в JSON есть только true, false и null.");
        }

        var node = new JsonNode(kind, _position);
        _position += literal.Length;
        node.End = _position;
        return node;
    }

    private JsonNode ReadNumber()
    {
        var node = new JsonNode(JsonNodeKind.Number, _position);
        var end = JsonNumbers.Scan(_text, _position);
        if (end < 0 || (end < _text.Length && IsWordChar(_text[end])))
        {
            throw Error("Неверное число: JSON понимает числа вида -12, 0.5 или 1e-3.");
        }

        _position = end;
        node.End = end;
        return node;
    }

    private void SkipBlanks()
    {
        while (_position < _text.Length)
        {
            var c = _text[_position];
            if (c is ' ' or '\t' or '\r' or '\n' or '﻿')
            {
                _position++;
            }
            else if (c == '/' && _position + 1 < _text.Length && _text[_position + 1] == '/')
            {
                while (_position < _text.Length && _text[_position] is not ('\r' or '\n'))
                {
                    _position++;
                }
            }
            else if (c == '/' && _position + 1 < _text.Length && _text[_position + 1] == '*')
            {
                var close = _text.IndexOf("*/", _position + 2, StringComparison.Ordinal);
                if (close < 0)
                {
                    throw Error("Комментарий /* не закрыт.");
                }

                _position = close + 2;
            }
            else
            {
                return;
            }
        }
    }

    private char? Peek() => _position < _text.Length ? _text[_position] : null;

    private static bool IsWordChar(char c) => char.IsLetterOrDigit(c) || c is '_' or '.' or '+' or '-';

    private JsonSyntaxException Error(string message) => new(_position, message);

    private sealed class JsonSyntaxException(int position, string message) : Exception(message)
    {
        public int Position { get; } = position;
    }
}

internal static class JsonNumbers
{
    /// <summary>The end of a JSON number starting at <paramref name="start"/>, or -1 when there is none.</summary>
    public static int Scan(string text, int start)
    {
        var i = start;
        if (i < text.Length && text[i] == '-')
        {
            i++;
        }

        if (i >= text.Length || !char.IsAsciiDigit(text[i]))
        {
            return -1;
        }

        if (text[i] == '0')
        {
            i++;
        }
        else
        {
            while (i < text.Length && char.IsAsciiDigit(text[i]))
            {
                i++;
            }
        }

        if (i < text.Length && text[i] == '.')
        {
            if (++i >= text.Length || !char.IsAsciiDigit(text[i]))
            {
                return -1;
            }

            while (i < text.Length && char.IsAsciiDigit(text[i]))
            {
                i++;
            }
        }

        if (i < text.Length && text[i] is 'e' or 'E')
        {
            if (++i < text.Length && text[i] is '+' or '-')
            {
                i++;
            }

            if (i >= text.Length || !char.IsAsciiDigit(text[i]))
            {
                return -1;
            }

            while (i < text.Length && char.IsAsciiDigit(text[i]))
            {
                i++;
            }
        }

        return i;
    }

    /// <summary>A whole value that JSON writes without quotes: a number, true, false or null.</summary>
    public static bool IsLiteral(string value) =>
        value is "true" or "false" or "null" || (value.Length > 0 && Scan(value, 0) == value.Length);
}
