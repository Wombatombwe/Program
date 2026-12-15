using System.Globalization;
using System.Text;
using ConfigMind.Application.Configuration.Engine;
using ConfigMind.Domain.Configuration.Documents;

namespace ConfigMind.Application.Configuration.Formats.Json;

/// <summary>
/// Works out the text edits for a JSON document and the reasons an edit cannot be written. The validator
/// reports <see cref="Problems"/>; the writer applies <see cref="Edits"/>. Both read the original text again,
/// so the document model needs no JSON-specific state.
/// </summary>
internal sealed class JsonEditPlan
{
    private readonly ConfigurationDocument _document;
    private readonly string _text;
    private readonly JsonLayout _layout;
    private readonly string _eol;
    private readonly string _unit;
    private readonly string _colon;

    private JsonEditPlan(ConfigurationDocument document)
    {
        _document = document;
        _text = document.OriginalText;
        _layout = JsonParser.ParseLayout(_text);
        _eol = document.Layout.LineEnding;
        _unit = DetectIndentUnit();
        _colon = DetectColon();
    }

    public List<TextEdit> Edits { get; } = [];

    public List<ConfigurationDiagnostic> Problems { get; } = [];

    public List<string> Notes { get; } = [];

    public static JsonEditPlan Build(ConfigurationDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);

