using ConfigMind.Infrastructure.Steam.KeyValues;

namespace ConfigMind.Infrastructure.Steam;

/// <summary>Reads library paths from <c>steamapps/libraryfolders.vdf</c> (current and legacy formats).</summary>
public static class SteamLibraryFolders
{
    public const long MaxFileBytes = 1024 * 1024;

    public static IReadOnlyList<string> Parse(KeyValueNode root)
    {
        ArgumentNullException.ThrowIfNull(root);

        if (!string.Equals(root.Key, "libraryfolders", StringComparison.OrdinalIgnoreCase) || !root.IsBlock)
        {
            throw new FormatException($"Expected a \"libraryfolders\" block, found \"{root.Key}\".");
        }

        var paths = new List<string>();
        foreach (var child in root.Children)
        {
            // Libraries have numeric keys; other keys (TimeNextStatsReport, ContentStatsID) are metadata.
            if (!uint.TryParse(child.Key, out _))
            {
                continue;
            }

            var path = child.IsBlock ? child.GetString("path") : child.Value;
            if (!string.IsNullOrWhiteSpace(path))
            {
                paths.Add(path);
            }
        }

        return paths;
    }
}
