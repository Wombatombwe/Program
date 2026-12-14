using ConfigMind.Domain.Games;

namespace ConfigMind.Application.Games;

public interface IGameLibraryService
{
    Task<IReadOnlyList<GameLibraryEntry>> GetLibraryAsync(CancellationToken cancellationToken);

    /// <summary>Runs discovery and merges the result into the saved library without creating duplicates.</summary>
    Task<LibraryScanResult> RescanAsync(CancellationToken cancellationToken);

    Task<ManualAddResult> AddManualAsync(string installPath, string? name, CancellationToken cancellationToken);

    Task<bool> RemoveAsync(long id, CancellationToken cancellationToken);
}

public sealed record LibraryScanResult(
    IReadOnlyList<GameLibraryEntry> Library,
    IReadOnlyList<DiscoveryIssue> Issues,
    LibraryMergeCounts Counts);

public enum ManualAddStatus
{
    Added,
    AlreadyInLibrary,
    FolderNotFound,
    InvalidPath,
}

public sealed record ManualAddResult(ManualAddStatus Status, GameLibraryEntry? Entry = null);
