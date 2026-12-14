using System.Globalization;
using ConfigMind.Application.Games;
using ConfigMind.Domain.Games;
using Microsoft.Data.Sqlite;

namespace ConfigMind.Infrastructure.Persistence;

public sealed class SqliteGameRepository(SqliteConnectionFactory connections) : IGameRepository
{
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
        command.CommandText = SelectColumns + " ORDER BY Name COLLATE NOCASE, InstallPath;";
        return Task.FromResult<IReadOnlyList<GameLibraryEntry>>(ReadAll(command));
    }

    public Task<GameLibraryEntry?> FindByInstallationKeyAsync(string installationKey, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using var connection = connections.Open();
        return Task.FromResult(FindByKey(connection, null, installationKey));
    }

    public Task<LibraryMergeCounts> MergeScanAsync(
        IReadOnlyList<GameInstallation> found,
        GameSource missingSource,
        DateTimeOffset scannedAt,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(found);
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

            if (FindByKey(connection, transaction, game.InstallationKey) is { } existing)
            {
                Update(connection, transaction, existing.Id, game, scannedAt);
                updated++;
            }
            else
            {
                Insert(connection, transaction, game, scannedAt);
                added++;
            }
        }

        var missing = 0;
        foreach (var (id, key) in KeysForSource(connection, transaction, missingSource))
        {
            if (!seenKeys.Contains(key))
            {
                missing += MarkMissing(connection, transaction, id);
            }
        }

        transaction.Commit();
        return Task.FromResult(new LibraryMergeCounts(added, updated, missing));
    }

    public Task<GameLibraryEntry> AddAsync(GameInstallation installation, DateTimeOffset addedAt, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(installation);
        cancellationToken.ThrowIfCancellationRequested();

        using var connection = connections.Open();
        using var transaction = connection.BeginTransaction();
        if (FindByKey(connection, transaction, installation.InstallationKey) is not null)
        {
            throw new InvalidOperationException("This folder is already in the library.");
        }

        Insert(connection, transaction, installation, addedAt);
        var entry = FindByKey(connection, transaction, installation.InstallationKey)!;
        transaction.Commit();
        return Task.FromResult(entry);
    }

    public Task<bool> RemoveAsync(long id, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using var connection = connections.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "DELETE FROM GameInstallations WHERE Id = $id;";
        command.Parameters.AddWithValue("$id", id);
        return Task.FromResult(command.ExecuteNonQuery() == 1);
    }

    private static GameLibraryEntry? FindByKey(SqliteConnection connection, SqliteTransaction? transaction, string key)
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = SelectColumns + " WHERE InstallationKey = $key;";
        command.Parameters.AddWithValue("$key", key);
        return ReadAll(command).SingleOrDefault();
    }

    private static List<(long Id, string Key)> KeysForSource(SqliteConnection connection, SqliteTransaction transaction, GameSource source)
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = "SELECT Id, InstallationKey FROM GameInstallations WHERE Source = $source AND IsMissing = 0;";
        command.Parameters.AddWithValue("$source", source.ToString());
        using var reader = command.ExecuteReader();
        var result = new List<(long, string)>();
        while (reader.Read())
        {
            result.Add((reader.GetInt64(0), reader.GetString(1)));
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
