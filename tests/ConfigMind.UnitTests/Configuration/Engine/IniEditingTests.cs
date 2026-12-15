using System.Text;
using ConfigMind.Application.Configuration.Engine;
using ConfigMind.Application.Configuration.Formats.Ini;
using ConfigMind.Domain.Configuration;
using ConfigMind.Domain.Configuration.Documents;

namespace ConfigMind.UnitTests.Configuration.Engine;

public sealed class IniEditingTests
{
    private static readonly ConfigurationEngine Engine = new(new ConfigurationFormatRegistry([IniFormat.Create()]));

    private static ConfigurationDocument Load(string fixture) =>
        Engine.Load(File.ReadAllBytes(Fixture.PathOf("Ini", fixture)), ConfigFormat.Ini).Document!;

    private static ConfigurationDocument LoadText(string text) =>
        Engine.Load(Encoding.UTF8.GetBytes(text), ConfigFormat.Ini).Document!;

    private static string SaveText(ConfigurationDocument document)
    {
        var saved = Engine.Save(document);
        Assert.True(saved.CanWrite, string.Join("; ", saved.Diagnostics));
        return ConfigurationTextCodec.Decode(saved.Bytes).Text;
    }

    [Fact]
    public void Reads_sections_keys_and_values()
    {
        var document = Load("skyrim-prefs.ini");

        Assert.Equal(["", "Display", "General", "Interface"], document.Sections.Select(s => s.Name));
        Assert.Equal("1", document.Find("Display", "bFull Screen")!.Value);
        Assert.Equal("\"NVIDIA GeForce RTX 4070\"", document.Find("display", "SD3DDEVICE")!.Value);
        Assert.Equal("BGS_LOGO.BIK;comment-looking text stays part of the value", document.Find("General", "sIntroSequence")!.Value);
        Assert.Equal(3, document.Find("Display", "bFull Screen")!.Line);
        Assert.Empty(document.Diagnostics);
    }

    [Fact]
    public void Changing_a_value_changes_only_that_value()
    {
        var document = Load("skyrim-prefs.ini");
        var original = document.OriginalText;

        document.SetValue("Display", "iSize W", "2560");
        var written = SaveText(document);

        Assert.Equal(original.Replace("iSize W=1920", "iSize W=2560", StringComparison.Ordinal), written);
    }

    [Fact]
    public void Spacing_around_values_is_kept()
    {
        var document = Load("odd-spacing.ini");
        var original = document.OriginalText;

        document.SetValue("", "key", "new");
        document.SetValue("", "Tabbed", "7");
        document.SetValue("", "empty", "filled");
        var written = SaveText(document);

        var expected = original
            .Replace("  key   =   value with spaces   ", "  key   =   new   ", StringComparison.Ordinal)
            .Replace("\tTabbed\t=\t42\t", "\tTabbed\t=\t7\t", StringComparison.Ordinal)
            .Replace("empty=\r\n", "empty=filled\r\n", StringComparison.Ordinal);
        Assert.Equal(expected, written);
    }

    [Fact]
    public void Odd_lines_are_reported_with_their_place_and_kept()
    {
        var document = Load("odd-spacing.ini");

        Assert.Contains(document.Diagnostics, d => d.Line == 4 && d.Message.Contains("Пустой ключ", StringComparison.Ordinal));
        Assert.Contains(document.Diagnostics, d => d.Line == 5 && d.Column == 1 && d.Message.Contains("ключ=значение", StringComparison.Ordinal));
        Assert.DoesNotContain(document.Diagnostics, d => d.Line == 6); // a comment after a header is fine
        Assert.NotNull(document.FindSection("Spaced Section"));
        Assert.Equal("x = y", document.Find("Spaced Section", "inner")!.Value);
        Assert.False(document.HasCriticalErrors);
    }

