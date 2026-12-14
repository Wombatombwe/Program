namespace ConfigMind.Domain.Configuration;

/// <summary>How sure ConfigMind is that a file holds game settings. Low results need the user's confirmation.</summary>
public enum DiscoveryConfidence
{
    Low,
    Medium,
    High,
}
