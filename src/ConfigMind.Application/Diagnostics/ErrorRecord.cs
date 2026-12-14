namespace ConfigMind.Application.Diagnostics;

/// <summary>
/// A short, display-safe description of an unhandled error.
/// It keeps the exception type and message only: no stack traces or file contents.
/// </summary>
public sealed record ErrorRecord(DateTimeOffset Timestamp, string Source, string ExceptionType, string Message);
