using System.Globalization;
using System.Text;
using System.Xml;

namespace ConfigMind.Application.Configuration.Formats.Xml;

/// <summary>name="value". <see cref="ValueStart"/>..<see cref="ValueEnd"/> is the text between the quotes.</summary>
internal sealed record XmlAttributeNode(string Name, int NameStart, int ValueStart, int ValueEnd, char Quote, string Value);

/// <summary>A run of character data. <see cref="Start"/>..<see cref="End"/> is the raw text (inside the CDATA markers for CDATA).</summary>
internal sealed record XmlTextNode(int Start, int End, bool IsCData, string Value);

/// <summary>An element and where its parts are in the text. Ends are exclusive.</summary>
internal sealed class XmlElementNode(string name, int start)
{
    public string Name { get; } = name;

    /// <summary>The "&lt;" of the start tag.</summary>
    public int Start { get; } = start;

    /// <summary>Just after the last attribute, or after the name when there is none: where a new attribute goes.</summary>
    public int AttributesEnd { get; set; }

    /// <summary>Just after the "&gt;" (or "/&gt;") of the start tag.</summary>
    public int StartTagEnd { get; set; }

    public bool IsSelfClosing { get; set; }

    /// <summary>The "&lt;/" of the end tag; equals <see cref="StartTagEnd"/> for a self-closing element.</summary>
    public int EndTagStart { get; set; }

    public int End { get; set; }

    public List<XmlAttributeNode> Attributes { get; } = [];

    public List<XmlElementNode> Children { get; } = [];

    public List<XmlTextNode> Texts { get; } = [];

    /// <summary>Comments or processing instructions inside the element.</summary>
    public bool HasMarkupInContent { get; set; }

    public bool HasText => Texts.Any(t => t.IsCData || t.Value.Length > 0);

    public bool HasNonBlankText => Texts.Any(t => t.IsCData || !string.IsNullOrWhiteSpace(t.Value));

    public string TextValue => string.Concat(Texts.Select(t => t.Value));

    /// <summary>The content is one plain run of text or one CDATA section, or nothing: it can be replaced as a whole.</summary>
    public bool HasSimpleContent => Children.Count == 0 && !HasMarkupInContent && Texts.Count <= 1;
}

internal sealed record XmlReadError(int Position, string Message);

/// <summary>
/// A small XML 1.0 reader that keeps positions. It reads elements, attributes, text, CDATA, comments,
/// processing instructions and a DOCTYPE without an internal subset; entity declarations are refused,
/// so nothing from the file can expand into more text than it holds. It never throws on bad input.
/// </summary>
internal sealed class XmlTreeReader
{
    public const int MaxDepth = 256;

    private readonly string _text;
    private int _position;

    private XmlTreeReader(string text) => _text = text;

    public static (XmlElementNode? Root, XmlReadError? Error) Read(string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        var reader = new XmlTreeReader(text);
        try
        {
            return (reader.ReadDocument(), null);
        }
        catch (XmlSyntaxException e)
        {
            return (null, new XmlReadError(e.Position, e.Message));
        }
    }

    /// <summary>A name ConfigMind may create: an XML name without a namespace prefix.</summary>
    public static bool IsPlainName(string name)
    {
        try
        {
            return name.Length > 0 && XmlConvert.VerifyNCName(name) == name;
        }
        catch (XmlException)
        {
            return false;
        }
    }

    /// <summary>Characters XML 1.0 allows in a document.</summary>
    public static bool IsAllowedText(string value)
    {
        for (var i = 0; i < value.Length; i++)
        {
            var c = value[i];
            if (char.IsHighSurrogate(c) && i + 1 < value.Length && char.IsLowSurrogate(value[i + 1]))
            {
                i++;
                continue;
            }

            if (!XmlConvert.IsXmlChar(c))
            {
                return false;
            }
        }

        return true;
    }

    private XmlElementNode ReadDocument()
    {
        if (Peek() == '﻿')
        {
            _position++;
        }

        if (StartsWith("<?xml") && _position + 5 < _text.Length && IsBlank(_text[_position + 5]))
        {
            SkipPast("?>", "Объявление <?xml не закрыто.");
        }

        SkipMisc(allowDoctype: true);
        if (Peek() != '<')
        {
            throw Error(_position >= _text.Length ? "Файл пуст: в нём нет корневого элемента." : "Перед корневым элементом есть текст.");
        }

        var root = ReadElement(0);
        SkipMisc(allowDoctype: false);
        if (_position < _text.Length)
        {
            throw Error("После корневого элемента есть лишний текст или второй корневой элемент.");
        }

        return root;
    }

    private void SkipMisc(bool allowDoctype)
    {
        while (true)
        {
            SkipBlanks();
            if (StartsWith("<!--"))
            {
                SkipComment();
            }
            else if (StartsWith("<?"))
            {
                SkipProcessingInstruction();
            }
            else if (allowDoctype && StartsWith("<!DOCTYPE"))
            {
                SkipDoctype();
                allowDoctype = false;
            }
            else
            {
                return;
            }
        }
    }

