namespace ConfigMind.Domain.Configuration;

/// <summary>A folder ConfigMind is allowed to scan, and why.</summary>
public sealed record ScanLocation
{
    public ScanLocation(string root, ScanLocationKind kind, int maxDepth, string reason)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(root);
        ArgumentException.ThrowIfNullOrWhiteSpace(reason);
        ArgumentOutOfRangeException.ThrowIfNegative(maxDepth);
        if (!Path.IsPathFullyQualified(root))
        {
            throw new ArgumentException("A scan root must be an absolute path.", nameof(root));
        }

        Root = Games.InstallationPath.Normalize(root);
        Kind = kind;
        MaxDepth = maxDepth;
        Reason = reason;
    }

    public string Root { get; }

    public ScanLocationKind Kind { get; }

    /// <summary>0 = only files directly in <see cref="Root"/>.</summary>
    public int MaxDepth { get; }

    /// <summary>Why this folder is scanned, shown to the user.</summary>
    public string Reason { get; }

    public bool IsUserProfileLocation => Kind is not ScanLocationKind.GameDirectory and not ScanLocationKind.Custom;
}
