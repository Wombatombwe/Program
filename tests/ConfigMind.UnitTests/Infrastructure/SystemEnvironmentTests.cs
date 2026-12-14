using ConfigMind.Infrastructure;

namespace ConfigMind.UnitTests.Infrastructure;

public sealed class SystemEnvironmentTests
{
    [Fact]
    public void Reports_runtime_facts_and_configured_paths()
    {
        var paths = new AppPaths(Path.Combine(Path.GetTempPath(), "ConfigMindTests", "env"));

        var environment = new SystemEnvironment(paths);

        Assert.False(string.IsNullOrWhiteSpace(environment.ApplicationVersion));
        Assert.DoesNotContain('+', environment.ApplicationVersion);
        Assert.StartsWith(".NET", environment.RuntimeDescription, StringComparison.Ordinal);
        Assert.False(string.IsNullOrWhiteSpace(environment.OperatingSystemDescription));
        Assert.False(string.IsNullOrWhiteSpace(environment.ProcessArchitecture));
        Assert.Equal(paths.DataDirectory, environment.DataDirectory);
        Assert.Equal(paths.LogDirectory, environment.LogDirectory);
    }
}
