using ConfigMind.Domain.Games;

namespace ConfigMind.Application.Games;

/// <summary>Stores the game library. Entries are unique by <see cref="GameInstallation.InstallationKey"/>.</summary>
public interface IGameRepository
{
    Task<IReadOnlyList<GameLibraryEntry>> GetAllAsync(CancellationToken cancellationToken);

    Task<GameLibraryEntry?> FindByInstallationKeyAsync(string installationKey, CancellationToken cancellationToken);

    /// <summary>
    /// Applies one scan in a single transaction: inserts new installations, updates known ones,
    /// and marks <paramref name="missingSource"/> entries that were not found as missing.
    /// </summary>
    Task<LibraryMergeCounts> MergeScanAsync(
        IReadOnlyList<GameInstallation> found,
        GameSource missingSource,
        DateTimeOffset scannedAt,
        CancellationToken cancellationToken);

    Task<GameLibraryEntry> AddAsync(GameInstallation installation, DateTimeOffset addedAt, CancellationToken cancellationToken);

    /// <summary>Removes the library entry only. Returns false when it did not exist.</summary>
    Task<bool> RemoveAsync(long id, CancellationToken cancellationToken);
}

public sealed record LibraryMergeCounts(int Added, int Updated, int MarkedMissing);
