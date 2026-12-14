# ConfigMind

ConfigMind is a Windows desktop application that discovers, explains and safely edits game configuration files.
It finds standard and hidden configs (including mod settings), shows known and unknown parameters, explains them
with clear confidence levels, and applies changes only through preview, backup and explicit user confirmation.

> Status: **early development** (Master Plan stages 0–3). The app finds installed Steam games, keeps a game library
> in SQLite (with manual entries) and finds each game's configuration files with a confidence score.
> Parsing, editing and AI are not implemented yet.

## Requirements

- Windows 10/11 x64 to run the app
- [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) (10.0.100 or later)
- Visual Studio 2026 with the ".NET desktop development" workload, or Rider / VS Code with C# Dev Kit

## Build, test, run

```powershell
dotnet restore ConfigMind.sln
dotnet build ConfigMind.sln
dotnet test --solution ConfigMind.sln
dotnet run --project src/ConfigMind.App
```

Logs are written to `%LOCALAPPDATA%\ConfigMind\logs`, the database to `%LOCALAPPDATA%\ConfigMind\configmind.db`.

The core libraries and tests also build and run on Linux and macOS; the WPF app itself runs only on Windows.

## Repository layout

| Path | Purpose |
| --- | --- |
| `src/ConfigMind.Domain` | Entities, rules, value objects. No UI, storage or AI dependencies. |
| `src/ConfigMind.Application` | Use cases and orchestration; ports (interfaces) implemented by Infrastructure. |
| `src/ConfigMind.Infrastructure` | Filesystem, OS facts, logging; later SQLite and Windows APIs. |
| `src/ConfigMind.App` | WPF UI (MVVM) and the composition root. |
| `tests/ConfigMind.UnitTests` | Unit and architecture tests. |
| `docs/` | Master Plan, architecture notes, ADRs. |

## Working with AI agents

Read [AGENTS.md](AGENTS.md) first. The full specification is in
[docs/TechnicalSpecification](docs/TechnicalSpecification/ConfigMind-AI-Development-Master-Plan.md).
