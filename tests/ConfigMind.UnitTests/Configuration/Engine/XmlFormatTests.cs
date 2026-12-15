using System.Text;
using ConfigMind.Application.Configuration.Engine;
using ConfigMind.Application.Configuration.Formats.Xml;
using ConfigMind.Domain.Configuration;
using ConfigMind.Domain.Configuration.Documents;

namespace ConfigMind.UnitTests.Configuration.Engine;

public sealed class XmlFormatTests
{
    private static readonly ConfigurationEngine Engine = new(new ConfigurationFormatRegistry([XmlFormat.Create()]));

    private static ConfigurationDocument Load(string fixture) =>
        Engine.Load(File.ReadAllBytes(Fixture.PathOf("Xml", fixture)), ConfigFormat.Xml).Document!;

    private static ConfigurationDocument LoadText(string text) =>
        Engine.Load(Encoding.UTF8.GetBytes(text), ConfigFormat.Xml).Document!;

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
    [InlineData("game-settings.xml")]
    [InlineData("app.config")]
    [InlineData("compact.xml")]
    [InlineData("bom-utf16.xml")]
    [InlineData("doctype.xml")]
    public void Unchanged_documents_are_written_back_byte_for_byte(string fixture)
    {
        var original = File.ReadAllBytes(Fixture.PathOf("Xml", fixture));

        var document = Engine.Load(original, ConfigFormat.Xml).Document!;

        Assert.False(document.HasCriticalErrors, string.Join("; ", document.Diagnostics));
        Assert.Equal(original, Engine.Save(document).Bytes);
    }

    [Fact]
    public void Elements_with_attributes_or_children_become_sections_named_by_their_path()
    {
        var document = Load("game-settings.xml");

        Assert.Equal(
            ["", "Graphics", "Graphics/Shadows", "Audio", "Bindings", "Bindings/Bind[1]", "Bindings/Bind[2]", "Player"],
            document.Sections.Select(s => s.Name));
        Assert.Equal("3", document.Find("", "@version")!.Value);
        Assert.Equal("High", document.Find("Graphics", "@quality")!.Value);
        Assert.Equal("1920x1080", document.Find("Graphics", "Resolution")!.Value);
        Assert.Equal("", document.Find("Graphics", "Empty")!.Value);
        Assert.Equal("", document.Find("Graphics", "SelfClosing")!.Value);
        Assert.Equal("false", document.Find("Graphics/Shadows", "@enabled")!.Value);
        Assert.Equal("Speakers & Headphones", document.Find("Audio", "Device")!.Value);
        Assert.Equal("LeftCtrl", document.Find("Bindings/Bind[2]", "@key")!.Value);
        Assert.Equal("if (a < b) run();", document.Find("", "Script")!.Value);
        Assert.Equal("Hero \"One\"", document.Find("Player", "@name")!.Value);
        Assert.Equal("Main <player>", document.Find("Player", XmlParser.TextKey)!.Value);
        Assert.Equal(6, document.Find("Graphics", "Fov")!.Line);
        Assert.Empty(document.Diagnostics);
    }

    [Fact]
    public void Edits_replace_only_the_values_and_escape_them()
    {
        var document = Load("game-settings.xml");
        var original = document.OriginalText;

        document.SetValue("Graphics", "Resolution", "2560x1440");
        document.SetValue("Graphics", "@quality", "Ultra & More");
        document.SetValue("Audio", "Device", "<Headset>");
        document.SetValue("Bindings/Bind[1]", "@key", "W");
        document.SetValue("Player", "@name", "It's \"me\"");
        document.SetValue("Player", XmlParser.TextKey, "Second");
        document.SetValue("", "Script", "run(1 > 0);");

        var expected = original
            .Replace("<Resolution>1920x1080<", "<Resolution>2560x1440<", StringComparison.Ordinal)
            .Replace("quality=\"High\"", "quality=\"Ultra &amp; More\"", StringComparison.Ordinal)
            .Replace("Speakers &amp; Headphones", "&lt;Headset&gt;", StringComparison.Ordinal)
            .Replace("key=\"Space\"", "key=\"W\"", StringComparison.Ordinal)
            .Replace("name='Hero \"One\"'", "name='It&apos;s \"me\"'", StringComparison.Ordinal)
            .Replace("Main &lt;player&gt;", "Second", StringComparison.Ordinal)
            .Replace("if (a < b) run();", "run(1 > 0);", StringComparison.Ordinal);
        Assert.Equal(expected, SaveText(document));
    }

