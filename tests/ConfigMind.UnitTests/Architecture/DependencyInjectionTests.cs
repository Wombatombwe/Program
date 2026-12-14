using ConfigMind.Application;
using ConfigMind.Application.Diagnostics;
using ConfigMind.Infrastructure;
using Microsoft.Extensions.DependencyInjection;

namespace ConfigMind.UnitTests.Architecture;

public sealed class DependencyInjectionTests
{
    [Fact]
    public void Application_and_infrastructure_registrations_resolve()
    {
        var services = new ServiceCollection()
            .AddApplication()
            .AddInfrastructure(new AppPaths(Path.Combine(Path.GetTempPath(), "ConfigMindTests", "di")));

        using var provider = services.BuildServiceProvider(new ServiceProviderOptions
        {
            ValidateOnBuild = true,
            ValidateScopes = true,
        });

        Assert.NotNull(provider.GetRequiredService<IDiagnosticsService>());
        Assert.Same(provider.GetRequiredService<IErrorJournal>(), provider.GetRequiredService<IErrorJournal>());
    }
}
