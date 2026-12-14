using System.Security.Cryptography;
using ConfigMind.Application.Games;
using ConfigMind.Domain.Games;
using ConfigMind.Infrastructure.Steam;
using Microsoft.Extensions.Logging.Abstractions;

namespace ConfigMind.UnitTests.Steam;

public sealed class SteamGameDiscoveryProviderTests : IDisposable
{
    private readonly TempDirectory _temp = new();

    private sealed class FixedRoots(params string[] roots) : ISteamRootLocator
    {
        public IReadOnlyList<string> FindSteamRoots() => roots;
    }

    private static SteamGameDiscoveryProvider CreateProvider(params string[] roots) =>
        new(new FixedRoots(roots), NullLogger<SteamGameDiscoveryProvider>.Instance);

    /// <summary>Steam root with Skyrim, plus a second library with Cyberpunk.</summary>
    private (string Root, string SecondLibrary) CreateSteamWithTwoLibraries()
    {
        var root = _temp.CreateDirectory("Steam");
        var second = _temp.CreateDirectory("SteamLibrary");

        CopyFixture("appmanifest_489830.acf", root);
        CopyFixture("appmanifest_1091500.acf", second);
        WriteLibraryFolders(root, root, second);
        return (root, second);
    }

    private static void CopyFixture(string fixture, string library, string? targetName = null)
    {
        var target = Path.Combine(library, "steamapps", targetName ?? fixture);
        Directory.CreateDirectory(Path.GetDirectoryName(target)!);
        File.Copy(Fixture.PathOf("Steam", fixture), target, overwrite: true);
    }

    private static void WriteLibraryFolders(string root, params string[] libraries)
    {
        var entries = libraries.Select((path, i) =>
            $"\t\"{i}\"\n\t{{\n\t\t\"path\"\t\t\"{path.Replace(@"\", @"\\", StringComparison.Ordinal)}\"\n\t}}\n");
        var text = "\"libraryfolders\"\n{\n" + string.Concat(entries) + "}\n";
        Directory.CreateDirectory(Path.Combine(root, "steamapps"));
        File.WriteAllText(Path.Combine(root, "steamapps", "libraryfolders.vdf"), text);
    }

    [Fact]
    public async Task Finds_games_in_every_library()
    {
        var (root, second) = CreateSteamWithTwoLibraries();

        var result = await CreateProvider(root).DiscoverAsync(TestContext.Current.CancellationToken);

        Assert.Empty(result.Issues);
        Assert.Equal(2, result.Games.Count);
        Assert.Equal([root, second], result.CompletelyScannedLocations);

        var skyrim = Assert.Single(result.Games, g => g.ExternalId == "489830");
        Assert.Equal(GameSource.Steam, skyrim.Source);
        Assert.Equal("The Elder Scrolls V: Skyrim Special Edition", skyrim.Name);
        Assert.Equal(Path.Combine(root, "steamapps", "common", "Skyrim Special Edition"), skyrim.InstallPath);
        Assert.Equal(root, skyrim.LibraryPath);
        Assert.Equal("16045296", skyrim.BuildId);

        var cyberpunk = Assert.Single(result.Games, g => g.ExternalId == "1091500");
        Assert.Equal(Path.Combine(second, "steamapps", "common", "Cyberpunk 2077"), cyberpunk.InstallPath);
    }

    [Fact]
    public async Task A_broken_manifest_is_reported_and_the_scan_continues()
    {
        var (root, second) = CreateSteamWithTwoLibraries();
        CopyFixture("broken_unclosed.acf", root, "appmanifest_400.acf");
        CopyFixture("broken_traversal.acf", second, "appmanifest_666.acf");
        CopyFixture("broken_no_appid.acf", second, "appmanifest_777.acf");

        var result = await CreateProvider(root).DiscoverAsync(TestContext.Current.CancellationToken);

        Assert.Equal(["1091500", "489830"], result.Games.Select(g => g.ExternalId).Order());
        Assert.Equal(3, result.Issues.Count);
        Assert.Empty(result.CompletelyScannedLocations);
        Assert.All(result.Issues, i => Assert.Equal(DiscoveryIssueSeverity.Warning, i.Severity));
        Assert.Contains(result.Issues, i => i.Path!.EndsWith("appmanifest_400.acf", StringComparison.Ordinal));
        Assert.Contains(result.Issues, i => i.Path!.EndsWith("appmanifest_666.acf", StringComparison.Ordinal));
        Assert.DoesNotContain(result.Games, g => g.Name == "Escape attempt");
    }

