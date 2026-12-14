namespace ConfigMind.Application.Games;

public interface IGameDiscoveryService
{
    /// <summary>Runs every discovery provider and merges their results without duplicates.</summary>
    Task<GameDiscoveryResult> DiscoverAsync(CancellationToken cancellationToken);
}
