using ConfigMind.Domain.Configuration;

namespace ConfigMind.Application.Configuration;

public sealed record ConfigScanOptions
{
    /// <summary>Extra folders the user asked to include.</summary>
    public IReadOnlyList<string> AdditionalRoots { get; init; } = [];

    public FileTreeScanLimits Limits { get; init; } = new();
}

public sealed record ConfigScanProgress(string CurrentLocation, int EntriesVisited, int CandidatesFound);

public sealed record ConfigScanResult(
    IReadOnlyList<DiscoveredConfigFile> Files,
    IReadOnlyList<ScanLocation> Locations,
    FileTreeScanStatistics Statistics);

public interface IConfigurationDiscoveryService
{
    /// <summary>Lists the folders that would be scanned, without scanning them.</summary>
    IReadOnlyList<ScanLocation> PlanLocations(Domain.Games.GameInstallation game, ConfigScanOptions options);

    Task<ConfigScanResult> DiscoverAsync(
        Domain.Games.GameInstallation game,
        ConfigScanOptions options,
        IProgress<ConfigScanProgress>? progress,
        CancellationToken cancellationToken);
}
