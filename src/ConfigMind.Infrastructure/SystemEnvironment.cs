using System.Reflection;
using System.Runtime.InteropServices;
using ConfigMind.Application.Diagnostics;

namespace ConfigMind.Infrastructure;

public sealed class SystemEnvironment(AppPaths paths) : ISystemEnvironment
{
    public string ApplicationVersion { get; } = ReadApplicationVersion();

    public string RuntimeDescription => RuntimeInformation.FrameworkDescription;

    public string OperatingSystemDescription => RuntimeInformation.OSDescription;

    public string ProcessArchitecture => RuntimeInformation.ProcessArchitecture.ToString();

    public string DataDirectory => paths.DataDirectory;

    public string LogDirectory => paths.LogDirectory;

    private static string ReadApplicationVersion()
    {
        var assembly = Assembly.GetEntryAssembly() ?? typeof(SystemEnvironment).Assembly;
        var informational = assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;
        if (!string.IsNullOrWhiteSpace(informational))
        {
            // Drop the "+<commit>" build metadata the SDK appends.
            var plus = informational.IndexOf('+', StringComparison.Ordinal);
            return plus > 0 ? informational[..plus] : informational;
        }

        return assembly.GetName().Version?.ToString() ?? "unknown";
    }
}
