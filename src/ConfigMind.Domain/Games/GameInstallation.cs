namespace ConfigMind.Domain.Games;

/// <summary>
/// One installed copy of a game. A game can have several installations (different libraries or versions).
/// </summary>
public sealed record GameInstallation
{
    public GameInstallation(
        GameSource source,
        string externalId,
        string name,
        string installPath,
        bool isFullyInstalled = true,
        string? libraryPath = null,
        string? buildId = null,
        DateTimeOffset? lastUpdated = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(externalId);
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentException.ThrowIfNullOrWhiteSpace(installPath);
        if (!Path.IsPathFullyQualified(installPath))
        {
            throw new ArgumentException("The install path must be absolute.", nameof(installPath));
        }

        Source = source;
        ExternalId = externalId;
        Name = name.Trim();
        InstallPath = InstallationPath.Normalize(installPath);
        IsFullyInstalled = isFullyInstalled;
        LibraryPath = libraryPath is null ? null : InstallationPath.Normalize(libraryPath);
        BuildId = buildId;
        LastUpdated = lastUpdated;
    }

    public GameSource Source { get; }

    /// <summary>The id in the source system: the Steam app id, or a generated id for manual entries.</summary>
    public string ExternalId { get; }

    public string Name { get; }

    public string InstallPath { get; }

    public bool IsFullyInstalled { get; }

    public string? LibraryPath { get; }

    public string? BuildId { get; }

    public DateTimeOffset? LastUpdated { get; }

    /// <summary>
    /// Identity used to merge duplicates: the same folder on disk is the same installation,
    /// whichever source reported it.
    /// </summary>
    public string InstallationKey => InstallationPath.ToKey(InstallPath);
}
