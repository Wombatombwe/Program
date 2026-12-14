namespace ConfigMind.Domain.Games;

/// <summary>
/// A game installation saved in ConfigMind's library.
/// Removing an entry from the library never deletes game files.
/// </summary>
public sealed record GameLibraryEntry(
    long Id,
    GameInstallation Installation,
    bool IsMissing,
    DateTimeOffset FirstSeen,
    DateTimeOffset LastSeen);
