using ConfigMind.Infrastructure.Steam;
using ConfigMind.Infrastructure.Steam.KeyValues;

namespace ConfigMind.UnitTests.Steam;

public sealed class SteamAppManifestTests
{
    private static SteamAppManifest ParseFixture(string name, uint? expectedAppId = null) =>
        SteamAppManifest.Parse(KeyValueParser.Parse(Fixture.Read("Steam", name)), expectedAppId);

    [Fact]
    public void Reads_the_fields_ConfigMind_needs()
    {
        var manifest = ParseFixture("appmanifest_489830.acf", 489830);

        Assert.Equal(489830u, manifest.AppId);
        Assert.Equal("The Elder Scrolls V: Skyrim Special Edition", manifest.Name);
        Assert.Equal("Skyrim Special Edition", manifest.InstallDirectory);
        Assert.True(manifest.IsFullyInstalled);
        Assert.Equal("16045296", manifest.BuildId);
        Assert.Equal(DateTimeOffset.FromUnixTimeSeconds(1733000000), manifest.LastUpdated);
    }

    [Fact]
    public void Reads_combined_state_flags()
    {
        var manifest = ParseFixture("appmanifest_1091500.acf");

        Assert.True(manifest.IsFullyInstalled);
        Assert.True(manifest.StateFlags.HasFlag(SteamAppStates.UpdateRequired));
    }

    [Fact]
    public void Missing_optional_fields_use_safe_defaults()
    {
        var manifest = SteamAppManifest.Parse(KeyValueParser.Parse("""
            "AppState" { "appid" "70" "installdir" "Half-Life" }
            """));

        Assert.Equal("App 70", manifest.Name);
        Assert.Equal(SteamAppStates.None, manifest.StateFlags);
        Assert.False(manifest.IsFullyInstalled);
        Assert.Null(manifest.BuildId);
        Assert.Null(manifest.LastUpdated);
    }

    [Theory]
    [InlineData("broken_no_appid.acf", "appid")]
    [InlineData("broken_traversal.acf", "installdir")]
    [InlineData("broken_not_appstate.acf", "AppState")]
    public void Rejects_invalid_manifests(string fixture, string expectedMessagePart)
    {
        var ex = Assert.Throws<FormatException>(() => ParseFixture(fixture));

        Assert.Contains(expectedMessagePart, ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Rejects_a_manifest_whose_id_differs_from_its_file_name()
    {
        var ex = Assert.Throws<FormatException>(() => ParseFixture("appmanifest_489830.acf", 12345));

        Assert.Contains("12345", ex.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("..")]
    [InlineData(".")]
    [InlineData("")]
    [InlineData(" Game")]
    [InlineData("Game/Sub")]
    [InlineData(@"Game\Sub")]
    [InlineData(@"C:\Windows")]
    [InlineData("/etc")]
    [InlineData("Game\0Name")]
    public void Unsafe_install_folder_names_are_rejected(string installDir) =>
        Assert.False(SteamAppManifest.IsSafeFolderName(installDir));

    [Theory]
    [InlineData("Skyrim Special Edition")]
    [InlineData("Cyberpunk 2077")]
    [InlineData("Half-Life 2.Episode")]
    public void Normal_install_folder_names_are_accepted(string installDir) =>
        Assert.True(SteamAppManifest.IsSafeFolderName(installDir));

    [Theory]
    [InlineData("appmanifest_489830.acf", true, 489830u)]
    [InlineData("APPMANIFEST_70.ACF", true, 70u)]
    [InlineData("appmanifest_0.acf", false, 0u)]
    [InlineData("appmanifest_-1.acf", false, 0u)]
    [InlineData("appmanifest_abc.acf", false, 0u)]
    [InlineData("appmanifest_70.acf.bak", false, 0u)]
    [InlineData("libraryfolders.vdf", false, 0u)]
    public void Extracts_app_id_from_file_name(string fileName, bool expected, uint expectedId)
    {
        Assert.Equal(expected, SteamAppManifest.TryGetAppIdFromFileName(fileName, out var appId));
        Assert.Equal(expectedId, appId);
    }
}
