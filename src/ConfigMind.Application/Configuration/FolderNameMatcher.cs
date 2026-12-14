using System.Text;
using ConfigMind.Domain.Games;

namespace ConfigMind.Application.Configuration;

/// <summary>
/// Decides whether a folder under Documents or AppData belongs to a game, by comparing names
/// without punctuation, spaces or case. See docs/Research/Config-Locations.md.
/// </summary>
public static class FolderNameMatcher
{
    public const int MinimumLength = 5;

    /// <summary>Folder names that appear everywhere and say nothing about a specific game.</summary>
    private static readonly HashSet<string> GenericNames = new(StringComparer.Ordinal)
    {
        "edition", "editions", "games", "saved", "saves", "config", "configs", "settings", "launcher",
        "common", "steam", "microsoft", "windows", "program", "programs", "packages", "temp", "cache",
        "special", "definitive", "remastered", "enhanced", "deluxe", "ultimate", "complete", "anniversary",
    };

    public static string Normalize(string name)
    {
        ArgumentNullException.ThrowIfNull(name);

        var builder = new StringBuilder(name.Length);
        foreach (var c in name)
        {
            if (char.IsLetterOrDigit(c))
            {
                builder.Append(char.ToLowerInvariant(c));
            }
        }

        return builder.ToString();
    }

    /// <summary>Normalised names to look for: the game's display name and its install folder name.</summary>
    public static IReadOnlyList<string> TokensFor(GameInstallation game)
    {
        ArgumentNullException.ThrowIfNull(game);

        return new[] { game.Name, Path.GetFileName(game.InstallPath) }
            .Select(Normalize)
            .Where(t => t.Length >= MinimumLength && !GenericNames.Contains(t))
            .Distinct(StringComparer.Ordinal)
            .ToArray();
    }

    public static bool Matches(string folderName, IReadOnlyList<string> tokens)
    {
        ArgumentNullException.ThrowIfNull(tokens);

        var folder = Normalize(folderName);
        if (folder.Length < MinimumLength || GenericNames.Contains(folder))
        {
            return false;
        }

        foreach (var token in tokens)
        {
            if (folder.Contains(token, StringComparison.Ordinal) || token.Contains(folder, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }
}
