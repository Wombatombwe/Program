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

        // The same folder twice is scanned once, as deep as the deepest request (first reason wins on ties).
        var distinct = planned
            .GroupBy(l => InstallationPath.ToKey(l.Root), StringComparer.Ordinal)
            .Select(g => g.MaxBy(l => l.MaxDepth)!)
            .ToArray();

        // A folder already covered, to its full depth, by another planned folder is not listed twice.
        // Partial overlaps are handled during the walk by ScanVisitLog.
        return distinct.Where(inner => !distinct.Any(outer => !ReferenceEquals(outer, inner) && Covers(outer, inner))).ToArray();
    }

    /// <summary>True when walking <paramref name="outer"/> already visits everything <paramref name="inner"/> would.</summary>
    internal static bool Covers(ScanLocation outer, ScanLocation inner)
    {
        var outerKey = InstallationPath.ToKey(outer.Root).TrimEnd('/') + "/";
        var innerKey = InstallationPath.ToKey(inner.Root).TrimEnd('/') + "/";
        if (!innerKey.StartsWith(outerKey, StringComparison.Ordinal) || innerKey.Length == outerKey.Length)
        {
            return false;
        }

        var levelsBelow = innerKey[outerKey.Length..].Count(c => c == '/');
        return levelsBelow + inner.MaxDepth <= outer.MaxDepth;
    }

    public Task<ConfigScanResult> DiscoverAsync(
        GameInstallation game,
        ConfigScanOptions options,
        IProgress<ConfigScanProgress>? progress,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(game);
        ArgumentNullException.ThrowIfNull(options);
        options.Limits.Validate();

        return Task.Run(() => Discover(game, options, progress, cancellationToken), cancellationToken);
    }

    private ConfigScanResult Discover(GameInstallation game, ConfigScanOptions options, IProgress<ConfigScanProgress>? progress, CancellationToken cancellationToken)
    {
        var locations = PlanLocations(game, options);
        var limits = options.Limits;
        var statistics = new FileTreeScanStatistics();
        var found = new Dictionary<string, DiscoveredConfigFile>(StringComparer.Ordinal);
        var lastReported = 0;
        var visited = new ScanVisitLog();

        foreach (var location in locations)
        {
            foreach (var file in scanner.Enumerate(location, limits, statistics, visited, cancellationToken))
            {
                cancellationToken.ThrowIfCancellationRequested();

                // Files are yielded far apart in folders full of subfolders: report whenever
                // enough entries have passed, not on exact multiples.
                if (statistics.EntriesVisited - lastReported >= ProgressEvery)
                {
                    lastReported = statistics.EntriesVisited;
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
