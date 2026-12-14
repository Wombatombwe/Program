# INI files in games

- Date: 2026-12-14
- Purpose: decide how ConfigMind reads and writes INI files (Stage 4).

## Sources

- Windows profile API, GetPrivateProfileString:
  https://learn.microsoft.com/en-us/windows/win32/api/winbase/nf-winbase-getprivateprofilestring (accessed 2026-12-14)
- Unreal Engine, Configuration Files:
  https://dev.epicgames.com/documentation/en-us/unreal-engine/configuration-files-in-unreal-engine (accessed 2026-12-14)
- INI file overview: https://en.wikipedia.org/wiki/INI_file (accessed 2026-12-14)

## What games write

- `[Section]` headers and `key=value` lines. Windows' own API compares section and key names without case;
  ConfigMind does the same.
- Whole-line comments with `;`, sometimes `#`.
- Keys may contain spaces (Bethesda: `bFull Screen=1`) and dots (Unreal: `sg.ResolutionQuality=3`).
- Unreal Engine section names can be paths (`[/Script/Engine.GameUserSettings]`), and keys can start with array
  operators `+`, `-`, `.`, `!`, which repeat the same key on purpose.
- Values can contain `;` and `#` (file names, command lines), so ConfigMind does **not** treat text after the
  value as an inline comment. Quotes are part of the value and are kept as written.
- Encodings seen: UTF-8 without BOM, UTF-8 with BOM, UTF-16 LE with BOM (Unreal on Windows), and legacy single-byte
  code pages. Line endings are usually CRLF.

## Decisions

| Case | Behaviour |
| --- | --- |
| Blank line, `;` or `#` comment | Kept as is |
| `[Name]` | Section; spaces inside the brackets trimmed; text after `]` other than a comment is a warning |
| `[Name` without `]` | Critical: writing refused |
| `key = value` | Key and value trimmed; spacing around them kept on write |
| Line without `=` | Warning with line and column; line kept as is |
| `=value` (empty key) | Warning; line kept as is |
| Same key twice in a section (not an Unreal array operation) | Warning; the last one is the effective value and the one edited |
| Same section twice | Warning; keys are read from all copies |
| NUL character | Critical: probably binary or damaged |
| New key | After the last key of its section, with the file's `=` spacing; header-only section: right after the header |
| New section | At the end of the file after a blank line |
| Value with a line break or leading/trailing spaces | Refused by the validator: INI cannot hold it |
| Character the file encoding cannot hold (Latin-1 files) | Refused |

## Not verified

- No real game files were read in this environment (Linux container); fixtures are hand-written from the
  formats above. Checking the editor on real files on Windows is part of the manual test plan.
