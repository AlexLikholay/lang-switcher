# 086 — Typo exceptions in the user store [cloud]

| Field | Value |
|---|---|
| Milestone | M9 — Typo correction |
| Environment | `cloud` |
| Size | S |
| Status | Todo |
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
- [ ] Migration from 060's schema to this one keeps every record; a fresh database has the table.
- [ ] Reads never block (as 060's test, with the writer delayed by 1 s).
- [ ] Export → import into an empty store reproduces the typo exceptions; malformed lines reported with line numbers.
- [ ] Matching ignores case (`Пирвет` and `пирвет` are one); the schema still has no counter table (ADR-0027).

## Test plan
UserData.Tests on temporary directories.

## Definition of Done (CLAUDE.md)
- [ ] Acceptance criteria restated, tests listed, task list created
- [ ] Tests written first and observed failing for the right reason
- [ ] Smallest change that makes them pass
- [ ] `dotnet build -warnaserror` and `dotnet test` fully green (no skipped tests)
- [ ] EvalHarness gates: n/a
- [ ] Self-review against this ticket, ARCHITECTURE and CLAUDE.md; no dead code or untracked TODOs
- [ ] Docs updated (ARCHITECTURE §8, `docs/user-data-format.md`, ticket status, ROADMAP board); commit message references `#086`
- [ ] Report: test counts, deferred items, open questions
