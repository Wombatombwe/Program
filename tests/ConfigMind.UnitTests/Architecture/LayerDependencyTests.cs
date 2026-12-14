using System.Reflection;
using ConfigMind.Domain;
using ConfigMind.Infrastructure;

namespace ConfigMind.UnitTests.Architecture;

/// <summary>
/// Enforces the layer rules from AGENTS.md by inspecting compiled assembly references.
/// </summary>
public sealed class LayerDependencyTests
{
    private static readonly string[] UiFrameworks = ["PresentationFramework", "PresentationCore", "WindowsBase", "System.Windows.Forms"];
    private static readonly string[] StorageAndAi = ["Microsoft.Data.Sqlite", "Microsoft.EntityFrameworkCore", "OllamaSharp", "OpenAI", "Anthropic", "Microsoft.Extensions.AI"];

    [Fact]
    public void Domain_references_only_the_base_class_library()
    {
        var references = ReferencedAssemblies(typeof(DomainAssembly).Assembly);

        Assert.All(references, name => Assert.True(
            name == "netstandard" || name.StartsWith("System", StringComparison.Ordinal),
            $"Domain must not reference {name}."));
    }

    [Fact]
    public void Application_does_not_reference_infrastructure_ui_storage_or_ai()
    {
        var references = ReferencedAssemblies(typeof(ConfigMind.Application.DependencyInjection).Assembly);

        string[] forbidden = ["ConfigMind.Infrastructure", "ConfigMind.App", "ConfigMind", "Serilog", .. UiFrameworks, .. StorageAndAi];
        Assert.Empty(references.Intersect(forbidden));
    }

    [Fact]
    public void Infrastructure_does_not_reference_ui()
    {
        var references = ReferencedAssemblies(typeof(AppPaths).Assembly);

        Assert.Empty(references.Intersect([.. UiFrameworks, "ConfigMind.App", "ConfigMind"]));
    }

    private static HashSet<string> ReferencedAssemblies(Assembly assembly) =>
        [.. assembly.GetReferencedAssemblies().Select(a => a.Name!)];
}