    [Fact]
    public void New_keys_go_after_the_last_key_of_their_section_in_the_file_style()
    {
        var document = Load("skyrim-prefs.ini");

        document.SetValue("Display", "bBorderless", "1");
        var written = SaveText(document);

        Assert.Contains("sD3DDevice=\"NVIDIA GeForce RTX 4070\"\r\nbBorderless=1\r\n\r\n# graphics", written, StringComparison.Ordinal);
        Assert.Contains(Engine.Save(document).FormattingNotes, n => n.Contains("[Display]", StringComparison.Ordinal));
    }

    [Fact]
    public void New_keys_copy_the_spacing_around_the_equals_sign()
    {
        var document = LoadText("[A]\nx = 1\n");

        document.SetValue("A", "y", "2");

        Assert.Equal("[A]\nx = 1\ny = 2\n", SaveText(document));
    }

    [Fact]
    public void Adding_to_a_last_line_without_a_line_break_keeps_the_file_ending()
    {
        var document = Load("no-trailing-newline.ini");

        document.SetValue("Video", "fullscreen", "true");
        document.SetValue("Audio", "volume", "80");

        Assert.Equal("[Video]\nwidth=1280\nheight=720\nfullscreen=true\n\n[Audio]\nvolume=80", SaveText(document));
    }

    [Fact]
    public void New_sections_go_at_the_end_after_a_blank_line()
    {
        var document = LoadText("[A]\r\nx=1\r\n");

        document.SetValue("B", "y", "2");

        Assert.Equal("[A]\r\nx=1\r\n\r\n[B]\r\ny=2\r\n", SaveText(document));
    }

    [Fact]
    public void An_empty_file_gets_global_keys_and_sections()
    {
        var document = Load("empty.ini");

        document.SetValue("", "version", "3");
        document.SetValue("Video", "fov", "90");

        Assert.Equal("version=3\r\n\r\n[Video]\r\nfov=90\r\n", SaveText(document));
    }

    [Fact]
    public void Header_only_section_gets_keys_right_after_the_header()
    {
        var document = LoadText("[A]\n[B]\nz=1\n");

        document.SetValue("A", "x", "1");

        Assert.Equal("[A]\nx=1\n[B]\nz=1\n", SaveText(document));
    }

    [Fact]
    public void Duplicate_keys_are_reported_and_the_last_one_is_edited()
    {
        var document = Load("duplicates.ini");

        Assert.Equal("20", document.Find("Audio", "volume")!.Value);
        Assert.Contains(document.Diagnostics, d => d.Line == 3 && d.Message.Contains("повторяется", StringComparison.Ordinal));
        Assert.Contains(document.Diagnostics, d => d.Line == 6 && d.Message.Contains("[Audio]", StringComparison.Ordinal));
        Assert.Equal("50", document.Find("Audio", "music")!.Value);

        document.SetValue("Audio", "volume", "30");
        var written = SaveText(document);

        Assert.Contains("volume=10\r\nvolume=30\r\n", written, StringComparison.Ordinal);
    }

    [Fact]
    public void Unreal_array_operations_are_not_duplicates()
    {
        var document = Load("unreal-gameusersettings.ini");

        Assert.Empty(document.Diagnostics);
        Assert.Equal(2, document.FindSection("Core.System")!.Entries.Count(e => e.Key == "+Paths"));
        Assert.Equal("100", document.Find("ScalabilityGroups", "sg.ResolutionQuality")!.Value);
    }

    [Fact]
    public void Utf16_files_stay_utf16_with_their_byte_order_mark()
    {
        var document = Load("utf16le-bom.ini");

        Assert.Equal("Ünïcødé ✓", document.Find("Settings", "Name")!.Value);
        document.SetValue("Settings", "Quality", "Ультра");
        var bytes = Engine.Save(document).Bytes!;

        Assert.Equal([0xFF, 0xFE], bytes[..2]);
        Assert.Equal(document.OriginalText.Replace("Quality=High", "Quality=Ультра", StringComparison.Ordinal),
            Encoding.Unicode.GetString(bytes[2..]));
    }

