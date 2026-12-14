# Research: Steam library files (`libraryfolders.vdf`, `appmanifest_*.acf`)

- Date checked: 2026-12-14
- Used by: Master Plan stage 2 (Steam Discovery)
- Decision: **proceed** with an in-house read-only parser (no new dependency).

## Sources

There is **no official Valve specification** for these two files. Their syntax is Valve's text KeyValues format,
which is documented by the Valve Developer Community wiki. The fields below come from that page, from widely used
open-source readers and from real Steam installations; treat field meanings as observed, not guaranteed.

| Source | Kind | URL |
| --- | --- | --- |
| Valve Developer Community: KeyValues | Community wiki run by Valve | https://developer.valvesoftware.com/wiki/KeyValues |
| ValveKeyValue (SteamDatabase) | Open-source .NET reader, MIT | https://github.com/ValveResourceFormat/ValveKeyValue |
| steamlocate (Rust) | Open-source reader of library folders and manifests | https://docs.rs/crate/steamlocate/2.0.1/source/src/library.rs |

## Text KeyValues syntax (subset needed here)

- A document is a sequence of `key value` pairs. A value is either a string or a `{ ... }` block of pairs.
- Tokens are double-quoted strings or unquoted words (ending at whitespace, `{`, `}` or `"`).
- In quoted strings Steam writes `\\` for a backslash (Windows paths). Recognised escapes: `\\`, `\"`, `\n`, `\t`.
  An unknown escape is kept as written.
- `//` starts a comment to the end of the line.
- A token in square brackets after a value (`[$WIN32]`) is a platform conditional; it is ignored.
- Keys are case-insensitive in practice (`AppState`, `appstate`). Duplicate keys are allowed; the reader keeps
  all of them and lookups return the first.
- Files are UTF-8 (with or without BOM).

## `steamapps/libraryfolders.vdf`

Current format (2021 and later):

```
"libraryfolders"
{
    "0"
    {
        "path"      "C:\\Program Files (x86)\\Steam"
        "label"     ""
        "contentid" "1234567890"
        "totalsize" "0"
        "apps"      { "228980" "123456" }
    }
    "1" { "path" "D:\\SteamLibrary" ... }
}
```

Legacy format (before 2021), still found on old installs:

```
"LibraryFolders"
{
    "TimeNextStatsReport" "1600000000"
    "ContentStatsID"      "-123"
    "1"                   "D:\\SteamLibrary"
}
```

Reader rules: numeric child keys are libraries; a block child uses its `path` value, a string child is the path
itself. The Steam root is always a library, even if the file is missing or broken.

## `steamapps/appmanifest_<appid>.acf`

```
"AppState"
{
    "appid"        "489830"
    "name"         "The Elder Scrolls V: Skyrim Special Edition"
    "StateFlags"   "4"
    "installdir"   "Skyrim Special Edition"
    "LastUpdated"  "1733000000"
    "SizeOnDisk"   "12345678"
    "buildid"      "16000000"
    ...
}
```

| Field | Meaning | Use in ConfigMind |
| --- | --- | --- |
| `appid` | Steam application id | Required. Must be a positive integer and match the file name. |
| `name` | Display name | Required; falls back to `App <appid>` if empty. |
| `installdir` | Folder under `steamapps/common` | Required. Must be a single folder name (no `..`, no separators, not rooted). |
| `StateFlags` | Bit flags; `4` = fully installed, `2` = update required, `1024` = update running | Shown as installed / not fully installed. |
| `LastUpdated` | Unix time of the last update | Optional, informative. |
| `buildid` | Build number | Optional; useful later for game version tracking. |

## Locating the Steam root

1. Windows registry `HKCU\Software\Valve\Steam\SteamPath` (per user, forward slashes).
2. `HKLM\SOFTWARE\WOW6432Node\Valve\Steam\InstallPath` (machine-wide).
3. Default `%ProgramFiles(x86)%\Steam`.
4. On Linux (future Steam Deck support): `~/.local/share/Steam`, `~/.steam/steam`.

A candidate counts only if it contains a `steamapps` folder.

## Safety limits chosen

- Read-only access, opened with `FileShare.ReadWrite | FileShare.Delete` so Steam is never blocked.
- `libraryfolders.vdf` up to 1 MiB, each manifest up to 256 KiB; larger files are reported and skipped.
- Parser nesting depth up to 32; deeper input is rejected.
- Library and manifest enumeration is not recursive. Libraries are de-duplicated by full path.
- A broken manifest or unreadable library becomes a reported issue; scanning continues.

## Limitations

- Binary VDF files (`appinfo.vdf`, `shortcuts.vdf`) are not read in this stage.
- Non-Steam shortcuts and other launchers come later as separate discovery providers.
- `installdir` can in theory differ in case from the folder on disk; on Windows this does not matter.
