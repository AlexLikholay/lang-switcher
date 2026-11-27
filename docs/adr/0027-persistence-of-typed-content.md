# ADR-0027: Persistence boundaries for typed content

Status: Accepted · 2026-11-27 (planning session) · Amends ADR-0011, ADR-0013

## Context
CLAUDE.md says "never persist or log typed text", while ADR-0011/0013 persist exceptions (a key sequence is effectively a word) and learning counters after a single manual conversion, and allow a debug mode that logs token contents.

## Decision
- On disk, typed content may exist only as **user-data records**: user lexicon entries (manual or learned) and exceptions (case-normalised key sequence). Nothing else, ever.
- **Learning counters live in memory only.** On reaching 2 they become a learned user-lexicon entry. The `learning_counters` table is removed from the schema.
- **Debug mode with token contents is out of v1.** Reintroducing it needs a new ADR.
- Diagnostics are content-free.
- UserData keeps lexicon and exceptions in memory and writes off the engine thread; Core never waits on SQLite in the decision path.

## Consequences
- A single manual conversion leaves no trace after restart.
- An automated privacy test (type a sentinel word, then scan every file the app wrote) guards the rule.
