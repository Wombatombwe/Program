namespace ConfigMind.Application.Diagnostics;

/// <summary>
/// Keeps the most recent unhandled errors in memory so the diagnostics panel can show them.
/// </summary>
public interface IErrorJournal
{
    ErrorRecord Record(Exception exception, string source);

    /// <summary>Returns the recorded errors, newest first.</summary>
    IReadOnlyList<ErrorRecord> GetRecent();
}
