namespace ConfigMind.Infrastructure.Persistence;

/// <summary>
/// All schema migrations, in order. The schema version is stored in SQLite's <c>PRAGMA user_version</c>.
/// Start minimal and grow by adding migrations; never change one that has shipped.
/// </summary>
public static class Migrations
{
    public static IReadOnlyList<Migration> All { get; } =
    [
        new(1, "Game library", """
            CREATE TABLE GameInstallations (
                Id               INTEGER PRIMARY KEY AUTOINCREMENT,
                Source           TEXT    NOT NULL CHECK (Source IN ('Steam', 'Manual')),
                ExternalId       TEXT    NOT NULL,
                Name             TEXT    NOT NULL,
                InstallPath      TEXT    NOT NULL,
                InstallationKey  TEXT    NOT NULL UNIQUE,
                LibraryPath      TEXT    NULL,
                BuildId          TEXT    NULL,
                LastUpdatedUtc   TEXT    NULL,
                IsFullyInstalled INTEGER NOT NULL CHECK (IsFullyInstalled IN (0, 1)),
                IsMissing        INTEGER NOT NULL DEFAULT 0 CHECK (IsMissing IN (0, 1)),
                FirstSeenUtc     TEXT    NOT NULL,
                LastSeenUtc      TEXT    NOT NULL
            );

            CREATE INDEX IX_GameInstallations_Source_ExternalId ON GameInstallations (Source, ExternalId);
            """),
        new(2, "Hidden library entries", """
            -- A Steam game the user removed from the library stays hidden on later rescans.
            ALTER TABLE GameInstallations ADD COLUMN IsHidden INTEGER NOT NULL DEFAULT 0 CHECK (IsHidden IN (0, 1));
            """),
    ];

    public static int LatestVersion => All[^1].Version;
}
