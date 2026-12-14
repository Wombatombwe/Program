# Research: where games keep their settings, and how ConfigMind scores candidates

- Date: 2026-12-14
- Used by: Master Plan stage 3 (Configuration Discovery)
- Sources: Microsoft Learn (Known Folders, `Environment.SpecialFolder`, reparse points); conventions observed in
  the three reference games of the Master Plan. Per-game paths are observations, not guarantees.

## Common locations on Windows

| Location | Folder | Typical use |
| --- | --- | --- |
| Game folder | `<install>` and sub-folders such as `config`, `cfg`, `settings` | Defaults, engine `.ini`, mod configs |
| Documents | `Documents\My Games\<Game>`, `Documents\<Publisher>\<Game>`, `Documents\<Game>` | Bethesda, many Unreal titles |
| Saved Games | `%USERPROFILE%\Saved Games\<Game>` | Some newer titles |
| Local AppData | `%LOCALAPPDATA%\<Game>` or `\<Publisher>\<Game>`; Unreal: `\<Project>\Saved\Config\Windows` | Unreal Engine, CD Projekt |
| LocalLow | `%USERPROFILE%\AppData\LocalLow\<Company>\<Game>` | Unity games |
| Roaming AppData | `%APPDATA%\<Game>`, `%APPDATA%\.minecraft` | Minecraft, older titles |
| Steam userdata | `<Steam>\userdata\<account>\<appid>` | Steam Cloud saves and some configs (later stage) |

Reference games:

- Skyrim Special Edition: `Documents\My Games\Skyrim Special Edition\Skyrim.ini`, `SkyrimPrefs.ini`; defaults in the game folder.
- Cyberpunk 2077: `%LOCALAPPDATA%\CD Projekt Red\Cyberpunk 2077\UserSettings.json`; engine `.ini` under the game folder `engine\config`.
- Minecraft Java Edition: `%APPDATA%\.minecraft\options.txt` (key:value), `servers.dat` (binary NBT).

## How folders under the user profile are chosen

ConfigMind never scans the whole Documents or AppData tree. For each user-profile root it looks one and two levels
down for folders whose name matches the game: the game's name or install-folder name, compared after removing
punctuation, spaces and a leading dot, ignoring case (`Cyberpunk 2077` matches `cyberpunk2077`, `Minecraft` matches
`.minecraft`). A match must be at least 4 characters long; one name containing the other counts.

## Limits and safety

- Only planned roots are scanned; every path is checked to stay inside its root.
- Reparse points (symbolic links, junctions, OneDrive placeholders) are neither followed nor read.
- Depth: 6 levels in the game folder, 5 under user-profile matches. At most 50,000 entries visited, 2,000 candidates.
- Files over 4 MiB are not considered; only the first 4 KiB are read to sniff the content.
- Inaccessible folders are counted and skipped. Scanning can be cancelled at any time.
- Folders that never hold settings are skipped: caches, shader caches, crash dumps, logs, screenshots, videos, `.git`.

## Scoring

One extension alone is not enough to call a file a game config (Master Plan §2.2). Signals add up:

| Signal | Points |
| --- | --- |
| Config extension (`.ini .cfg .json .xml .toml .properties .conf .config .yaml .yml`) | +35 |
| `.txt` whose content looks like `key=value` / `key:value` lines (takes the place of the +35 extension signal; the content row below still applies, as for every format) | +25 |
| Name suggests settings (`config`, `settings`, `prefs`, `options`, `user`, `graphics`, `video`, `display`, `input`, `controls`, `keybind`, `launcher`, `engine`, `game`) | +25 |
| Parent folder suggests settings (`config`, `configs`, `cfg`, `settings`, `prefs`, `saved`) | +15 |
| Found under a matched user-profile folder (Documents, AppData, Saved Games) | +15 |
| Content matches the expected format: INI sections, key/value lines | +20 |
| Content matches for JSON (`{`/`[`) or XML (`<`): weak, data files look the same | +10 |
| Binary content (NUL bytes in the first 4 KiB) | rejected, unless the name suggests settings (then low, "binary, not editable") |

Confidence: **High** ≥ 70, **Medium** ≥ 50, **Low** ≥ 25; below 25 the file is not listed.
Examples: `Documents\My Games\Skyrim Special Edition\SkyrimPrefs.ini` 95 (High); `UserSettings.json` in
`AppData\Local\CD Projekt Red\Cyberpunk 2077` 85 (High); a `strings.json` data file in the game folder 45 (Low).
Every result lists the reasons that produced its score.
