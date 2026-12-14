namespace ConfigMind.Domain.Configuration;

/// <summary>A file that probably holds settings, with the evidence for that guess.</summary>
public sealed record DiscoveredConfigFile(
    string Path,
    long SizeBytes,
    DateTimeOffset LastModified,
    ConfigFormat Format,
    int Score,
    DiscoveryConfidence Confidence,
    IReadOnlyList<string> Reasons,
    ScanLocation Location)
{
    public bool IsEditableCandidate => Format != ConfigFormat.Binary;

    /// <summary>Path relative to the scanned root, for display.</summary>
    public string RelativePath => System.IO.Path.GetRelativePath(Location.Root, Path);
}