    private void SkipDoctype()
    {
        var start = _position;
        while (_position < _text.Length && _text[_position] != '>')
        {
            if (_text[_position] == '[')
            {
                throw Error("DOCTYPE с внутренними объявлениями (сущностями) не поддерживается: файл открыт только для просмотра.");
            }

            if (_text[_position] is '"' or '\'')
            {
                var close = _text.IndexOf(_text[_position], _position + 1);
                if (close < 0)
                {
                    throw new XmlSyntaxException(start, "DOCTYPE не закрыт.");
                }

                _position = close;
            }

            _position++;
        }

        if (_position >= _text.Length)
        {
            throw new XmlSyntaxException(start, "DOCTYPE не закрыт.");
        }

        _position++;
    }

    private XmlElementNode ReadElement(int depth)
    {
        if (depth >= MaxDepth)
        {
            throw Error($"Вложенность глубже {MaxDepth} уровней.");
        }

        var start = _position;
        _position++;
        var name = ReadName("После «<» ожидалось имя элемента.");
        var element = new XmlElementNode(name, start) { AttributesEnd = _position };
        var seen = new HashSet<string>(StringComparer.Ordinal);
        while (true)
        {
            var beforeBlanks = _position;
            SkipBlanks();
            if (StartsWith("/>"))
            {
                _position += 2;
                element.IsSelfClosing = true;
                element.StartTagEnd = _position;
                element.EndTagStart = _position;
                element.End = _position;
                return element;
            }

            if (Peek() == '>')
            {
                _position++;
                element.StartTagEnd = _position;
                break;
            }

            if (_position >= _text.Length)
            {
                throw new XmlSyntaxException(start, $"Тег <{name}> не закрыт.");
            }

            if (_position == beforeBlanks)
            {
                throw Error($"В теге <{name}> ожидался пробел, «>» или «/>».");
            }

            var attribute = ReadAttribute();
            if (!seen.Add(attribute.Name))
            {
                throw new XmlSyntaxException(attribute.NameStart, $"Атрибут «{attribute.Name}» повторяется в теге <{name}>.");
            }

            element.Attributes.Add(attribute);
            element.AttributesEnd = _position;
        }

        ReadContent(element, depth);
        return element;
    }

    private XmlAttributeNode ReadAttribute()
    {
        var nameStart = _position;
        var name = ReadName("Ожидалось имя атрибута.");
        SkipBlanks();
        if (Peek() != '=')
        {
            throw Error($"После атрибута «{name}» ожидалось «=».");
        }

        _position++;
        SkipBlanks();
        if (Peek() is not ('"' or '\''))
        {
            throw Error($"Значение атрибута «{name}» должно быть в кавычках.");
        }

        var quote = _text[_position++];
        var valueStart = _position;
        var value = new StringBuilder();
        while (true)
        {
            if (_position >= _text.Length)
            {
                throw new XmlSyntaxException(valueStart - 1, $"Значение атрибута «{name}» не закрыто кавычкой.");
            }

            var c = _text[_position];
            if (c == quote)
            {
                break;
            }

            if (c == '<')
            {
                throw Error($"В значении атрибута «{name}» символ «<» должен быть записан как &lt;.");
            }

            if (c == '&')
            {
                value.Append(ReadReference());
                continue;
            }

            CheckChar(c);

            // Attribute-value normalization (XML 1.0 §3.3.3): line breaks and tabs read as spaces.
            if (c == '\r' && _position + 1 < _text.Length && _text[_position + 1] == '\n')
            {
                _position++;
            }

            value.Append(c is '\t' or '\n' or '\r' ? ' ' : c);
            _position++;
        }

        var attribute = new XmlAttributeNode(name, nameStart, valueStart, _position, quote, value.ToString());
        _position++;
        return attribute;
    }

