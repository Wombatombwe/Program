using ConfigMind.Domain.Games;

namespace ConfigMind.Application.Games;

/// <summary>Stores the game library. Entries are unique by <see cref="GameInstallation.InstallationKey"/>.</summary>
public interface IGameRepository
{
    Task<IReadOnlyList<GameLibraryEntry>> GetAllAsync(CancellationToken cancellationToken);

    Task<GameLibraryEntry?> FindByInstallationKeyAsync(string installationKey, CancellationToken cancellationToken);

    /// <summary>
    /// Applies one scan in a single transaction: inserts new installations, updates known ones,
    /// and marks entries as missing when they were not found again, but only if their library folder
    /// is in <paramref name="completelyScannedLibraryKeys"/> (installation keys of fully read libraries).
    /// </summary>
    Task<LibraryMergeCounts> MergeScanAsync(
        IReadOnlyList<GameInstallation> found,
        IReadOnlySet<string> completelyScannedLibraryKeys,
        DateTimeOffset scannedAt,
        CancellationToken cancellationToken);

    /// <summary>Adds an installation. Returns null when its folder is already in the library.</summary>
    Task<GameLibraryEntry?> TryAddAsync(GameInstallation installation, DateTimeOffset addedAt, CancellationToken cancellationToken);

    /// <summary>
    /// Removes an entry from the library view: manual entries are deleted, launcher entries are hidden so a
    /// rescan does not bring them back (adding the folder manually shows it again). Game files are never touched.
    /// Returns false when there was nothing to remove.
    /// </summary>
    Task<bool> RemoveAsync(long id, CancellationToken cancellationToken);
}

public sealed record LibraryMergeCounts(int Added, int Updated, int MarkedMissing);
