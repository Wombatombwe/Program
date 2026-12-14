using ConfigMind.Domain.Games;

namespace ConfigMind.Application.Games;

public sealed record GameDiscoveryResult(IReadOnlyList<GameInstallation> Games, IReadOnlyList<DiscoveryIssue> Issues)
{
    public static GameDiscoveryResult Empty { get; } = new([], []);
}
