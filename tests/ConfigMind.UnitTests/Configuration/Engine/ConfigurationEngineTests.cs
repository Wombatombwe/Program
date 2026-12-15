using System.Text;
using ConfigMind.Application.Configuration.Engine;
using ConfigMind.Application.Configuration.Formats.Ini;
using ConfigMind.Domain.Configuration;
using ConfigMind.Domain.Configuration.Documents;

namespace ConfigMind.UnitTests.Configuration.Engine;

public sealed class ConfigurationEngineTests
{
    [Theory]
    [InlineData(ConfigFormat.Json, "пока не поддерживается")]
    [InlineData(ConfigFormat.Binary, "только просмотр")]
    public void Unsupported_formats_are_not_loaded(ConfigFormat format, string reason)
    {
        var engine = new ConfigurationEngine(new ConfigurationFormatRegistry([IniFormat.Create()]));

        var result = engine.Load("{}"u8, format);

        Assert.False(result.IsSupported);
        Assert.Contains(reason, result.UnsupportedReason, StringComparison.Ordinal);
        Assert.False(engine.Supports(format));
        Assert.True(engine.Supports(ConfigFormat.Ini));
    }

    [Fact]
    public void The_registry_refuses_binary_and_repeated_formats()
    {
        var binary = IniFormat.Create() with { Format = ConfigFormat.Binary };

        Assert.Throws<ArgumentException>(() => new ConfigurationFormatRegistry([binary]));
        Assert.Throws<ArgumentException>(() => new ConfigurationFormatRegistry([IniFormat.Create(), IniFormat.Create()]));
    }

    [Fact]
    public void A_writer_that_loses_an_edit_is_caught_by_reading_back()
    {
        var lossy = IniFormat.Create() with { Writer = new IgnoringWriter() };
        var engine = new ConfigurationEngine(new ConfigurationFormatRegistry([lossy]));
        var document = engine.Load("[A]\r\nx=1\r\n"u8, ConfigFormat.Ini).Document!;

        document.SetValue("A", "x", "2");
        var saved = engine.Save(document);

        Assert.False(saved.CanWrite);
        Assert.Contains(saved.Diagnostics, d => d.IsCritical && d.Message.Contains("Проверка не прошла", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("a\r\nb\r\n", "\r\n", false, true)]
    [InlineData("a\nb", "\n", false, false)]
    [InlineData("a\rb\r", "\r", false, true)]
    [InlineData("a\r\nb\nc\r\n", "\r\n", true, true)]
    [InlineData("", "\r\n", false, false)]
    public void Detects_line_endings(string text, string ending, bool mixed, bool endsWithNewline)
    {
        var layout = ConfigurationTextCodec.Decode(Encoding.UTF8.GetBytes(text)).Layout;

        Assert.Equal(ending, layout.LineEnding);
        Assert.Equal(mixed, layout.HasMixedLineEndings);
        Assert.Equal(endsWithNewline, layout.EndsWithNewline);
    }

    [Fact]
    public void Utf32_files_are_shown_but_not_writable()
    {
        byte[] utf32 = [0xFF, 0xFE, 0x00, 0x00, (byte)'a', 0, 0, 0];

        var decoded = ConfigurationTextCodec.Decode(utf32);

        Assert.Contains(decoded.Diagnostics, d => d.IsCritical);
    }

    [Fact]
    public void Layout_is_described_for_people()
    {
        var layout = ConfigurationTextCodec.Decode([0xEF, 0xBB, 0xBF, (byte)'a', (byte)'\r', (byte)'\n']).Layout;

        Assert.Equal("UTF-8 с BOM, CRLF", layout.Describe());
    }

    [Fact]
    public void Text_lines_keep_exact_positions()
    {
        var lines = TextLines.Enumerate("a\r\nbb\ncc\rd").ToArray();

        Assert.Equal([new TextLine(1, 0, 1, 2), new TextLine(2, 3, 2, 1), new TextLine(3, 6, 2, 1), new TextLine(4, 9, 1, 0)], lines);
    }

    [Fact]
    public void Text_edits_at_one_position_insert_before_replacing_whatever_their_order()
    {
        var replaceFirst = TextEdits.Apply("abc", [new TextEdit(1, 1, "X", 0), new TextEdit(1, 0, "+", 1)]);
        var insertFirst = TextEdits.Apply("abc", [new TextEdit(1, 0, "+", 0), new TextEdit(1, 1, "X", 1)]);

        Assert.Equal("a+Xc", replaceFirst);
        Assert.Equal("a+Xc", insertFirst);
        Assert.Throws<InvalidOperationException>(() => TextEdits.Apply("abc", [new TextEdit(0, 2, "", 0), new TextEdit(1, 1, "", 1)]));
    }

    private sealed class IgnoringWriter : IConfigurationWriter
    {
        public string Write(ConfigurationDocument document, ICollection<string> notes) => document.OriginalText;
    }
}
