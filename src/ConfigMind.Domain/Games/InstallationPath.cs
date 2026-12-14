namespace ConfigMind.Domain.Games;

/// <summary>Path rules for comparing game installation folders.</summary>
public static class InstallationPath
{
    /// <summary>Full path without trailing separators (except for a drive or file-system root).</summary>
    public static string Normalize(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);

        var full = Path.GetFullPath(path);
        var root = Path.GetPathRoot(full) ?? string.Empty;
        return full.Length > root.Length ? Path.TrimEndingDirectorySeparator(full) : full;
    }

    /// <summary>
    /// Comparison key. Windows paths are case-insensitive, and ConfigMind targets Windows,
    /// so the key ignores case and separator style.
    /// </summary>
    public static string ToKey(string path) =>
        Normalize(path).Replace('\\', '/').ToUpperInvariant();
}
