using ConfigMind.Domain.Configuration;

namespace ConfigMind.Application.Configuration;

/// <summary>A file seen while walking a scan location. Only metadata; contents are read separately.</summary>
public sealed record ScannedFile(string Path, long SizeBytes, DateTimeOffset LastModified, ScanLocation Location)
{
    public string FileName => System.IO.Path.GetFileName(Path);

    public string Extension => System.IO.Path.GetExtension(Path).ToLowerInvariant();

    public string ParentFolderName => System.IO.Path.GetFileName(System.IO.Path.GetDirectoryName(Path)) ?? string.Empty;
}

/// <summary>Hard limits for one discovery run.</summary>
public sealed record FileTreeScanLimits
{
    public int MaxEntriesVisited { get; init; } = 50_000;

    public long MaxFileSizeBytes { get; init; } = 4 * 1024 * 1024;

    public int MaxCandidates { get; init; } = 2_000;

    public int SniffBytes { get; init; } = 4 * 1024;

    /// <summary>Every limit must be positive: a zero limit would silently return partial results.</summary>
    public void Validate()
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(MaxEntriesVisited);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(MaxFileSizeBytes);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(MaxCandidates);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(SniffBytes);
    }
}

/// <summary>Counters for one discovery run. Thread-confined: written by the scanning thread only.</summary>
public sealed class FileTreeScanStatistics
{
    public int DirectoriesVisited { get; set; }

    public int EntriesVisited { get; set; }

    public int InaccessibleDirectories { get; set; }

    /// <summary>Folders whose listing failed part-way: the entries after the failure were not seen.</summary>
    public int PartiallyReadDirectories { get; set; }

    public int ReparsePointsSkipped { get; set; }

    public int ExcludedDirectories { get; set; }

    public int LargeFilesSkipped { get; set; }

    public int UnreadableFiles { get; set; }

    /// <summary>Set when a limit stopped the scan early, with a human-readable explanation.</summary>
    public string? LimitReached { get; set; }
}

/// <summary>
/// Folders already walked in one discovery run, with how many levels below each were still allowed,
/// so overlapping locations ("Documents" and "Documents\My Games\Game") do not walk the same folders twice.
/// </summary>
public sealed class ScanVisitLog
{
    private readonly Dictionary<string, int> _remainingDepth = new(StringComparer.Ordinal);

    /// <summary>False when the folder was already walked with at least as many levels left below it.</summary>
    public bool TryVisit(string directoryPath, int remainingDepth)
    {
        var key = Domain.Games.InstallationPath.ToKey(directoryPath);
        if (_remainingDepth.TryGetValue(key, out var earlier) && earlier >= remainingDepth)
        {
            return false;
        }

        _remainingDepth[key] = remainingDepth;
        return true;
    }
}

/// <summary>Walks one scan location within limits. Implemented in Infrastructure.</summary>
public interface IFileTreeScanner
{
    IEnumerable<ScannedFile> Enumerate(
        ScanLocation location,
        FileTreeScanLimits limits,
        FileTreeScanStatistics statistics,
        ScanVisitLog visited,
        CancellationToken cancellationToken);
}

/// <summary>Reads the first bytes of a file without locking or changing it.</summary>
public interface IFileHeadReader
{
    byte[] ReadHead(string path, int maxBytes);
}

/// <summary>Plans which folders to scan for a game.</summary>
public interface IConfigScanLocationProvider
{
    IReadOnlyList<ScanLocation> GetLocations(Domain.Games.GameInstallation game);
}
