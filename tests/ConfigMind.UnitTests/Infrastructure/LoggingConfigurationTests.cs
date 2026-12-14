using ConfigMind.Infrastructure;
using ConfigMind.Infrastructure.Logging;

namespace ConfigMind.UnitTests.Infrastructure;

public sealed class LoggingConfigurationTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "ConfigMindTests", Guid.NewGuid().ToString("N"));

    [Fact]
    public void CreateLogger_creates_the_log_directory_and_writes_to_a_file()
    {
        var paths = new AppPaths(_root);

        using (var logger = (Serilog.Core.Logger)LoggingConfiguration.CreateLogger(paths))
        {
            logger.Information("Test entry {Value}", 42);
        }

        var file = Assert.Single(Directory.GetFiles(paths.LogDirectory, "configmind-*.log"));
        Assert.Contains("Test entry 42", File.ReadAllText(file), StringComparison.Ordinal);
    }

    public void Dispose()
    {
        if (Directory.Exists(_root))
        {
            Directory.Delete(_root, recursive: true);
        }
    }
}
