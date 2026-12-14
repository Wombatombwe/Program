namespace ConfigMind.Application.Diagnostics;

/// <summary>
/// Everything the diagnostics panel shows, captured at one moment.
/// </summary>
public sealed record DiagnosticsSnapshot(
    DateTimeOffset CapturedAt,
    string ApplicationVersion,
    string RuntimeDescription,
    string OperatingSystemDescription,
    string ProcessArchitecture,
    string DataDirectory,
    string LogDirectory,
    IReadOnlyList<ErrorRecord> RecentErrors);
