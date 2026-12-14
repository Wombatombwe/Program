using System.Security.Cryptography;
using ConfigMind.Application.Configuration;
using ConfigMind.Domain.Configuration;
using ConfigMind.Domain.Games;
using ConfigMind.Infrastructure.Configuration;
using Microsoft.Extensions.Logging.Abstractions;

namespace ConfigMind.UnitTests.Configuration;

/// <summary>End-to-end discovery over a fake user profile and game folders.</summary>
public sealed class ConfigurationDiscoveryTests : IDisposable
{
    private const string Ini = "[Display]\nbFull Screen=1\niSize W=1920\niSize H=1080\n";

    private readonly TempDirectory _temp = new();
    private readonly UserFolders _folders;

    public ConfigurationDiscoveryTests()
    {
        _folders = new UserFolders(
            _temp.CreateDirectory("profile", "Documents"),
            _temp.CreateDirectory("profile", "Saved Games"),
            _temp.CreateDirectory("profile", "AppData", "Local"),
            _temp.CreateDirectory("profile", "AppData", "LocalLow"),
            _temp.CreateDirectory("profile", "AppData", "Roaming"));

        // Unrelated folders that must not be scanned.
        _temp.WriteFile(Ini, "profile", "Documents", "Taxes", "settings.ini");
        _temp.WriteFile(Ini, "profile", "AppData", "Local", "Browser", "Prefs.ini");
    }

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private ConfigurationDiscoveryService CreateService() => new(
        new ConfigScanLocationProvider(_folders),
        new FileTreeScanner(),
        new FileHeadReader(),
        NullLogger<ConfigurationDiscoveryService>.Instance);

    private GameInstallation Skyrim()
    {
        var install = _temp.CreateDirectory("steam", "common", "Skyrim Special Edition");
        _temp.WriteFile(Ini, "steam", "common", "Skyrim Special Edition", "Skyrim_Default.ini");
        _temp.WriteFile("{ \"a\": 1 }", "steam", "common", "Skyrim Special Edition", "Data", "strings.json");
        _temp.WriteFile("MZ\0\0binary", "steam", "common", "Skyrim Special Edition", "SkyrimSE.exe");
        _temp.WriteFile(Ini, "profile", "Documents", "My Games", "Skyrim Special Edition", "Skyrim.ini");
        _temp.WriteFile(Ini, "profile", "Documents", "My Games", "Skyrim Special Edition", "SkyrimPrefs.ini");
        return new GameInstallation(GameSource.Steam, "489830", "The Elder Scrolls V: Skyrim Special Edition", install);
    }

    [Fact]
    public void Plans_the_game_folder_and_matching_profile_folders_only()
    {
        var game = Skyrim();
        _temp.CreateDirectory("profile", "AppData", "Local", "CD Projekt Red", "Cyberpunk 2077");

        var locations = CreateService().PlanLocations(game, new ConfigScanOptions());

        Assert.Equal(2, locations.Count);
        Assert.Equal(ScanLocationKind.GameDirectory, locations[0].Kind);
        Assert.Equal(ScanLocationKind.Documents, locations[1].Kind);
        Assert.EndsWith(Path.Combine("My Games", "Skyrim Special Edition"), locations[1].Root, StringComparison.Ordinal);
    }

