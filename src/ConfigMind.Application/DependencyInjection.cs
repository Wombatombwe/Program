using ConfigMind.Application.Configuration;
using ConfigMind.Application.Configuration.Engine;
using ConfigMind.Application.Configuration.Formats.Ini;
using ConfigMind.Application.Configuration.Formats.Json;
using ConfigMind.Application.Configuration.Formats.KeyValue;
using ConfigMind.Application.Configuration.Formats.Xml;
using ConfigMind.Application.Diagnostics;
using ConfigMind.Application.Games;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace ConfigMind.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.TryAddSingleton(TimeProvider.System);
        services.AddSingleton<IErrorJournal>(sp => new ErrorJournal(sp.GetRequiredService<TimeProvider>()));
        services.AddSingleton<IDiagnosticsService, DiagnosticsService>();
        services.AddSingleton<IGameDiscoveryService, GameDiscoveryService>();
        services.AddSingleton<IGameLibraryService, GameLibraryService>();
        services.AddSingleton<IConfigurationDiscoveryService, ConfigurationDiscoveryService>();
        services.AddSingleton(IniFormat.Create());
        services.AddSingleton(KeyValueFormats.Cfg());
        services.AddSingleton(KeyValueFormats.Text());
        services.AddSingleton(KeyValueFormats.Properties());
        services.AddSingleton(JsonFormat.Create());
        services.AddSingleton(XmlFormat.Create());
        services.AddSingleton<IConfigurationFormatRegistry, ConfigurationFormatRegistry>();
        services.AddSingleton<IConfigurationEngine, ConfigurationEngine>();

        return services;
    }
}
