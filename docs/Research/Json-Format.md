# JSON settings files

- Date: 2026-12-15
- Purpose: decide how ConfigMind reads and writes `.json` settings files (Stage 4).

## Sources

- RFC 8259, The JavaScript Object Notation (JSON) Data Interchange Format: https://www.rfc-editor.org/rfc/rfc8259 (accessed 2026-12-15)
- Visual Studio Code, JSON with Comments: https://code.visualstudio.com/docs/languages/json#_json-with-comments (accessed 2026-12-15)

## How ConfigMind reads JSON

- A hand-written reader that keeps the position of every value (System.Text.Json does not give positions
  that let us replace one value and keep the rest of the file byte for byte).
- Strict RFC 8259 values, plus what editor and game settings files often have (JSONC): `//` and `/* */`
  comments and trailing commas. Single quotes, unquoted names, `NaN`, hex numbers are errors.
- Every object is a section named by its path: the root object is the global section, `graphics`,
  `graphics.shadows`; objects inside a list are `keybinds[0]`, `keybinds[1]`.
- Strings, numbers, `true`, `false`, `null` are entries. Strings are shown unescaped. A list of plain values
  (or an empty list) is one entry that holds its JSON text, e.g. `[1, 2, 3]`.
- A root that is not an object is one entry named `$` (warning); a root list of objects gives sections `[0]`, `[1]`.
- Names are case-sensitive. A repeated name in one object is a warning; the last one is effective and edited.
- Errors are critical with line and column; the file is view-only. Nesting deeper than 256 levels is an error.

## How ConfigMind writes JSON

| Case | Behaviour |
| --- | --- |
| Unchanged file | Byte for byte, including comments, BOM, line endings |
| String value | Only the text between the quotes is replaced; `"`, `\` and control characters are escaped, other text is kept as is |
| Number / `true` / `false` / `null` | Must stay one of these; anything else is refused (no silent change of type) |
| List of plain values | Must stay such a list; objects and broken lists are refused |
| New key | At the end of its object, with the file's indentation, `:` spacing and trailing-comma style; a comment after the last value stays on its line |
| New value that looks like a number, `true`, `false`, `null` | Written without quotes (formatting note); anything else as a string |
| New section `a.b.c` | Created as nested objects under the deepest object that exists |
| Name that is already in the object | Refused |
| New section with `[ ]` or empty parts in the new part of its name | Refused: lists are not created |
| Root that is not an object | Value can be edited, nothing can be added |

## Not verified

- Fixtures are written from the formats above, not copied from real game installs.
- Path names are joined with `.`: a key that itself contains a dot can read like a nested path. Such clashes
  are reported as repeated sections.
