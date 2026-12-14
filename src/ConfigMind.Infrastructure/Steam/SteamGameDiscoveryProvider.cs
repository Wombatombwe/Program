using ConfigMind.Application.Games;
using ConfigMind.Domain.Games;
using ConfigMind.Infrastructure.FileSystem;
using ConfigMind.Infrastructure.Steam.KeyValues;
using Microsoft.Extensions.Logging;

namespace ConfigMind.Infrastructure.Steam;

/// <summary>
/// Finds installed Steam games by reading Steam's library files. Never writes to Steam folders.
/// A broken library or manifest becomes a <see cref="DiscoveryIssue"/>; scanning continues.
/// </summary>
public sealed partial class SteamGameDiscoveryProvider(
    ISteamRootLocator rootLocator,
    ILogger<SteamGameDiscoveryProvider> logger) : IGameDiscoveryProvider
{
    public const string ProviderName = "Steam";

    /// <summary>Steam tools and runtimes that are not games.</summary>
    private static readonly HashSet<uint> NonGameAppIds =
    [
        228980,  // Steamworks Common Redistributables
        1070560, // Steam Linux Runtime 1.0 (scout)
        1391110, // Steam Linux Runtime 2.0 (soldier)
        1628350, // Steam Linux Runtime 3.0 (sniper)
    ];

    private static readonly EnumerationOptions ManifestEnumeration = new()
    {
        RecurseSubdirectories = false,
        IgnoreInaccessible = true,
        MatchCasing = MatchCasing.CaseInsensitive,
        AttributesToSkip = FileAttributes.Directory,
    };

    public string Name => ProviderName;

    public Task<GameDiscoveryResult> DiscoverAsync(CancellationToken cancellationToken) =>
        Task.Run(() => Discover(cancellationToken), cancellationToken);

    private GameDiscoveryResult Discover(CancellationToken cancellationToken)
    {
        var games = new List<GameInstallation>();
        var issues = new List<DiscoveryIssue>();
        var completeLibraries = new List<string>();

        var roots = rootLocator.FindSteamRoots();
        if (roots.Count == 0)
        {
            issues.Add(Warning("Steam не найден на этом компьютере."));
            return new GameDiscoveryResult(games, issues);
        }

        foreach (var library in FindLibraries(roots, issues))
        {
            cancellationToken.ThrowIfCancellationRequested();
            var issuesBefore = issues.Count;
            ScanLibrary(library, games, issues, cancellationToken);
            if (issues.Count == issuesBefore)
            {
                completeLibraries.Add(library);
            }
        }

        LogScanFinished(games.Count, issues.Count);
        return new GameDiscoveryResult(games, issues, completeLibraries);
    }

    private static List<string> FindLibraries(IReadOnlyList<string> roots, List<DiscoveryIssue> issues)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var libraries = new List<string>();

        void Add(string path)
        {
            if (!Path.IsPathFullyQualified(path))
            {
                issues.Add(Warning("Путь библиотеки Steam не является абсолютным и пропущен.", path));
                return;
            }

            var normalized = InstallationPath.Normalize(path);
            if (seen.Add(InstallationPath.ToKey(normalized)))
            {
                libraries.Add(normalized);
            }
        }

        foreach (var root in roots)
        {
            // The Steam folder itself is always a library.
            Add(root);

            var file = Path.Combine(root, "steamapps", "libraryfolders.vdf");
            if (!File.Exists(file))
            {
                continue;
            }

            try
            {
                var text = SafeFileReader.ReadText(file, SteamLibraryFolders.MaxFileBytes);
                foreach (var path in SteamLibraryFolders.Parse(KeyValueParser.Parse(text)))
                {
                    Add(path);
                }
            }
            catch (Exception ex) when (IsReadOrFormatError(ex))
            {
                issues.Add(Warning($"Не удалось прочитать список библиотек Steam: {ex.Message}", file));
            }
        }

        return libraries;
    }

    private void ScanLibrary(string library, List<GameInstallation> games, List<DiscoveryIssue> issues, CancellationToken cancellationToken)
    {
        var steamApps = Path.Combine(library, "steamapps");
        if (!Directory.Exists(steamApps))
        {
            issues.Add(Warning("Библиотека Steam недоступна (диск отключён или папка удалена).", library));
            return;
        }

        IEnumerable<string> manifests;
        try
        {
            manifests = Directory.EnumerateFiles(steamApps, "appmanifest_*.acf", ManifestEnumeration);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            issues.Add(Warning($"Нет доступа к библиотеке Steam: {ex.Message}", library));
            return;
        }

        foreach (var file in manifests)
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (!SteamAppManifest.TryGetAppIdFromFileName(Path.GetFileName(file), out var appIdFromName))
            {
                continue;
            }

            try
            {
                var text = SafeFileReader.ReadText(file, SteamAppManifest.MaxFileBytes);
                var manifest = SteamAppManifest.Parse(KeyValueParser.Parse(text), appIdFromName);
                if (NonGameAppIds.Contains(manifest.AppId) || manifest.Name.StartsWith("Proton", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                games.Add(new GameInstallation(
                    GameSource.Steam,
                    manifest.AppId.ToString(System.Globalization.CultureInfo.InvariantCulture),
                    manifest.Name,
                    Path.Combine(steamApps, "common", manifest.InstallDirectory),
                    manifest.IsFullyInstalled,
                    library,
                    manifest.BuildId,
                    manifest.LastUpdated));
            }
            catch (Exception ex) when (IsReadOrFormatError(ex))
            {
                LogManifestSkipped(file, ex.Message);
                issues.Add(Warning($"Манифест пропущен: {ex.Message}", file));
            }
        }
    }

    private static bool IsReadOrFormatError(Exception ex) =>
        ex is IOException or UnauthorizedAccessException or FormatException or ArgumentException;

    private static DiscoveryIssue Warning(string message, string? path = null) =>
        new(ProviderName, DiscoveryIssueSeverity.Warning, message, path);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Skipped Steam manifest {Path}: {Reason}")]
    private partial void LogManifestSkipped(string path, string reason);

    [LoggerMessage(Level = LogLevel.Information, Message = "Steam scan finished: {GameCount} games, {IssueCount} issues")]
    private partial void LogScanFinished(int gameCount, int issueCount);
}