    [Fact]
    public async Task A_manifest_whose_id_differs_from_its_file_name_is_skipped()
    {
        var root = _temp.CreateDirectory("Steam");
        CopyFixture("appmanifest_489830.acf", root, "appmanifest_1.acf");

        var result = await CreateProvider(root).DiscoverAsync(TestContext.Current.CancellationToken);

        Assert.Empty(result.Games);
        Assert.Single(result.Issues);
    }

    [Fact]
    public async Task An_oversized_manifest_is_skipped()
    {
        var root = _temp.CreateDirectory("Steam");
        var padding = new string(' ', (int)SteamAppManifest.MaxFileBytes);
        _temp.WriteFile("\"AppState\" { \"appid\" \"5\" \"installdir\" \"Big\" }" + padding, "Steam", "steamapps", "appmanifest_5.acf");

        var result = await CreateProvider(root).DiscoverAsync(TestContext.Current.CancellationToken);

        Assert.Empty(result.Games);
        Assert.Contains("limit", Assert.Single(result.Issues).Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Steam_tools_are_not_listed_as_games()
    {
        var root = _temp.CreateDirectory("Steam");
        CopyFixture("appmanifest_228980.acf", root);
        CopyFixture("appmanifest_489830.acf", root);

        var result = await CreateProvider(root).DiscoverAsync(TestContext.Current.CancellationToken);

        Assert.Equal("489830", Assert.Single(result.Games).ExternalId);
    }

    [Fact]
    public async Task A_missing_library_is_reported()
    {
        var root = _temp.CreateDirectory("Steam");
        CopyFixture("appmanifest_489830.acf", root);
        var missing = _temp.Combine("DisconnectedDrive");
        WriteLibraryFolders(root, root, missing);

        var result = await CreateProvider(root).DiscoverAsync(TestContext.Current.CancellationToken);

        Assert.Single(result.Games);
        Assert.Equal(missing, Assert.Single(result.Issues).Path);
        Assert.Equal([root], result.CompletelyScannedLocations);
    }

    [Fact]
    public async Task A_broken_library_list_still_scans_the_steam_folder()
    {
        var root = _temp.CreateDirectory("Steam");
        CopyFixture("appmanifest_489830.acf", root);
        _temp.WriteFile("\"libraryfolders\" { \"0\" {", "Steam", "steamapps", "libraryfolders.vdf");

        var result = await CreateProvider(root).DiscoverAsync(TestContext.Current.CancellationToken);

        Assert.Single(result.Games);
        Assert.EndsWith("libraryfolders.vdf", Assert.Single(result.Issues).Path, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Libraries_listed_twice_are_scanned_once()
    {
        var root = _temp.CreateDirectory("Steam");
        CopyFixture("appmanifest_489830.acf", root);
        WriteLibraryFolders(root, root, root + Path.DirectorySeparatorChar, root);

        var result = await CreateProvider(root, root).DiscoverAsync(TestContext.Current.CancellationToken);

        Assert.Single(result.Games);
        Assert.Empty(result.Issues);
    }

    [Fact]
    public async Task Reports_when_steam_is_not_installed()
    {
        var result = await CreateProvider().DiscoverAsync(TestContext.Current.CancellationToken);

        Assert.Empty(result.Games);
        Assert.Contains("не найден", Assert.Single(result.Issues).Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Scanning_does_not_change_any_steam_file()
    {
        var (root, _) = CreateSteamWithTwoLibraries();
        CopyFixture("broken_unclosed.acf", root, "appmanifest_400.acf");
        var before = Snapshot(_temp.Path);

        await CreateProvider(root).DiscoverAsync(TestContext.Current.CancellationToken);

        Assert.Equal(before, Snapshot(_temp.Path));
    }

    [Fact]
    public async Task Honours_cancellation()
    {
        var (root, _) = CreateSteamWithTwoLibraries();
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => CreateProvider(root).DiscoverAsync(cts.Token));
    }

    private static SortedDictionary<string, string> Snapshot(string directory) =>
        new(Directory.EnumerateFiles(directory, "*", SearchOption.AllDirectories).ToDictionary(
            f => f,
            f => $"{File.GetLastWriteTimeUtc(f):O}|{Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(f)))}"),
            StringComparer.Ordinal);

    public void Dispose() => _temp.Dispose();
}
