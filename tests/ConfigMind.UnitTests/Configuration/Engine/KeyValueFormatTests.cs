using System.Text;
using ConfigMind.Application.Configuration.Engine;
using ConfigMind.Application.Configuration.Formats.Ini;
using ConfigMind.Application.Configuration.Formats.KeyValue;
using ConfigMind.Domain.Configuration;
using ConfigMind.Domain.Configuration.Documents;

namespace ConfigMind.UnitTests.Configuration.Engine;

public sealed class KeyValueFormatTests
{
    private static readonly ConfigurationEngine Engine = new(new ConfigurationFormatRegistry(
        [IniFormat.Create(), KeyValueFormats.Cfg(), KeyValueFormats.Text(), KeyValueFormats.Properties()]));

    private static ConfigurationDocument Load(string fixture, ConfigFormat format) =>
        Engine.Load(File.ReadAllBytes(Fixture.PathOf("KeyValue", fixture)), format).Document!;

    private static ConfigurationDocument LoadText(string text, ConfigFormat format) =>
        Engine.Load(Encoding.UTF8.GetBytes(text), format).Document!;

    private static string SaveText(ConfigurationDocument document)
    {
        var saved = Engine.Save(document);
        Assert.True(saved.CanWrite, string.Join("; ", saved.Diagnostics));
        return ConfigurationTextCodec.Decode(saved.Bytes).Text;
    }

    private static string Value(ConfigurationDocument document, string key) => document.Find("", key)!.Value;

    [Theory]
    [InlineData("source-config.cfg", ConfigFormat.Cfg)]
    [InlineData("quake-config.cfg", ConfigFormat.Cfg)]
    [InlineData("equals-style.conf", ConfigFormat.Cfg)]
    [InlineData("minecraft-options.txt", ConfigFormat.KeyValueText)]
    [InlineData("server.properties", ConfigFormat.Properties)]
    public void Unchanged_documents_are_written_back_byte_for_byte(string fixture, ConfigFormat format)
    {
        var original = File.ReadAllBytes(Fixture.PathOf("KeyValue", fixture));

        var document = Engine.Load(original, format).Document!;
        var saved = Engine.Save(document);

        Assert.False(document.HasCriticalErrors, string.Join("; ", document.Diagnostics));
        Assert.Equal(original, saved.Bytes);
    }

