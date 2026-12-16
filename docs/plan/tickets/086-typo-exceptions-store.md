# 086 — Typo exceptions in the user store [cloud]

| Field | Value |
|---|---|
| Milestone | M9 — Typo correction |
| Environment | `cloud` |
| Size | S |
| Status | Done |
| Blocked by | 060, 062, 081 |
| Blocks | 096 |

## Goal
Persist typo exceptions like the other user data: SQLite, cache, listing, import/export and "delete all my data"
(ADR-0035 amending ADR-0027).

## Scope
**In**
- Migration: `typo_exceptions(id, lang, word, source manual|undo|ignored, created_at)`; `word` is the lower-cased
  lookup form, unique per language.
- `IUserStore.HasTypoException` and `AddTypoException` (contract of 081) on the in-memory cache; writes off the engine
  thread; an existing word changes nothing.
- Listing and removal APIs for the UI (096), by source.
- Import/export (062's format): a third record kind, `typo<TAB>lang<TAB>word<TAB>source`; documented in
  `docs/user-data-format.md`.
- "Delete all my data" removes them with the rest (062).

- **From 060:** migrations are `UserDatabase._migrations` (UserData), one SQL script per version, forward only; add
  this table as version 2 (`SqliteUserStore.SchemaVersion` follows), and a test that a version-1 database with records
  is migrated with them kept. A database from a newer version is set aside, so a downgrade starts empty: keep that in
  mind for the release notes. The cache pattern to follow: a `ConcurrentDictionary` with a span alternate lookup (no
  allocation per read), an `ImmutableList` snapshot for the listings, the record queued to `UserStoreWriter`.

- **From 062:** the format is in `docs/user-data-format.md` and `UserDataTransfer` (UserData): add `typo` to the kinds
  `Parse` knows (4 fields, then an optional `#` comment), write the typo exceptions after the exceptions, and document the
  kind (the page already names it under "Kinds added later"; until then its lines are `UnknownKind` errors). Validate as
  the `lexicon` kind does (`LanguageSubtags.IsPrimarySubtag`; a word with no white space or control character) plus the
  sources `manual`, `undo`, `ignored`; add through an internal `TryAddTypoException` that returns whether it added, under
  the store's `_mutation` lock as `TryAdd` does. "Delete all": `SqliteUserStore.DeleteAll` empties the caches under that
  lock: clear the new cache and its list there too; the files go with `user.db`.
- **From 081 (2026-12-14):** `SqliteUserStore` already implements the contract in memory only (`_typoExceptions`, keyed as a
  word, `WriteWordKey`; cleared by `DeleteAll`; `TypoExceptionsInMemoryTests` in UserData.Tests). Replace it with the
  persisted cache and keep those tests; `TypoExceptionSource` (`Manual`, `Undo`, `Ignored`) is Core's.

- **From 085 (2026-12-15):** the engine writes typo exceptions with all three sources: `Undo` (undo of a typo correction without layout exceptions), `Ignored` (the third ignored hint of a word, per language and lower-cased form; the counters stay in Core's memory) and `Manual` (`Engine.NeverLikeThis` on a typo entry). Each comes through `IUserStore.AddTypoException` on the engine thread, the word as rendered (the as-typed core).

**Out:** UI (096).

## References
ARCHITECTURE §8, §9; ADR-0013, ADR-0027, ADR-0035; tickets 060, 062, 081.

## Projects and interfaces
`src/LangSwitcher.UserData`, `tests/LangSwitcher.UserData.Tests`, `docs/user-data-format.md`.

## Acceptance criteria
- [x] Migration from 060's schema to this one keeps every record; a fresh database has the table.
- [x] Reads never block (as 060's test, with the writer delayed by 1 s).
- [x] Export → import into an empty store reproduces the typo exceptions; malformed lines reported with line numbers.
- [x] Matching ignores case (`Пирвет` and `пирвет` are one); the schema still has no counter table (ADR-0027).

## Test plan
UserData.Tests on temporary directories.

## Definition of Done (CLAUDE.md)
- [x] Acceptance criteria restated, tests listed, task list created
- [x] Tests written first and observed failing for the right reason
- [x] Smallest change that makes them pass
- [x] `dotnet build -warnaserror` and `dotnet test` fully green (no skipped tests)
- [x] EvalHarness gates: n/a
- [x] Self-review against this ticket, ARCHITECTURE and CLAUDE.md; no dead code or untracked TODOs
- [x] Docs updated (ARCHITECTURE §8, `docs/user-data-format.md`, ticket status, ROADMAP board); commit message references `#086`
- [x] Report: test counts, deferred items, open questions

## Implementation notes (2026-12-16)
- **Schema 2** (`UserDatabase._migrations[1]`): `typo_exceptions(id, lang, word, source, created_at)`, `source` checked by
  SQL (`manual`, `undo`, `ignored`), `UNIQUE (lang, word)`; `word` is the lower-cased lookup form
  (`LexiconForms.Lowered`: apostrophes unified, then lower case), so `Пирвет` and `пирвет` are one record and the first
  added keeps its source and time. A record the load cannot read (empty text, unknown source, a time that is no integer)
  makes the database corrupt, as 060's records do. A version-1 database is migrated with every record kept.
- **Store** (`SqliteUserStore`): the in-memory set of 081 became a `ConcurrentDictionary<string, UserTypoException>` keyed as
  a word (`WriteWordKey`; reads through the span alternate lookup, no allocation), an `ImmutableList` snapshot for the
  listings `TypoExceptions()` and `TypoExceptions(source)`, the record queued to `UserStoreWriter` under `_mutation`.
  `RemoveTypoException(language, word)` (any case; `false` if none) leaves memory at once and queues a
  `TypoExceptionRemoval` (`DELETE`), in order with the inserts, so a removal then a new add persists the new record.
  Removal of words and layout exceptions is still 096's (`RemoveWord`/`RemoveException`, as noted there).
  `UserTypoException` (public record: language, word, source, `CreatedAt`; `ToString` content-free).
- **Transfer:** the kind `typo<TAB>language<TAB>word<TAB>source`, written after the exceptions, validated as `lexicon`
  (language subtag, a word with no white space or control character) and the three sources; added through
  `TryAddTypoException`. An earlier build reports such lines as `UnknownKind` and imports the rest.
- **Delete all:** `DeleteAll` empties the new cache and its list under `_mutation`; the rows go with `user.db`.
- **Downgrade:** a build of schema 1 sets a schema-2 database aside as from a newer version; noted in ticket 104 for the
  release notes.
- **Tests** (written first: 20 of 164 failed for the missing table and behaviour, against stubs): UserData.Tests 153 → 164.
  `TypoExceptionsInMemoryTests` became `TypoExceptionStoreTests` (10): its three checks kept, except that "not persisted"
  is now "persisted across a restart" (the ticket's change); plus the stored encoding, duplicates in any case, listings
  by source, removal (at once, after a restart, then re-adding), content-free records, delete all on disk. `MigrationTests`
  14 (+2: a version-1 database with records migrated; an unreadable typo record), the version and table assertions moved
  to schema 2, the "newer version" database to version 3. `NonBlockingTests`: each round also adds and reads a typo
  exception (budget 1 ms unchanged). `UserDataTransferTests` 11 (+2: malformed `typo` lines with their numbers;
  duplicates in any case), the round trip and the exact export with typo lines; the malformed-lines test's unknown kind
  is now `phrase` (`typo` became known). `DeleteAllTests`: typo exceptions added and checked gone.
  Whole suite on Linux 3,172 → 3,183, none failed or skipped.
- **Stability** (`docs/TEST-STABILITY.md` §1): the timing test keeps its `TimingCollection` and median of 5 spaced
  attempts; the new calls are warmed up before measuring; reads during writes are covered by the store's existing
  ordering (every assertion after `Dispose`, which drains the writer); failures name the record and the query.
  §2: UserData.Tests 10 times with the in-process runner, LanguagePacks.Tests beside each as load: 10 of 10 green.
  As `NonBlockingTests` is timing-bound and the store's tests use the writer thread:
  [flake-rate run 49811599501](https://github.com/AlexLikholay/lang-switcher/actions/runs/49811599501) on `5fea8bf`,
  `project` tests/LangSwitcher.UserData.Tests (every test), 50 `windows-latest` and 20 `ubuntu-latest` runs: no test failed.
- **CI:** [run 49811586243](https://github.com/AlexLikholay/lang-switcher/actions/runs/49811586243) (push) on `5fea8bf`:
  every job green (Linux 139 s, Windows 184 s; packs, perf gate, five quality gates); on `ubuntu-latest` 3,183 tests in
  8 projects, on `windows-latest` 3,926 in 11 (UserData.Tests 164 on both), none failed or skipped.

