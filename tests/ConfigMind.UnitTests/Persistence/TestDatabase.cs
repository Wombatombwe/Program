using ConfigMind.Infrastructure;
using ConfigMind.Infrastructure.Persistence;
using Microsoft.Extensions.Logging.Abstractions;

namespace ConfigMind.UnitTests.Persistence;

/// <summary>A migrated SQLite database in a temp folder.</summary>
internal sealed class TestDatabase : IDisposable
{
    private readonly TempDirectory _temp = new();

    public TestDatabase(bool migrate = true)
    {
        Paths = new AppPaths(_temp.Path);
        Connections = new SqliteConnectionFactory(Paths);
        if (migrate)
        {
            CreateMigrator().Migrate();
        }
    }

    public AppPaths Paths { get; }

    public SqliteConnectionFactory Connections { get; }

    public DatabaseMigrator CreateMigrator(TimeProvider? time = null) =>
        new(Connections, Paths, time ?? TimeProvider.System, NullLogger<DatabaseMigrator>.Instance);

    public string Combine(params string[] parts) => _temp.Combine(parts);

    public string CreateDirectory(params string[] parts) => _temp.CreateDirectory(parts);

    public object? Scalar(string sql)
    {
        using var connection = Connections.Open();
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        return command.ExecuteScalar();
    }

    public void Dispose() => _temp.Dispose();
}
