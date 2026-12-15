using ConfigMind.Application.Configuration.Engine;
using ConfigMind.Domain.Configuration.Documents;

namespace ConfigMind.Application.Configuration.Formats.Json;

/// <summary>
/// Reads JSON into sections and entries. Every object is a section named by its path ("graphics",
/// "graphics.shadows", "profiles[0]"); the root object is the global section. Scalars are entries;
/// an array of scalars is one entry holding the array's JSON text. Never throws on bad input.
/// </summary>
public sealed class JsonParser : IConfigurationParser
{
    /// <summary>The entry that holds a root value that is not an object (rare: most settings files are objects).</summary>
    public const string RootValueKey = "$";

    public ParsedConfiguration Parse(string text) => ParseLayout(text).Parsed;

    /// <summary>The parsed configuration plus, for each section in order, the object it came from.</summary>
    internal static JsonLayout ParseLayout(string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        var lines = new LineIndex(text);
        var (root, error) = JsonTreeReader.Read(text);
        var global = new ConfigurationSection(string.Empty, 0, null);
        if (error is not null)
        {
            var (line, column) = lines.Locate(error.Position);
            return new JsonLayout(
                new ParsedConfiguration([global], [ConfigurationDiagnostic.Critical(line, column, error.Message + " Файл открыт только для просмотра.")]),
                [null],
                root,
                lines);
        }

        var walker = new Walker(text, lines);
        walker.Walk(root!, global);
        return new JsonLayout(new ParsedConfiguration(walker.Sections, walker.Diagnostics), walker.Objects, root, lines);
    }

    private sealed class Walker(string text, LineIndex lines)
    {
        private readonly Dictionary<string, ConfigurationSection> _firstSection = new(StringComparer.Ordinal);

        public List<ConfigurationSection> Sections { get; } = [];

        public List<JsonNode?> Objects { get; } = [];

        public List<ConfigurationDiagnostic> Diagnostics { get; } = [];

        public void Walk(JsonNode root, ConfigurationSection global)
        {
            Sections.Add(global);
            if (root.Kind == JsonNodeKind.Object)
            {
                Objects.Add(root);
                _firstSection[string.Empty] = global;
                AddMembers(root, global, string.Empty);
                return;
            }

            Objects.Add(null);
            if (root.IsArrayOfObjects)
            {
                AddArrayOfObjects(root, string.Empty);
                return;
            }

            global.AddParsed(Entry(RootValueKey, root, root.Start));
            Diagnostics.Add(ConfigurationDiagnostic.Warning(lines.Locate(root.Start).Line, 1,
                "Корень файла не объект: значение можно изменить, но новые параметры добавить нельзя."));
        }

        private void AddMembers(JsonNode obj, ConfigurationSection section, string path)
        {
            var firstEntry = new Dictionary<string, ConfigurationEntry>(StringComparer.Ordinal);
            var seen = new Dictionary<string, int>(StringComparer.Ordinal);
            foreach (var member in obj.Members)
            {
                var line = lines.Locate(member.NameStart).Line;
                if (seen.TryGetValue(member.Name, out var firstLine))
                {
                    Diagnostics.Add(ConfigurationDiagnostic.Warning(line, lines.Locate(member.NameStart).Column,
                        $"Имя «{member.Name}» повторяется в одном объекте (впервые в строке {firstLine}); большинство программ берут последнее значение."));
                }
                else
                {
                    seen[member.Name] = line;
                }

                var childPath = path.Length == 0 ? member.Name : path + "." + member.Name;
                if (member.Value.Kind == JsonNodeKind.Object)
                {
                    AddObject(member.Value, childPath);
                }
                else if (member.Value.IsArrayOfObjects)
                {
                    AddArrayOfObjects(member.Value, childPath);
                }
                else
                {
                    var entry = Entry(member.Name, member.Value, member.NameStart);
                    if (firstEntry.TryGetValue(member.Name, out var first))
                    {
                        first.IsDuplicate = true;
                        entry.IsDuplicate = true;
                    }
                    else
                    {
                        firstEntry[member.Name] = entry;
                    }

                    section.AddParsed(entry);
                }
            }
        }

        private void AddArrayOfObjects(JsonNode array, string path)
        {
            for (var i = 0; i < array.Items.Count; i++)
            {
                AddObject(array.Items[i], $"{path}[{i}]");
            }
        }

        private void AddObject(JsonNode obj, string path)
        {
            var (line, column) = lines.Locate(obj.Start);
            var section = new ConfigurationSection(path, line, new TextSpan(obj.Start, obj.End - obj.Start));
            if (_firstSection.TryGetValue(path, out var first))
            {
                // Two paths read the same, for example a repeated name or a key with a dot in it.
                first.IsDuplicate = true;
                section.IsDuplicate = true;
                Diagnostics.Add(ConfigurationDiagnostic.Warning(line, column,
                    $"Объект «{path}» встречается в файле больше одного раза; параметры показаны в каждом из них."));
            }
            else
            {
                _firstSection[path] = section;
            }

            Sections.Add(section);
            Objects.Add(obj);
            AddMembers(obj, section, path);
        }

        private ConfigurationEntry Entry(string key, JsonNode value, int start)
        {
            var span = JsonValues.ValueSpan(value);
            var shown = value.Kind == JsonNodeKind.String ? value.Text! : text.Substring(span.Start, span.Length);
            return new ConfigurationEntry(key, shown, lines.Locate(value.Start).Line, span, new TextSpan(start, value.End - start));
        }
    }
}

/// <summary>A parse with the JSON object behind each section (null for a global section that is not an object).</summary>
internal sealed record JsonLayout(ParsedConfiguration Parsed, IReadOnlyList<JsonNode?> Objects, JsonNode? Root, LineIndex Lines);

internal static class JsonValues
{
    /// <summary>Strings: the text between the quotes, so an edit keeps the quotes. Anything else: the whole token.</summary>
    public static TextSpan ValueSpan(JsonNode value) => value.Kind == JsonNodeKind.String
        ? new TextSpan(value.Start + 1, value.End - value.Start - 2)
        : new TextSpan(value.Start, value.End - value.Start);
}

/// <summary>Turns positions into 1-based lines and columns.</summary>
internal sealed class LineIndex
{
    private readonly List<int> _starts = [0];

    public LineIndex(string text)
    {
        foreach (var line in TextLines.Enumerate(text))
        {
            if (line.HasBreak)
            {
                _starts.Add(line.End);
            }
        }
    }

    public (int Line, int Column) Locate(int position)
    {
        var index = _starts.BinarySearch(position);
        if (index < 0)
        {
            index = ~index - 1;
        }

        return (index + 1, position - _starts[index] + 1);
    }

    public int LineStart(int position) => _starts[Locate(position).Line - 1];
}