    private void ReadContent(XmlElementNode element, int depth)
    {
        var textStart = _position;
        var text = new StringBuilder();

        void FlushText()
        {
            if (_position > textStart)
            {
                element.Texts.Add(new XmlTextNode(textStart, _position, false, text.ToString()));
            }

            text.Clear();
        }

        while (true)
        {
            if (_position >= _text.Length)
            {
                throw new XmlSyntaxException(element.Start, $"Элемент <{element.Name}> не закрыт.");
            }

            var c = _text[_position];
            if (c == '<')
            {
                FlushText();
                if (StartsWith("</"))
                {
                    element.EndTagStart = _position;
                    _position += 2;
                    var nameStart = _position;
                    var name = ReadName("После «</» ожидалось имя элемента.");
                    if (!string.Equals(name, element.Name, StringComparison.Ordinal))
                    {
                        throw new XmlSyntaxException(nameStart, $"Закрывающий тег </{name}> не совпадает с открывающим <{element.Name}>.");
                    }

                    SkipBlanks();
                    if (Peek() != '>')
                    {
                        throw Error($"Закрывающий тег </{name}> не закрыт.");
                    }

                    _position++;
                    element.End = _position;
                    return;
                }

                if (StartsWith("<!--"))
                {
                    SkipComment();
                    element.HasMarkupInContent = true;
                }
                else if (StartsWith("<![CDATA["))
                {
                    var start = _position + 9;
                    var close = _text.IndexOf("]]>", start, StringComparison.Ordinal);
                    if (close < 0)
                    {
                        throw Error("Раздел CDATA не закрыт.");
                    }

                    element.Texts.Add(new XmlTextNode(start, close, true, Normalize(_text[start..close])));
                    _position = close + 3;
                }
                else if (StartsWith("<?"))
                {
                    SkipProcessingInstruction();
                    element.HasMarkupInContent = true;
                }
                else if (StartsWith("<!"))
                {
                    throw Error("Неожиданная разметка «<!» внутри элемента.");
                }
                else
                {
                    element.Children.Add(ReadElement(depth + 1));
                }

                textStart = _position;
                continue;
            }

            if (c == '&')
            {
                text.Append(ReadReference());
                continue;
            }

            if (c == ']' && StartsWith("]]>"))
            {
                throw Error("В тексте «]]>» должно быть записано как ]]&gt;.");
            }

            CheckChar(c);
            if (c == '\r')
            {
                // End-of-line handling (XML 1.0 §2.11): CRLF and a lone CR read as LF.
                if (_position + 1 < _text.Length && _text[_position + 1] == '\n')
                {
                    _position++;
                }

                c = '\n';
            }

            text.Append(c);
            _position++;
        }
    }

    private string ReadReference()
    {
        var start = _position;
        var semicolon = _text.IndexOf(';', _position);
        if (semicolon < 0 || semicolon - start > 12)
        {
            throw Error("Символ «&» должен быть записан как &amp;.");
        }

        var body = _text[(start + 1)..semicolon];
        _position = semicolon + 1;
        switch (body)
        {
            case "lt": return "<";
            case "gt": return ">";
            case "amp": return "&";
            case "quot": return "\"";
            case "apos": return "'";
        }

        if (body.StartsWith('#'))
        {
            var hex = body.StartsWith("#x", StringComparison.Ordinal);
            var digits = hex ? body[2..] : body[1..];
            if (digits.Length > 0
                && int.TryParse(digits, hex ? NumberStyles.AllowHexSpecifier : NumberStyles.None, CultureInfo.InvariantCulture, out var code)
                && code is >= 0 and <= 0x10FFFF && code is not (>= 0xD800 and <= 0xDFFF))
            {
                var decoded = char.ConvertFromUtf32(code);
                if (IsAllowedText(decoded))
                {
                    return decoded;
                }
            }

            throw new XmlSyntaxException(start, $"Неверная ссылка на символ «&{body};».");
        }

        throw new XmlSyntaxException(start, $"Неизвестная сущность «&{body};»: файл открыт только для просмотра.");
    }

    private string ReadName(string error)
    {
        var start = _position;
        while (_position < _text.Length && !IsBlank(_text[_position]) && _text[_position] is not ('>' or '/' or '=' or '<' or '"' or '\''))
        {
            _position++;
        }

        var name = _text[start.._position];
        try
        {
            if (name.Length == 0 || XmlConvert.VerifyName(name) != name)
            {
                throw new XmlSyntaxException(start, error);
            }
        }
        catch (XmlException)
        {
            throw new XmlSyntaxException(start, $"«{name}» не подходит как имя в XML.");
        }

        return name;
    }

    private void SkipComment()
    {
        var close = _text.IndexOf("-->", _position + 4, StringComparison.Ordinal);
        if (close < 0)
        {
            throw Error("Комментарий <!-- не закрыт.");
        }

        _position = close + 3;
    }

    private void SkipProcessingInstruction() => SkipPast("?>", "Инструкция <? не закрыта.");

    private void SkipPast(string marker, string error)
    {
        var close = _text.IndexOf(marker, _position + 2, StringComparison.Ordinal);
        if (close < 0)
        {
            throw Error(error);
        }

        _position = close + marker.Length;
    }

    private void SkipBlanks()
    {
        while (_position < _text.Length && IsBlank(_text[_position]))
        {
            _position++;
        }
    }

    private void CheckChar(char c)
    {
        if (!XmlConvert.IsXmlChar(c) && !char.IsSurrogate(c))
        {
            throw Error("Символ, недопустимый в XML (например, нулевой): похоже, файл двоичный или повреждён.");
        }
    }

    private static string Normalize(string text) => text.Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n');

    private static bool IsBlank(char c) => c is ' ' or '\t' or '\r' or '\n';

    private bool StartsWith(string value) => string.CompareOrdinal(_text, _position, value, 0, value.Length) == 0;

    private char? Peek() => _position < _text.Length ? _text[_position] : null;

    private XmlSyntaxException Error(string message) => new(_position, message);

    private sealed class XmlSyntaxException(int position, string message) : Exception(message)
    {
        public int Position { get; } = position;
    }
}
