using ConfigMind.Application.Configuration.Engine;
using ConfigMind.Domain.Configuration;
using ConfigMind.Domain.Configuration.Documents;

namespace ConfigMind.Application.Configuration.Formats.Json;

/// <summary>Replaces changed values in place and adds new members at the end of their object.</summary>
public sealed class JsonWriter : IConfigurationWriter
{
    public string Write(ConfigurationDocument document, ICollection<string> notes)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(notes);

        var plan = JsonEditPlan.Build(document);
        if (plan.Problems.Any(p => p.IsCritical))
        {
            throw new InvalidOperationException("The JSON document has edits that cannot be written; validate it first.");
        }

        foreach (var note in plan.Notes)
        {
            notes.Add(note);
        }

        return TextEdits.Apply(document.OriginalText, plan.Edits);
    }
}

/// <summary>Refuses edits that would change a value's JSON type in a way the file cannot hold, or repeat a name in an object.</summary>
public sealed class JsonValidator : IConfigurationValidator
{
    public IReadOnlyList<ConfigurationDiagnostic> Validate(ConfigurationDocument document) => JsonEditPlan.Build(document).Problems;
}

public static class JsonFormat
{
    /// <summary>JSON names are case-sensitive.</summary>
    public static ConfigurationFormatDefinition Create() =>
        new(ConfigFormat.Json, "JSON", StringComparer.Ordinal, new JsonParser(), new JsonWriter(), new JsonValidator());
}
