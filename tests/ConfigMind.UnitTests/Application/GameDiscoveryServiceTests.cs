using ConfigMind.Application.Games;
using ConfigMind.Domain.Games;
using Microsoft.Extensions.Logging.Abstractions;

namespace ConfigMind.UnitTests.Application;

public sealed class GameDiscoveryServiceTests
{
    private static readonly string Root = Path.Combine(Path.GetTempPath(), "ConfigMindTests", "games");

    private sealed class StubProvider(string name, Func<CancellationToken, Task<GameDiscoveryResult>> discover) : IGameDiscoveryProvider
    {
        public string Name => name;

        public Task<GameDiscoveryResult> DiscoverAsync(CancellationToken cancellationToken) => discover(cancellationToken);
    }

    private static StubProvider Returning(string name, params GameInstallation[] games) =>
        new(name, _ => Task.FromResult(new GameDiscoveryResult(games, [new DiscoveryIssue(name, DiscoveryIssueSeverity.Warning, $"{name} note")])));

    private static GameInstallation Game(string id, string name, string folder, GameSource source = GameSource.Steam) =>
        new(source, id, name, Path.Combine(Root, folder));

    private static GameDiscoveryService CreateService(params IGameDiscoveryProvider[] providers) =>
        new(providers, NullLogger<GameDiscoveryService>.Instance);

    [Fact]
    public async Task Merges_results_from_all_providers_sorted_by_name()
    {
        var service = CreateService(
            Returning("A", Game("2", "Witcher", "w"), Game("1", "Cyberpunk", "c")),
            Returning("B", Game("x", "Minecraft", "m", GameSource.Manual)));

        var result = await service.DiscoverAsync(TestContext.Current.CancellationToken);

        Assert.Equal(["Cyberpunk", "Minecraft", "Witcher"], result.Games.Select(g => g.Name));
        Assert.Equal(["A note", "B note"], result.Issues.Select(i => i.Message));
    }

    [Fact]
    public async Task The_same_folder_reported_twice_is_one_installation()
    {
        var steam = Game("489830", "Skyrim SE", "skyrim");
        var duplicate = new GameInstallation(GameSource.Manual, "m1", "Skyrim (manual)", Path.Combine(Root, "SKYRIM") + Path.DirectorySeparatorChar);
        var service = CreateService(Returning("Steam", steam), Returning("Manual", duplicate));

        var result = await service.DiscoverAsync(TestContext.Current.CancellationToken);

        Assert.Same(steam, Assert.Single(result.Games));
    }

    [Fact]
    public async Task A_failing_provider_is_reported_and_others_still_run()
    {
        var service = CreateService(
            new StubProvider("Broken", _ => throw new InvalidOperationException("kaput")),
            Returning("Steam", Game("1", "Game", "g")));

        var result = await service.DiscoverAsync(TestContext.Current.CancellationToken);

        Assert.Single(result.Games);
        var error = Assert.Single(result.Issues, i => i.Severity == DiscoveryIssueSeverity.Error);
        Assert.Equal("Broken", error.Provider);
        Assert.Contains("kaput", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Cancellation_is_not_swallowed()
    {
        using var cts = new CancellationTokenSource();
        var service = CreateService(new StubProvider("Slow", async ct =>
        {
            await cts.CancelAsync();
            ct.ThrowIfCancellationRequested();
            return GameDiscoveryResult.Empty;
        }));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => service.DiscoverAsync(cts.Token));
    }
}
