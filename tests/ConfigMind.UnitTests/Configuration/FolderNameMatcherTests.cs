using ConfigMind.Application.Configuration;
using ConfigMind.Domain.Games;

namespace ConfigMind.UnitTests.Configuration;

public sealed class FolderNameMatcherTests
{
    private static IReadOnlyList<string> Tokens(string name, string folder) =>
        FolderNameMatcher.TokensFor(new GameInstallation(GameSource.Steam, "1", name, Path.Combine(Path.GetTempPath(), folder)));

    [Theory]
    [InlineData("The Elder Scrolls V: Skyrim Special Edition", "Skyrim Special Edition", "Skyrim Special Edition", true)]
    [InlineData("The Elder Scrolls V: Skyrim Special Edition", "Skyrim Special Edition", "Skyrim", true)]
    [InlineData("Cyberpunk 2077", "Cyberpunk 2077", "Cyberpunk 2077", true)]
    [InlineData("Cyberpunk 2077", "Cyberpunk 2077", "cyberpunk2077", true)]
    [InlineData("Minecraft", "Minecraft", ".minecraft", true)]
    [InlineData("Cyberpunk 2077", "Cyberpunk 2077", "CD Projekt Red", false)]
    [InlineData("The Elder Scrolls V: Skyrim Special Edition", "Skyrim Special Edition", "Edition", false)]
    [InlineData("The Elder Scrolls V: Skyrim Special Edition", "Skyrim Special Edition", "Saved", false)]
    [InlineData("Cyberpunk 2077", "Cyberpunk 2077", "Cyb", false)]
    [InlineData("Fallout 4", "Fallout 4", "Fallout", false)]
    [InlineData("Fallout 4", "Fallout 4", "Fallout4", true)]
    [InlineData("Fallout 4", "Fallout 4", "Fallout 3", false)]
    [InlineData("Dark Souls", "DARK SOULS", "Dark Souls II", false)]
    [InlineData("Dark Souls III", "DARK SOULS III", "DarkSoulsIII", true)]
    public void Matches_folders_by_normalised_name(string gameName, string installFolder, string folder, bool expected) =>
        Assert.Equal(expected, FolderNameMatcher.Matches(folder, Tokens(gameName, installFolder)));

    [Fact]
    public void Normalise_keeps_only_letters_and_digits_in_lower_case() =>
        Assert.Equal("elderscrollsvskyrim", FolderNameMatcher.Normalize("Elder Scrolls V: Skyrim!"));

    [Fact]
    public void Short_or_generic_names_give_no_tokens() =>
        Assert.Empty(Tokens("Saved", "Game"));
}
