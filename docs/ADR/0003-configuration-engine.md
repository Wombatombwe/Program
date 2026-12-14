# ADR 0003: Configuration engine keeps the original text and edits values in place

- Status: Accepted
- Date: 2026-12-14

## Context

The Master Plan (§2.3, Stage 4) asks for separate parser, writer and validator per format, a format registry,
round-trip tests, preserved unknown fields, comments, line order, encodings and line endings, a warning when
the writer changes formatting, and no writing after a critical parse error. Game configs are edited by people
and by other tools; rewriting a whole file from a model loses comments and layout, and users notice.

Options considered:

1. Parse into a model and serialise the model (simple, but loses comments and spacing unless the model holds
   every byte of trivia).
2. A full concrete syntax tree per format (exact, but a large tree type per format).
3. Keep the original text; parsers record where each value is (`TextSpan`); writers replace only changed values
   and insert new keys and sections at well-defined places.

## Decision

Option 3.

- `ConfigurationDocument` (Domain) holds the format, the original text, the `TextLayout` (encoding, BOM, line
  endings, final newline), the sections and entries, and the read diagnostics. Entries keep their original
  value, line and value span; `IsModified` compares against the original.
- `ConfigurationTextCodec` decodes UTF-8 (with or without BOM), UTF-16 LE/BE (with or without BOM) and falls back
  to Latin-1 for non-UTF-8 bytes, which maps every byte to one character and back, so such files round-trip
  exactly. UTF-32 and undecodable files are shown but marked critical.
- Per format: `IConfigurationParser` (never throws; problems become diagnostics with line and column),
  `IConfigurationWriter` (edits the original text and reports formatting notes), `IConfigurationValidator`
  (refuses edits the format cannot hold). They are registered as a `ConfigurationFormatDefinition` in
  `ConfigurationFormatRegistry`; binary and unknown formats cannot be registered.
- `ConfigurationEngine.Save` refuses to produce bytes when: reading found a critical problem; the validator or
  the encoding check finds a critical problem; or the written text, read back with the same parser, has a
  critical problem or gives any key a different value (verification step of the pipeline).
- `Save` returns bytes only. Backups, applying to disk and rollback are a later stage.

## Consequences

- An unchanged document is written back byte for byte; this is tested for every fixture.
- New keys follow simple placement rules (after the last key of their section; new sections at the end) and
  copy the file's `=` spacing; the writer reports where it put them.
- JSON and XML will need value spans from a span-aware reader rather than `System.Text.Json` / `XDocument`
  serialisation; this is the cost of exact preservation.
