using ConfigMind.Application.Configuration.Engine;
using ConfigMind.Domain.Configuration.Documents;

namespace ConfigMind.Application.Configuration.Formats.Xml;

/// <summary>
/// Reads XML into sections and entries. The root element is the global section; an element with attributes
/// or child elements is a section named by its path ("Graphics", "Graphics/Shadows", "add[2]" when a name
/// repeats). Attributes are entries named "@name"; an element with only text is an entry named after it;
/// the text of an element that also has attributes is the entry "#text". Never throws on bad input.
/// </summary>
public sealed class XmlParser : IConfigurationParser
{
    public const string TextKey = "#text";
    public const char AttributePrefix = '@';
    public const char PathSeparator = '/';

    public ParsedConfiguration Parse(string text) => ParseLayout(text).Parsed;

    internal static XmlLayout ParseLayout(string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        var lines = new LineIndex(text);
        var (root, error) = XmlTreeReader.Read(text);
        var global = new ConfigurationSection(string.Empty, 0, null);
        if (error is not null)
        {
            var (line, column) = lines.Locate(error.Position);
            return new XmlLayout(
                new ParsedConfiguration([global], [ConfigurationDiagnostic.Critical(line, column, error.Message + " Файл открыт только для просмотра.")]),
                [],
                new Dictionary<int, XmlValueTarget>(),
                lines);
        }

        var walker = new Walker(lines);
        walker.Sections.Add(global);
        walker.Elements.Add(root!);
        walker.AddContent(root!, global, string.Empty);
        return new XmlLayout(new ParsedConfiguration(walker.Sections, walker.Diagnostics), walker.Elements, walker.Targets, lines);
    }

    /// <summary>Where the value of an element's text is: inside the content, or at "/&gt;" of an empty element.</summary>
    internal static TextSpan ContentSpan(XmlElementNode element) => element.IsSelfClosing
        ? new TextSpan(element.StartTagEnd - 2, 0)
        : new TextSpan(element.StartTagEnd, element.EndTagStart - element.StartTagEnd);

    private sealed class Walker(LineIndex lines)
    {
        public List<ConfigurationSection> Sections { get; } = [];

        public List<XmlElementNode> Elements { get; } = [];

        public List<ConfigurationDiagnostic> Diagnostics { get; } = [];

        public Dictionary<int, XmlValueTarget> Targets { get; } = [];

        public void AddContent(XmlElementNode element, ConfigurationSection section, string path)
        {
            foreach (var attribute in element.Attributes)
            {
                var span = new TextSpan(attribute.ValueStart, attribute.ValueEnd - attribute.ValueStart);
                Targets[span.Start] = new XmlValueTarget(element, attribute);
                section.AddParsed(new ConfigurationEntry(AttributePrefix + attribute.Name, attribute.Value,
                    lines.Locate(attribute.NameStart).Line, span, new TextSpan(attribute.NameStart, attribute.ValueEnd + 1 - attribute.NameStart)));
            }

            if (element.Children.Count == 0)
            {
                if (element.HasText)
                {
                    section.AddParsed(TextEntry(TextKey, element));
                }

                return;
            }

            if (element.HasNonBlankText)
            {
                var (line, column) = lines.Locate(element.Texts.First(t => t.IsCData || !string.IsNullOrWhiteSpace(t.Value)).Start);
                Diagnostics.Add(ConfigurationDiagnostic.Warning(line, column,
                    $"В элементе <{element.Name}> текст стоит между вложенными элементами: он сохранится, но не показывается."));
            }

            var counts = element.Children.GroupBy(c => c.Name, StringComparer.Ordinal).ToDictionary(g => g.Key, g => g.Count(), StringComparer.Ordinal);
            var seen = new Dictionary<string, int>(StringComparer.Ordinal);
            foreach (var child in element.Children)
            {
                var index = seen[child.Name] = seen.GetValueOrDefault(child.Name) + 1;
                var key = counts[child.Name] > 1 ? $"{child.Name}[{index}]" : child.Name;
                if (child.Attributes.Count == 0 && child.Children.Count == 0)
                {
                    section.AddParsed(TextEntry(key, child));
                    continue;
                }

                var childPath = path.Length == 0 ? key : path + PathSeparator + key;
                var childSection = new ConfigurationSection(childPath, lines.Locate(child.Start).Line, new TextSpan(child.Start, child.End - child.Start));
                Sections.Add(childSection);
                Elements.Add(child);
                AddContent(child, childSection, childPath);
            }
        }

        private ConfigurationEntry TextEntry(string key, XmlElementNode element)
        {
            var span = ContentSpan(element);
            Targets[span.Start] = new XmlValueTarget(element, null);
            return new ConfigurationEntry(key, element.TextValue, lines.Locate(element.Start).Line, span,
                new TextSpan(element.Start, element.End - element.Start));
        }
    }
}

/// <summary>What an entry's value is: an attribute, or the text of an element.</summary>
internal sealed record XmlValueTarget(XmlElementNode Element, XmlAttributeNode? Attribute);

/// <summary>A parse with the element behind each section and the target behind each value position.</summary>
internal sealed record XmlLayout(
    ParsedConfiguration Parsed,
    IReadOnlyList<XmlElementNode> Elements,
    IReadOnlyDictionary<int, XmlValueTarget> Targets,
    LineIndex Lines);
