using System.Text;
using ConfigMind.Application.Configuration;
using ConfigMind.Domain.Configuration;

namespace ConfigMind.UnitTests.Configuration;

public sealed class ConfigFileClassifierTests
{
    private static readonly string Root = Path.Combine(Path.GetTempPath(), "ConfigMindTests", "classify");

    private static ScannedFile File(string relativePath, ScanLocationKind kind = ScanLocationKind.GameDirectory) =>
        new(Path.Combine(Root, relativePath), 100, DateTimeOffset.UnixEpoch, new ScanLocation(Root, kind, 5, "test"));

    private static DiscoveredConfigFile? Classify(string relativePath, string content, ScanLocationKind kind = ScanLocationKind.GameDirectory) =>
        ConfigFileClassifier.Classify(File(relativePath, kind), Encoding.UTF8.GetBytes(content));

    private const string Ini = "[Display]\nbFull Screen=1\niSize W=1920\niSize H=1080\n";

    [Fact]
    public void Skyrim_prefs_in_documents_is_high_confidence()
    {
        var result = Classify("SkyrimPrefs.ini", Ini, ScanLocationKind.Documents)!;

        Assert.Equal(ConfigFormat.Ini, result.Format);
        Assert.Equal(DiscoveryConfidence.High, result.Confidence);
        Assert.Equal(95, result.Score);
        Assert.Equal(4, result.Reasons.Count);
    }

    [Fact]
    public void Cyberpunk_user_settings_in_appdata_is_high_confidence()
    {
        var result = Classify("UserSettings.json", "{ \"version\": 3, \"data\": [] }", ScanLocationKind.LocalAppData)!;

        Assert.Equal(ConfigFormat.Json, result.Format);
        Assert.Equal(DiscoveryConfidence.High, result.Confidence);
    }

    [Fact]
    public void Minecraft_options_txt_is_recognised_as_key_value_text()
    {
        var result = Classify("options.txt", "version:3465\nautoJump:false\nfov:0.0\nrenderDistance:12\n", ScanLocationKind.RoamingAppData)!;

        Assert.Equal(ConfigFormat.KeyValueText, result.Format);
        Assert.Equal(DiscoveryConfidence.High, result.Confidence);
    }

    [Fact]
    public void An_extension_alone_is_only_low_confidence()
    {
        var result = Classify(Path.Combine("data", "strings.json"), "{ \"hello\": \"world\" }")!;

        Assert.Equal(DiscoveryConfidence.Low, result.Confidence);
    }

    [Fact]
    public void Engine_ini_in_a_config_folder_of_the_game_is_high_confidence()
    {
        var result = Classify(Path.Combine("engine", "config", "Engine.ini"), Ini)!;

        Assert.Equal(DiscoveryConfidence.High, result.Confidence);
        Assert.Contains(result.Reasons, r => r.Contains("config", StringComparison.Ordinal));
    }

    [Fact]
    public void Prose_text_files_are_not_configs()
    {
        Assert.Null(Classify("readme.txt", "Thank you for playing our game.\nPlease visit our website for support.\n"));
        Assert.Null(Classify("notes", "just some words here"));
    }

    [Fact]
    public void Unknown_extensions_are_not_configs() =>
        Assert.Null(Classify("level.dat2", Ini));

    [Fact]
    public void Binary_files_are_listed_only_with_a_settings_name_and_never_as_editable()
    {
        var binary = new byte[] { 0x0A, 0x00, 0x05, 0x00, 0xFF };

        Assert.Null(ConfigFileClassifier.Classify(File("servers.dat"), binary));

        var settings = ConfigFileClassifier.Classify(File("settings.dat"), binary)!;
        Assert.Equal(ConfigFormat.Binary, settings.Format);
        Assert.Equal(DiscoveryConfidence.Low, settings.Confidence);
        Assert.False(settings.IsEditableCandidate);
    }

    [Fact]
    public void Upper_case_extensions_are_recognised()
    {
        var result = Classify("Settings.INI", Ini)!;

        Assert.Equal(ConfigFormat.Ini, result.Format);
        Assert.Contains("Расширение .ini", result.Reasons);
    }