    [Fact]
    public void Utf8_with_bom_keeps_the_bom_and_cyrillic_text()
    {
        var document = Load("utf8-bom-cyrillic.ini");

        Assert.Equal("Странник", document.Find("Профиль", "ИмяИгрока")!.Value);
        document.SetValue("Профиль", "Язык", "английский");
        var bytes = Engine.Save(document).Bytes!;

        Assert.Equal([0xEF, 0xBB, 0xBF], bytes[..3]);
        Assert.Contains("Язык=английский\r\n", Encoding.UTF8.GetString(bytes[3..]), StringComparison.Ordinal);
    }

    [Fact]
    public void Latin1_files_refuse_characters_they_cannot_hold()
    {
        var document = Load("latin1.ini");
        Assert.Equal("Pokémon Trainer", document.Find("Player", "name")!.Value);
        Assert.Contains(document.Diagnostics, d => d.Message.Contains("Latin-1", StringComparison.Ordinal));

        document.SetValue("Player", "city", "Zürich");
        var ok = Engine.Save(document);
        Assert.True(ok.CanWrite);
        Assert.Equal((byte)0xFC, ok.Bytes![Array.IndexOf(ok.Bytes, (byte)'Z') + 1]);

        document.SetValue("Player", "city", "Москва");
        var refused = Engine.Save(document);
        Assert.False(refused.CanWrite);
        Assert.Contains(refused.Diagnostics, d => d.IsCritical && d.Message.Contains("кодировке", StringComparison.Ordinal));
    }

