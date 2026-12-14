using ConfigMind.Domain.Games;
using Microsoft.Extensions.Logging;

namespace ConfigMind.Application.Games;

public sealed partial class GameDiscoveryService(
    IEnumerable<IGameDiscoveryProvider> providers,
    ILogger<GameDiscoveryService> logger) : IGameDiscoveryService
{
    private readonly IGameDiscoveryProvider[] _providers = [.. providers];

    public async Task<GameDiscoveryResult> DiscoverAsync(CancellationToken cancellationToken)
    {
        var games = new Dictionary<string, GameInstallation>(StringComparer.Ordinal);
        var issues = new List<DiscoveryIssue>();
        var completeLocations = new List<string>();

        foreach (var provider in _providers)
        {
            cancellationToken.ThrowIfCancellationRequested();

            GameDiscoveryResult result;
            try
            {
                result = await provider.DiscoverAsync(cancellationToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                // One broken provider must not break discovery as a whole.
                LogProviderFailed(ex, provider.Name);
                issues.Add(new DiscoveryIssue(provider.Name, DiscoveryIssueSeverity.Error, $"Источник не отработал: {ex.Message}"));
                continue;
            }

            issues.AddRange(result.Issues);
            completeLocations.AddRange(result.CompletelyScannedLocations);
            foreach (var game in result.Games)
            {
                // First report wins; the same folder reported twice is one installation.
                games.TryAdd(game.InstallationKey, game);
            }
        }

        var ordered = games.Values
            .OrderBy(g => g.Name, StringComparer.CurrentCultureIgnoreCase)
            .ThenBy(g => g.InstallPath, StringComparer.OrdinalIgnoreCase)
            .ToArray();

        LogDiscoveryFinished(ordered.Length, issues.Count);
        return new GameDiscoveryResult(ordered, issues, completeLocations);
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "Game discovery provider {Provider} failed")]
    private partial void LogProviderFailed(Exception exception, string provider);

    [LoggerMessage(Level = LogLevel.Information, Message = "Game discovery finished: {GameCount} games, {IssueCount} issues")]
    private partial void LogDiscoveryFinished(int gameCount, int issueCount);
}