    [Fact]
    public void Empty_elements_can_get_a_value()
    {
        var document = Load("game-settings.xml");

        document.SetValue("Graphics", "Empty", "a");
        document.SetValue("Graphics", "SelfClosing", "b");

        var text = SaveText(document);
        Assert.Contains("<Empty>a</Empty>", text, StringComparison.Ordinal);
        Assert.Contains("<SelfClosing>b</SelfClosing>", text, StringComparison.Ordinal);
    }

    [Fact]
    public void Line_breaks_and_tabs_in_attributes_are_kept_as_references()
    {
        var document = LoadText("<a x=\"1\"><b>t</b></a>");

        document.SetValue("", "@x", "line1\nline2\ttab\r");
        document.SetValue("", "b", "cr\rlf\n");

        Assert.Equal("<a x=\"line1&#10;line2&#9;tab&#13;\"><b>cr&#13;lf\n</b></a>", SaveText(document));
    }

    [Fact]
    public void New_attributes_and_elements_go_at_the_end_in_the_file_style()
    {
        var document = Load("app.config");

        document.SetValue("appSettings", "@file", "user.config");
        document.SetValue("appSettings/add[2]", "@note", "x");
        document.SetValue("", "startup", "fast");

        Assert.Equal(
            "<?xml version=\"1.0\" encoding=\"utf-8\"?>\r\n<configuration>\r\n\t<appSettings file=\"user.config\">\r\n"
            + "\t\t<add key=\"Volume\" value=\"50\" />\r\n\t\t<add key=\"Language\" value=\"en\" note=\"x\" />\r\n\t</appSettings>\r\n"
            + "\t<!-- keep this comment -->\r\n\t<startup>fast</startup>\r\n</configuration>\r\n",
            SaveText(document));
    }

    [Fact]
    public void New_nested_elements_are_created_under_the_deepest_existing_one()
    {
        var document = Load("game-settings.xml");

        document.SetValue("Graphics/Post/Bloom", "@enabled", "true");
        document.SetValue("Graphics/Post", "Sharpen", "0.2");
        document.GetOrAddSection("Network");

        var text = SaveText(document);

        Assert.Contains(
            "    <SelfClosing/>\n    <Post>\n      <Sharpen>0.2</Sharpen>\n      <Bloom enabled=\"true\" />\n    </Post>\n  </Graphics>",
            text, StringComparison.Ordinal);
        Assert.Contains("  <Network />\n</Settings>", text, StringComparison.Ordinal);
    }

    [Fact]
    public void Self_closing_and_single_line_elements_get_children_too()
    {
        var document = Load("game-settings.xml");
        document.SetValue("Graphics/Shadows", "Distance", "120");
        Assert.Contains(
            "    <Shadows enabled=\"false\" >\n      <Distance>120</Distance>\n    </Shadows>\n",
            SaveText(document), StringComparison.Ordinal);

        var compact = Load("compact.xml");
        compact.SetValue("", "d", "3");
        compact.SetValue("", "@y", "2");
        Assert.Equal("<a x=\"1\" y=\"2\"><b>2</b><c/><d>3</d></a>", SaveText(compact));
    }

    [Fact]
    public void A_utf16_file_keeps_its_encoding()
    {
        var document = Load("bom-utf16.xml");

        document.SetValue("", "name", "Мир");

        var saved = Engine.Save(document);
        Assert.True(saved.CanWrite);
        Assert.Equal(
            Encoding.Unicode.GetPreamble().Concat(Encoding.Unicode.GetBytes("<?xml version=\"1.0\" encoding=\"utf-16\"?>\n<config>\n    <name>Мир</name>\n</config>\n")),
            saved.Bytes);
    }

    [Fact]
    public void A_doctype_without_declarations_is_read()
    {
        var document = Load("doctype.xml");

        Assert.Equal("1280", document.Find("dict", "integer")!.Value);
        Assert.Equal("1.0", document.Find("", "@version")!.Value);
    }

