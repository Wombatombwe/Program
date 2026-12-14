using System.Text;

namespace ConfigMind.Infrastructure.Steam.KeyValues;

/// <summary>
/// Read-only parser for Valve's text KeyValues format (VDF/ACF), as used by Steam library files.
/// See docs/Research/Steam-Library-Formats.md for the supported syntax.
/// </summary>
public static class KeyValueParser
{
    public const int MaxDepth = 32;

    /// <summary>Parses a document and returns its single root node.</summary>
    public static KeyValueNode Parse(string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        var reader = new Reader(text);
        var token = reader.Next();
        if (token.Kind == TokenKind.End)
        {
            throw reader.Error("The document is empty.");
        }

        var root = ParsePair(reader, token, depth: 0);

        // Trailing content after the root is unusual; Steam does not write it. Reject so a damaged file is not half-read.
        var trailing = reader.Next();
        if (trailing.Kind != TokenKind.End)
        {
            throw ErrorAt("Unexpected content after the root block.", trailing);
        }

        return root;
    }

    private static KeyValueNode ParsePair(Reader reader, Token keyToken, int depth)
    {
        if (keyToken.Kind != TokenKind.String)
        {
            throw ErrorAt("Expected a key.", keyToken);
        }

        var valueToken = reader.Next();
        switch (valueToken.Kind)
        {
            case TokenKind.String:
                reader.SkipConditional();
                return KeyValueNode.CreateValue(keyToken.Text, valueToken.Text, keyToken.Line);

            case TokenKind.OpenBrace:
                if (depth + 1 > MaxDepth)
                {
                    throw ErrorAt($"Nesting is deeper than {MaxDepth} levels.", valueToken);
                }

                var children = new List<KeyValueNode>();
                while (true)
                {
                    var next = reader.Next();
                    if (next.Kind == TokenKind.CloseBrace)
                    {
                        reader.SkipConditional();
                        return KeyValueNode.CreateBlock(keyToken.Text, children, keyToken.Line);
                    }

                    if (next.Kind == TokenKind.End)
                    {
                        throw ErrorAt($"Block \"{keyToken.Text}\" is not closed.", next);
                    }

                    children.Add(ParsePair(reader, next, depth + 1));
                }

            case TokenKind.End:
                throw ErrorAt($"Key \"{keyToken.Text}\" has no value.", valueToken);

            default:
                throw ErrorAt($"Unexpected '}}' after key \"{keyToken.Text}\".", valueToken);
        }
    }

    private static KeyValueParseException ErrorAt(string message, Token at) =>
        new(message, at.Line, at.Column);

    private enum TokenKind
    {
        String,
        OpenBrace,
        CloseBrace,
        Conditional,
        End,
    }

    private readonly record struct Token(TokenKind Kind, string Text, int Line, int Column);

    private sealed class Reader(string text)
    {
        private int _position = text.Length > 0 && text[0] == '﻿' ? 1 : 0;
        private int _line = 1;
        private int _lineStart;
        private Token? _peeked;

        public Token Next()
        {
            if (_peeked is { } peeked)
            {
                _peeked = null;
                return peeked;
            }

            return ReadToken();
        }

        /// <summary>Consumes an optional platform conditional such as [$WIN32] after a value.</summary>
        public void SkipConditional()
        {
            var token = ReadToken();
            if (token.Kind != TokenKind.Conditional)
            {
                _peeked = token;
            }
        }

        public KeyValueParseException Error(string message) =>
            new(message, _line, _position - _lineStart + 1);

        private Token ReadToken()
        {
            SkipWhitespaceAndComments();

            var line = _line;
            var column = _position - _lineStart + 1;
            if (_position >= text.Length)
            {
                return new Token(TokenKind.End, string.Empty, line, column);
            }

            var c = text[_position];
            switch (c)
            {
                case '{':
                    _position++;
                    return new Token(TokenKind.OpenBrace, "{", line, column);
                case '}':
                    _position++;
                    return new Token(TokenKind.CloseBrace, "}", line, column);
                case '"':
                    return new Token(TokenKind.String, ReadQuoted(line, column), line, column);
                case '[':
                    return new Token(TokenKind.Conditional, ReadConditional(line, column), line, column);
                default:
                    return new Token(TokenKind.String, ReadUnquoted(), line, column);
            }
        }

        private void SkipWhitespaceAndComments()
        {
            while (_position < text.Length)
            {
                var c = text[_position];
                if (c == '\n')
                {
                    _position++;
                    _line++;
                    _lineStart = _position;
                }
                else if (char.IsWhiteSpace(c))
                {
                    _position++;
                }
                else if (c == '/' && _position + 1 < text.Length && text[_position + 1] == '/')
                {
                    while (_position < text.Length && text[_position] != '\n')
                    {
                        _position++;
                    }
                }
                else
                {
                    return;
                }
            }
        }

        private string ReadQuoted(int line, int column)
        {
            _position++; // opening quote
            var builder = new StringBuilder();
            while (_position < text.Length)
            {
                var c = text[_position++];
                if (c == '"')
                {
                    return builder.ToString();
                }

                if (c == '\n')
                {
                    _line++;
                    _lineStart = _position;
                }

                if (c == '\\' && _position < text.Length)
                {
                    var escaped = text[_position];
                    switch (escaped)
                    {
                        case '\\': builder.Append('\\'); _position++; continue;
                        case '"': builder.Append('"'); _position++; continue;
                        case 'n': builder.Append('\n'); _position++; continue;
                        case 't': builder.Append('\t'); _position++; continue;
                        default: builder.Append('\\'); continue; // unknown escape: keep as written
                    }
                }

                builder.Append(c);
            }

            throw new KeyValueParseException("A quoted string is not closed.", line, column);
        }

        private string ReadConditional(int line, int column)
        {
            var start = _position;
            while (_position < text.Length && text[_position] != ']' && text[_position] != '\n')
            {
                _position++;
            }

            if (_position >= text.Length || text[_position] != ']')
            {
                throw new KeyValueParseException("A conditional is not closed.", line, column);
            }

            _position++;
            return text[start.._position];
        }

        private string ReadUnquoted()
        {
            var start = _position;
            while (_position < text.Length)
            {
                var c = text[_position];
                if (char.IsWhiteSpace(c) || c is '{' or '}' or '"')
                {
                    break;
                }

                _position++;
            }

            return text[start.._position];
        }
    }
}
