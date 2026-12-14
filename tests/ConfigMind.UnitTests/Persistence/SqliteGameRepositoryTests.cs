using ConfigMind.Domain.Games;
using ConfigMind.Infrastructure.Persistence;

namespace ConfigMind.UnitTests.Persistence;

public sealed class SqliteGameRepositoryTests : IDisposable
{
    private static readonly DateTimeOffset T1 = new(2026, 12, 1, 10, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset T2 = T1.AddDays(1);

    private readonly TestDatabase _db = new();
    private readonly SqliteGameRepository _repository;

    public SqliteGameRepositoryTests() => _repository = new SqliteGameRepository(_db.Connections);

    private GameInstallation Steam(string id, string name, string folder, string? build = null) =>
        new(GameSource.Steam, id, name, _db.Combine("Steam", folder), isFullyInstalled: true, _db.Combine("Steam"), build, T1);

    private GameInstallation Manual(string name, string folder) =>
        new(GameSource.Manual, Guid.NewGuid().ToString("N"), name, _db.Combine(folder));

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private HashSet<string> SteamComplete => [InstallationPath.ToKey(_db.Combine("Steam"))];

    [Fact]
    public async Task Saves_and_reads_back_every_field()
    {
        var skyrim = Steam("489830", "Skyrim SE", "skyrim", build: "16045296");

        var counts = await _repository.MergeScanAsync([skyrim], SteamComplete, T1, Ct);

        Assert.Equal(new LibraryMergeCountsDto(1, 0, 0), Dto(counts));
        var entry = Assert.Single(await _repository.GetAllAsync(Ct));
        Assert.Equal(skyrim, entry.Installation);
        Assert.False(entry.IsMissing);
        Assert.Equal(T1, entry.FirstSeen);
        Assert.Equal(T1, entry.LastSeen);
    }

    [Fact]
    public async Task Rescanning_the_same_games_creates_no_duplicates()
    {
        GameInstallation[] scan = [Steam("1", "A", "a"), Steam("2", "B", "b")];
        await _repository.MergeScanAsync(scan, SteamComplete, T1, Ct);

        var counts = await _repository.MergeScanAsync([Steam("1", "A", "a", build: "new"), Steam("2", "B", "b")], SteamComplete, T2, Ct);

        Assert.Equal(new LibraryMergeCountsDto(0, 2, 0), Dto(counts));
        var library = await _repository.GetAllAsync(Ct);
        Assert.Equal(2, library.Count);
        var a = library.Single(e => e.Installation.ExternalId == "1");
        Assert.Equal("new", a.Installation.BuildId);
        Assert.Equal(T1, a.FirstSeen);
        Assert.Equal(T2, a.LastSeen);
    }

    [Fact]
    public async Task The_same_folder_twice_in_one_scan_is_saved_once()
    {
        var counts = await _repository.MergeScanAsync([Steam("1", "A", "a"), Steam("1", "A", "a")], SteamComplete, T1, Ct);

        Assert.Equal(1, counts.Added);
        Assert.Single(await _repository.GetAllAsync(Ct));
    }

    [Fact]
    public async Task Games_not_found_again_are_marked_missing_not_deleted_and_come_back()
    {
        await _repository.MergeScanAsync([Steam("1", "A", "a"), Steam("2", "B", "b")], SteamComplete, T1, Ct);

        var counts = await _repository.MergeScanAsync([Steam("1", "A", "a")], SteamComplete, T2, Ct);
        Assert.Equal(1, counts.MarkedMissing);
        Assert.True((await _repository.GetAllAsync(Ct)).Single(e => e.Installation.ExternalId == "2").IsMissing);

        await _repository.MergeScanAsync([Steam("1", "A", "a"), Steam("2", "B", "b")], SteamComplete, T2, Ct);
        Assert.All(await _repository.GetAllAsync(Ct), e => Assert.False(e.IsMissing));
    }

    [Fact]
    public async Task Manual_entries_are_not_marked_missing_by_a_steam_scan()
    {
        await _repository.TryAddAsync(Manual("Minecraft", "minecraft"), T1, Ct);

        var counts = await _repository.MergeScanAsync([], SteamComplete, T2, Ct);

        Assert.Equal(0, counts.MarkedMissing);
        Assert.False(Assert.Single(await _repository.GetAllAsync(Ct)).IsMissing);
    }

    [Fact]
    public async Task A_manual_entry_later_found_by_steam_becomes_one_steam_entry()
    {
        var manual = new GameInstallation(GameSource.Manual, "m", "My Skyrim", _db.Combine("Steam", "skyrim"));
        await _repository.TryAddAsync(manual, T1, Ct);

        await _repository.MergeScanAsync([Steam("489830", "Skyrim SE", "skyrim")], SteamComplete, T2, Ct);

        var entry = Assert.Single(await _repository.GetAllAsync(Ct));
        Assert.Equal(GameSource.Steam, entry.Installation.Source);
        Assert.Equal("489830", entry.Installation.ExternalId);
    }

    [Fact]
    public async Task Adding_a_folder_that_is_already_saved_is_refused()
    {
        await _repository.TryAddAsync(Manual("Game", "game"), T1, Ct);

        Assert.Null(await _repository.TryAddAsync(Manual("Game again", "game"), T2, Ct));
        Assert.Single(await _repository.GetAllAsync(Ct));
    }

    [Fact]
    public async Task Concurrent_adds_of_one_folder_save_it_once()
    {
        var adds = Enumerable.Range(0, 8)
            .Select(i => Task.Run(() => _repository.TryAddAsync(Manual($"Game {i}", "game"), T1, Ct), Ct))
            .ToArray();

        var results = await Task.WhenAll(adds);

        Assert.Single(results, r => r is not null);
        Assert.Single(await _repository.GetAllAsync(Ct));
    }

    [Fact]
    public async Task Games_in_a_library_that_was_not_read_completely_are_not_marked_missing()
    {
        await _repository.MergeScanAsync([Steam("1", "A", "a")], SteamComplete, T1, Ct);

        var counts = await _repository.MergeScanAsync([], new HashSet<string>(), T2, Ct);

        Assert.Equal(0, counts.MarkedMissing);
        Assert.False(Assert.Single(await _repository.GetAllAsync(Ct)).IsMissing);
    }

    [Fact]
    public async Task Remove_deletes_only_the_library_entry()
    {
        var folder = _db.CreateDirectory("installed");
        var entry = await _repository.TryAddAsync(new GameInstallation(GameSource.Manual, "m", "Game", folder), T1, Ct);

        Assert.True(await _repository.RemoveAsync(entry!.Id, Ct));
        Assert.False(await _repository.RemoveAsync(entry.Id, Ct));
        Assert.Empty(await _repository.GetAllAsync(Ct));
        Assert.True(Directory.Exists(folder));
    }

    [Fact]
    public async Task A_removed_steam_game_stays_removed_after_rescans()
    {
        await _repository.MergeScanAsync([Steam("1", "A", "a"), Steam("2", "B", "b")], SteamComplete, T1, Ct);
        var removed = (await _repository.GetAllAsync(Ct)).Single(e => e.Installation.ExternalId == "2");

        Assert.True(await _repository.RemoveAsync(removed.Id, Ct));
        Assert.False(await _repository.RemoveAsync(removed.Id, Ct));
        var counts = await _repository.MergeScanAsync([Steam("1", "A", "a"), Steam("2", "B", "b", build: "9")], SteamComplete, T2, Ct);

        Assert.Equal(new LibraryMergeCountsDto(0, 1, 0), Dto(counts));
        Assert.Equal("1", Assert.Single(await _repository.GetAllAsync(Ct)).Installation.ExternalId);
        Assert.Null(await _repository.FindByInstallationKeyAsync(removed.Installation.InstallationKey, Ct));
    }

    [Fact]
    public async Task Adding_a_removed_steam_folder_again_shows_it_again()
    {
        await _repository.MergeScanAsync([Steam("1", "A", "a")], SteamComplete, T1, Ct);
        var entry = Assert.Single(await _repository.GetAllAsync(Ct));
        await _repository.RemoveAsync(entry.Id, Ct);

        var restored = await _repository.TryAddAsync(Manual("A", Path.Combine("Steam", "a")), T2, Ct);

        Assert.Equal(entry.Id, restored!.Id);
        Assert.Equal(GameSource.Steam, Assert.Single(await _repository.GetAllAsync(Ct)).Installation.Source);
    }

    [Fact]
    public async Task FindByInstallationKey_matches_regardless_of_case()
    {
        var game = Steam("1", "A", "Game");
        await _repository.MergeScanAsync([game], SteamComplete, T1, Ct);

        var found = await _repository.FindByInstallationKeyAsync(InstallationPath.ToKey(_db.Combine("Steam", "GAME")), Ct);

        Assert.NotNull(found);
    }

    private sealed record LibraryMergeCountsDto(int Added, int Updated, int Missing);

    private static LibraryMergeCountsDto Dto(ConfigMind.Application.Games.LibraryMergeCounts c) => new(c.Added, c.Updated, c.MarkedMissing);

    public void Dispose() => _db.Dispose();
}
