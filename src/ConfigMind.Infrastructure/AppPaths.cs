namespace ConfigMind.Infrastructure;

/// <summary>
/// Locations where ConfigMind keeps its own data. ConfigMind never stores its data next to game files.
/// </summary>
public sealed class AppPaths
{
    public const string ApplicationFolderName = "ConfigMind";

    public AppPaths(string dataDirectory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(dataDirectory);
        if (!Path.IsPathFullyQualified(dataDirectory))
        {
            throw new ArgumentException("The data directory must be an absolute path.", nameof(dataDirectory));
        }

        DataDirectory = Path.GetFullPath(dataDirectory);
        LogDirectory = Path.Combine(DataDirectory, "logs");
        DatabasePath = Path.Combine(DataDirectory, "configmind.db");
        DatabaseBackupDirectory = Path.Combine(DataDirectory, "backups", "database");
    }

    public string DataDirectory { get; }

    public string LogDirectory { get; }

    /// <summary>SQLite database with ConfigMind's own metadata (library, later profiles and history).</summary>
    public string DatabasePath { get; }

    /// <summary>Copies of the database taken before each schema migration.</summary>
    public string DatabaseBackupDirectory { get; }

    /// <summary>
    /// %LOCALAPPDATA%\ConfigMind on Windows; the equivalent per-user folder elsewhere (used by tests and CI).
    /// </summary>
    public static AppPaths ForCurrentUser()
    {
        var localAppData = Environment.GetFolderPath(
            Environment.SpecialFolder.LocalApplicationData,
            Environment.SpecialFolderOption.DoNotVerify);

        if (string.IsNullOrWhiteSpace(localAppData))
        {
            throw new InvalidOperationException("The per-user local application data folder is not available.");
        }

        return new AppPaths(Path.Combine(localAppData, ApplicationFolderName));
    }
}
