using System.Globalization;
using ConfigMind.Infrastructure.Steam.KeyValues;

namespace ConfigMind.Infrastructure.Steam;

/// <summary>The fields ConfigMind uses from <c>steamapps/appmanifest_&lt;appid&gt;.acf</c>.</summary>
public sealed record SteamAppManifest(
    uint AppId,
    string Name,
    string InstallDirectory,
    SteamAppStates StateFlags,
    string? BuildId,
    DateTimeOffset? LastUpdated)
{
    public const long MaxFileBytes = 256 * 1024;

    public bool IsFullyInstalled => StateFlags.HasFlag(SteamAppStates.FullyInstalled);

    /// <summary>Extracts the app id from a file name such as <c>appmanifest_489830.acf</c>.</summary>
    public static bool TryGetAppIdFromFileName(string fileName, out uint appId)
    {
        appId = 0;
        const string prefix = "appmanifest_";
        const string suffix = ".acf";
        if (!fileName.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)
            || !fileName.EndsWith(suffix, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        var digits = fileName[prefix.Length..^suffix.Length];
        return uint.TryParse(digits, NumberStyles.None, CultureInfo.InvariantCulture, out appId) && appId > 0;
    }

    public static SteamAppManifest Parse(KeyValueNode root, uint? expectedAppId = null)
    {
        ArgumentNullException.ThrowIfNull(root);

        if (!string.Equals(root.Key, "AppState", StringComparison.OrdinalIgnoreCase) || !root.IsBlock)
        {
            throw new FormatException($"Expected an \"AppState\" block, found \"{root.Key}\".");
        }

        var appIdText = root.GetString("appid");
        if (!uint.TryParse(appIdText, NumberStyles.None, CultureInfo.InvariantCulture, out var appId) || appId == 0)
        {
            throw new FormatException("The manifest has no valid \"appid\".");
        }

        if (expectedAppId is { } expected && expected != appId)
        {
            throw new FormatException($"The manifest describes app {appId}, but its file name says {expected}.");
        }

        var installDir = root.GetString("installdir");
        if (!IsSafeFolderName(installDir))
        {
            throw new FormatException("The manifest has a missing or unsafe \"installdir\".");
        }

        var name = root.GetString("name");
        if (string.IsNullOrWhiteSpace(name))
        {
            name = $"App {appId}";
        }

        var flags = uint.TryParse(root.GetString("StateFlags"), NumberStyles.None, CultureInfo.InvariantCulture, out var rawFlags)
            ? (SteamAppStates)rawFlags
            : SteamAppStates.None;

        DateTimeOffset? lastUpdated = long.TryParse(root.GetString("LastUpdated"), NumberStyles.None, CultureInfo.InvariantCulture, out var unix)
            && unix > 0 && unix < 253402300799
            ? DateTimeOffset.FromUnixTimeSeconds(unix)
            : null;

        var buildId = root.GetString("buildid");

        return new SteamAppManifest(appId, name.Trim(), installDir!, flags, string.IsNullOrWhiteSpace(buildId) ? null : buildId, lastUpdated);
    }

    /// <summary>
    /// installdir must be one folder name inside steamapps/common. Anything else could point the
    /// game path outside the library (path traversal) and is rejected.
    /// </summary>
    internal static bool IsSafeFolderName(string? value) =>
        !string.IsNullOrWhiteSpace(value)
        && value.Trim() == value
        && value is not "." and not ".."
        && value.IndexOfAny(['/', '\\', ':']) < 0
        && value.IndexOfAny(Path.GetInvalidFileNameChars()) < 0;
}

[Flags]
public enum SteamAppStates : uint
{
    None = 0,
    Uninstalled = 1,
    UpdateRequired = 2,
    FullyInstalled = 4,
    UpdateRunning = 1024,
}
