using ConfigMind.Domain.Games;

namespace ConfigMind.Application.Games;

public sealed class GameLibraryService(
    IGameDiscoveryService discovery,
    IGameRepository repository,
    TimeProvider timeProvider) : IGameLibraryService
{
    public Task<IReadOnlyList<GameLibraryEntry>> GetLibraryAsync(CancellationToken cancellationToken) =>
        repository.GetAllAsync(cancellationToken);

    public async Task<LibraryScanResult> RescanAsync(CancellationToken cancellationToken)
    {
        var discovered = await discovery.DiscoverAsync(cancellationToken).ConfigureAwait(false);

        // Only Steam entries can go missing for now. If the Steam provider itself failed,
        // do not mark everything as missing because of it.
        var steamFailed = discovered.Issues.Any(i => i.Severity == DiscoveryIssueSeverity.Error && i.Provider == "Steam");
        var steamGames = discovered.Games.Where(g => g.Source == GameSource.Steam).ToArray();

        cancellationToken.ThrowIfCancellationRequested();
        var counts = steamFailed
            ? new LibraryMergeCounts(0, 0, 0)
            : await repository.MergeScanAsync(steamGames, GameSource.Steam, timeProvider.GetUtcNow(), cancellationToken).ConfigureAwait(false);

        var library = await repository.GetAllAsync(cancellationToken).ConfigureAwait(false);
        return new LibraryScanResult(library, discovered.Issues, counts);
    }

    public async Task<ManualAddResult> AddManualAsync(string installPath, string? name, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(installPath) || !Path.IsPathFullyQualified(installPath))
        {
            return new ManualAddResult(ManualAddStatus.InvalidPath);
        }

        string normalized;
        try
        {
            normalized = InstallationPath.Normalize(installPath);
        }
        catch (Exception ex) when (ex is ArgumentException or PathTooLongException or NotSupportedException)
        {
            return new ManualAddResult(ManualAddStatus.InvalidPath);
        }

        if (!Directory.Exists(normalized))
        {
            return new ManualAddResult(ManualAddStatus.FolderNotFound);
        }

        var key = InstallationPath.ToKey(normalized);
        var existing = await repository.FindByInstallationKeyAsync(key, cancellationToken).ConfigureAwait(false);
        if (existing is not null)
        {
            return new ManualAddResult(ManualAddStatus.AlreadyInLibrary, existing);
        }

        var displayName = string.IsNullOrWhiteSpace(name) ? Path.GetFileName(normalized) : name.Trim();
        if (string.IsNullOrWhiteSpace(displayName))
        {
            displayName = normalized;
        }

        var installation = new GameInstallation(GameSource.Manual, Guid.NewGuid().ToString("N"), displayName, normalized);
        var entry = await repository.AddAsync(installation, timeProvider.GetUtcNow(), cancellationToken).ConfigureAwait(false);
        return new ManualAddResult(ManualAddStatus.Added, entry);
    }

    public Task<bool> RemoveAsync(long id, CancellationToken cancellationToken) =>
        repository.RemoveAsync(id, cancellationToken);
}
