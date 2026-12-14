namespace ConfigMind.App.Navigation;

/// <summary>An entry in the side menu.</summary>
public sealed record NavigationItem(string Title, string Glyph, Type PageType);
