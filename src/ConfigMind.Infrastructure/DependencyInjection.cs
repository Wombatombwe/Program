using ConfigMind.Application.Diagnostics;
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

        return services;
    }
}
