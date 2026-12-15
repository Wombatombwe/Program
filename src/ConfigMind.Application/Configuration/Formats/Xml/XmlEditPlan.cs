using System.Text;
using ConfigMind.Application.Configuration.Engine;
using ConfigMind.Domain.Configuration.Documents;

namespace ConfigMind.Application.Configuration.Formats.Xml;

/// <summary>
/// Works out the text edits for an XML document and the reasons an edit cannot be written. The validator
/// reports <see cref="Problems"/>; the writer applies <see cref="Edits"/>.
/// </summary>
internal sealed class XmlEditPlan
{
    private readonly ConfigurationDocument _document;
    private readonly string _text;
    private readonly XmlLayout _layout;
    private readonly string _eol;
    private readonly string _unit;
    private readonly char _quote;

    private XmlEditPlan(ConfigurationDocument document)
    {
        _document = document;
        _text = document.OriginalText;
        _layout = XmlParser.ParseLayout(_text);
        _eol = document.Layout.LineEnding;
        _unit = DetectIndentUnit();
        _quote = _layout.Elements.SelectMany(e => e.Attributes).Select(a => a.Quote).FirstOrDefault('"');
    }

    public List<TextEdit> Edits { get; } = [];

    public List<ConfigurationDiagnostic> Problems { get; } = [];

    public List<string> Notes { get; } = [];

    public static XmlEditPlan Build(ConfigurationDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);

