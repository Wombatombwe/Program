# ADR 0002: SQLite access and schema migrations

- Status: Accepted
- Date: 2026-12-14

## Context

The Master Plan locks SQLite for metadata and asks for migrations, indexes, transactions, a schema version and
database backups, starting from a minimal schema. Options considered: EF Core + EF migrations, Dapper + DbUp,
or Microsoft.Data.Sqlite with hand-written SQL.

## Decision

- Use **Microsoft.Data.Sqlite** directly with parameterised SQL. No ORM.
- Keep the schema version in `PRAGMA user_version`. Migrations are numbered SQL scripts in
  `Infrastructure/Persistence/Migrations.cs`; each runs in its own transaction together with the version bump.
- Before migrating an existing database, copy it with the SQLite backup API to `backups/database/` and verify
  the copy opens with the expected version. If verification fails, nothing is migrated.
- A database with a newer version than the app knows is refused, not modified.
- Connections are not pooled so the file is never left locked.

## Consequences

- One small dependency, full control over SQL and transactions, easy to review.
- Mapping code is written by hand; if the schema grows large, Dapper can be added later without changing
  the migration approach.
- Released migrations must never be edited; fixes go into a new migration.