    [Fact]
    public void Mixed_line_endings_are_kept_and_new_lines_use_the_common_one()
    {
        var document = Load("mixed-endings.ini");
        Assert.True(document.Layout.HasMixedLineEndings);
        Assert.Equal("\r\n", document.Layout.LineEnding);

        document.SetValue("A", "w", "0");
        var saved = Engine.Save(document);

        Assert.Equal("[A]\r\nx=1\ny=2\r\nw=0\r\n[B]\rz=3\r\n", Encoding.UTF8.GetString(saved.Bytes!));
        Assert.Contains(saved.FormattingNotes, n => n.Contains("смешанные", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("line\nbreak")]
    [InlineData("trailing ")]
    [InlineData(" leading")]
    public void Values_ini_cannot_hold_are_refused(string value)
    {
        var document = Load("skyrim-prefs.ini");

        document.SetValue("Display", "iSize W", value);
        var saved = Engine.Save(document);

        Assert.False(saved.CanWrite);
        Assert.Contains(saved.Diagnostics, d => d.IsCritical && d.Line == 4);
    }

    [Theory]
    [InlineData("a=b")]
    [InlineData(";comment")]
    [InlineData("[x")]
    [InlineData(" padded")]
    [InlineData("")]
    public void Keys_ini_cannot_hold_are_refused(string key)
    {
        var document = Load("skyrim-prefs.ini");

        document.SetValue("Display", key, "1");

        Assert.False(Engine.Save(document).CanWrite);
    }

    [Theory]
    [InlineData("a]b")]
    [InlineData(" ")]
    public void Section_names_ini_cannot_hold_are_refused(string name)
    {
        var document = Load("skyrim-prefs.ini");

        document.SetValue(name, "k", "1");

        Assert.False(Engine.Save(document).CanWrite);
    }

    [Fact]
    public void A_nul_character_makes_the_file_unwritable()
    {
        var document = LoadText("[A]\nx=1\0\n");

        Assert.True(document.HasCriticalErrors);
        Assert.Contains(document.Diagnostics, d => d.IsCritical && d.Line == 2 && d.Column == 4);
        Assert.False(Engine.Save(document).CanWrite);
    }

    [Fact]
    public void An_empty_section_name_is_critical_and_never_a_second_global_section()
    {
        var document = LoadText("a=1\n[]\nb=2\n");

        Assert.Contains(document.Diagnostics, d => d.IsCritical && d.Line == 2);
        Assert.Single(document.Sections, s => s.IsGlobal);
        Assert.Same(document.Global, document.GetOrAddSection(""));
        Assert.Throws<ArgumentException>(() => ConfigurationSection.CreateNew(""));
    }

    [Fact]
    public void A_bad_new_key_is_reported_at_its_section_header()
    {
        var document = Load("skyrim-prefs.ini");

        document.SetValue("General", "bad=key", "1");
        var saved = Engine.Save(document);

        Assert.Contains(saved.Diagnostics, d => d.IsCritical && d.Line == 9 && d.Message.Contains("[General]", StringComparison.Ordinal));
    }

    [Fact]
    public void Collections_cannot_be_changed_from_outside()
    {
        var diagnostics = new List<ConfigurationDiagnostic>();
        var global = new ConfigurationSection("", 0, null);
        var document = new ConfigurationDocument(ConfigFormat.Ini, "", ConfigurationTextCodec.Decode([]).Layout, [global], diagnostics, StringComparer.OrdinalIgnoreCase);

        diagnostics.Add(ConfigurationDiagnostic.Critical(1, 1, "added later"));

        Assert.False(document.HasCriticalErrors);
        Assert.False(global.Entries is IList<ConfigurationEntry> { IsReadOnly: false });
        Assert.False(document.Sections is IList<ConfigurationSection> { IsReadOnly: false });
        Assert.Throws<ArgumentException>(() => new ConfigurationDocument(ConfigFormat.Ini, "",
            document.Layout, [global, new ConfigurationSection("", 0, null)], [], StringComparer.OrdinalIgnoreCase));
    }

    [Fact]
    public void Many_edits_on_one_file_all_land_in_place()
    {
        var text = "[S]\n" + string.Concat(Enumerable.Range(0, 2000).Select(i => $"k{i}={i}\n"));
        var document = LoadText(text);

        for (var i = 0; i < 2000; i += 2)
        {
            document.SetValue("S", $"k{i}", $"v{i}");
        }

        var written = SaveText(document);

        Assert.Contains("k0=v0\nk1=1\nk2=v2\n", written, StringComparison.Ordinal);
        Assert.EndsWith("k1998=v1998\nk1999=1999\n", written, StringComparison.Ordinal);
    }

    [Fact]
    public void Notes_say_where_new_global_keys_went()
    {
        var empty = LoadText("[A]\nx=1\n");
        empty.SetValue("", "top", "1");
        var withKeys = LoadText("v=1\n[A]\nx=1\n");
        withKeys.SetValue("", "w", "2");

        Assert.Contains(Engine.Save(empty).FormattingNotes, n => n.Contains("в начало файла", StringComparison.Ordinal));
        Assert.Contains(Engine.Save(withKeys).FormattingNotes, n => n.Contains("до первой секции", StringComparison.Ordinal));
        Assert.Equal("v=1\nw=2\n[A]\nx=1\n", SaveText(withKeys));
    }

    [Fact]
    public void A_loop_over_all_entries_may_add_keys_and_sections()
    {
        var document = Load("skyrim-prefs.ini");

        foreach (var entry in document.AllEntries)
        {
            document.SetValue("Copy", entry.Key, entry.Value);
        }

        Assert.Equal("1", document.Find("Copy", "bFull Screen")!.Value);
    }

    [Fact]
    public void Edits_are_tracked()
    {
        var document = Load("skyrim-prefs.ini");
        Assert.False(document.IsModified);

        var entry = document.SetValue("Display", "iSize W", "1920");
        Assert.False(document.IsModified);

        entry.SetValue("1280");
        Assert.True(entry.IsModified);
        Assert.Equal("1920", entry.OriginalValue);
        Assert.True(document.IsModified);
    }

    [Fact]
    public void Changing_an_empty_last_value_without_a_final_newline_and_adding_a_key_keeps_both_lines()
    {
        var document = LoadText("[Video]\nWidth=1920\nHeight=");

        document.SetValue("Video", "Height", "1080");
        document.SetValue("Video", "VSync", "1");
        document.SetValue("Audio", "Volume", "5");

        Assert.Equal("[Video]\nWidth=1920\nHeight=1080\nVSync=1\n\n[Audio]\nVolume=5", SaveText(document));
    }
}