        var plan = new JsonEditPlan(document);
        plan.PlanValueEdits();
        plan.PlanAdditions();
        return plan;
    }

    private void PlanValueEdits()
    {
        foreach (var entry in _document.AllEntries.Where(e => !e.IsNew && e.IsModified))
        {
            var span = entry.ValueSpan!.Value;
            if (span.Start > 0 && _text[span.Start - 1] == '"')
            {
                Edits.Add(new TextEdit(span.Start, span.Length, Escape(entry.Value), Edits.Count));
            }
            else if (_text[span.Start] == '[')
            {
                if (JsonTreeReader.TryReadValue(entry.Value) is not { Kind: JsonNodeKind.Array } array || array.IsArrayOfObjects)
                {
                    Problems.Add(ConfigurationDiagnostic.Critical(entry.Line, 0,
                        $"Значение «{entry.Key}» — список JSON: новое значение должно быть списком вида [1, 2] или [\"a\", \"b\"]."));
                    continue;
                }

                Edits.Add(new TextEdit(span.Start, span.Length, entry.Value, Edits.Count));
            }
            else if (JsonNumbers.IsLiteral(entry.Value))
            {
                Edits.Add(new TextEdit(span.Start, span.Length, entry.Value, Edits.Count));
            }
            else
            {
                Problems.Add(ConfigurationDiagnostic.Critical(entry.Line, 0,
                    $"Значение «{entry.Key}» в файле записано без кавычек (число, true, false или null): новое значение тоже должно быть числом, true, false или null."));
            }
        }
    }

    private void PlanAdditions()
    {
        var existing = _document.Sections.Where(s => !s.IsNew).ToList();
        if (existing.Count != _layout.Objects.Count)
        {
            throw new InvalidOperationException("The document does not match its original JSON text.");
        }

        var pending = new Dictionary<int, Pending>();
        Pending PendingFor(int index) => pending.TryGetValue(index, out var p) ? p : pending[index] = new Pending();

        for (var i = 0; i < existing.Count; i++)
        {
            foreach (var entry in existing[i].Entries.Where(e => e.IsNew))
            {
                if (_layout.Objects[i] is null)
                {
                    Problems.Add(ConfigurationDiagnostic.Critical(0, 0,
                        $"Параметр «{entry.Key}» добавить некуда: корень файла не объект JSON."));
                    continue;
                }

                PendingFor(i).AddEntry(entry);
            }
        }

        foreach (var section in _document.Sections.Where(s => s.IsNew))
        {
            var segments = section.Name.Split('.');
            var (index, depth) = FindAncestor(existing, segments);
            if (segments[depth..].Any(s => s.Length == 0 || s.AsSpan().IndexOfAny('[', ']') >= 0))
            {
                Problems.Add(ConfigurationDiagnostic.Critical(0, 0,
                    $"Объект «{section.Name}» нельзя создать: части имени через точку не должны быть пустыми, а новые части — содержать [ ] (списки создаются только в самом файле)."));
                continue;
            }

            if (_layout.Objects[index] is null)
            {
                Problems.Add(ConfigurationDiagnostic.Critical(0, 0,
                    $"Объект «{section.Name}» добавить некуда: корень файла не объект JSON."));
                continue;
            }

            var target = PendingFor(index);
            foreach (var segment in segments[depth..])
            {
                target = target.Child(segment);
            }

            foreach (var entry in section.Entries)
            {
                target.AddEntry(entry);
            }
        }

        foreach (var (index, additions) in pending.OrderBy(p => p.Key))
        {
            var obj = _layout.Objects[index]!;
            var name = existing[index].Name;
            if (!CheckNames(obj, additions, name))
            {
                continue;
            }

            Insert(obj, additions);
            Notes.Add(name.Length == 0
                ? "Новые параметры добавлены в конец корневого объекта."
                : $"Новые параметры добавлены в конец объекта «{name}».");
        }

        if (pending.Values.Any(p => p.HasLiteralValues()))
        {
            Notes.Add("Значения новых параметров, похожие на числа, true, false или null, записаны без кавычек; остальные — строками.");
        }
    }

    /// <summary>The deepest existing object on the new section's path, and how many path segments it covers.</summary>
    private (int Index, int Depth) FindAncestor(List<ConfigurationSection> existing, string[] segments)
    {
        for (var depth = segments.Length - 1; depth > 0; depth--)
        {
            var prefix = string.Join('.', segments[..depth]);
            var index = existing.FindLastIndex(s => _document.NameComparer.Equals(s.Name, prefix));
            if (index >= 0)
            {
                return (index, depth);
            }
        }

        return (0, 0);
    }

    private bool CheckNames(JsonNode obj, Pending additions, string sectionName)
    {
        var ok = true;
        foreach (var (path, name) in additions.Clashes(obj.Members.Select(m => m.Name), sectionName))
        {
            Problems.Add(ConfigurationDiagnostic.Critical(0, 0, path.Length == 0
                ? $"Имя «{name}» уже есть в корневом объекте (как вложенный объект, список или новый параметр): второе такое имя не добавлено."
                : $"Имя «{name}» уже есть в объекте «{path}» (как вложенный объект, список или новый параметр): второе такое имя не добавлено."));
            ok = false;
        }

        return ok;
    }

    private void Insert(JsonNode obj, Pending additions)
    {
        var close = obj.End - 1;
        var closeLine = _layout.Lines.LineStart(close);
        var closeOnOwnLine = closeLine > obj.Start && IsBlank(closeLine, close);
        var closeIndent = Indent(closeLine);

        if (obj.Members.Count == 0)
        {
            if (closeOnOwnLine)
            {
                Edits.Add(new TextEdit(closeLine, 0, Lines(additions, closeIndent + _unit, trailingComma: false), Edits.Count));
            }
            else
            {
                var indent = Indent(_layout.Lines.LineStart(obj.Start));
                var body = Lines(additions, indent + _unit, trailingComma: false);
                Edits.Add(new TextEdit(obj.Start + 1, 0, _eol + body + indent, Edits.Count));
            }

            return;
        }

        var last = obj.Members[^1].Value;
        if (closeOnOwnLine)
        {
            var first = obj.Members[0];
            var firstLine = _layout.Lines.LineStart(first.NameStart);
            var memberIndent = IsBlank(firstLine, first.NameStart) && firstLine > obj.Start ? Indent(firstLine) : closeIndent + _unit;
            if (obj.TrailingComma is null)
            {
                Edits.Add(new TextEdit(last.End, 0, ",", Edits.Count));
            }

            Edits.Add(new TextEdit(closeLine, 0, Lines(additions, memberIndent, trailingComma: obj.TrailingComma is not null), Edits.Count));
            return;
        }

        var inline = string.Join(", ", additions.Render(this, indent: null));
        Edits.Add(obj.TrailingComma is { } comma
            ? new TextEdit(comma + 1, 0, " " + inline + ",", Edits.Count)
            : new TextEdit(last.End, 0, ", " + inline, Edits.Count));
    }

    private string Lines(Pending additions, string indent, bool trailingComma)
    {
        var members = additions.Render(this, indent);
        var builder = new StringBuilder();
        for (var i = 0; i < members.Count; i++)
        {
            builder.Append(indent).Append(members[i]);
            if (i < members.Count - 1 || trailingComma)
            {
                builder.Append(',');
            }

            builder.Append(_eol);
        }

        return builder.ToString();
    }

    private string Member(string name, string renderedValue) => Quote(name) + _colon + renderedValue;

    /// <summary>A value for a new key: numbers, true, false and null without quotes, everything else as a string.</summary>
    private static string NewValue(string value) => JsonNumbers.IsLiteral(value) ? value : Quote(value);

    private bool IsBlank(int from, int to)
    {
        for (var i = from; i < to; i++)
        {
            if (_text[i] is not (' ' or '\t'))
            {
                return false;
            }
        }

        return true;
    }

    private string Indent(int lineStart)
    {
        var end = lineStart;
        while (end < _text.Length && _text[end] is ' ' or '\t')
        {
            end++;
        }

        return _text[lineStart..end];
    }

    /// <summary>How much one level indents, from the first multi-line object; two spaces when nothing shows it.</summary>
    private string DetectIndentUnit()
    {
        foreach (var obj in _layout.Objects)
        {
            if (obj is not { Members.Count: > 0 })
            {
                continue;
            }

            var close = obj.End - 1;
            var closeLine = _layout.Lines.LineStart(close);
            var firstLine = _layout.Lines.LineStart(obj.Members[0].NameStart);
            if (closeLine > obj.Start && firstLine > obj.Start && IsBlank(closeLine, close) && IsBlank(firstLine, obj.Members[0].NameStart))
            {
                var outer = Indent(closeLine);
                var inner = Indent(firstLine);
                if (inner.Length > outer.Length && inner.StartsWith(outer, StringComparison.Ordinal))
                {
                    return inner[outer.Length..];
                }
            }
        }

        return "  ";
    }

    /// <summary>The text between a name and its value in the first member ("": ", ":", " : "), when it is that simple.</summary>
    private string DetectColon()
    {
        var obj = _layout.Objects.FirstOrDefault(o => o is { Members.Count: > 0 });
        if (obj is null)
        {
            return ": ";
        }

        var member = obj.Members[0];
        var between = _text[member.NameEnd..member.Value.Start];
        return between.Trim() == ":" && !between.Contains('\n', StringComparison.Ordinal) && !between.Contains('\r', StringComparison.Ordinal)
            ? between
            : ": ";
    }

    internal static string Quote(string value) => "\"" + Escape(value) + "\"";

    /// <summary>JSON string escaping. Non-ASCII text stays as it is; the engine checks it fits the file's encoding.</summary>
    internal static string Escape(string value)
    {
        var builder = new StringBuilder(value.Length + 8);
        foreach (var c in value)
        {
            _ = c switch
            {
                '"' => builder.Append("\\\""),
                '\\' => builder.Append("\\\\"),
                '\n' => builder.Append("\\n"),
                '\r' => builder.Append("\\r"),
                '\t' => builder.Append("\\t"),
                '\b' => builder.Append("\\b"),
                '\f' => builder.Append("\\f"),
                < ' ' => builder.Append("\\u").Append(((int)c).ToString("x4", CultureInfo.InvariantCulture)),
                _ => builder.Append(c),
            };
        }

        return builder.ToString();
    }

    /// <summary>New keys and new nested objects waiting to be written into one object.</summary>
    private sealed class Pending
    {
        private readonly List<ConfigurationEntry> _entries = [];
        private readonly List<(string Name, Pending Value)> _children = [];

        public void AddEntry(ConfigurationEntry entry) => _entries.Add(entry);

        public Pending Child(string name)
        {
            foreach (var (existing, value) in _children)
            {
                if (string.Equals(existing, name, StringComparison.Ordinal))
                {
                    return value;
                }
            }

            var child = new Pending();
            _children.Add((name, child));
            return child;
        }

        /// <summary>Names that would appear twice in one object: against the existing members, then inside new objects.</summary>
        public IEnumerable<(string Path, string Name)> Clashes(IEnumerable<string> existingNames, string path)
        {
            var taken = new HashSet<string>(existingNames, StringComparer.Ordinal);
            foreach (var name in _entries.Select(e => e.Key).Concat(_children.Select(c => c.Name)))
            {
                if (!taken.Add(name))
                {
                    yield return (path, name);
                }
            }

            foreach (var (name, child) in _children)
            {
                foreach (var clash in child.Clashes([], path.Length == 0 ? name : path + "." + name))
                {
                    yield return clash;
                }
            }
        }

        public bool HasLiteralValues() => _entries.Any(e => JsonNumbers.IsLiteral(e.Value)) || _children.Any(c => c.Value.HasLiteralValues());

        /// <summary>Each member as text. <paramref name="indent"/> null writes nested objects on one line.</summary>
        public List<string> Render(JsonEditPlan plan, string? indent)
        {
            var members = _entries.Select(e => plan.Member(e.Key, NewValue(e.Value))).ToList();
            foreach (var (name, child) in _children)
            {
                var inner = child.Render(plan, indent is null ? null : indent + plan._unit);
                string body;
                if (inner.Count == 0)
                {
                    body = "{}";
                }
                else if (indent is null)
                {
                    body = "{ " + string.Join(", ", inner) + " }";
                }
                else
                {
                    var innerIndent = indent + plan._unit;
                    body = "{" + plan._eol + string.Join("," + plan._eol, inner.Select(m => innerIndent + m)) + plan._eol + indent + "}";
                }

                members.Add(plan.Member(name, body));
            }

            return members;
        }
    }
}
