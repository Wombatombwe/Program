using ConfigMind.Application.Configuration.Engine;
using ConfigMind.Domain.Configuration;
using ConfigMind.Domain.Configuration.Documents;

namespace ConfigMind.Application.Configuration.Formats.Xml;

/// <summary>Replaces changed values in place and adds new attributes and elements at the end of their element.</summary>
public sealed class XmlWriter : IConfigurationWriter
{
    public string Write(ConfigurationDocument document, ICollection<string> notes)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(notes);

        var plan = XmlEditPlan.Build(document);
        if (plan.Problems.Any(p => p.IsCritical))
        {
            throw new InvalidOperationException("The XML document has edits that cannot be written; validate it first.");
        }

        foreach (var note in plan.Notes)
        {
            notes.Add(note);
        }

        return TextEdits.Apply(document.OriginalText, plan.Edits);
    }
}

/// <summary>Refuses names that are not XML names, characters XML cannot hold, and names that would repeat.</summary>
public sealed class XmlValidator : IConfigurationValidator
{
    public IReadOnlyList<ConfigurationDiagnostic> Validate(ConfigurationDocument document) => XmlEditPlan.Build(document).Problems;
}

public static class XmlFormat
{
    /// <summary>XML names are case-sensitive.</summary>
    public static ConfigurationFormatDefinition Create() =>
        new(ConfigFormat.Xml, "XML", StringComparer.Ordinal, new XmlParser(), new XmlWriter(), new XmlValidator());
}
