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

        // Games can only go missing from libraries that were read completely. A failed provider,
        // a disconnected drive or a broken manifest leaves the saved entries as they were.
        var completeLibraries = discovered.CompletelyScannedLocations
            .Select(InstallationPath.ToKey)
            .ToHashSet(StringComparer.Ordinal);

        cancellationToken.ThrowIfCancellationRequested();
        var counts = await repository
            .MergeScanAsync(discovered.Games, completeLibraries, timeProvider.GetUtcNow(), cancellationToken)
            .ConfigureAwait(false);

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
        var entry = await repository.TryAddAsync(installation, timeProvider.GetUtcNow(), cancellationToken).ConfigureAwait(false);
        if (entry is null)
        {
            // Another add or a scan saved the same folder between the check above and this insert.
            existing = await repository.FindByInstallationKeyAsync(key, cancellationToken).ConfigureAwait(false);
            return new ManualAddResult(ManualAddStatus.AlreadyInLibrary, existing);
        }

        return new ManualAddResult(ManualAddStatus.Added, entry);
    }

    public Task<bool> RemoveAsync(long id, CancellationToken cancellationToken) =>
        repository.RemoveAsync(id, cancellationToken);
}
