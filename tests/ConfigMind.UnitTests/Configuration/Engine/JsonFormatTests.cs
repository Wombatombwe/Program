using System.Text;
using ConfigMind.Application.Configuration.Engine;
using ConfigMind.Application.Configuration.Formats.Json;
using ConfigMind.Domain.Configuration;
using ConfigMind.Domain.Configuration.Documents;

namespace ConfigMind.UnitTests.Configuration.Engine;

public sealed class JsonFormatTests
{
    private static readonly ConfigurationEngine Engine = new(new ConfigurationFormatRegistry([JsonFormat.Create()]));

    private static ConfigurationDocument Load(string fixture) =>
        Engine.Load(File.ReadAllBytes(Fixture.PathOf("Json", fixture)), ConfigFormat.Json).Document!;

    private static ConfigurationDocument LoadText(string text) =>
        Engine.Load(Encoding.UTF8.GetBytes(text), ConfigFormat.Json).Document!;

    private static string SaveText(ConfigurationDocument document)
    {
        var saved = Engine.Save(document);
        Assert.True(saved.CanWrite, string.Join("; ", saved.Diagnostics));
        return ConfigurationTextCodec.Decode(saved.Bytes).Text;
    }

    private static ConfigurationSaveResult Refused(ConfigurationDocument document)
    {
        var saved = Engine.Save(document);
        Assert.False(saved.CanWrite);
        return saved;
    }

    [Theory]
    [InlineData("game-settings.json")]
    [InlineData("editor-settings.jsonc")]
    [InlineData("compact.json")]
    [InlineData("bom.json")]
    [InlineData("root-array.json")]
    public void Unchanged_documents_are_written_back_byte_for_byte(string fixture)
    {
        var original = File.ReadAllBytes(Fixture.PathOf("Json", fixture));

        var document = Engine.Load(original, ConfigFormat.Json).Document!;

        Assert.False(document.HasCriticalErrors, string.Join("; ", document.Diagnostics));
        Assert.Equal(original, Engine.Save(document).Bytes);
    }

    [Fact]
    public void Objects_become_sections_named_by_their_path()
    {
        var document = Load("game-settings.json");

        Assert.Equal(
            ["", "graphics", "graphics.shadows", "audio", "keybinds[0]", "keybinds[1]"],
            document.Sections.Select(s => s.Name));
        Assert.Equal("3", document.Find("", "version")!.Value);
        Assert.Equal("Hero \"One\"", document.Find("", "player")!.Value);
        Assert.Equal("C:\\Games\\Save\u00e9", document.Find("", "path")!.Value);
        Assert.Equal("true", document.Find("graphics", "fullscreen")!.Value);
        Assert.Equal("[1, 2, 3]", document.Find("graphics", "presets")!.Value);
        Assert.Equal("120", document.Find("graphics.shadows", "distance")!.Value);
        Assert.Equal("null", document.Find("audio", "device")!.Value);
        Assert.Equal("crouch", document.Find("keybinds[1]", "action")!.Value);
        Assert.Equal(9, document.Find("graphics.shadows", "quality")!.Line);
        Assert.Empty(document.Diagnostics);
    }

    [Fact]
    public void Edits_replace_only_the_values()
    {
        var document = Load("game-settings.json");
        var original = document.OriginalText;

        document.SetValue("graphics", "resolution", "2560x1440");
        document.SetValue("graphics.shadows", "distance", "200");
        document.SetValue("graphics", "fullscreen", "false");
        document.SetValue("", "player", "New \"Name\"\\x");
        document.SetValue("graphics", "presets", "[4, 5]");
        document.SetValue("keybinds[0]", "key", "W");

        var expected = original
            .Replace("\"1920x1080\"", "\"2560x1440\"", StringComparison.Ordinal)
            .Replace("\"distance\": 120", "\"distance\": 200", StringComparison.Ordinal)
            .Replace("\"fullscreen\": true", "\"fullscreen\": false", StringComparison.Ordinal)
            .Replace("\"Hero \\\"One\\\"\"", "\"New \\\"Name\\\"\\\\x\"", StringComparison.Ordinal)
            .Replace("[1, 2, 3]", "[4, 5]", StringComparison.Ordinal)
            .Replace("\"key\": \"Space\"", "\"key\": \"W\"", StringComparison.Ordinal);
        Assert.Equal(expected, SaveText(document));
    }

    [Fact]
    public void Untouched_escapes_stay_as_written()
    {
        var document = Load("game-settings.json");

        document.SetValue("", "version", "4");

        Assert.Contains("\"C:\\\\Games\\\\Save\\u00e9\"", SaveText(document), StringComparison.Ordinal);
    }

    [Fact]
    public void Control_characters_in_a_new_string_are_escaped()
    {
        var document = LoadText("{\"a\": \"x\"}");

        document.SetValue("", "a", "line1\nline2\ttab\u0001");

        Assert.Equal("{\"a\": \"line1\\nline2\\ttab\\u0001\"}", SaveText(document));
    }

