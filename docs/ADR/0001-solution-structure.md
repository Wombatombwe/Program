# ADR 0001: Solution structure and platform-neutral core

- Status: Accepted
- Date: 2026-12-14

## Context

The Master Plan locks WPF on .NET 10 for a Windows-only application. AI coding agents often run in Linux
containers, where WPF apps cannot run. Most of ConfigMind's risk sits in parsers, path validation and the
Apply pipeline, which do not need a UI.

## Decision

- Start with five projects: App (WPF), Domain, Application, Infrastructure, UnitTests. Add other projects
  (Configuration, GameAdapters, AI, Performance, ScalingLab, PluginSystem) only when a task needs them.
- Domain, Application and Infrastructure target `net10.0`, not `net10.0-windows`. Windows-specific code
  (registry, DPAPI, PresentMon) goes behind Application interfaces, in a Windows-targeted project or behind
  `OperatingSystem.IsWindows()` checks.
- `EnableWindowsTargeting` is on so the whole solution restores and builds on Linux; CI runs on Windows and Ubuntu.
- Tests use xUnit v3 on Microsoft.Testing.Platform (required by `dotnet test` on the .NET 10 SDK for xUnit v3 4.x).
- Solution file stays `ConfigMind.sln` as named in the Master Plan (`.slnx` can be adopted later).

## Consequences

- Core logic and most tests run on any OS, including in cloud agents.
- UI behaviour still needs manual checks on Windows.
- Developers must not add Windows-only APIs to the core projects without an abstraction.
