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
            if (folder == token)
            {
                return true;
            }

            // "Fallout" vs "Fallout 4", "Dark Souls" vs "Dark Souls II": another game of the same series.
            if (IsSequelOf(folder, token) || IsSequelOf(token, folder))
            {
                continue;
            }

            // A title inside a longer folder name ("Cyberpunk 2077 Settings"), or a folder named after most of
            // the start of a title ("Monster Hunter" for "Monster Hunter Rise"). A word from the middle of a title
            // ("Hunter") or a short first word ("Dragon" for "Dragon Quest") is not enough.
            if (folder.Contains(token, StringComparison.Ordinal)
                || (token.StartsWith(folder, StringComparison.Ordinal) && folder.Length * 10 >= token.Length * 6))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>True when <paramref name="longer"/> is <paramref name="shorter"/> plus a number or roman numeral.</summary>
    internal static bool IsSequelOf(string longer, string shorter)
    {
        if (longer.Length <= shorter.Length || !longer.StartsWith(shorter, StringComparison.Ordinal))
        {
            return false;
        }

        var suffix = longer[shorter.Length..];
        return suffix.All(char.IsDigit) || IsRomanNumeral(suffix);
    }

    /// <summary>A roman numeral from II to XXXIX ("ii", "xiv", "xvi"), as used in sequel titles.</summary>
    internal static bool IsRomanNumeral(string text)
    {
        if (text.Length == 0 || text == "i")
        {
            return false;
        }

        var rest = text.AsSpan();
        var tens = 0;
        while (rest.StartsWith("x") && tens < 3)
        {
            rest = rest[1..];
            tens++;
        }

        if (rest.IsEmpty)
        {
            return true;
        }

        return rest is "i" or "ii" or "iii" or "iv" or "v" or "vi" or "vii" or "viii" or "ix";
    }
}
