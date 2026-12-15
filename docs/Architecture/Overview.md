# Architecture overview

Style: **modular monolith** with a plugin/adapter system added later (Master Plan §5).

```
ConfigMind.App (WPF, net10.0-windows)
  ├─ Views + ViewModels (CommunityToolkit.Mvvm)
  └─ App.xaml.cs — composition root (Generic Host, DI, Serilog)
        │ uses
        ▼
ConfigMind.Application (net10.0) ── ports: ISystemEnvironment, …
        │ uses                            ▲ implemented by
        ▼                                 │
ConfigMind.Domain (net10.0)        ConfigMind.Infrastructure (net10.0)
```

## Rules

- Domain references only the base class library.
- Application references Domain and `Microsoft.Extensions.*.Abstractions` only.
- Infrastructure implements Application ports. No UI references.
- The App project talks to Application services. Only the composition root touches Infrastructure.
- These rules are checked by `LayerDependencyTests`.

## What exists today (stages 0–3)

| Area | Implementation |
| --- | --- |
| Hosting and DI | `Host.CreateApplicationBuilder` in `App.xaml.cs` |
| Logging | Serilog, rolling daily files in `%LOCALAPPDATA%\ConfigMind\logs`, 14 files kept, 10 MB per file |
| Global errors | `GlobalExceptionHandler`: UI-thread errors are logged, recorded and the app keeps running; AppDomain and unobserved task errors are logged and recorded |
| Error journal | `ErrorJournal`: thread-safe, in-memory, last 50 errors, type and message only |
| Diagnostics | `DiagnosticsService` → diagnostics page (version, runtime, OS, paths, recent errors) |
| Navigation | `MainViewModel` + `NavigationService` (page ViewModels from DI, DataTemplates map them to views) |
| Least privilege | `app.manifest` requests `asInvoker`; per-monitor DPI v2 and long paths enabled |
| Game discovery | `GameDiscoveryService` runs every `IGameDiscoveryProvider`, isolates provider failures, merges duplicates by install folder |
| Steam | `SteamRootLocator` (registry + default folders), `KeyValueParser` (text VDF), `SteamLibraryFolders`, `SteamAppManifest`, `SteamGameDiscoveryProvider` (read-only, size limits, broken files become warnings) |
| Games page | Scans on first open, can be re-run or cancelled, shows warnings with file paths |
| Database | `%LOCALAPPDATA%\ConfigMind\configmind.db` (SQLite, WAL). `DatabaseMigrator` applies numbered migrations at startup, each in a transaction, after a verified backup to `backups\database` |
| Game library | `GameLibraryService` + `SqliteGameRepository`: rescan merges by install folder (no duplicates), Steam games are marked missing only when their library was read completely (never deleted), atomic manual add, remove deletes manual entries and hides Steam entries so rescans do not bring them back; game files are never touched |
| Config discovery | `ConfigScanLocationProvider` plans the game folder plus matching folders under Documents, Saved Games and AppData (one or two levels down); `FileTreeScanner` walks them breadth-first without following reparse points, within depth, entry and size limits; `ConfigFileClassifier` scores each file and explains why; `ConfigurationDiscoveryService` runs it off the UI thread with progress and cancellation |
| Configs page | Pick a game, see where ConfigMind looks, add extra folders, scan or cancel; low-confidence results are hidden until the user asks for them |
| Configuration engine | `ConfigurationEngine` + `ConfigurationFormatRegistry`: per format a parser, writer and validator (INI; CFG/CONF, key-value TXT and properties share one line-based implementation with per-format rules; JSON/JSONC and XML with position-keeping readers, objects and elements as sections named by path). Documents keep the original text and value positions; writers change only edited values, so unchanged files round-trip byte for byte. Encoding, BOM and line endings are kept. Writing is refused after critical read errors, invalid edits, or a failed read-back check (ADR 0003) |