    [Fact]
    public void A_relative_additional_folder_is_rejected_instead_of_silently_skipped()
    {
        var game = Skyrim();

        var error = Assert.Throws<ArgumentException>(() =>
            CreateService().PlanLocations(game, new ConfigScanOptions { AdditionalRoots = [Path.Combine("relative", "folder")] }));

        Assert.Contains("полным путём", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void The_provider_lists_a_my_games_folder_once()
    {
        var game = Skyrim();

        var locations = new ConfigScanLocationProvider(_folders).GetLocations(game);

        Assert.Single(locations, l => l.Kind == ScanLocationKind.Documents);
    }

    [Fact]
    public void Finds_publisher_and_dot_folders()
    {
        _temp.CreateDirectory("profile", "AppData", "Local", "CD Projekt Red", "Cyberpunk 2077");
        _temp.CreateDirectory("profile", "AppData", "Roaming", ".minecraft");
        var provider = new ConfigScanLocationProvider(_folders);

        var cyberpunk = provider.GetLocations(new GameInstallation(GameSource.Steam, "1091500", "Cyberpunk 2077", _temp.Combine("cp")));
        var minecraft = provider.GetLocations(new GameInstallation(GameSource.Manual, "m", "Minecraft", _temp.Combine("mc")));

        Assert.Equal(ScanLocationKind.LocalAppData, Assert.Single(cyberpunk).Kind);
        Assert.Equal(".minecraft", Path.GetFileName(Assert.Single(minecraft).Root));
    }

    [Fact]
    public async Task Finds_settings_ranked_by_confidence_and_ignores_unrelated_folders()
    {
        var result = await CreateService().DiscoverAsync(Skyrim(), new ConfigScanOptions(), null, Ct);

        var names = result.Files.Select(f => Path.GetFileName(f.Path)).ToArray();
        Assert.Equal("SkyrimPrefs.ini", names[0]);
        Assert.Contains("Skyrim.ini", names);
        Assert.Contains("Skyrim_Default.ini", names);
        Assert.DoesNotContain("SkyrimSE.exe", names);
        Assert.DoesNotContain("Prefs.ini", names);
        Assert.DoesNotContain(result.Files, f => f.Path.Contains("Taxes", StringComparison.Ordinal));
        Assert.Equal(DiscoveryConfidence.Low, result.Files.Single(f => f.Path.EndsWith("strings.json", StringComparison.Ordinal)).Confidence);
    }

    [Fact]
    public async Task Includes_folders_the_user_added_once()
    {
        var extra = _temp.CreateDirectory("mods", "MyMod");
        _temp.WriteFile(Ini, "mods", "MyMod", "MyModSettings.ini");

        var result = await CreateService().DiscoverAsync(Skyrim(), new ConfigScanOptions { AdditionalRoots = [extra, extra] }, null, Ct);

        Assert.Single(result.Locations, l => l.Kind == ScanLocationKind.Custom);
        Assert.Contains(result.Files, f => f.Path.EndsWith("MyModSettings.ini", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Stops_at_the_candidate_limit()
    {
        var result = await CreateService().DiscoverAsync(Skyrim(), new ConfigScanOptions { Limits = new FileTreeScanLimits { MaxCandidates = 2 } }, null, Ct);

        Assert.Equal(2, result.Files.Count);
        Assert.NotNull(result.Statistics.LimitReached);
    }

    [Fact]
    public async Task Zero_limits_are_rejected()
    {
        var options = new ConfigScanOptions { Limits = new FileTreeScanLimits { MaxCandidates = 0 } };

        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => CreateService().DiscoverAsync(Skyrim(), options, null, Ct));
    }

    [Fact]
    public async Task Overlapping_locations_walk_each_folder_once()
    {
        var game = Skyrim();
        var common = Path.GetDirectoryName(game.InstallPath)!;

        var alone = await CreateService().DiscoverAsync(game, new ConfigScanOptions(), null, Ct);
        var overlapping = await CreateService().DiscoverAsync(game, new ConfigScanOptions { AdditionalRoots = [common] }, null, Ct);

        // "common" adds one entry of its own (the game folder); the game folder is not walked again.
        Assert.Equal(alone.Statistics.EntriesVisited + 1, overlapping.Statistics.EntriesVisited);
        Assert.Equal(alone.Files.Select(f => f.Path).Order(), overlapping.Files.Select(f => f.Path).Order());
    }

    [Fact]
    public void A_user_folder_that_repeats_a_planned_one_keeps_the_deeper_depth()
    {
        var game = Skyrim();
        var myGamesFolder = _temp.Combine("profile", "Documents", "My Games", "Skyrim Special Edition");

        var locations = CreateService().PlanLocations(game, new ConfigScanOptions { AdditionalRoots = [myGamesFolder] });

        var planned = Assert.Single(locations, l => l.Root.EndsWith("Skyrim Special Edition", StringComparison.Ordinal)
            && l.Root.Contains("My Games", StringComparison.Ordinal));
        Assert.Equal(6, planned.MaxDepth);
    }

    [Fact]
    public void A_folder_fully_inside_a_deeper_location_is_not_planned_twice()
    {
        var outer = new ScanLocation(Path.Combine(_temp.Path, "a"), ScanLocationKind.Custom, 6, "outer");
        var inner = new ScanLocation(Path.Combine(_temp.Path, "a", "b"), ScanLocationKind.Custom, 3, "inner");
        var deepInner = new ScanLocation(Path.Combine(_temp.Path, "a", "b"), ScanLocationKind.Custom, 6, "deep");

        Assert.True(ConfigurationDiscoveryService.Covers(outer, inner));
        Assert.False(ConfigurationDiscoveryService.Covers(outer, deepInner));
        Assert.False(ConfigurationDiscoveryService.Covers(inner, outer));
    }

    [Fact]
    public async Task Progress_is_reported_even_when_files_are_far_apart()
    {
        var reports = new List<ConfigScanProgress>();
        var service = new ConfigurationDiscoveryService(
            new ConfigScanLocationProvider(_folders),
            new SparseScanner(),
            new FileHeadReader(),
            NullLogger<ConfigurationDiscoveryService>.Instance);

        await service.DiscoverAsync(Skyrim(), new ConfigScanOptions(), new SyncProgress(reports), Ct);

        // 100 files, 7 entries apart: never an exact multiple of 250 at a file.
        Assert.True(reports.Count(r => r.CurrentLocation.Length > 0) >= 2);
    }

    private sealed class SyncProgress(List<ConfigScanProgress> reports) : IProgress<ConfigScanProgress>
    {
        public void Report(ConfigScanProgress value) => reports.Add(value);
    }

    private sealed class SparseScanner : IFileTreeScanner
    {
        public IEnumerable<ScannedFile> Enumerate(ScanLocation location, FileTreeScanLimits limits, FileTreeScanStatistics statistics, ScanVisitLog visited, CancellationToken cancellationToken)
        {
            if (location.Kind != ScanLocationKind.GameDirectory)
            {
                yield break;
            }

            for (var i = 0; i < 100; i++)
            {
                statistics.EntriesVisited += 7;
                yield return new ScannedFile(Path.Combine(location.Root, $"bin{i}.exe"), 10, DateTimeOffset.UnixEpoch, location);
            }
        }
    }

    [Fact]
    public async Task Scanning_changes_no_file()
    {
        var game = Skyrim();
        var before = Snapshot();

        await CreateService().DiscoverAsync(game, new ConfigScanOptions(), null, Ct);

        Assert.Equal(before, Snapshot());
    }

    [Fact]
    public async Task Can_be_cancelled()
    {
        var game = Skyrim();
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => CreateService().DiscoverAsync(game, new ConfigScanOptions(), null, cts.Token));
    }

    private SortedDictionary<string, string> Snapshot() =>
        new(Directory.EnumerateFiles(_temp.Path, "*", SearchOption.AllDirectories).ToDictionary(
            f => f,
            f => $"{File.GetLastWriteTimeUtc(f):O}|{Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(f)))}"),
            StringComparer.Ordinal);

    public void Dispose() => _temp.Dispose();
}