    [Fact]
    public void Reads_source_console_lines()
    {
        var document = Load("source-config.cfg", ConfigFormat.Cfg);

        Assert.Equal("\"+forward\"", Value(document, "bind \"w\""));
        Assert.Equal("\"+moveleft\"", Value(document, "BIND \"a\""));
        Assert.Equal("1", Value(document, "cl_showfps"));
        Assert.Equal("\"My // Name\"", Value(document, "name"));
        Assert.Equal("\"3\"", Value(document, "sensitivity"));
        Assert.Equal("", Value(document, "unbindall"));

        // exec is meant to repeat; sensitivity is not.
        var warning = Assert.Single(document.Diagnostics);
        Assert.Equal(11, warning.Line);
        Assert.Contains("sensitivity", warning.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Editing_a_cfg_value_keeps_its_comment_and_quotes_and_new_keys_follow_the_file_style()
    {
        var document = Load("source-config.cfg", ConfigFormat.Cfg);
        var original = document.OriginalText;

        document.SetValue("", "cl_showfps", "0");
        document.SetValue("", "fov_desired", "90");
        document.SetValue("", "bind \"d\"", "\"+moveright\"");
        var written = SaveText(document);

        Assert.Equal(
            original.Replace("cl_showfps 1 // show fps", "cl_showfps 0 // show fps", StringComparison.Ordinal)
            + "fov_desired 90\r\nbind \"d\" \"+moveright\"\r\n",
            written);
    }

    [Fact]
    public void Quake_seta_lines_keep_the_variable_in_the_key()
    {
        var document = Load("quake-config.cfg", ConfigFormat.Cfg);

        Assert.Equal("\"125\"", Value(document, "seta com_maxfps"));
        Assert.Equal("\"+scores\"", Value(document, "bind TAB"));
        Assert.Empty(document.Diagnostics);
    }

    [Fact]
    public void Equals_style_cfg_copies_the_spacing_and_allows_slashes_in_values()
    {
        var document = Load("equals-style.conf", ConfigFormat.Cfg);
        Assert.Equal("http://example.com/path", Value(document, "url"));

        document.SetValue("", "url", "https://example.org/other");
        document.SetValue("", "vsync", "1");

        Assert.Equal("# launcher settings\nwidth = 1920\nheight = 1080\nurl=https://example.org/other\nvsync = 1", SaveText(document));
    }

    [Theory]
    [InlineData("a // b", false)]
    [InlineData("\"a // b\"", true)]
    public void A_cfg_value_with_a_comment_marker_needs_quotes(string value, bool writable)
    {
        var document = Load("source-config.cfg", ConfigFormat.Cfg);

        document.SetValue("", "fps_max", value);

        Assert.Equal(writable, Engine.Save(document).CanWrite);
    }

    [Theory]
    [InlineData("two words")]
    [InlineData("key=x")]
    [InlineData("// comment")]
    [InlineData("\"quoted\"")]
    [InlineData("cl\tshowfps")]
    [InlineData("bind\tw")]
    public void Cfg_keys_that_would_read_differently_are_refused(string key)
    {
        var document = Load("source-config.cfg", ConfigFormat.Cfg);

        document.SetValue("", key, "1");

        Assert.False(Engine.Save(document).CanWrite);
    }

    [Theory]
    [InlineData(ConfigFormat.Cfg)]
    [InlineData(ConfigFormat.KeyValueText)]
    [InlineData(ConfigFormat.Properties)]
    public void Key_value_formats_have_no_sections(ConfigFormat format)
    {
        var document = LoadText("a=1\n", format);

        document.SetValue("Video", "b", "2");
        var saved = Engine.Save(document);

        Assert.False(saved.CanWrite);
        Assert.Contains(saved.Diagnostics, d => d.Message.Contains("нет секций", StringComparison.Ordinal));
    }

    [Fact]
    public void Minecraft_options_split_at_the_first_colon()
    {
        var document = Load("minecraft-options.txt", ConfigFormat.KeyValueText);
        Assert.Equal("mc.example.com:25565", Value(document, "lastServer"));
        Assert.Null(document.Find("", "LASTSERVER"));

        document.SetValue("", "lastServer", "play.example.net:25566");
        document.SetValue("", "renderDistance", "16");
        var written = SaveText(document);

        Assert.Contains("lastServer:play.example.net:25566\n", written, StringComparison.Ordinal);
        Assert.EndsWith("key_key.forward:key.keyboard.w\nrenderDistance:16\n", written, StringComparison.Ordinal);
    }

    [Fact]
    public void Server_properties_keep_escapes_and_fill_empty_values()
    {
        var document = Load("server.properties", ConfigFormat.Properties);
        Assert.Equal("\\u00A7aHello World", Value(document, "motd"));
        Assert.Equal("", Value(document, "level-seed"));
        Assert.Null(document.Find("", "MAX-PLAYERS"));

        document.SetValue("", "level-seed", "12345");
        document.SetValue("", "max-players", "10");

        Assert.Equal(document.OriginalText
            .Replace("level-seed=\n", "level-seed=12345\n", StringComparison.Ordinal)
            .Replace("max-players=20", "max-players=10", StringComparison.Ordinal), SaveText(document));
    }

    [Fact]
    public void A_continued_properties_value_is_read_but_never_written()
    {
        var document = Load("continued.properties", ConfigFormat.Properties);

        Assert.True(document.HasCriticalErrors);
        Assert.Contains(document.Diagnostics, d => d.IsCritical && d.Line == 2);
        Assert.False(Engine.Save(document).CanWrite);
    }

    [Theory]
    [InlineData("C:\\path\\", false)]
    [InlineData("C:\\path\\\\", true)]
    public void A_properties_value_must_not_end_in_a_continuation(string value, bool writable)
    {
        var document = Load("server.properties", ConfigFormat.Properties);

        document.SetValue("", "level-name", value);

        Assert.Equal(writable, Engine.Save(document).CanWrite);
    }

    [Fact]
    public void Properties_keys_also_end_at_whitespace()
    {
        var document = LoadText("server-port 25565\nmotd = Hello there\nkey\\ with\\ spaces=v\n", ConfigFormat.Properties);

        Assert.Equal("25565", document.Find("", "server-port")!.Value);
        Assert.Equal("Hello there", document.Find("", "motd")!.Value);
        Assert.Equal("v", document.Find("", "key\\ with\\ spaces")!.Value);
        Assert.Empty(document.Diagnostics);

        document.SetValue("", "server-port", "25566");
        document.SetValue("", "two words", "x");
        Assert.False(Engine.Save(document).CanWrite);

        var fresh = LoadText("server-port 25565\n", ConfigFormat.Properties);
        fresh.SetValue("", "server-port", "25566");
        fresh.SetValue("", "max-players", "5");
        Assert.Equal("server-port 25566\nmax-players 5\n", SaveText(fresh));
    }

    [Fact]
    public void Slashes_after_an_equals_sign_stay_in_a_cfg_value()
    {
        var document = LoadText("url = http://example.com // not a comment here\nfov 90 // a comment here\n", ConfigFormat.Cfg);

        Assert.Equal("http://example.com // not a comment here", document.Find("", "url")!.Value);
        Assert.Equal("90", document.Find("", "fov")!.Value);
    }

    [Fact]
    public void Escaped_separators_stay_in_a_properties_key()
    {
        var document = LoadText("a\\:b=c\nx\\=y:z\n", ConfigFormat.Properties);

        Assert.Equal("c", document.Find("", "a\\:b")!.Value);
        Assert.Equal("z", document.Find("", "x\\=y")!.Value);

        document.SetValue("", "a\\:b", "d");
        Assert.Equal("a\\:b=d\nx\\=y:z\n", SaveText(document));
    }

    [Fact]
    public void Escaped_separators_and_spaces_can_start_a_new_properties_key()
    {
        var document = LoadText("a=1\n", ConfigFormat.Properties);

        document.SetValue("", "x\\:y", "2");
        document.SetValue("", "key\\ with\\ spaces", "3");
        Assert.Equal("a=1\nx\\:y=2\nkey\\ with\\ spaces=3\n", SaveText(document));

        var raw = LoadText("a=1\n", ConfigFormat.Properties);
        raw.SetValue("", "x:y", "2");
        Assert.False(Engine.Save(raw).CanWrite);

        var trailing = LoadText("a=1\n", ConfigFormat.Properties);
        trailing.SetValue("", "ends\\", "2");
        Assert.False(Engine.Save(trailing).CanWrite);
    }

    [Fact]
    public void An_escaped_trailing_space_keeps_a_properties_file_view_only()
    {
        // Not a continuation ("\\ " escapes a space), but the significant trailing blanks cannot survive a trimmed value.
        var document = LoadText("key=value\\   \nnext=1\n", ConfigFormat.Properties);

        var diagnostic = Assert.Single(document.Diagnostics);
        Assert.True(diagnostic.IsCritical);
        Assert.Equal(1, diagnostic.Line);
        Assert.Contains("экранированным пробелом", diagnostic.Message, StringComparison.Ordinal);
        Assert.Equal("1", document.Find("", "next")!.Value);
        Assert.False(Engine.Save(document).CanWrite);
    }

    [Fact]
    public void Changing_an_empty_last_value_without_a_final_newline_and_adding_a_key_keeps_both_lines()
    {
        var document = LoadText("a=1\nlast=", ConfigFormat.KeyValueText);

        document.SetValue("", "last", "2");
        document.SetValue("", "added", "3");

        Assert.Equal("a=1\nlast=2\nadded=3", SaveText(document));
    }

    [Fact]
    public void Adding_to_a_file_without_keys_appends_at_the_end()
    {
        var document = LoadText("# only a comment", ConfigFormat.KeyValueText);

        document.SetValue("", "a", "1");

        Assert.Equal("# only a comment\r\na=1", SaveText(document));
    }

    [Theory]
    [InlineData(ConfigFormat.Cfg, "this line has an = but no key\n=orphan\n")]
    [InlineData(ConfigFormat.KeyValueText, "no separator here\n")]
    public void Lines_that_are_not_key_value_are_reported_and_kept(ConfigFormat format, string text)
    {
        var document = LoadText(text, format);

        Assert.Contains(document.Diagnostics, d => !d.IsCritical);
        Assert.Equal(Encoding.UTF8.GetBytes(text), Engine.Save(document).Bytes);
    }
}
