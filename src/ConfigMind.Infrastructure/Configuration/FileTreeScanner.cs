using ConfigMind.Application.Configuration;
using ConfigMind.Domain.Configuration;

namespace ConfigMind.Infrastructure.Configuration;

/// <summary>
/// Breadth-first walk of one scan location. Never follows reparse points (symbolic links, junctions,
/// cloud placeholders) found inside the root, never leaves the root, honours depth, entry and size limits,
/// and skips folders it cannot read. Metadata only: file contents are not opened here.
/// The root itself may be a link or junction on purpose: games moved to another drive through a junction
/// and redirected Documents folders must still be scanned. Only the root is followed, nothing below it.
/// </summary>
public sealed class FileTreeScanner : IFileTreeScanner
{
    private static bool IsAccessError(Exception ex) =>
        ex is UnauthorizedAccessException or IOException or System.Security.SecurityException;

    /// <summary>Folder names that never hold settings and can be huge.</summary>
    internal static readonly HashSet<string> ExcludedDirectoryNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "cache", "caches", "shadercache", "shadercaches", "dxcache", "glcache", "gpucache", "webcache", "code cache",
        "crashdumps", "crashes", "crashreports", "logs", "log", "screenshots", "videos", "movies", "temp", "tmp",
        ".git", ".svn", "__pycache__", "node_modules", "_commonredist", "directx", "redist", "redistributables",
    };

    private static readonly EnumerationOptions OneLevel = new()
    {
        RecurseSubdirectories = false,
        // Access errors must surface so they are counted in the statistics, not swallowed.
        IgnoreInaccessible = false,
        AttributesToSkip = 0,
        ReturnSpecialDirectories = false,
    };

    public IEnumerable<ScannedFile> Enumerate(
        ScanLocation location,
        FileTreeScanLimits limits,
        FileTreeScanStatistics statistics,
        ScanVisitLog visited,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(location);
        ArgumentNullException.ThrowIfNull(limits);
        ArgumentNullException.ThrowIfNull(statistics);
        ArgumentNullException.ThrowIfNull(visited);

        var root = new DirectoryInfo(location.Root);
        if (!root.Exists)
        {
            yield break;
        }

        var rootPrefix = Path.EndsInDirectorySeparator(root.FullName) ? root.FullName : root.FullName + Path.DirectorySeparatorChar;
        var pending = new Queue<(DirectoryInfo Directory, int Depth)>();
        pending.Enqueue((root, 0));

        while (pending.Count > 0)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var (directory, depth) = pending.Dequeue();
            if (!visited.TryVisit(directory.FullName, location.MaxDepth - depth))
            {
                continue; // another location of this run already walked it at least as deep
            }

            statistics.DirectoriesVisited++;

            // Entries are streamed, not collected, so one huge folder cannot exhaust memory
            // before the entry limit applies.
            IEnumerator<FileSystemInfo> entries;
            try
            {
                entries = directory.EnumerateFileSystemInfos("*", OneLevel).GetEnumerator();
            }
            catch (Exception ex) when (IsAccessError(ex))
            {
                statistics.InaccessibleDirectories++;
                continue;
            }

            using var _ = entries;
            while (true)
            {
                cancellationToken.ThrowIfCancellationRequested();

                FileSystemInfo entry;
                try
                {
                    if (!entries.MoveNext())
                    {
                        break;
                    }

                    entry = entries.Current;
                }
                catch (Exception ex) when (IsAccessError(ex))
                {
                    // A .NET directory enumerator cannot continue after it throws, so the rest of this
                    // folder is lost. Count it apart from folders that could not be opened at all.
                    statistics.PartiallyReadDirectories++;
                    break;
                }

                if (statistics.EntriesVisited >= limits.MaxEntriesVisited)
                {
                    statistics.LimitReached = $"Просмотрено {limits.MaxEntriesVisited:N0} файлов и папок; поиск остановлен на этом пределе.";
                    yield break;
                }

                statistics.EntriesVisited++;

                // Defence in depth: entries must stay inside the root even if something above changes.
                if (!entry.FullName.StartsWith(rootPrefix, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                if (entry.Attributes.HasFlag(FileAttributes.ReparsePoint))
                {
                    statistics.ReparsePointsSkipped++;
                    continue;
                }

                if (entry is DirectoryInfo subdirectory)
                {
                    if (ExcludedDirectoryNames.Contains(subdirectory.Name))
                    {
                        statistics.ExcludedDirectories++;
                    }
                    else if (depth < location.MaxDepth)
                    {
                        pending.Enqueue((subdirectory, depth + 1));
                    }

                    continue;
                }

                if (entry is FileInfo file)
                {
                    long length;
                    DateTimeOffset modified;
                    try
                    {
                        length = file.Length;
                        modified = file.LastWriteTimeUtc;
                    }
                    catch (Exception ex) when (IsAccessError(ex))
                    {
                        statistics.UnreadableFiles++;
                        continue;
                    }

                    if (length > limits.MaxFileSizeBytes)
                    {
                        statistics.LargeFilesSkipped++;
                        continue;
                    }

                    yield return new ScannedFile(file.FullName, length, modified, location);
                }
            }
        }
    }
}