    [Theory]
    [InlineData("Graphics", "Resolution")]
    [InlineData("Graphics", "Shadows")]
    [InlineData("Bindings", "Bind")]
    [InlineData("", "@version")]
    public void A_new_name_cannot_repeat_an_existing_one(string section, string key)
    {
        var document = Load("game-settings.xml");
        var target = document.Sections.Single(s => s.Name == section);

        target.AddNew(key, "1");

        Assert.Contains(Refused(document).Diagnostics, d => d.Message.Contains("уже есть", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("two words")]
    [InlineData("1st")]
    [InlineData("ns:name")]
    [InlineData("@")]
    [InlineData("@bad name")]
    [InlineData("Bind[3]")]
    [InlineData("#text")]
    public void New_names_must_be_plain_xml_names(string key)
    {
        var document = Load("game-settings.xml");

        document.SetValue("Audio", key, "1");

        Refused(document);
    }

    [Theory]
    [InlineData("Bindings/Bind[3]")]
    [InlineData("A//B")]
    [InlineData("A/ns:B")]
    public void New_element_paths_must_be_plain_names(string name)
    {
        var document = Load("game-settings.xml");

        document.GetOrAddSection(name);

        Refused(document);
    }

    [Fact]
    public void Elements_cannot_be_added_to_an_element_with_text()
    {
        var document = Load("game-settings.xml");

        document.SetValue("Player", "Level", "5");

        Assert.Contains(Refused(document).Diagnostics, d => d.Message.Contains("с текстом", StringComparison.Ordinal));
    }

    [Fact]
    public void Characters_xml_cannot_hold_are_refused()
    {
        var document = Load("game-settings.xml");

        document.SetValue("Graphics", "Fov", "9\u00010");

        Refused(document);
    }

    [Fact]
    public void A_cdata_value_cannot_hold_its_end_marker()
    {
        var document = Load("game-settings.xml");

        document.SetValue("", "Script", "a]]>b");

        Assert.Contains(Refused(document).Diagnostics, d => d.Message.Contains("CDATA", StringComparison.Ordinal));
    }

    [Fact]
    public void Text_with_comments_inside_is_shown_but_not_edited()
    {
        var document = LoadText("<a><b>1<!-- note -->2</b></a>");

        Assert.Equal("12", document.Find("", "b")!.Value);

        document.SetValue("", "b", "3");
        Assert.Contains(Refused(document).Diagnostics, d => d.Message.Contains("комментариями", StringComparison.Ordinal));
    }

    [Fact]
    public void Text_between_child_elements_is_reported_and_kept()
    {
        var document = LoadText("<a>loose<b>1</b></a>");

        var warning = Assert.Single(document.Diagnostics);
        Assert.False(warning.IsCritical);

        document.SetValue("", "b", "2");
        Assert.Equal("<a>loose<b>2</b></a>", SaveText(document));
    }

    [Fact]
    public void Line_endings_inside_text_read_as_line_feeds()
    {
        var document = LoadText("<a><b>x\r\ny</b><c v=\"p\r\nq\tr\" /></a>");

        Assert.Equal("x\ny", document.Find("", "b")!.Value);
        Assert.Equal("p q r", document.Find("c", "@v")!.Value);
    }

    [Theory]
    [InlineData("", 1)]
    [InlineData("just text", 1)]
    [InlineData("<a>", 1)]
    [InlineData("<a>\n</b>", 2)]
    [InlineData("<a x=1/>", 1)]
    [InlineData("<a x=\"1\" x=\"2\"/>", 1)]
    [InlineData("<a>\n&unknown;</a>", 2)]
    [InlineData("<a>\n&#0;</a>", 2)]
    [InlineData("<a>\nR&D</a>", 2)]
    [InlineData("<a/><b/>", 1)]
    [InlineData("<!DOCTYPE a [<!ENTITY e \"x\">]>\n<a>&e;</a>", 1)]
    [InlineData("<a><!-- open</a>", 1)]
    [InlineData("<a>\0</a>", 1)]
    [InlineData("<a x=\"<\"/>", 1)]
    public void Broken_xml_is_view_only_with_the_place_of_the_problem(string text, int line)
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
        var text = string.Concat(Enumerable.Repeat("<a>", 10_000)) + string.Concat(Enumerable.Repeat("</a>", 10_000));

        Assert.True(LoadText(text).HasCriticalErrors);
    }
}
