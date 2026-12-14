using Microsoft.Data.Sqlite;

namespace ConfigMind.Infrastructure.Persistence;

/// <summary>Opens connections to ConfigMind's own SQLite database. Never used for game files.</summary>
public sealed class SqliteConnectionFactory
{
    private readonly string _connectionString;

    public SqliteConnectionFactory(AppPaths paths)
        : this(paths?.DatabasePath ?? throw new ArgumentNullException(nameof(paths)))
    {
    }

    public SqliteConnectionFactory(string databasePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(databasePath);

        DatabasePath = databasePath;
        _connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = databasePath,
            Mode = SqliteOpenMode.ReadWriteCreate,
            ForeignKeys = true,

            // No pooling: connections are short-lived and the file must not stay locked after use
            // (backups, tests deleting temp folders).
            Pooling = false,
            DefaultTimeout = 30,
        }.ToString();
    }

    public string DatabasePath { get; }

    public SqliteConnection Open()
    {
        var connection = new SqliteConnection(_connectionString);
        connection.Open();
        return connection;
    }
}
