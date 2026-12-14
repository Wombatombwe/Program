namespace ConfigMind.Infrastructure.Steam;

/// <summary>Finds Steam installation folders on this machine.</summary>
public interface ISteamRootLocator
{
    /// <summary>Existing folders that contain a <c>steamapps</c> folder, without duplicates.</summary>
    IReadOnlyList<string> FindSteamRoots();
}
