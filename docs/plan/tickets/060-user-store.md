# 060 — SQLite user store [cloud]

| Field | Value |
|---|---|
| Milestone | M5 — UserData |
| Environment | `cloud` |
| Size | M |
| Status | Todo |
| Blocked by | 027, 028 |
| Blocks | 062, 086, 090, 096 |

## Goal
`IUserStore` backed by SQLite with an in-memory cache, so that Core reads user data without I/O and writes never block the engine (ADR-0013, ADR-0027).

## Scope
**In**
- `user.db` via Microsoft.Data.Sqlite: `user_lexicon(id, lang, word, source manual|learned, created_at, last_used_at)`, `exceptions(id, key_seq BLOB, from_lang, to_lang, source manual|undo, created_at)`, schema-version table; forward-only migrations. No learning-counter table.
- In-memory cache loaded at start; lock-free reads from the engine thread; writes queued to a background writer.
- Key-sequence encoding with Shift/Caps Lock normalised (shared with Core's matching).
- Listing APIs for the UI (manual vs learned, exceptions).
- Corrupt or newer-version database: renamed aside, start empty, diagnostic raised (fail-open).
- Data directory injected by the App (`%LOCALAPPDATA%\LangSwitcher\`).
- **From 023:** Core reads `ContainsWord` for the veto (the current language: the as-typed core, and each candidate's core keys rendered in the current layout) and for eligibility (the candidate's language: its core's rendering), as rendered (in any case since 041, below), and `HasException` with the candidate's core keys, Shift and Caps Lock ignored by the store (Core.Tests' `TestUserData` does the same: share the normalisation).
- **From 027:** an undo calls `IUserStore.AddException(core keys, from, to, ExceptionSource.Undo)` once for each language of the text's layouts (two for a text like `так`, ru and uk), with the keys as typed, Shift and Caps Lock included: the store normalises them. It is called on the engine thread at the boundary of the user's Backspace, so it must not block (the contract's in-memory write, persisted in the background).
- **From 028:** Core now writes words through `IUserStore.AddWord`: `Learned` after two kept manual conversions of one key sequence to one language (the counters stay in Core's memory, ADR-0027), `Manual` from "add last word to dictionary". Adding an existing word changes nothing (the contract).
- **From 041:** `ContainsWord` matches in any case: compare the word and the entries in their lower-cased lookup form (`LexiconForms.Lowered` per character: lower-cased, apostrophes unified), as Core.Tests' `TestUserData` does; keep entries as added (the UI lists them so), and treat an `AddWord` that matches an entry as the existing word. Learning stores the rendering as converted (`Привет`), which then counts for every case.

**Out:** settings (061); import/export (062); UI (096).

## References
ARCHITECTURE §8; ADR-0013, ADR-0025, ADR-0027.

## Projects and interfaces
`UserData` (`IUserStore` implementation), `UserData.Tests`.

## Acceptance criteria
- [ ] Migration tests: empty → v1; a database from a newer version → set aside, empty store, diagnostic.
- [ ] Reads never block: with a writer artificially delayed by 1 s, engine-side reads return within 1 ms.
- [ ] Exception lookup ignores Shift/Caps Lock; learned and manual entries persist across restart.
- [ ] Schema contains no table for learning counters (test inspects the schema).
- [ ] Concurrency test: reads during writes are consistent.

## Test plan
Unit and integration tests on temporary directories (Linux and Windows). No golden pairs.

## Definition of Done (CLAUDE.md)
- [ ] Acceptance criteria restated, tests listed, task list created
- [ ] Tests written first and observed failing for the right reason
- [ ] Smallest change that makes them pass
- [ ] `dotnet build -warnaserror` and `dotnet test` fully green (no skipped tests)
- [ ] EvalHarness gates: n/a (no decision change)
- [ ] Self-review against this ticket, ARCHITECTURE and CLAUDE.md; no dead code or untracked TODOs
- [ ] Docs updated (ticket status, ROADMAP board); commit message references `#060`
- [ ] Report: what was done, test counts, deferred items, open questions
