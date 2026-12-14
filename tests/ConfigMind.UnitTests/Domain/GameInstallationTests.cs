using ConfigMind.Domain.Games;

namespace ConfigMind.UnitTests.Domain;

public sealed class GameInstallationTests
{
    private static readonly string Root = Path.Combine(Path.GetTempPath(), "ConfigMindTests");

    [Fact]
    public void Normalises_the_install_path()
    {
        var game = new GameInstallation(GameSource.Steam, "1", "  Game  ", Path.Combine(Root, "a", "..", "Game") + Path.DirectorySeparatorChar);

        Assert.Equal(Path.Combine(Root, "Game"), game.InstallPath);
        Assert.Equal("Game", game.Name);
    }

    [Fact]
    public void Installation_key_ignores_case_and_trailing_separator()
    {
        var a = new GameInstallation(GameSource.Steam, "1", "Game", Path.Combine(Root, "Games", "Skyrim"));
        var b = new GameInstallation(GameSource.Manual, "m", "Game", Path.Combine(Root, "GAMES", "skyrim") + Path.DirectorySeparatorChar);

        Assert.Equal(a.InstallationKey, b.InstallationKey);
    }

    [Theory]
    [InlineData("relative/path")]
    [InlineData("Game")]
    public void Rejects_relative_install_paths(string path) =>
        Assert.Throws<ArgumentException>(() => new GameInstallation(GameSource.Manual, "1", "Game", path));

    [Fact]
    public void Requires_id_and_name()
    {
        var path = Path.Combine(Root, "Game");

        Assert.Throws<ArgumentException>(() => new GameInstallation(GameSource.Steam, " ", "Game", path));
        Assert.Throws<ArgumentException>(() => new GameInstallation(GameSource.Steam, "1", "", path));
    }

    [Fact]
    public void Root_paths_keep_their_separator()
    {
        var root = Path.GetPathRoot(Path.GetTempPath())!;

        Assert.Equal(root, InstallationPath.Normalize(root));
    }
}