    [Fact]
    public void New_keys_go_at_the_end_of_their_object_in_the_file_style()
    {
        var document = Load("game-settings.json");

        document.SetValue("graphics.shadows", "softness", "0.5");
        document.SetValue("audio", "language", "ru");
        document.SetValue("", "lastSave", "slot 2");

        var text = SaveText(document);

        Assert.Contains("      \"distance\": 120,\n      \"softness\": 0.5\n    },", text, StringComparison.Ordinal);
        Assert.Contains("    \"device\": null,\n    \"language\": \"ru\"\n  },", text, StringComparison.Ordinal);
        Assert.EndsWith("\"path\": \"C:\\\\Games\\\\Save\\u00e9\",\n  \"lastSave\": \"slot 2\"\n}\n", text, StringComparison.Ordinal);
        var saved = Engine.Save(document);
        Assert.Contains(saved.FormattingNotes, n => n.Contains("без кавычек", StringComparison.Ordinal));
    }

    [Fact]
    public void New_nested_objects_are_created_under_the_deepest_existing_one()
    {
        var document = Load("game-settings.json");

        document.SetValue("graphics.post.bloom", "enabled", "true");
        document.SetValue("graphics.post", "sharpen", "0.2");
        document.GetOrAddSection("network");

        var text = SaveText(document);

        Assert.Contains(
            "    \"presets\": [1, 2, 3],\n    \"post\": {\n      \"sharpen\": 0.2,\n      \"bloom\": {\n        \"enabled\": true\n      }\n    }\n  },",
            text, StringComparison.Ordinal);
        Assert.Contains("  \"network\": {}\n}", text, StringComparison.Ordinal);
    }

    [Fact]
    public void Comments_trailing_commas_tabs_and_crlf_are_kept()
    {
        var document = Load("editor-settings.jsonc");

        Assert.Equal("1", document.Find("", "window.zoomLevel")!.Value);
        Assert.Equal("144", document.Find("render", "maxFps")!.Value);
        Assert.Equal("[\r\n\t\t\"a\",\r\n\t\t\"b\",\r\n\t]", document.Find("", "recent")!.Value);

        document.SetValue("render", "maxFps", "240");
        document.SetValue("render", "hdr", "true");
        document.SetValue("", "theme", "dark");

        Assert.Equal(
            "// Settings with comments and trailing commas\r\n{\r\n\t\"window.zoomLevel\": 1, // bigger UI\r\n\t/* block\r\n\t   comment */\r\n"
            + "\t\"render\": {\r\n\t\t\"vsync\": false,\r\n\t\t\"maxFps\": 240,\r\n\t\t\"hdr\": true,\r\n\t},\r\n"
            + "\t\"recent\": [\r\n\t\t\"a\",\r\n\t\t\"b\",\r\n\t],\r\n\t\"theme\": \"dark\",\r\n}\r\n",
            SaveText(document));
    }

    [Fact]
    public void A_comment_after_the_last_value_stays_on_its_line()
    {
        var document = LoadText("{\n  \"a\": 1 // first\n}\n");

        document.SetValue("", "b", "2");

        Assert.Equal("{\n  \"a\": 1, // first\n  \"b\": 2\n}\n", SaveText(document));
    }

    [Fact]
    public void Single_line_and_empty_objects_get_new_keys_too()
    {
        var document = Load("compact.json");

        document.SetValue("b", "e", "y");
        document.SetValue("", "f", "false");

        Assert.Equal("{\"a\":1,\"b\":{\"c\":\"x\", \"e\":\"y\"},\"d\":[], \"f\":false}", SaveText(document));

        var empty = LoadText("{}");
        empty.SetValue("", "a", "1");
        empty.SetValue("x", "b", "c");
        // A file without line breaks gets the Windows line ending for new lines.
        Assert.Equal("{\r\n  \"a\": 1,\r\n  \"x\": {\r\n    \"b\": \"c\"\r\n  }\r\n}", SaveText(empty));
    }

