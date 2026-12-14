using System.Globalization;
using ConfigMind.Application.Games;
using ConfigMind.Domain.Games;
using Microsoft.Data.Sqlite;

namespace ConfigMind.Infrastructure.Persistence;

public sealed class SqliteGameRepository(SqliteConnectionFactory connections) : IGameRepository
{
    private const int SqliteConstraintError = 19; // SQLITE_CONSTRAINT

    private const string SelectColumns = """
        SELECT Id, Source, ExternalId, Name, InstallPath, LibraryPath, BuildId, LastUpdatedUtc,
               IsFullyInstalled, IsMissing, FirstSeenUtc, LastSeenUtc
        FROM GameInstallations
        """;

    public Task<IReadOnlyList<GameLibraryEntry>> GetAllAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using var connection = connections.Open();
        using var command = connection.CreateCommand();
        command.CommandText = SelectColumns + " WHERE IsHidden = 0 ORDER BY Name COLLATE NOCASE, InstallPath;";
        return Task.FromResult<IReadOnlyList<GameLibraryEntry>>(ReadAll(command));
    }

    public Task<GameLibraryEntry?> FindByInstallationKeyAsync(string installationKey, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using var connection = connections.Open();
        var entry = FindByKey(connection, null, installationKey, out var hidden);
        return Task.FromResult(hidden ? null : entry);
    }

    public Task<LibraryMergeCounts> MergeScanAsync(
        IReadOnlyList<GameInstallation> found,
        IReadOnlySet<string> completelyScannedLibraryKeys,
        DateTimeOffset scannedAt,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(found);
        ArgumentNullException.ThrowIfNull(completelyScannedLibraryKeys);
        cancellationToken.ThrowIfCancellationRequested();

        using var connection = connections.Open();
        using var transaction = connection.BeginTransaction();

        int added = 0, updated = 0;
        var seenKeys = new HashSet<string>(StringComparer.Ordinal);
        foreach (var game in found)
        {
            if (!seenKeys.Add(game.InstallationKey))
            {
                continue; // the same folder twice in one scan
            }

            if (FindByKey(connection, transaction, game.InstallationKey, out var hidden) is { } existing)
            {
                // Hidden entries are kept up to date but stay hidden and are not counted.
                Update(connection, transaction, existing.Id, game, scannedAt);
                if (!hidden)
                {
                    updated++;
                }
            }
            else
            {
                Insert(connection, transaction, game, scannedAt);
                added++;
            }
        }

        var missing = 0;
        foreach (var (id, key, libraryPath) in PresentEntriesWithLibrary(connection, transaction))
        {
            if (!seenKeys.Contains(key) && completelyScannedLibraryKeys.Contains(InstallationPath.ToKey(libraryPath)))
            {
                missing += MarkMissing(connection, transaction, id);
            }
        }

        transaction.Commit();
        return Task.FromResult(new LibraryMergeCounts(added, updated, missing));
    }

    public Task<GameLibraryEntry?> TryAddAsync(GameInstallation installation, DateTimeOffset addedAt, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(installation);
        cancellationToken.ThrowIfCancellationRequested();

        using var connection = connections.Open();

        // BEGIN IMMEDIATE takes the write lock first, so a concurrent add waits instead of racing;
        // the UNIQUE constraint on InstallationKey is the final guard.
        using var transaction = connection.BeginTransaction(deferred: false);
        if (FindByKey(connection, transaction, installation.InstallationKey, out var hidden) is { } existing)
        {
            if (!hidden)
            {
                return Task.FromResult<GameLibraryEntry?>(null);
            }

            // The user removed this folder earlier and now adds it again: show the saved entry.
            SetHidden(connection, transaction, existing.Id, hidden: false);
            transaction.Commit();
            return Task.FromResult<GameLibraryEntry?>(existing);
        }

        try
        {
            Insert(connection, transaction, installation, addedAt);
        }
        catch (SqliteException ex) when (ex.SqliteErrorCode == SqliteConstraintError)
        {
            return Task.FromResult<GameLibraryEntry?>(null);
        }

        var entry = FindByKey(connection, transaction, installation.InstallationKey, out _)!;
        transaction.Commit();
        return Task.FromResult<GameLibraryEntry?>(entry);
    }

    public Task<bool> RemoveAsync(long id, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using var connection = connections.Open();
        using var command = connection.CreateCommand();

        // Manual entries are deleted. Entries from a launcher are hidden instead, so the next scan
        // does not bring them back. Game files are never touched either way.
        command.CommandText = """
            DELETE FROM GameInstallations WHERE Id = $id AND Source = 'Manual';
            UPDATE GameInstallations SET IsHidden = 1 WHERE Id = $id AND Source <> 'Manual' AND IsHidden = 0;
            """;
        command.Parameters.AddWithValue("$id", id);
        return Task.FromResult(command.ExecuteNonQuery() == 1);
    }

    private static void SetHidden(SqliteConnection connection, SqliteTransaction transaction, long id, bool hidden)
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = "UPDATE GameInstallations SET IsHidden = $hidden WHERE Id = $id;";
        command.Parameters.AddWithValue("$hidden", hidden ? 1 : 0);
        command.Parameters.AddWithValue("$id", id);
        command.ExecuteNonQuery();
    }

    private static GameLibraryEntry? FindByKey(SqliteConnection connection, SqliteTransaction? transaction, string key, out bool hidden)
    {
        hidden = false;
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = SelectColumns + " WHERE InstallationKey = $key;";
        command.Parameters.AddWithValue("$key", key);
        var entry = ReadAll(command).SingleOrDefault();
        if (entry is not null)
        {
            using var hiddenCommand = connection.CreateCommand();
            hiddenCommand.Transaction = transaction;
            hiddenCommand.CommandText = "SELECT IsHidden FROM GameInstallations WHERE Id = $id;";
            hiddenCommand.Parameters.AddWithValue("$id", entry.Id);
            hidden = Convert.ToInt64(hiddenCommand.ExecuteScalar(), CultureInfo.InvariantCulture) == 1;
        }

        return entry;
    }

    /// <summary>Entries not yet marked missing that belong to a library (manual entries have none).</summary>
    private static List<(long Id, string Key, string LibraryPath)> PresentEntriesWithLibrary(SqliteConnection connection, SqliteTransaction transaction)
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = "SELECT Id, InstallationKey, LibraryPath FROM GameInstallations WHERE IsMissing = 0 AND IsHidden = 0 AND LibraryPath IS NOT NULL;";
        using var reader = command.ExecuteReader();
        var result = new List<(long, string, string)>();
        while (reader.Read())
        {
            result.Add((reader.GetInt64(0), reader.GetString(1), reader.GetString(2)));
        }

        return result;
    }

    private static void Insert(SqliteConnection connection, SqliteTransaction transaction, GameInstallation game, DateTimeOffset now)
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            INSERT INTO GameInstallations
                (Source, ExternalId, Name, InstallPath, InstallationKey, LibraryPath, BuildId, LastUpdatedUtc,
                 IsFullyInstalled, IsMissing, FirstSeenUtc, LastSeenUtc)
            VALUES
                ($source, $externalId, $name, $installPath, $key, $libraryPath, $buildId, $lastUpdated,
                 $fullyInstalled, 0, $now, $now);
            """;
        BindInstallation(command, game);
        command.Parameters.AddWithValue("$now", FormatTime(now));
        command.ExecuteNonQuery();
    }

    private static void Update(SqliteConnection connection, SqliteTransaction transaction, long id, GameInstallation game, DateTimeOffset now)
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            UPDATE GameInstallations SET
                Source = $source, ExternalId = $externalId, Name = $name, InstallPath = $installPath,
                LibraryPath = $libraryPath, BuildId = $buildId, LastUpdatedUtc = $lastUpdated,
                IsFullyInstalled = $fullyInstalled, IsMissing = 0, LastSeenUtc = $now
            WHERE Id = $id;
            """;
        BindInstallation(command, game);
        command.Parameters.AddWithValue("$now", FormatTime(now));
        command.Parameters.AddWithValue("$id", id);
        command.ExecuteNonQuery();
    }

    private static int MarkMissing(SqliteConnection connection, SqliteTransaction transaction, long id)
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = "UPDATE GameInstallations SET IsMissing = 1 WHERE Id = $id;";
        command.Parameters.AddWithValue("$id", id);
        return command.ExecuteNonQuery();
    }

    private static void BindInstallation(SqliteCommand command, GameInstallation game)
    {
        command.Parameters.AddWithValue("$source", game.Source.ToString());
        command.Parameters.AddWithValue("$externalId", game.ExternalId);
        command.Parameters.AddWithValue("$name", game.Name);
        command.Parameters.AddWithValue("$installPath", game.InstallPath);
        command.Parameters.AddWithValue("$key", game.InstallationKey);
        command.Parameters.AddWithValue("$libraryPath", (object?)game.LibraryPath ?? DBNull.Value);
        command.Parameters.AddWithValue("$buildId", (object?)game.BuildId ?? DBNull.Value);
        command.Parameters.AddWithValue("$lastUpdated", game.LastUpdated is { } t ? FormatTime(t) : DBNull.Value);
        command.Parameters.AddWithValue("$fullyInstalled", game.IsFullyInstalled ? 1 : 0);
    }

    private static List<GameLibraryEntry> ReadAll(SqliteCommand command)
    {
        using var reader = command.ExecuteReader();
        var entries = new List<GameLibraryEntry>();
        while (reader.Read())
        {
            var installation = new GameInstallation(
                Enum.Parse<GameSource>(reader.GetString(1)),
                reader.GetString(2),
                reader.GetString(3),
                reader.GetString(4),
                reader.GetInt64(8) == 1,
                reader.IsDBNull(5) ? null : reader.GetString(5),
                reader.IsDBNull(6) ? null : reader.GetString(6),
                reader.IsDBNull(7) ? null : ParseTime(reader.GetString(7)));

            entries.Add(new GameLibraryEntry(
                reader.GetInt64(0),
                installation,
                reader.GetInt64(9) == 1,
                ParseTime(reader.GetString(10)),
                ParseTime(reader.GetString(11))));
        }

        return entries;
    }

    private static string FormatTime(DateTimeOffset value) =>
        value.ToUniversalTime().ToString("O", CultureInfo.InvariantCulture);

    private static DateTimeOffset ParseTime(string value) =>
        DateTimeOffset.Parse(value, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind);
}
