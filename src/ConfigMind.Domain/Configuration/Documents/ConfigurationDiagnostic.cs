namespace ConfigMind.Domain.Configuration.Documents;

public enum ConfigurationDiagnosticSeverity
{
    /// <summary>Worth knowing; the file can still be edited and written.</summary>
    Warning,

    /// <summary>The structure is unclear; writing is refused so the file is not damaged.</summary>
    Critical,
}

/// <summary>A problem found while reading, checking or writing a configuration file, with its place in the file.</summary>
/// <param name="Line">1-based line number, or 0 when the problem concerns the whole file.</param>
/// <param name="Column">1-based column, or 0 when unknown.</param>
public sealed record ConfigurationDiagnostic(ConfigurationDiagnosticSeverity Severity, int Line, int Column, string Message)
{
    public bool IsCritical => Severity == ConfigurationDiagnosticSeverity.Critical;

    public static ConfigurationDiagnostic Warning(int line, int column, string message) =>
        new(ConfigurationDiagnosticSeverity.Warning, line, column, message);

    public static ConfigurationDiagnostic Critical(int line, int column, string message) =>
        new(ConfigurationDiagnosticSeverity.Critical, line, column, message);

    public override string ToString() => Line > 0 ? $"Строка {Line}: {Message}" : Message;
}
