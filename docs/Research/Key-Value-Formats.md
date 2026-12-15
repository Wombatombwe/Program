# Line-based key-value formats: CFG, TXT, properties

- Date: 2026-12-14
- Purpose: decide how ConfigMind reads and writes `.cfg`/`.conf`, key-value `.txt` and `.properties` files (Stage 4).

## Sources

- Valve Developer Community, CFG: https://developer.valvesoftware.com/wiki/CFG (accessed 2026-12-14)
- Valve Developer Community, exec: https://developer.valvesoftware.com/wiki/Exec (accessed 2026-12-14)
- Minecraft Wiki, server.properties: https://minecraft.wiki/w/Server.properties (accessed 2026-12-14)
- Java SE, `java.util.Properties.load`: https://docs.oracle.com/en/java/javase/21/docs/api/java.base/java/util/Properties.html (accessed 2026-12-14)

## CFG / CONF

- Source and Quake console files: one command per line, `name value` or `name "value"`. `//` starts a comment,
  also after a command, unless it is inside quotes. Command names ignore case.
- `bind "w" "+forward"`, `alias`, `unbind` and Quake's `set`/`seta` take a first argument that names what is set,
  so ConfigMind keeps it in the key: the key of `bind "w" "+forward"` is `bind "w"`, the value `"+forward"`.
- `exec`, `echo`, `say`, `wait`, `unbindall` are meant to repeat: no duplicate warning for them.
- Many other games use `.cfg`/`.conf` for plain `key=value` lines. A line whose key is followed by `=` is read
  that way, and then `//` is part of the value (URLs).
- Values keep their quotes as written.

## Key-value TXT

- Example: Minecraft `options.txt`, `key:value`, one per line. The key runs to the first `=` or `:`, so values
  such as `mc.example.com:25565` keep their colons. Names are case-sensitive.

## Properties

- Java properties as used by Minecraft `server.properties`: the key ends at the first unescaped `=`, `:` or
  whitespace (`key=value`, `key = value`, `key value`); `\:`, `\=` and `\ ` stay part of the key. Comments with
  `#` or `!`, names case-sensitive.
- Escapes such as `§` are shown and edited exactly as written; ConfigMind does not decode them yet.
- A line ending in an odd number of backslashes continues on the next line. Such files are shown but not
  written (critical), and a new value ending in a single backslash is refused.

## Common rules

| Case | Behaviour |
| --- | --- |
| Blank line, comment line | Kept |
| Line ConfigMind cannot read as key and value | Warning with line and column; kept |
| Same key twice (not a repeating command) | Warning; the last one is effective and edited |
| New key | After the last key of the file, with the file's own separator (`" "`, `" = "`, `":"`) |
| New section | Refused: these formats have no sections |
| Value with a line break or edge spaces | Refused |
| CFG value with `//` outside quotes in a `name value` line | Refused: it would become a comment |

## Not verified

- Fixtures are written from the formats above, not copied from real game installs.
