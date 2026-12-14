using System.Globalization;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging;

namespace ConfigMind.Infrastructure.Persistence;

/// <summary>
/// Brings the database to the latest schema. Each migration runs in its own transaction.
/// An existing database is backed up before it is changed.
/// </summary>
public sealed partial class DatabaseMigrator(
    SqliteConnectionFactory connections,
    AppPaths paths,
    TimeProvider timeProvider,
    ILogger<DatabaseMigrator> logger)
{
    public DatabaseMigrationResult Migrate() => Migrate(Migrations.All);

    internal DatabaseMigrationResult Migrate(IReadOnlyList<Migration> migrations)
    {
        ArgumentNullException.ThrowIfNull(migrations);
        ValidateSequence(migrations);

        var latest = migrations.Count == 0 ? 0 : migrations[^1].Version;
        var directory = Path.GetDirectoryName(Path.GetFullPath(connections.DatabasePath));
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        using var connection = connections.Open();
        var current = GetVersion(connection);

        if (current > latest)
        {
            // A newer ConfigMind wrote this database. Do not touch it.
            throw new InvalidOperationException(
                $"The database schema version {current} is newer than this version of ConfigMind supports ({latest}).");
        }

        if (current == latest)
        {
            return new DatabaseMigrationResult(current, latest, BackupPath: null);
        }

        string? backupPath = null;
        if (current > 0)
        {
            backupPath = Backup(connection, current);
        }

        Execute(connection, "PRAGMA journal_mode = WAL;");

        foreach (var migration in migrations.Where(m => m.Version > current))
        {
            // BEGIN IMMEDIATE takes the write lock, then the version is read again inside the transaction:
            // if another ConfigMind instance applied this migration meanwhile, it is skipped.
            using var transaction = connection.BeginTransaction(deferred: false);
            if (GetVersion(connection, transaction) >= migration.Version)
            {
                continue;
            }

            Execute(connection, migration.Sql, transaction);
            Execute(connection, $"PRAGMA user_version = {migration.Version.ToString(CultureInfo.InvariantCulture)};", transaction);
            transaction.Commit();
            LogMigrationApplied(migration.Version, migration.Description);
        }

        return new DatabaseMigrationResult(current, latest, backupPath);
    }

    internal static int GetVersion(SqliteConnection connection, SqliteTransaction? transaction = null)
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = "PRAGMA user_version;";
        return Convert.ToInt32(command.ExecuteScalar(), CultureInfo.InvariantCulture);
    }

    private string Backup(SqliteConnection connection, int version)
    {
        Directory.CreateDirectory(paths.DatabaseBackupDirectory);
        var stamp = timeProvider.GetUtcNow().ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);
        var target = Path.Combine(paths.DatabaseBackupDirectory, $"configmind-v{version}-{stamp}.db");

        using (var destination = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = target, Pooling = false }.ToString()))
        {
            destination.Open();
            connection.BackupDatabase(destination);
        }

        // Verify the copy opens and has the same version before changing the original.
        using (var check = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = target, Mode = SqliteOpenMode.ReadOnly, Pooling = false }.ToString()))
        {
            check.Open();
            if (GetVersion(check) != version)
            {
                throw new InvalidOperationException("The database backup could not be verified; migration stopped.");
            }
        }

        LogBackupCreated(target);
        return target;
    }

    private static void ValidateSequence(IReadOnlyList<Migration> migrations)
    {
        for (var i = 0; i < migrations.Count; i++)
        {
            if (migrations[i].Version != i + 1)
            {
                throw new InvalidOperationException("Migrations must be numbered 1, 2, 3… without gaps.");
            }
        }
    }

    private static void Execute(SqliteConnection connection, string sql, SqliteTransaction? transaction = null)
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = sql;
        command.ExecuteNonQuery();
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Applied database migration {Version}: {Description}")]
    private partial void LogMigrationApplied(int version, string description);

    [LoggerMessage(Level = LogLevel.Information, Message = "Database backed up before migration to {Path}")]
    private partial void LogBackupCreated(string path);
}

public sealed record DatabaseMigrationResult(int FromVersion, int ToVersion, string? BackupPath);
