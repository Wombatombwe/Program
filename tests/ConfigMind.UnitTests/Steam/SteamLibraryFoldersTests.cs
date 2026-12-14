using ConfigMind.Infrastructure.Steam;
using ConfigMind.Infrastructure.Steam.KeyValues;

namespace ConfigMind.UnitTests.Steam;

public sealed class SteamLibraryFoldersTests
{
    [Fact]
    public void Reads_current_format()
    {
        var paths = SteamLibraryFolders.Parse(KeyValueParser.Parse(Fixture.Read("Steam", "libraryfolders_current.vdf")));

        Assert.Equal([@"C:\Program Files (x86)\Steam", @"D:\SteamLibrary"], paths);
    }

    [Fact]
    public void Reads_legacy_format_and_ignores_metadata_keys()
    {
        var paths = SteamLibraryFolders.Parse(KeyValueParser.Parse(Fixture.Read("Steam", "libraryfolders_legacy.vdf")));

        Assert.Equal([@"D:\SteamLibrary", @"E:\Games\Steam"], paths);
    }

    [Fact]
    public void Skips_libraries_without_a_path()
    {
        var paths = SteamLibraryFolders.Parse(KeyValueParser.Parse("""
            "libraryfolders" { "0" { "label" "x" } "1" { "path" "" } "2" { "path" "D:\\Games" } }
            """));

        Assert.Equal([@"D:\Games"], paths);
    }

    [Fact]
    public void Rejects_other_documents()
    {
        Assert.Throws<FormatException>(() => SteamLibraryFolders.Parse(KeyValueParser.Parse("\"AppState\" { }")));
        Assert.Throws<FormatException>(() => SteamLibraryFolders.Parse(KeyValueParser.Parse("\"libraryfolders\" \"x\"")));
    }
}
