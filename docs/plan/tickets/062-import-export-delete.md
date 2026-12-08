# 062 — Import/export and "delete all my data" [cloud]

| Field | Value |
|---|---|
| Milestone | M5 — UserData |
| Environment | `cloud` |
| Size | S |
| Status | Todo |
| Blocked by | 060 |
| Blocks | 086, 096 |

## Goal
Users can move their lexicon and exceptions as UTF-8 text and erase everything the app stores (ADR-0013, ADR-0011).

## Scope
**In**
- Export/import formats (UTF-8, one record per line, `#` comments): lexicon `lang<TAB>word<TAB>source`; exceptions `from<TAB>to<TAB>hex key sequence` with an optional human-readable hint comment.
- Import validation, de-duplication, a per-line error report; nothing partially applied on fatal errors.
- "Delete all my data": removes `user.db`, `settings.json` and logs from the data directory; the app returns to defaults.

- **From ADR-0035 (2026-12-08):** typo exceptions are a third record kind; 086 adds them to this format and to "delete
  all". Leave the format open for another record kind (a kind field first on each line, or a section per kind).

**Out:** UI (096); typo exceptions (086).

## References
ARCHITECTURE §8, §9; ADR-0011, ADR-0013, ADR-0027.

## Projects and interfaces
`UserData` (import/export, data wipe), `UserData.Tests`.

## Acceptance criteria
- [ ] Export → import into an empty store reproduces identical records.
- [ ] Malformed lines are reported with line numbers and not imported; valid lines are.
- [ ] After "delete all", the data directory contains no files written by the app.
- [ ] Format documented in `docs/user-data-format.md`.

## Test plan
Unit tests on temporary directories. No golden pairs.

## Definition of Done (CLAUDE.md)
- [ ] Acceptance criteria restated, tests listed, task list created
- [ ] Tests written first and observed failing for the right reason
- [ ] Smallest change that makes them pass
- [ ] `dotnet build -warnaserror` and `dotnet test` fully green (no skipped tests)
- [ ] EvalHarness gates: n/a
- [ ] Self-review against this ticket, ARCHITECTURE and CLAUDE.md; no dead code or untracked TODOs
- [ ] Docs updated (format doc, ticket status, ROADMAP board); commit message references `#062`
- [ ] Report: what was done, test counts, deferred items, open questions