    [Fact]
    public void A_bom_and_non_ascii_text_survive_an_edit()
    {
        var document = Load("bom.json");

        document.SetValue("", "name", "Мир");
        document.SetValue("", "muted", "false");

        var saved = Engine.Save(document);
        Assert.True(saved.CanWrite);
        Assert.Equal(
            Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes("{\n    \"name\": \"Мир\",\n    \"volume\": 50,\n    \"muted\": false\n}\n")),
            saved.Bytes);
    }

    [Fact]
    public void A_root_array_of_objects_is_shown_as_sections()
    {
        var document = Load("root-array.json");

        Assert.Equal(["", "[0]", "[1]"], document.Sections.Select(s => s.Name));
        Assert.Equal("false", document.Find("[1]", "enabled")!.Value);

        document.SetValue("[1]", "enabled", "true");
        document.SetValue("[0]", "name", "first");

        Assert.Equal("[\n  { \"id\": 1, \"enabled\": true, \"name\": \"first\" },\n  { \"id\": 2, \"enabled\": true }\n]\n", SaveText(document));

        document.SetValue("", "top", "1");
        Assert.False(Engine.Save(document).CanWrite);
    }

    [Theory]
    [InlineData("version", "four")]
    [InlineData("version", "")]
    [InlineData("version", "01")]
    [InlineData("version", "1.")]
    [InlineData("version", "NaN")]
    public void A_value_written_without_quotes_must_stay_a_json_literal(string key, string value)
    {
        var document = Load("game-settings.json");

        document.SetValue("", key, value);

        Assert.Contains(Refused(document).Diagnostics, d => d.Message.Contains("без кавычек", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("1")]
    [InlineData("[1, 2")]
    [InlineData("{\"a\": 1}")]
    [InlineData("[{\"a\": 1}]")]
    public void A_list_value_must_stay_a_list_of_plain_values(string value)
    {
        var document = Load("game-settings.json");

        document.SetValue("graphics", "presets", value);

        Assert.Contains(Refused(document).Diagnostics, d => d.Message.Contains("список", StringComparison.Ordinal));
    }

    [Fact]
    public void A_literal_can_change_to_another_literal()
    {
        var document = Load("game-settings.json");

        document.SetValue("audio", "device", "-1.5e3");
        document.SetValue("graphics", "fullscreen", "null");

        var text = SaveText(document);
        Assert.Contains("\"device\": -1.5e3", text, StringComparison.Ordinal);
        Assert.Contains("\"fullscreen\": null", text, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("", "graphics")]
    [InlineData("", "keybinds")]
    public void A_new_key_cannot_repeat_a_nested_object_or_list(string section, string key)
    {
        var document = Load("game-settings.json");

        document.SetValue(section, key, "1");

        Assert.Contains(Refused(document).Diagnostics, d => d.Message.Contains("уже есть", StringComparison.Ordinal));
    }

    [Fact]
    public void A_new_object_cannot_repeat_a_value_or_a_new_key()
    {
        var document = Load("game-settings.json");
        document.GetOrAddSection("version.minor");
        Assert.Contains(Refused(document).Diagnostics, d => d.Message.Contains("«version»", StringComparison.Ordinal));

        var clash = Load("game-settings.json");
        clash.SetValue("added", "b", "1");
        clash.SetValue("added.b", "c", "2");
        Assert.Contains(Refused(clash).Diagnostics, d => d.Message.Contains("«added»", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("a..b")]
    [InlineData("list[0]")]
    [InlineData("graphics.")]
    public void New_object_names_must_be_plain_paths(string name)
    {
        var document = Load("game-settings.json");

        document.GetOrAddSection(name);

        Refused(document);
    }

    [Fact]
    public void A_key_inside_a_list_item_can_get_a_new_object()
    {
        var document = Load("game-settings.json");

        document.SetValue("keybinds[0].mods", "shift", "true");

        Assert.Contains("{ \"action\": \"jump\", \"key\": \"Space\", \"mods\": { \"shift\": true } }", SaveText(document), StringComparison.Ordinal);
    }

    [Fact]
    public void Repeated_names_are_reported_and_the_last_one_wins()
    {
        var document = LoadText("{\n  \"a\": 1,\n  \"a\": 2\n}");

        Assert.Equal("2", document.Find("", "a")!.Value);
        Assert.All(document.Global.Entries, e => Assert.True(e.IsDuplicate));
        var warning = Assert.Single(document.Diagnostics);
        Assert.False(warning.IsCritical);
        Assert.Equal(3, warning.Line);

        document.SetValue("", "a", "3");
        Assert.Equal("{\n  \"a\": 1,\n  \"a\": 3\n}", SaveText(document));
    }

    [Theory]
    [InlineData("", 1)]
    [InlineData("{\"a\": 1,, }", 1)]
    [InlineData("{\"a\": 1}\n{\"b\": 2}", 2)]
    [InlineData("{\n  'a': 1\n}", 2)]
    [InlineData("{\n  \"a\": tru\n}", 2)]
    [InlineData("{\n  \"a\": 01\n}", 2)]
    [InlineData("{\n  \"a\": \"open\n}", 2)]
    [InlineData("{\n  \"a\": \"\\x\"\n}", 2)]
    [InlineData("{\n  \"a\": 1\n", 3)]
    [InlineData("{\n  \"a\": 1 /* open\n}", 2)]
    [InlineData("{ a: 1 }", 1)]
    public void Broken_json_is_view_only_with_the_place_of_the_problem(string text, int line)
    {
        var document = LoadText(text);

        var problem = Assert.Single(document.Diagnostics);
        Assert.True(problem.IsCritical);
        Assert.Equal(line, problem.Line);
        Assert.False(Engine.Save(document).CanWrite);
    }

    [Fact]
    public void Very_deep_nesting_is_refused_without_a_stack_overflow()
    {
        var text = new string('[', 10_000) + new string(']', 10_000);

        var document = LoadText(text);

        Assert.True(document.HasCriticalErrors);
    }

    [Fact]
    public void A_root_scalar_can_be_edited_but_not_extended()
    {
        var document = LoadText("\"just text\"");

        Assert.Equal("just text", document.Find("", JsonParser.RootValueKey)!.Value);
        Assert.False(document.HasCriticalErrors);

        document.SetValue("", JsonParser.RootValueKey, "other");
        Assert.Equal("\"other\"", SaveText(document));
    }
}
