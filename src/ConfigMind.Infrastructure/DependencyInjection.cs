using ConfigMind.Application.Configuration;
using ConfigMind.Application.Diagnostics;
using ConfigMind.Application.Games;
using ConfigMind.Infrastructure.Configuration;
using ConfigMind.Infrastructure.Persistence;
using ConfigMind.Infrastructure.Steam;
using Microsoft.Extensions.DependencyInjection;

namespace ConfigMind.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, AppPaths paths)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(paths);

        services.AddSingleton(paths);
        services.AddSingleton<ISystemEnvironment, SystemEnvironment>();

        services.AddSingleton(sp => new SqliteConnectionFactory(sp.GetRequiredService<AppPaths>()));
        services.AddSingleton<DatabaseMigrator>();
        services.AddSingleton<IGameRepository, SqliteGameRepository>();

        services.AddSingleton(UserFolders.ForCurrentUser());
        services.AddSingleton<IConfigScanLocationProvider, ConfigScanLocationProvider>();
        services.AddSingleton<IFileTreeScanner, FileTreeScanner>();
        services.AddSingleton<IFileHeadReader, FileHeadReader>();

        services.AddSingleton<ISteamRootLocator, SteamRootLocator>();
        services.AddSingleton<IGameDiscoveryProvider, SteamGameDiscoveryProvider>();

        return services;
    }
}
