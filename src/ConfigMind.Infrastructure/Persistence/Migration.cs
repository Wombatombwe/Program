namespace ConfigMind.Infrastructure.Persistence;

/// <summary>One schema step. Versions start at 1 and increase by 1. Never edit a released migration.</summary>
public sealed record Migration(int Version, string Description, string Sql);
