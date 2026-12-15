# XML settings files

- Date: 2026-12-15
- Purpose: decide how ConfigMind reads and writes `.xml` and `.config` settings files (Stage 4).

## Sources

- Extensible Markup Language (XML) 1.0 (Fifth Edition), W3C: https://www.w3.org/TR/xml/ (accessed 2026-12-15)
  - §2.11 end-of-line handling, §3.3.3 attribute-value normalization, §4.6 predefined entities.

## How ConfigMind reads XML

- A small hand-written reader that keeps positions (`System.Xml` readers do not give the spans needed to
  replace one value and keep the rest of the file byte for byte). `XmlConvert` checks names and characters.
- Read: XML declaration, comments, processing instructions, CDATA, the five predefined entities and
  character references, a DOCTYPE without an internal subset.
- Refused (critical, view-only): DOCTYPE with an internal subset or any other entity (no entity expansion),
  malformed markup, duplicate attributes, characters XML forbids, nesting deeper than 256 levels.
- The root element is the global section. An element with attributes or child elements is a section named by its
  path with `/` (`Graphics/Shadows`); repeated names get 1-based indexes (`appSettings/add[2]`).
- Attributes are entries `@name`. An element with only text (or empty) is an entry named after it. The text of an
  element that also has attributes is `#text`. Text between child elements is kept but not shown (warning).
- As XML requires, line breaks in text read as `\n`, and tabs and line breaks in attribute values read as spaces.
- Names are case-sensitive.

## How ConfigMind writes XML

| Case | Behaviour |
| --- | --- |
| Unchanged file | Byte for byte, including the declaration, comments, BOM and encoding (e.g. UTF-16) |
| Attribute value | Only the text between the quotes is replaced; `&`, `<`, `>`, the quote, tab and line breaks are escaped |
| Element text | Only the content is replaced; `&`, `<`, `>` and carriage returns are escaped. An empty `<a/>` becomes `<a>value</a>` |
| CDATA text | Replaced inside the CDATA; a value with `]]>` or a carriage return is refused |
| Text with comments inside | Shown, edit refused |
| New `@name` | Added after the last attribute, with the file's quote character |
| New `name` | Added as `<name>value</name>` at the end of the element, with the file's indentation |
| New section `A/B` | Created as nested elements under the deepest existing element |
| Name that is not a plain XML name (spaces, `:`, `[ ]`), or already exists | Refused |
| Elements added to an element with text | Refused (mixed content) |

## Not verified

- Fixtures are written from the specification, not copied from real game installs.
- The `encoding` in the XML declaration is not read: ConfigMind uses the BOM or UTF-8, else a Latin-1
  fallback that keeps the bytes. Edits with characters that encoding cannot hold are refused.
