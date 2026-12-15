using ConfigMind.Application;
using ConfigMind.Application.Configuration;
using ConfigMind.Application.Diagnostics;
using ConfigMind.Application.Games;
using ConfigMind.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace ConfigMind.UnitTests.Architecture;

public sealed class DependencyInjectionTests
{
    [Fact]
    public void Application_and_infrastructure_registrations_resolve()
    {
        var services = new ServiceCollection()
            .AddSingleton(typeof(ILogger<>), typeof(NullLogger<>)) // the app host provides real logging
            .AddApplication()
            .AddInfrastructure(new AppPaths(Path.Combine(Path.GetTempPath(), "ConfigMindTests", "di")));

        using var provider = services.BuildServiceProvider(new ServiceProviderOptions
        {
            ValidateOnBuild = true,
            ValidateScopes = true,
        });

        Assert.NotNull(provider.GetRequiredService<IDiagnosticsService>());
        Assert.NotNull(provider.GetRequiredService<IGameDiscoveryService>());
        Assert.NotNull(provider.GetRequiredService<IGameLibraryService>());
        Assert.NotNull(provider.GetRequiredService<IConfigurationDiscoveryService>());
        Assert.True(provider.GetRequiredService<ConfigMind.Application.Configuration.Engine.IConfigurationEngine>().Supports(ConfigMind.Domain.Configuration.ConfigFormat.Ini));
        Assert.True(provider.GetRequiredService<ConfigMind.Application.Configuration.Engine.IConfigurationEngine>().Supports(ConfigMind.Domain.Configuration.ConfigFormat.Properties));
        Assert.True(provider.GetRequiredService<ConfigMind.Application.Configuration.Engine.IConfigurationEngine>().Supports(ConfigMind.Domain.Configuration.ConfigFormat.Json));
        Assert.True(provider.GetRequiredService<ConfigMind.Application.Configuration.Engine.IConfigurationEngine>().Supports(ConfigMind.Domain.Configuration.ConfigFormat.Xml));
        Assert.Contains(provider.GetServices<IGameDiscoveryProvider>(), p => p.Name == "Steam");
        Assert.Same(provider.GetRequiredService<IErrorJournal>(), provider.GetRequiredService<IErrorJournal>());
    }
}