        var plan = new XmlEditPlan(document);
        plan.PlanValueEdits();
        plan.PlanAdditions();
        return plan;
    }

    private void PlanValueEdits()
    {
        foreach (var entry in _document.AllEntries.Where(e => !e.IsNew && e.IsModified))
        {
            if (!XmlTreeReader.IsAllowedText(entry.Value))
            {
                Problems.Add(ConfigurationDiagnostic.Critical(entry.Line, 0,
                    $"Значение «{entry.Key}» содержит символы, недопустимые в XML (например, нулевой)."));
                continue;
            }

            var target = _layout.Targets[entry.ValueSpan!.Value.Start];
            if (target.Attribute is { } attribute)
            {
                Edits.Add(new TextEdit(attribute.ValueStart, attribute.ValueEnd - attribute.ValueStart,
                    EscapeAttribute(entry.Value, attribute.Quote), Edits.Count));
                continue;
            }

            var element = target.Element;
            if (!element.HasSimpleContent)
            {
                Problems.Add(ConfigurationDiagnostic.Critical(entry.Line, 0,
                    $"Текст «{entry.Key}» перемежается комментариями: такое значение пока можно только просматривать."));
                continue;
            }

            if (element.IsSelfClosing)
            {
                Edits.Add(new TextEdit(element.StartTagEnd - 2, 2, ">" + EscapeText(entry.Value) + "</" + element.Name + ">", Edits.Count));
            }
            else if (element.Texts is [{ IsCData: true } cdata])
            {
                if (entry.Value.Contains("]]>", StringComparison.Ordinal) || entry.Value.Contains('\r', StringComparison.Ordinal))
                {
                    Problems.Add(ConfigurationDiagnostic.Critical(entry.Line, 0,
                        $"Значение «{entry.Key}» записано в разделе CDATA: в нём не может быть «]]>» или символа возврата каретки."));
                    continue;
                }

                Edits.Add(new TextEdit(cdata.Start, cdata.End - cdata.Start, entry.Value, Edits.Count));
            }
            else
            {
                Edits.Add(new TextEdit(element.StartTagEnd, element.EndTagStart - element.StartTagEnd, EscapeText(entry.Value), Edits.Count));
            }
        }
    }

    private void PlanAdditions()
    {
        var existing = _document.Sections.Where(s => !s.IsNew).ToList();
        if (_layout.Elements.Count == 0)
        {
            return; // the file did not read; the engine refuses to write it before asking us
        }

        if (existing.Count != _layout.Elements.Count)
        {
            throw new InvalidOperationException("The document does not match its original XML text.");
        }

        var pending = new Dictionary<int, Pending>();
        Pending PendingFor(int index) => pending.TryGetValue(index, out var p) ? p : pending[index] = new Pending();

        for (var i = 0; i < existing.Count; i++)
        {
            foreach (var entry in existing[i].Entries.Where(e => e.IsNew))
            {
                if (CheckNewEntry(entry))
                {
                    PendingFor(i).Add(entry);
                }
            }
        }

        foreach (var section in _document.Sections.Where(s => s.IsNew))
        {
            var segments = section.Name.Split(XmlParser.PathSeparator);
            var (index, depth) = FindAncestor(existing, segments);
            if (segments[depth..].Any(s => !XmlTreeReader.IsPlainName(s)))
            {
                Problems.Add(ConfigurationDiagnostic.Critical(0, 0,
                    $"Элемент «{section.Name}» нельзя создать: каждая новая часть пути через «/» должна быть именем XML без [ ] и двоеточия."));
                continue;
            }

            var target = PendingFor(index);
            foreach (var segment in segments[depth..])
            {
                target = target.Child(segment);
            }

            foreach (var entry in section.Entries.Where(CheckNewEntry))
            {
                target.Add(entry);
            }
        }

        foreach (var (index, additions) in pending.OrderBy(p => p.Key))
        {
            var element = _layout.Elements[index];
            var name = existing[index].Name;
            if (!CheckNames(element, additions, name))
            {
                continue;
            }

            Insert(element, additions);
            Notes.Add(name.Length == 0
                ? $"Новые параметры добавлены в конец корневого элемента <{element.Name}>."
                : $"Новые параметры добавлены в конец элемента «{name}».");
        }
    }

    private bool CheckNewEntry(ConfigurationEntry entry)
    {
        var isAttribute = entry.Key.StartsWith(XmlParser.AttributePrefix);
        var name = isAttribute ? entry.Key[1..] : entry.Key;
        if (!XmlTreeReader.IsPlainName(name))
        {
            Problems.Add(ConfigurationDiagnostic.Critical(0, 0, entry.Key == XmlParser.TextKey
                ? "Текст можно добавить только элементу, у которого он уже есть."
                : $"«{entry.Key}» нельзя добавить: имя должно быть именем XML (буквы, цифры, «_», «-», «.»; без пробелов, [ ] и двоеточия), атрибут — с «@» в начале."));
            return false;
        }

        if (!XmlTreeReader.IsAllowedText(entry.Value))
        {
            Problems.Add(ConfigurationDiagnostic.Critical(0, 0,
                $"Значение «{entry.Key}» содержит символы, недопустимые в XML (например, нулевой)."));
            return false;
        }

        return true;
    }

    /// <summary>The deepest existing element on the new section's path, and how many path segments it covers.</summary>
    private (int Index, int Depth) FindAncestor(List<ConfigurationSection> existing, string[] segments)
    {
        for (var depth = segments.Length - 1; depth > 0; depth--)
        {
            var prefix = string.Join(XmlParser.PathSeparator, segments[..depth]);
            var index = existing.FindLastIndex(s => _document.NameComparer.Equals(s.Name, prefix));
            if (index >= 0)
            {
                return (index, depth);
            }
        }

        return (0, 0);
    }

    private bool CheckNames(XmlElementNode element, Pending additions, string sectionName)
    {
        var ok = true;
        foreach (var (path, name) in additions.Clashes(element.Attributes.Select(a => a.Name), element.Children.Select(c => c.Name), sectionName))
        {
            Problems.Add(ConfigurationDiagnostic.Critical(0, 0, path.Length == 0
                ? $"«{name}» уже есть в корневом элементе: второй такой атрибут или элемент не добавлен."
                : $"«{name}» уже есть в элементе «{path}»: второй такой атрибут или элемент не добавлен."));
            ok = false;
        }

        if (additions.HasElements && element.Children.Count == 0 && element.HasNonBlankText)
        {
            Problems.Add(ConfigurationDiagnostic.Critical(0, 0,
                $"В элемент «{(sectionName.Length == 0 ? element.Name : sectionName)}» с текстом нельзя добавить вложенные элементы."));
            ok = false;
        }

        return ok;
    }

    private void Insert(XmlElementNode element, Pending additions)
    {
        var attributes = additions.RenderAttributes(this);
        if (attributes.Length > 0)
        {
            Edits.Add(new TextEdit(element.AttributesEnd, 0, attributes, Edits.Count));
        }

        if (!additions.HasElements)
        {
            return;
        }

        var lineIndent = Indent(_layout.Lines.LineStart(element.Start));
        if (element.IsSelfClosing)
        {
            Edits.Add(new TextEdit(element.StartTagEnd - 2, 2,
                ">" + _eol + Lines(additions, lineIndent + _unit) + lineIndent + "</" + element.Name + ">", Edits.Count));
            return;
        }

        var endLine = _layout.Lines.LineStart(element.EndTagStart);
        if (endLine > element.Start && IsBlank(endLine, element.EndTagStart))
        {
            var childIndent = Indent(endLine) + _unit;
            if (element.Children.Count > 0)
            {
                var firstLine = _layout.Lines.LineStart(element.Children[0].Start);
                if (firstLine > element.Start && IsBlank(firstLine, element.Children[0].Start))
                {
                    childIndent = Indent(firstLine);
                }
            }

            Edits.Add(new TextEdit(endLine, 0, Lines(additions, childIndent), Edits.Count));
        }
        else if (element.Children.Count == 0 && element.StartTagEnd == element.EndTagStart)
        {
            Edits.Add(new TextEdit(element.StartTagEnd, 0, _eol + Lines(additions, lineIndent + _unit) + lineIndent, Edits.Count));
        }
        else
        {
            Edits.Add(new TextEdit(element.EndTagStart, 0, string.Concat(additions.RenderElements(this, indent: null)), Edits.Count));
        }
    }

    private string Lines(Pending additions, string indent)
    {
        var builder = new StringBuilder();
        foreach (var element in additions.RenderElements(this, indent))
        {
            builder.Append(indent).Append(element).Append(_eol);
        }

        return builder.ToString();
    }

    private string Attribute(string name, string value) => " " + name + "=" + _quote + EscapeAttribute(value, _quote) + _quote;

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

    /// <summary>How much one level indents, from the first element whose children are on their own lines; two spaces otherwise.</summary>
    private string DetectIndentUnit()
    {
        foreach (var element in _layout.Elements)
        {
            if (element.Children.Count == 0)
            {
                continue;
            }

            var child = element.Children[0];
            var childLine = _layout.Lines.LineStart(child.Start);
            var endLine = _layout.Lines.LineStart(element.EndTagStart);
            if (childLine > element.Start && endLine > child.Start && IsBlank(childLine, child.Start) && IsBlank(endLine, element.EndTagStart))
            {
                var outer = Indent(endLine);
                var inner = Indent(childLine);
                if (inner.Length > outer.Length && inner.StartsWith(outer, StringComparison.Ordinal))
                {
                    return inner[outer.Length..];
                }
            }
        }

        return "  ";
    }

    /// <summary>Text content: markup characters escaped; a carriage return as a reference so it is not read as a line break.</summary>
    internal static string EscapeText(string value) => value
        .Replace("&", "&amp;", StringComparison.Ordinal)
        .Replace("<", "&lt;", StringComparison.Ordinal)
        .Replace(">", "&gt;", StringComparison.Ordinal)
        .Replace("\r", "&#13;", StringComparison.Ordinal);

    /// <summary>Attribute values: also the quote, and tabs and line breaks, which a reader would otherwise turn into spaces.</summary>
    internal static string EscapeAttribute(string value, char quote) => EscapeText(value)
        .Replace(quote == '"' ? "\"" : "'", quote == '"' ? "&quot;" : "&apos;", StringComparison.Ordinal)
        .Replace("\t", "&#9;", StringComparison.Ordinal)
        .Replace("\n", "&#10;", StringComparison.Ordinal);

    /// <summary>New attributes, values and nested elements waiting to be written into one element.</summary>
    private sealed class Pending
    {
        private readonly List<ConfigurationEntry> _attributes = [];
        private readonly List<ConfigurationEntry> _values = [];
        private readonly List<(string Name, Pending Value)> _children = [];

        public bool HasElements => _values.Count > 0 || _children.Count > 0;

        public void Add(ConfigurationEntry entry)
        {
            if (entry.Key.StartsWith(XmlParser.AttributePrefix))
            {
                _attributes.Add(entry);
            }
            else
            {
                _values.Add(entry);
            }
        }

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

        /// <summary>Names that would appear twice: against the existing attributes and children, then inside new elements.</summary>
        public IEnumerable<(string Path, string Name)> Clashes(IEnumerable<string> attributes, IEnumerable<string> children, string path)
        {
            var takenAttributes = new HashSet<string>(attributes, StringComparer.Ordinal);
            foreach (var entry in _attributes.Where(a => !takenAttributes.Add(a.Key[1..])))
            {
                yield return (path, entry.Key);
            }

            var takenChildren = new HashSet<string>(children, StringComparer.Ordinal);
            foreach (var name in _values.Select(v => v.Key).Concat(_children.Select(c => c.Name)).Where(n => !takenChildren.Add(n)))
            {
                yield return (path, name);
            }

            foreach (var (name, child) in _children)
            {
                foreach (var clash in child.Clashes([], [], path.Length == 0 ? name : path + XmlParser.PathSeparator + name))
                {
                    yield return clash;
                }
            }
        }

        public string RenderAttributes(XmlEditPlan plan) => string.Concat(_attributes.Select(a => plan.Attribute(a.Key[1..], a.Value)));

        /// <summary>Each new element as text. <paramref name="indent"/> null writes nested elements on one line.</summary>
        public List<string> RenderElements(XmlEditPlan plan, string? indent)
        {
            var elements = _values.Select(v => "<" + v.Key + ">" + EscapeText(v.Value) + "</" + v.Key + ">").ToList();
            foreach (var (name, child) in _children)
            {
                var open = "<" + name + child.RenderAttributes(plan);
                if (!child.HasElements)
                {
                    elements.Add(open + " />");
                    continue;
                }

                var innerIndent = indent is null ? null : indent + plan._unit;
                var inner = child.RenderElements(plan, innerIndent);
                elements.Add(indent is null
                    ? open + ">" + string.Concat(inner) + "</" + name + ">"
                    : open + ">" + plan._eol + string.Concat(inner.Select(e => innerIndent + e + plan._eol)) + indent + "</" + name + ">");
            }

            return elements;
        }
    }
}
