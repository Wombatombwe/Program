# ConfigMind AI Agent Rules

These rules apply to every AI coding agent (and every human) working in this repository.
The full product and architecture specification is
[docs/TechnicalSpecification/ConfigMind-AI-Development-Master-Plan.md](docs/TechnicalSpecification/ConfigMind-AI-Development-Master-Plan.md).

1. Before every task, read this file and relevant Master Plan sections.
2. Inspect git status before editing. Never overwrite user changes.
3. Work on one explicitly requested task at a time.
4. Do not change locked decisions without approval and an ADR.
5. Domain must not depend on WPF, SQLite, AI SDKs, or concrete adapters.
6. UI must not access filesystem/database directly.
7. AI never writes configuration files; it returns a structured ChangePlan.
8. Never apply changes without explicit user confirmation.
9. Preserve unknown configuration entries.
10. Never present an AI hypothesis as a verified fact.
11. Never upload configs to cloud without explicit consent.
12. Never inject into game processes, bypass anti-cheat, or modify game memory.
13. Validate paths, hashes, identity, and concurrency before writing.
14. Create and verify backup before applying changes.
15. Add tests for meaningful behavior and failure paths.
16. Use official docs for external APIs; record version, license, limitations, sources.
17. Explain why every new dependency is needed.
18. Run dotnet format, build, and relevant tests before reporting completion.
19. Never claim a test passed unless actually run.
20. Report changed files, commands, results, limitations, and risks.
21. No destructive Git/filesystem operations without approval.
22. If requirements or safety boundaries are unclear, stop and ask one focused question.

## Repository facts for agents

- SDK: .NET 10 (pinned in `global.json`). Tests run on Microsoft.Testing.Platform:
  `dotnet test --solution ConfigMind.sln`.
- Verification commands, in order:
  ```
  dotnet format ConfigMind.sln --verify-no-changes
  dotnet build ConfigMind.sln
  dotnet test --solution ConfigMind.sln
  ```
- Package versions live only in `Directory.Packages.props` (central package management).
  Every package must be listed with its reason in [docs/Architecture/Dependencies.md](docs/Architecture/Dependencies.md).
- Warnings are errors (`Directory.Build.props`). Do not suppress an analyzer rule without a comment explaining why.
- Layer rules are enforced by `tests/ConfigMind.UnitTests/Architecture/LayerDependencyTests.cs`. Keep them green.
- `ConfigMind.Domain`, `ConfigMind.Application` and `ConfigMind.Infrastructure` target `net10.0` and must stay
  platform-neutral so they build and test on Linux CI. Windows-only code goes behind an Application interface,
  in a Windows-specific project or guarded by `OperatingSystem.IsWindows()`.
- `ConfigMind.App` (WPF) is the only Windows-only project. Only `App.xaml.cs` (the composition root)
  may use Infrastructure types.
- Never log configuration file contents: log paths, sizes and outcomes only.
- Create new projects only when a task needs them; do not add empty projects for future modules.
