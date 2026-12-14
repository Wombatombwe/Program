namespace ConfigMind.Application.Games;

/// <summary>
/// Finds games installed by one launcher (Steam now; Epic, GOG and others later).
/// Providers only read files. They must never change launcher files.
/// </summary>
public interface IGameDiscoveryProvider
{
    string Name { get; }

    Task<GameDiscoveryResult> DiscoverAsync(CancellationToken cancellationToken);
}
