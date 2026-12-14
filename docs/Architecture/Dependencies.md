# Dependencies

Every package must be listed here with its purpose, license and risks (AGENTS.md rule 17).
Versions are pinned in `Directory.Packages.props`. Checked on 2026-12-14 against nuget.org.

| Package | Version | Used by | Purpose | License | Notes and alternatives |
| --- | --- | --- | --- | --- | --- |
| Microsoft.Extensions.Hosting | 10.0.16 | App | Generic Host: DI container, configuration, lifetime | MIT | Matches .NET 10 LTS. 11.x exists but targets .NET 11 (STS); stay on 10.x. |
| Microsoft.Extensions.DependencyInjection(.Abstractions) | 10.0.16 | Application, tests | DI registration API | MIT | Abstractions only in Application. |
| Microsoft.Extensions.Logging.Abstractions | 10.0.16 | Application | `ILogger<T>` for use-case logging without a concrete logger | MIT | Added in stage 2 for discovery logging. |
| Microsoft.Data.Sqlite | 10.0.16 | Infrastructure | SQLite access for ConfigMind's own metadata (library; later profiles, history) | MIT | Bundles native SQLite via SQLitePCLRaw (Apache-2.0). No ORM and no migration library: see ADR 0002. |
| CommunityToolkit.Mvvm | 8.4.2 | App | `ObservableObject`, `[ObservableProperty]`, `[RelayCommand]` source generators | MIT | Locked by Master Plan §4. |
| Serilog | 4.4.2 | Infrastructure | Structured logging | Apache-2.0 | Locked by Master Plan §4. |
| Serilog.Sinks.File | 8.0.0 | Infrastructure | Rolling log files | Apache-2.0 | |
| Serilog.Extensions.Hosting | 10.0.0 | App | Routes `ILogger<T>` to Serilog | Apache-2.0 | |
| xunit.v3 | 4.0.4 | Tests | Test framework (runs on Microsoft.Testing.Platform) | Apache-2.0 | Locked by Master Plan §4. Runner selected in `global.json`. |

No package was added for Steam files: the KeyValues (VDF/ACF) reader is in-house and read-only
(see docs/Research/Steam-Library-Formats.md). ValveKeyValue (MIT) was considered; it would be the choice if
binary VDF (`appinfo.vdf`, `shortcuts.vdf`) becomes necessary.
