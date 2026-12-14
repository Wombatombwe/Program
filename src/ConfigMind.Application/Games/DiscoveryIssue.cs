namespace ConfigMind.Application.Games;

public enum DiscoveryIssueSeverity
{
    /// <summary>Something was skipped (one manifest, one library); the rest of the scan is fine.</summary>
    Warning,

    /// <summary>A whole provider failed; its games are missing from the result.</summary>
    Error,
}

/// <summary>A problem found during discovery. It names the file or folder, never file contents.</summary>
public sealed record DiscoveryIssue(string Provider, DiscoveryIssueSeverity Severity, string Message, string? Path = null);
