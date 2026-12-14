using ConfigMind.Application.Configuration.Engine;
using ConfigMind.Application.Configuration.Formats.Ini;
using ConfigMind.Domain.Configuration;

namespace ConfigMind.UnitTests.Configuration.Engine;

/// <summary>Every fixture must come back byte for byte when nothing was edited.</summary>
public sealed class IniRoundTripTests
{
    private static readonly ConfigurationEngine Engine = new(new ConfigurationFormatRegistry([IniFormat.Create()]));

    public static TheoryData<string> WritableFixtures() =>
    [
        "skyrim-prefs.ini",
        "unreal-gameusersettings.ini",
        "utf8-bom-cyrillic.ini",
        "utf16le-bom.ini",
        "utf16le-no-bom.ini",
        "utf16be-bom.ini",
        "mixed-endings.ini",
        "no-trailing-newline.ini",
        "duplicates.ini",
        "latin1.ini",
        "empty.ini",
        "odd-spacing.ini",
    ];

    [Theory]
    [MemberData(nameof(WritableFixtures))]
    public void Unchanged_documents_are_written_back_byte_for_byte(string name)
    {
        var original = File.ReadAllBytes(Fixture.PathOf("Ini", name));

        var document = Engine.Load(original, ConfigFormat.Ini).Document!;
        var saved = Engine.Save(document);

        Assert.False(document.HasCriticalErrors);
        Assert.True(saved.CanWrite, string.Join("; ", saved.Diagnostics));
        Assert.Equal(original, saved.Bytes);
        Assert.Empty(saved.FormattingNotes);
    }

    [Fact]
    public void Fixtures_keep_their_line_endings_after_checkout()
    {
        // .gitattributes marks the fixtures binary; this catches a checkout that converted them.
        var bytes = File.ReadAllBytes(Fixture.PathOf("Ini", "skyrim-prefs.ini"));

        Assert.Contains((byte)'\r', bytes);
        Assert.Equal(File.ReadAllText(Fixture.PathOf("Ini", "skyrim-prefs.ini")).Split('\n').Length - 1,
            bytes.Count(b => b == (byte)'\r'));
    }

    [Fact]
    public void A_broken_file_is_read_but_never_written()
    {
        var original = File.ReadAllBytes(Fixture.PathOf("Ini", "broken-header.ini"));

        var document = Engine.Load(original, ConfigFormat.Ini).Document!;
        var saved = Engine.Save(document);

        Assert.True(document.HasCriticalErrors);
        Assert.False(saved.CanWrite);
        var problem = Assert.Single(saved.Diagnostics);
        Assert.Equal(3, problem.Line);
        Assert.Equal(1, problem.Column);
        Assert.Contains("не закрыт", problem.Message, StringComparison.Ordinal);
    }
}
