using ConfigMind.Application.Games;
using ConfigMind.Domain.Games;
using ConfigMind.Infrastructure.Persistence;
using ConfigMind.UnitTests.Persistence;

namespace ConfigMind.UnitTests.Application;

public sealed class GameLibraryServiceTests : IDisposable
{
    private readonly TestDatabase _db = new();

    private sealed class StubDiscovery : IGameDiscoveryService
    {
        public GameDiscoveryResult Next { get; set; } = GameDiscoveryResult.Empty;

        public Task<GameDiscoveryResult> DiscoverAsync(CancellationToken cancellationToken) => Task.FromResult(Next);
    }

    private readonly StubDiscovery _discovery = new();

    private GameLibraryService CreateService() =>
        new(_discovery, new SqliteGameRepository(_db.Connections), TimeProvider.System);

    private GameInstallation SteamGame(string id, string folder) =>
        new(GameSource.Steam, id, $"Game {id}", _db.Combine("Steam", folder));

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private string[] SteamLibrary => [_db.Combine("Steam")];

    private GameInstallation SteamGameInLibrary(string id, string folder) =>
        new(GameSource.Steam, id, $"Game {id}", _db.Combine("Steam", folder), libraryPath: _db.Combine("Steam"));

    [Fact]
    public async Task Rescan_twice_keeps_one_entry_per_game()
    {
        var service = CreateService();
        _discovery.Next = new([SteamGame("1", "a"), SteamGame("2", "b")], [], SteamLibrary);

        await service.RescanAsync(Ct);
        var second = await service.RescanAsync(Ct);

        Assert.Equal(2, second.Library.Count);
        Assert.Equal(0, second.Counts.Added);
        Assert.Equal(2, second.Counts.Updated);
    }

    [Fact]
    public async Task A_failed_steam_provider_does_not_mark_the_library_missing()
    {
        var service = CreateService();
        _discovery.Next = new([SteamGameInLibrary("1", "a")], [], SteamLibrary);
        await service.RescanAsync(Ct);

        _discovery.Next = new([], [new DiscoveryIssue("Steam", DiscoveryIssueSeverity.Error, "crashed")]);
        var result = await service.RescanAsync(Ct);

        Assert.Equal(0, result.Counts.MarkedMissing);
        Assert.False(Assert.Single(result.Library).IsMissing);
        Assert.Single(result.Issues);
    }

    [Fact]
    public async Task A_library_with_warnings_does_not_mark_its_games_missing()
    {
        var service = CreateService();
        _discovery.Next = new([SteamGameInLibrary("1", "a"), SteamGameInLibrary("2", "b")], [], SteamLibrary);
        await service.RescanAsync(Ct);

        // Game 2's manifest is now broken: its library is not reported as completely scanned,
        // while another library is, so the set of complete libraries is not empty.
        _discovery.Next = new(
            [SteamGameInLibrary("1", "a")],
            [new DiscoveryIssue("Steam", DiscoveryIssueSeverity.Warning, "broken manifest")],
            [_db.Combine("OtherLibrary")]);
        var result = await service.RescanAsync(Ct);

        Assert.Equal(0, result.Counts.MarkedMissing);
        Assert.All(result.Library, e => Assert.False(e.IsMissing));
    }

    [Fact]
    public async Task A_game_gone_from_a_fully_read_library_is_marked_missing()
    {
        var service = CreateService();
        _discovery.Next = new([SteamGameInLibrary("1", "a"), SteamGameInLibrary("2", "b")], [], SteamLibrary);
        await service.RescanAsync(Ct);

        _discovery.Next = new([SteamGameInLibrary("1", "a")], [], SteamLibrary);
        var result = await service.RescanAsync(Ct);

        Assert.Equal(1, result.Counts.MarkedMissing);
        Assert.True(result.Library.Single(e => e.Installation.ExternalId == "2").IsMissing);
    }

    [Fact]
    public async Task Adds_a_manual_folder_named_after_the_folder()
    {
        var folder = _db.CreateDirectory("Games", "Minecraft");

        var result = await CreateService().AddManualAsync(folder, null, Ct);

        Assert.Equal(ManualAddStatus.Added, result.Status);
        Assert.Equal("Minecraft", result.Entry!.Installation.Name);
        Assert.Equal(GameSource.Manual, result.Entry.Installation.Source);
    }

    [Fact]
    public async Task Adding_the_same_folder_twice_returns_the_existing_entry()
    {
        var service = CreateService();
        var folder = _db.CreateDirectory("Games", "Minecraft");
        var first = await service.AddManualAsync(folder, "Minecraft", Ct);

        var second = await service.AddManualAsync(folder + Path.DirectorySeparatorChar, "Other name", Ct);

        Assert.Equal(ManualAddStatus.AlreadyInLibrary, second.Status);
        Assert.Equal(first.Entry!.Id, second.Entry!.Id);
        Assert.Single(await service.GetLibraryAsync(Ct));
    }

    [Fact]
    public async Task A_folder_found_by_steam_cannot_be_added_again_manually()
    {
        var service = CreateService();
        var folder = _db.CreateDirectory("Steam", "a");
        _discovery.Next = new([SteamGame("1", "a")], []);
        await service.RescanAsync(Ct);

        var result = await service.AddManualAsync(folder, null, Ct);

        Assert.Equal(ManualAddStatus.AlreadyInLibrary, result.Status);
    }

    [Fact]
    public async Task Rejects_missing_and_relative_folders()
    {
        var service = CreateService();

        Assert.Equal(ManualAddStatus.FolderNotFound, (await service.AddManualAsync(_db.Combine("nope"), null, Ct)).Status);
        Assert.Equal(ManualAddStatus.InvalidPath, (await service.AddManualAsync("relative/game", null, Ct)).Status);
        Assert.Equal(ManualAddStatus.InvalidPath, (await service.AddManualAsync("  ", null, Ct)).Status);
        Assert.Empty(await service.GetLibraryAsync(Ct));
    }

    public void Dispose() => _db.Dispose();
}
