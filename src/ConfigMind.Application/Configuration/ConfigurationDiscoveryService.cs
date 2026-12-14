using ConfigMind.Domain.Configuration;
using ConfigMind.Domain.Games;
using Microsoft.Extensions.Logging;

namespace ConfigMind.Application.Configuration;

/// <summary>
/// Finds files that probably hold a game's settings: plans bounded locations, walks them,
/// sniffs each plausible file and scores it. Read-only.
/// </summary>
public sealed partial class ConfigurationDiscoveryService(
    IConfigScanLocationProvider locationProvider,
    IFileTreeScanner scanner,
    IFileHeadReader headReader,
    ILogger<ConfigurationDiscoveryService> logger) : IConfigurationDiscoveryService
{
    private const int ProgressEvery = 250;

    public IReadOnlyList<ScanLocation> PlanLocations(GameInstallation game, ConfigScanOptions options)
    {
        ArgumentNullException.ThrowIfNull(game);
        ArgumentNullException.ThrowIfNull(options);

        var planned = new List<ScanLocation>(locationProvider.GetLocations(game));
        foreach (var root in options.AdditionalRoots)
        {
            // A relative path would depend on the current directory: refuse it loudly instead of skipping it.
            if (!Path.IsPathFullyQualified(root))
            {
                throw new ArgumentException($"Дополнительная папка должна быть полным путём: «{root}».", nameof(options));
            }

            planned.Add(new ScanLocation(root, ScanLocationKind.Custom, 6, "Папка, добавленная вручную"));
        }

        // The same folder twice is scanned once (first reason wins).
        return planned
            .GroupBy(l => InstallationPath.ToKey(l.Root), StringComparer.Ordinal)
            .Select(g => g.First())
            .ToArray();
    }

    public Task<ConfigScanResult> DiscoverAsync(
        GameInstallation game,
        ConfigScanOptions options,
        IProgress<ConfigScanProgress>? progress,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(game);
        ArgumentNullException.ThrowIfNull(options);

        return Task.Run(() => Discover(game, options, progress, cancellationToken), cancellationToken);
    }

    private ConfigScanResult Discover(GameInstallation game, ConfigScanOptions options, IProgress<ConfigScanProgress>? progress, CancellationToken cancellationToken)
    {
        var locations = PlanLocations(game, options);
        var limits = options.Limits;
        var statistics = new FileTreeScanStatistics();
        var found = new Dictionary<string, DiscoveredConfigFile>(StringComparer.Ordinal);

        foreach (var location in locations)
        {
            foreach (var file in scanner.Enumerate(location, limits, statistics, cancellationToken))
            {
                cancellationToken.ThrowIfCancellationRequested();

                if (statistics.EntriesVisited % ProgressEvery == 0)
                {
                    progress?.Report(new ConfigScanProgress(location.Root, statistics.EntriesVisited, found.Count));
                }

                var key = InstallationPath.ToKey(file.Path);
                if (found.ContainsKey(key) || !ConfigFileClassifier.IsWorthReading(file))
                {
                    continue;
                }

                byte[] head;
                try
                {
                    head = headReader.ReadHead(file.Path, limits.SniffBytes);
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                    statistics.UnreadableFiles++;
                    continue;
                }

                if (ConfigFileClassifier.Classify(file, head) is { } candidate)
                {
                    found[key] = candidate;
                    if (found.Count >= limits.MaxCandidates)
                    {
                        statistics.LimitReached = $"Найдено {limits.MaxCandidates} кандидатов; поиск остановлен на этом пределе.";
                        break;
                    }
                }
            }

            if (statistics.LimitReached is not null)
            {
                break;
            }
        }

        var files = found.Values
            .OrderByDescending(f => f.Score)
            .ThenBy(f => f.Path, StringComparer.OrdinalIgnoreCase)
            .ToArray();

        progress?.Report(new ConfigScanProgress(string.Empty, statistics.EntriesVisited, files.Length));
        LogFinished(game.Name, files.Length, statistics.EntriesVisited, locations.Count);
        return new ConfigScanResult(files, locations, statistics);
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Config discovery for {Game}: {Count} candidates, {Visited} entries visited in {Locations} locations")]
    private partial void LogFinished(string game, int count, int visited, int locations);
}
