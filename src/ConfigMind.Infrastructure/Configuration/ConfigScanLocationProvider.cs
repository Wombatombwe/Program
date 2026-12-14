using ConfigMind.Application.Configuration;
using ConfigMind.Domain.Configuration;
using ConfigMind.Domain.Games;

namespace ConfigMind.Infrastructure.Configuration;

/// <summary>Per-user folders where games keep settings. Missing ones are null.</summary>
public sealed record UserFolders(
    string? Documents,
    string? SavedGames,
    string? LocalAppData,
    string? LocalLowAppData,
    string? RoamingAppData)
{
    public static UserFolders ForCurrentUser()
    {
        static string? Special(Environment.SpecialFolder folder)
        {
            var path = Environment.GetFolderPath(folder, Environment.SpecialFolderOption.DoNotVerify);
            return string.IsNullOrWhiteSpace(path) ? null : path;
        }

        var profile = Special(Environment.SpecialFolder.UserProfile);
        var windows = OperatingSystem.IsWindows();
        return new UserFolders(
            Special(Environment.SpecialFolder.MyDocuments),
            windows && profile is not null ? Path.Combine(profile, "Saved Games") : null,
            Special(Environment.SpecialFolder.LocalApplicationData),
            windows && profile is not null ? Path.Combine(profile, "AppData", "LocalLow") : null,
            Special(Environment.SpecialFolder.ApplicationData));
    }
}

/// <summary>
/// Plans where to look for a game's settings: its install folder, plus folders under Documents,
/// Saved Games and AppData whose names match the game (one or two levels down). Never a whole profile folder.
/// </summary>
public sealed class ConfigScanLocationProvider(UserFolders folders) : IConfigScanLocationProvider
{
    public const int GameDirectoryDepth = 6;
    public const int UserFolderDepth = 5;

    private static readonly EnumerationOptions Directories = new()
    {
        RecurseSubdirectories = false,
        IgnoreInaccessible = true,
        AttributesToSkip = FileAttributes.ReparsePoint,
    };

    public IReadOnlyList<ScanLocation> GetLocations(GameInstallation game)
    {
        ArgumentNullException.ThrowIfNull(game);

        var locations = new List<ScanLocation>();
        if (Directory.Exists(game.InstallPath))
        {
            locations.Add(new ScanLocation(game.InstallPath, ScanLocationKind.GameDirectory, GameDirectoryDepth, "Папка установки игры"));
        }

        var tokens = FolderNameMatcher.TokensFor(game);
        if (tokens.Count == 0)
        {
            return locations;
        }

        AddMatches(locations, folders.Documents, ScanLocationKind.Documents, "Документы", tokens);
        if (folders.Documents is not null)
        {
            AddMatches(locations, Path.Combine(folders.Documents, "My Games"), ScanLocationKind.Documents, "Документы\\My Games", tokens);
        }

        AddMatches(locations, folders.SavedGames, ScanLocationKind.SavedGames, "Saved Games", tokens);
        AddMatches(locations, folders.LocalAppData, ScanLocationKind.LocalAppData, "AppData\\Local", tokens);
        AddMatches(locations, folders.LocalLowAppData, ScanLocationKind.LocalLowAppData, "AppData\\LocalLow", tokens);
        AddMatches(locations, folders.RoamingAppData, ScanLocationKind.RoamingAppData, "AppData\\Roaming", tokens);

        // Documents\My Games\<Game> is reached both from Documents (two levels) and from My Games (one level).
        return [.. locations.DistinctBy(l => InstallationPath.ToKey(l.Root), StringComparer.Ordinal)];
    }

    private static void AddMatches(List<ScanLocation> locations, string? baseFolder, ScanLocationKind kind, string label, IReadOnlyList<string> tokens)
    {
        if (baseFolder is null || !Path.IsPathFullyQualified(baseFolder) || !Directory.Exists(baseFolder))
        {
            return;
        }

        foreach (var level1 in SafeDirectories(baseFolder))
        {
            var name = Path.GetFileName(level1);
            if (FolderNameMatcher.Matches(name, tokens))
            {
                locations.Add(new ScanLocation(level1, kind, UserFolderDepth, $"{label}\\{name}: имя папки совпадает с игрой"));
                continue;
            }

            // Publisher\Game layout, e.g. AppData\Local\CD Projekt Red\Cyberpunk 2077.
            foreach (var level2 in SafeDirectories(level1))
            {
                var childName = Path.GetFileName(level2);
                if (FolderNameMatcher.Matches(childName, tokens))
                {
                    locations.Add(new ScanLocation(level2, kind, UserFolderDepth, $"{label}\\{name}\\{childName}: имя папки совпадает с игрой"));
                }
            }
        }
    }

    private static IEnumerable<string> SafeDirectories(string folder)
    {
        try
        {
            return [.. Directory.EnumerateDirectories(folder, "*", Directories)];
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or IOException or System.Security.SecurityException)
        {
            return [];
        }
    }
}
