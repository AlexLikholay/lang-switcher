# 060 — SQLite user store [cloud]

| Field | Value |
|---|---|
| Milestone | M5 — UserData |
| Environment | `cloud` |
| Size | M |
| Status | Done |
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
- [x] Migration tests: empty → v1; a database from a newer version → set aside, empty store, diagnostic.
- [x] Reads never block: with a writer artificially delayed by 1 s, engine-side reads return within 1 ms.
- [x] Exception lookup ignores Shift/Caps Lock; learned and manual entries persist across restart.
- [x] Schema contains no table for learning counters (test inspects the schema).
- [x] Concurrency test: reads during writes are consistent.

## Test plan
Unit and integration tests on temporary directories (Linux and Windows). No golden pairs.

## Definition of Done (CLAUDE.md)
- [x] Acceptance criteria restated, tests listed, task list created
- [x] Tests written first and observed failing for the right reason
- [x] Smallest change that makes them pass
- [x] `dotnet build -warnaserror` and `dotnet test` fully green (no skipped tests)
- [x] EvalHarness gates: n/a (no decision change)
- [x] Self-review against this ticket, ARCHITECTURE and CLAUDE.md; no dead code or untracked TODOs
- [x] Docs updated (ticket status, ROADMAP board); commit message references `#060`
- [x] Report: what was done, test counts, deferred items, open questions

## Implementation notes (2026-12-09)
- **Decision of 2026-12-09 (the user):** `last_used_at` is written NULL and nothing updates it: a read on the hot path
  must not write to disk, and no timestamps of the user's typing are kept. The ticket that needs it (e.g. pruning
  learned entries) defines it.
- **Core:** `KeySequenceForms` (public; CONTEXT: key-sequence form): for each key its scan code and its modifiers other
  than Shift and Caps Lock, two characters; `Of` and an allocation-free `Write`. `LearningCounters` and the shared
  `TestUserData` (tests/Shared/Golden) now match by it: one normalisation for Core, its test double and the store.
- **UserData:** `SqliteUserStore` (`IUserStore`, `IDisposable`; ARCHITECTURE §8 has the behaviour):
  - `UserDatabase`: schema v1 as a forward-only list of migrations (`schema_version` with one row; `source` checked by
    SQL; `UNIQUE (key_seq, from_lang, to_lang)`), `PRAGMA quick_check` and a validation of every record on load
    (non-empty texts, known sources, `key_seq` a whole number of keys with valid scan codes and no Shift/Caps), the
    encoding of `key_seq` (the form's characters as little-endian `uint16`).
  - The cache: `ConcurrentDictionary` with `GetAlternateLookup<ReadOnlySpan<char>>` (reads without allocation or lock),
    `ImmutableList` snapshots for the listings (`Words()`, `Words(source)`, `Exceptions()`; `UserLexiconEntry`,
    `UserException` with `ExceptionKey`s; `ToString` content-free).
  - `UserStoreWriter`: a background thread owning an unpooled connection, batches what is queued into one transaction,
    retries a failed batch one record at a time; `Flush` (internal, tests) and `Dispose` drain the queue.
  - Fail-open: `UserStoreDiagnostic` `DatabaseCorrupt`, `DatabaseFromNewerVersion` (file set aside, store empty),
    `DatabaseUnavailable` (memory only; only SQLite's `CORRUPT`/`NOTADB` count as corrupt, so a file another process
    holds locked is never set aside; loading waits at most 1 s), `WriteFailed`.
  - Package: Microsoft.Data.Sqlite 10.0.16 (MIT; SQLitePCLRaw bundle_e_sqlite3 2.1.14, Apache-2.0; SQLite, public
    domain), on the 10.x line of .NET 10; the trim/AOT analyzers of the product projects pass.
- **Tests:** UserData.Tests 28 (the smoke test kept): `MigrationTests` 12 (empty → v1 and its columns, an empty
  file, no counter table, a newer version and a corrupt file set aside byte for byte with a diagnostic, no
  `schema_version`, an unreadable record, two set-asides, a locked database left alone), `UserStoreTests` 12 (any case,
  apostrophes, Shift/Caps/AltGr, duplicates, restart, listings, the stored encoding, content-free records, a failed
  write, after `Dispose`), `NonBlockingTests` 1 (the writer delayed by 1 s: 5 attempts of 100 rounds of add-and-read,
  the median of each attempt's slowest round under 1 ms, nothing on disk yet), `ConcurrencyTests` 2 (readers on three threads during 2,000 writes see no record
  without the ones before it and only in-order listing prefixes; four threads adding the same words keep one record
  each, in memory and on disk). Core.Tests 1236 (`KeySequenceFormsTests` 4). Every UserData test passed 8 runs of 8 in
  the cloud container.
- **Flake found by CI (decision of 2026-12-09, the user):** the first version asserted the slowest of 100 rounds; on
  `windows-latest` one round took 4.1 ms (run 48391627521, attempt 1; attempt 2 green). Reproduced in the cloud
  container with the CPU oversubscribed: one add took 4.06 ms, reads 2–40 µs, no GC: a preemption by the scheduler,
  not a wait on the writer (which costs 1 s). The budget stays 1 ms; the test now takes the median of 5 attempts, as
  ticket 005 did for the LanguagePacks timing tests. It passed 10 of 10 runs under the same oversubscription, and a
  store whose reads wait for the writer does not pass it.
- **Out of scope, noted in those tickets:** removal APIs and "delete all" (062, 096), the typo-exceptions table as
  migration 2 (086), composing the store and disposing it at shutdown (090), third-party notices (096).
- **CI:** [run 48395616695](https://github.com/AlexLikholay/lang-switcher/actions/runs/48395616695) (push) on `fda619b`:
  every job green (Linux 157 s, Windows 163 s; packs, perf gate, five quality gates); on `ubuntu-latest` 2643 tests in
  8 projects, on `windows-latest` 3081 in 11 (UserData.Tests 28 on both), none failed or skipped.
- **Open for later tickets** (also noted in those tickets): 062, 086, 090, 096.
