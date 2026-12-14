using ConfigMind.Infrastructure.Persistence;
using Microsoft.Data.Sqlite;

namespace ConfigMind.UnitTests.Persistence;

public sealed class DatabaseMigratorTests
{
    [Fact]
    public void Creates_a_new_database_at_the_latest_version_without_backup()
    {
        using var db = new TestDatabase(migrate: false);

        var result = db.CreateMigrator().Migrate();

        Assert.Equal(0, result.FromVersion);
        Assert.Equal(Migrations.LatestVersion, result.ToVersion);
        Assert.Null(result.BackupPath);
        Assert.Equal((long)Migrations.LatestVersion, db.Scalar("PRAGMA user_version;"));
        Assert.Equal(0L, db.Scalar("SELECT COUNT(*) FROM GameInstallations;"));
        Assert.False(Directory.Exists(db.Paths.DatabaseBackupDirectory));
    }

    [Fact]
    public void Running_again_changes_nothing()
    {
        using var db = new TestDatabase();

        var result = db.CreateMigrator().Migrate();

        Assert.Equal(result.FromVersion, result.ToVersion);
        Assert.Null(result.BackupPath);
    }

    [Fact]
    public void Backs_up_an_existing_database_before_upgrading_and_keeps_data()
    {
        using var db = new TestDatabase(migrate: false);
        var v1 = new List<Migration> { new(1, "t", "CREATE TABLE T (V TEXT); INSERT INTO T VALUES ('kept');") };
        db.CreateMigrator().Migrate(v1);

        var v2 = new List<Migration>(v1) { new(2, "u", "CREATE TABLE U (X INTEGER);") };
        var result = db.CreateMigrator().Migrate(v2);

        Assert.Equal(1, result.FromVersion);
        Assert.Equal(2, result.ToVersion);
        Assert.NotNull(result.BackupPath);
        Assert.True(File.Exists(result.BackupPath));
        Assert.Equal("kept", db.Scalar("SELECT V FROM T;"));

        using var backup = new SqliteConnection($"Data Source={result.BackupPath};Mode=ReadOnly;Pooling=False");
        backup.Open();
        Assert.Equal(1, DatabaseMigrator.GetVersion(backup));
    }

    [Fact]
    public void A_failing_migration_is_rolled_back()
    {
        using var db = new TestDatabase(migrate: false);
        var migrations = new List<Migration>
        {
            new(1, "ok", "CREATE TABLE A (X INTEGER);"),
            new(2, "broken", "CREATE TABLE B (X INTEGER); THIS IS NOT SQL;"),
        };

        Assert.Throws<SqliteException>(() => db.CreateMigrator().Migrate(migrations));

        Assert.Equal(1L, db.Scalar("PRAGMA user_version;"));
        Assert.Equal(0L, db.Scalar("SELECT COUNT(*) FROM sqlite_master WHERE name = 'B';"));
    }

    [Fact]
    public void A_migration_applied_meanwhile_by_another_instance_is_skipped()
    {
        using var db = new TestDatabase(migrate: false);
        var second = new Migration(2, "second", "CREATE TABLE B (X INTEGER);");
        var migrations = new InterleavingList(
            [new(1, "first", "CREATE TABLE A (X INTEGER);"), second],
            beforeYieldingVersion: 2,
            otherInstance: () =>
            {
                // Another ConfigMind instance applies migration 2 between this instance's transactions.
                using var other = db.Connections.Open();
                using var command = other.CreateCommand();
                command.CommandText = second.Sql + " PRAGMA user_version = 2;";
                command.ExecuteNonQuery();
            });

        db.CreateMigrator().Migrate(migrations);

        Assert.Equal(2L, db.Scalar("PRAGMA user_version;"));
    }

    /// <summary>Runs an action just before the enumerator hands out a given migration.</summary>
    private sealed class InterleavingList(List<Migration> items, int beforeYieldingVersion, Action otherInstance) : IReadOnlyList<Migration>
    {
        public Migration this[int index] => items[index];

        public int Count => items.Count;

        public IEnumerator<Migration> GetEnumerator()
        {
            foreach (var item in items)
            {
                if (item.Version == beforeYieldingVersion)
                {
                    otherInstance();
                }

                yield return item;
            }
        }

        System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => GetEnumerator();
    }

    [Fact]
    public void Refuses_a_database_from_a_newer_version()
    {
        using var db = new TestDatabase();
        db.Scalar("PRAGMA user_version = 999;");

        var ex = Assert.Throws<InvalidOperationException>(() => db.CreateMigrator().Migrate());

        Assert.Contains("newer", ex.Message, StringComparison.Ordinal);
        Assert.Equal(999L, db.Scalar("PRAGMA user_version;"));
    }

    [Fact]
    public void Rejects_migrations_with_gaps()
    {
        using var db = new TestDatabase(migrate: false);

        Assert.Throws<InvalidOperationException>(() => db.CreateMigrator().Migrate([new(2, "gap", "SELECT 1;")]));
    }

    [Fact]
    public void Shipped_migrations_are_numbered_without_gaps() =>
        Assert.Equal(Enumerable.Range(1, Migrations.All.Count), Migrations.All.Select(m => m.Version));
}
