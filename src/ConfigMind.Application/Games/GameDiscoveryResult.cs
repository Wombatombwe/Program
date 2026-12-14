using ConfigMind.Domain.Games;

namespace ConfigMind.Application.Games;

/// <param name="Games">Installations found.</param>
/// <param name="Issues">Problems met on the way.</param>
/// <param name="CompletelyScannedLocations">
/// Library folders that were read without any problem. Only games from these folders may be marked missing
/// when they are not found again: a disconnected drive or a broken manifest must not make games look gone.
/// </param>
public sealed record GameDiscoveryResult(
    IReadOnlyList<GameInstallation> Games,
    IReadOnlyList<DiscoveryIssue> Issues,
    IReadOnlyList<string>? CompletelyScannedLocations = null)
{
    public static GameDiscoveryResult Empty { get; } = new([], []);

    public IReadOnlyList<string> CompletelyScannedLocations { get; init; } = CompletelyScannedLocations ?? [];
}
