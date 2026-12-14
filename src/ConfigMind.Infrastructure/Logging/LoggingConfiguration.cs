using Serilog;
using Serilog.Events;

namespace ConfigMind.Infrastructure.Logging;

/// <summary>
/// Builds the application logger. Logs go to rolling files under <see cref="AppPaths.LogDirectory"/>.
/// Rule: never log the contents of configuration files, only paths, sizes and outcomes.
/// </summary>
public static class LoggingConfiguration
{
    public const string LogFileName = "configmind-.log";
    public const int RetainedFileCount = 14;

    public static ILogger CreateLogger(AppPaths paths, LogEventLevel minimumLevel = LogEventLevel.Information)
    {
        ArgumentNullException.ThrowIfNull(paths);

        Directory.CreateDirectory(paths.LogDirectory);

        return new LoggerConfiguration()
            .MinimumLevel.Is(minimumLevel)
            .MinimumLevel.Override("Microsoft", LogEventLevel.Warning)
            .Enrich.FromLogContext()
            .WriteTo.File(
                Path.Combine(paths.LogDirectory, LogFileName),
                rollingInterval: RollingInterval.Day,
                retainedFileCountLimit: RetainedFileCount,
                fileSizeLimitBytes: 10 * 1024 * 1024,
                rollOnFileSizeLimit: true,
                formatProvider: System.Globalization.CultureInfo.InvariantCulture,
                outputTemplate: "{Timestamp:yyyy-MM-dd HH:mm:ss.fff zzz} [{Level:u3}] {SourceContext}: {Message:lj}{NewLine}{Exception}")
            .CreateLogger();
    }
}
