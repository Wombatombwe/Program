namespace ConfigMind.Application.Diagnostics;

public sealed class DiagnosticsService(
    ISystemEnvironment environment,
    IErrorJournal errorJournal,
    TimeProvider timeProvider) : IDiagnosticsService
{
    public DiagnosticsSnapshot GetSnapshot() => new(
        timeProvider.GetUtcNow(),
        environment.ApplicationVersion,
        environment.RuntimeDescription,
        environment.OperatingSystemDescription,
        environment.ProcessArchitecture,
        environment.DataDirectory,
        environment.LogDirectory,
        errorJournal.GetRecent());
}
