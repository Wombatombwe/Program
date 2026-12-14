using ConfigMind.Infrastructure.Steam.KeyValues;

namespace ConfigMind.UnitTests.Steam;

public sealed class KeyValueParserTests
{
    [Fact]
    public void Parses_nested_blocks_and_values()
    {
        var root = KeyValueParser.Parse("""
            "Root"
            {
                "name"  "value"
                "child" { "inner" "42" }
            }
            """);

        Assert.Equal("Root", root.Key);
        Assert.True(root.IsBlock);
        Assert.Equal("value", root.GetString("name"));
        Assert.Equal("42", root["child"]!.GetString("inner"));
    }

    [Fact]
    public void Unescapes_windows_paths_and_quotes()
    {
        var root = KeyValueParser.Parse("""
            "R" { "path" "C:\\Program Files (x86)\\Steam" "q" "say \"hi\"" "tab" "a\tb" }
            """);

        Assert.Equal(@"C:\Program Files (x86)\Steam", root.GetString("path"));
        Assert.Equal("say \"hi\"", root.GetString("q"));
        Assert.Equal("a\tb", root.GetString("tab"));
    }

    [Fact]
    public void Keeps_unknown_escape_sequences_as_written()
    {
        var root = KeyValueParser.Parse("""
            "R" { "v" "a\qb" }
            """);

        Assert.Equal(@"a\qb", root.GetString("v"));
    }

    [Fact]
    public void Ignores_comments_conditionals_and_byte_order_mark()
    {
        var root = KeyValueParser.Parse("\uFEFF" + """
            // leading comment
            "R"
            {
                "a" "1" [$WIN32]   // trailing comment
                "b" { "c" "2" } [$OSX]
            }
            """);

        Assert.Equal("1", root.GetString("a"));
        Assert.Equal("2", root["b"]!.GetString("c"));
        Assert.Equal(2, root.Children.Count);
    }

    [Fact]
    public void Accepts_unquoted_tokens()
    {
        var root = KeyValueParser.Parse("R { key value other{ x 1 } }");

        Assert.Equal("value", root.GetString("key"));
        Assert.Equal("1", root["other"]!.GetString("x"));
    }

    [Fact]
    public void Lookups_ignore_case_and_return_the_first_duplicate()
    {
        var root = KeyValueParser.Parse("""
            "R" { "Name" "first" "name" "second" }
            """);

        Assert.Equal("first", root.GetString("NAME"));
        Assert.Equal(2, root.Children.Count);
    }

    [Fact]
    public void Parses_real_world_manifest_fixture()
    {
        var root = KeyValueParser.Parse(Fixture.Read("Steam", "appmanifest_489830.acf"));

        Assert.Equal("AppState", root.Key);
        Assert.Equal("489830", root.GetString("appid"));
        Assert.Equal("russian", root["UserConfig"]!.GetString("language"));
    }

    [Theory]
    [InlineData("", "empty")]
    [InlineData("   // only a comment", "empty")]
    [InlineData("\"R\" {\n \"a\" \"1\"\n", "not closed")]
    [InlineData("\"R\" { \"a\" \"unterminated }", "quoted string")]
    [InlineData("\"R\"", "no value")]
    [InlineData("\"R\" { \"a\" }", "Unexpected '}'")]
    [InlineData("\"R\" { } \"extra\" \"x\"", "after the root")]
    [InlineData("}", "Expected a key")]
    [InlineData("\"R\" { \"a\" \"1\" [$WIN32 }", "conditional")]
    public void Rejects_malformed_documents(string text, string expectedMessagePart)
    {
        var ex = Assert.Throws<KeyValueParseException>(() => KeyValueParser.Parse(text));

        Assert.Contains(expectedMessagePart, ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Reports_line_of_the_error()
    {
        var ex = Assert.Throws<KeyValueParseException>(() => KeyValueParser.Parse("\"R\"\n{\n  \"a\" \"1\"\n  \"b\"\n}"));

        Assert.Equal(5, ex.Line);
    }

    [Fact]
    public void Rejects_nesting_deeper_than_the_limit()
    {
        var depth = KeyValueParser.MaxDepth + 1;
        var text = string.Concat(Enumerable.Repeat("\"k\" { ", depth)) + "\"leaf\" \"1\"" + string.Concat(Enumerable.Repeat(" }", depth));

        var ex = Assert.Throws<KeyValueParseException>(() => KeyValueParser.Parse(text));

        Assert.Contains("deeper", ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Accepts_nesting_at_the_limit()
    {
        var depth = KeyValueParser.MaxDepth;
        var text = string.Concat(Enumerable.Repeat("\"k\" { ", depth)) + "\"leaf\" \"1\"" + string.Concat(Enumerable.Repeat(" }", depth));

        Assert.Equal("k", KeyValueParser.Parse(text).Key);
    }
}