    [Fact]
    public void Utf16_without_byte_order_mark_is_text_not_binary()
    {
        var result = ConfigFileClassifier.Classify(File("GameUserSettings.ini"), Encoding.Unicode.GetBytes(Ini))!;

        Assert.Equal(ConfigFormat.Ini, result.Format);
        Assert.Contains("Содержимое соответствует формату", result.Reasons);
    }

    [Fact]
    public void Utf16_without_byte_order_mark_with_cyrillic_text_is_text_not_binary()
    {
        const string russian = "[Профиль]\r\nИмяИгрока=Странник\r\nЯзык=русский\r\nГромкость=80\r\n";

        var little = ConfigFileClassifier.Classify(File("settings.ini"), Encoding.Unicode.GetBytes(russian))!;
        var big = ConfigFileClassifier.Classify(File("settings.ini"), Encoding.BigEndianUnicode.GetBytes(russian))!;

        Assert.Equal(ConfigFormat.Ini, little.Format);
        Assert.Contains("Содержимое соответствует формату", little.Reasons);
        Assert.Equal(ConfigFormat.Ini, big.Format);
        Assert.Contains("Содержимое соответствует формату", big.Reasons);
    }

    [Fact]
    public void Binary_data_with_zero_bytes_is_not_mistaken_for_utf16()
    {
        byte[] binary = [0x4D, 0x5A, 0x90, 0x00, 0x03, 0x00, 0x00, 0x00, 0x04, 0x00, 0x00, 0x00, 0xFF, 0xFF, 0x00, 0x00];

        Assert.Null(ConfigFileClassifier.DetectUtf16(binary));
    }

    [Fact]
    public void A_head_cut_inside_a_surrogate_pair_is_still_utf16()
    {
        var bytes = Encoding.Unicode.GetBytes("key=value\r\nicon=\U0001F3AE\r\n");
        var cut = bytes[..^6]; // ends after the high surrogate of the emoji

        Assert.Equal(Encoding.Unicode, ConfigFileClassifier.DetectUtf16(cut));
    }

    [Fact]
    public void Short_prose_lines_are_not_key_value_pairs()
    {
        Assert.False(ConfigFileClassifier.LooksLikeKeyValue("Thanks everyone\nSee you\nHave fun\nGood luck\n"));
        Assert.True(ConfigFileClassifier.LooksLikeKeyValue("cl_showfps 1\nbind w +forward\nsensitivity 2.5\nname \"Player\"\nhud_style default\n"));
    }

    [Fact]
    public void Settings_with_carriage_return_line_endings_are_recognised()
    {
        Assert.True(ConfigFileClassifier.LooksLikeKeyValue("a=1\rb=2\rc=3\r"));
        Assert.NotNull(Classify("options.cfg", "fov=90\rsensitivity=2.5\rvsync=1\r"));
    }

    [Fact]
    public void Utf16_ini_files_are_read_correctly()
    {
        var bytes = Encoding.Unicode.GetPreamble().Concat(Encoding.Unicode.GetBytes(Ini)).ToArray();

        var result = ConfigFileClassifier.Classify(File("GameUserSettings.ini"), bytes)!;

        Assert.Equal(ConfigFormat.Ini, result.Format);
        Assert.Contains("Содержимое соответствует формату", result.Reasons);
    }

    [Theory]
    [InlineData("game.exe")]
    [InlineData("engine.dll")]
    [InlineData("textures.pak")]
    [InlineData("Skyrim - Textures0.bsa")]
    [InlineData("crash.log")]
    public void Never_reads_files_that_cannot_be_settings(string name) =>
        Assert.False(ConfigFileClassifier.IsWorthReading(File(name)));

    [Theory]
    [InlineData("a=1\nb=2\nc=3", true)]
    [InlineData("name \"Player\"\nsensitivity 2.5\nbind w +forward", true)]
    [InlineData("# comment\n[section]\nkey: value\nother: 2", true)]
    [InlineData("only one=line", false)]
    [InlineData("This is a sentence with words.\nAnd another long sentence that goes on and on and on and on and on and on and on and on and on and on and on and on and on and on and on and on and on and on and on and on and on and on and on and on and on and on and on and on and on.", false)]
    public void Detects_key_value_text(string text, bool expected) =>
        Assert.Equal(expected, ConfigFileClassifier.LooksLikeKeyValue(text));
}
