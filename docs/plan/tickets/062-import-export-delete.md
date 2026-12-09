# 062 — Import/export and "delete all my data" [cloud]

| Field | Value |
|---|---|
| Milestone | M5 — UserData |
| Environment | `cloud` |
| Size | S |
| Status | Done |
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

- **From 060:** `SqliteUserStore` (UserData) lists the records in the order added (`Words()`, `Words(source)`,
  `Exceptions()`: snapshots, any thread); an exception's keys are `ExceptionKey(ScanCode, ModifierState)`, Shift and
  Caps Lock left out, and `user.db` stores them as `key_seq`, the key-sequence form as unsigned 16-bit little-endian
  integers (scan code `0xE0xx` when extended, then the modifiers' flags, for each key; `ExceptionKey` gives both). An
  import can add through `AddWord` and `AddException` (an existing record changes nothing; a duplicate in any case is
  dropped by the store). "Delete all" must `Dispose` the store first (its writer holds the database open; Windows
  refuses to delete an open file) and empty its memory: it has no removal API yet, add one here or reopen the store on
  the emptied directory. Set-aside databases (`user.db.corrupt-*`, `user.db.newer-*`, with any `-journal`) are user data
  too: delete them with the rest.

**Out:** UI (096); typo exceptions (086).

## References
ARCHITECTURE §8, §9; ADR-0011, ADR-0013, ADR-0027.

## Projects and interfaces
`UserData` (import/export, data wipe), `UserData.Tests`.

## Acceptance criteria
- [x] Export → import into an empty store reproduces identical records.
- [x] Malformed lines are reported with line numbers and not imported; valid lines are.
- [x] After "delete all", the data directory contains no files written by the app.
- [x] Format documented in `docs/user-data-format.md`.

## Test plan
Unit tests on temporary directories. No golden pairs.

## Definition of Done (CLAUDE.md)
- [x] Acceptance criteria restated, tests listed, task list created
- [x] Tests written first and observed failing for the right reason
- [x] Smallest change that makes them pass
- [x] `dotnet build -warnaserror` and `dotnet test` fully green (no skipped tests)
- [x] EvalHarness gates: n/a (no decision change)
- [x] Self-review against this ticket, ARCHITECTURE and CLAUDE.md; no dead code or untracked TODOs
- [x] Docs updated (format doc, ticket status, ROADMAP board); commit message references `#062`
- [x] Report: what was done, test counts, deferred items, open questions

## Implementation notes (2026-12-09)
- **Decisions (user, 2026-12-09)**, asked before the tests were written, where the ticket read two ways:
  - *Format:* one file, the record's kind first (`lexicon`, `exception`; 086's `typo` fits), and the exception's source
    written as its last field: the ticket's line had none, but without it a round trip cannot reproduce the records. Keys
    as hexadecimal scan codes separated by spaces (`E038` when extended), modifiers as `+Ctrl`/`+Alt`/`+AltGr`/`+Win`; the
    hint is a trailing `#` comment the App renders. Creation times are not exported.
  - *Import merges:* it only adds; an existing record (or a repeat in the file) is counted as already present. A
    malformed line is reported by number and kind and skipped; fatal (nothing applied): the file cannot be read, is not
    UTF-8, or exceeds 16 MiB. An unknown kind is a line error, so an older version imports a newer file's known lines.
  - *Delete all* deletes only the files the app writes (database, journal and set-asides; settings, `.tmp` and
    set-asides; the `logs` folder), never other files or the directory; the stores go on without a restart.
- **Decided while implementing, from the docs:** languages are validated as settings validate them (2–3 lower-case ASCII
  letters; shared as `LanguageSubtags`), an exception's two languages must differ; a word has no white space or control
  character (a token's core has neither); a key must be storable as `user.db` stores it (`UserDatabase.IsStorableKey`,
  shared with the load's validation); a BOM, CRLF, blank lines and indented comments are accepted; every line is parsed
  before any record is added; the export is UTF-8 without a BOM, LF, a header comment naming the format; a hint with a
  control character is left out so it cannot break its line. After "delete all" no `user.db` exists until the next record
  (the writer creates the database again at the current schema), so the directory holds no app file.
- **Design** (UserData): `UserDataTransfer` (`Export`, `Import`, `MaxImportBytes`), `UserDataImportReport`
  (`UserDataImportFailure`, `UserDataImportError`, `UserDataLineError`; content-free), `UserDataEraser` (`DeleteAll`,
  `LogsDirectoryName`), `DeleteAllResult`; internal `UserDataFiles` (deletes a store's exact names and set-aside
  prefixes, counts what it cannot delete). `SqliteUserStore`: internal `TryAddWord` / `TryAddException` (whether added),
  `DeleteAll`; adds and the emptying share a short lock (`_mutation`, no I/O under it) so that a record is in memory
  exactly when it is queued for disk; the deletion is queued to `UserStoreWriter` (a `Deletion` item after the records
  before it: it closes the connection and deletes the files). `SettingsStore.DeleteAll` (internal): deletes its files,
  defaults, `Changed`.
- **Tests:** UserData.Tests 150 (+14): `UserDataTransferTests` 9 (round trip across a restart, the exact export with a
  hint, a hint that would break its line, 16 malformed lines with numbers and kinds and the valid ones imported, BOM/CRLF/
  comments, duplicates in the file and the store, not UTF-8, too large, a stream failing mid-read), `DeleteAllTests` 5
  (only the app's files deleted and a foreign file kept, the stores empty and at the defaults and persisting what comes
  next, records still queued deleted too, words added while deleting in memory exactly when on disk, a file that cannot be
  deleted making the result incomplete). Every UserData test passed 8 runs of 8 in the cloud container.
- **CI:** [run 48414349060](https://github.com/AlexLikholay/lang-switcher/actions/runs/48414349060) (push) on `72e5dd0`:
  every job green (Linux 164 s, Windows 173 s; packs, perf gate, five quality gates); on `ubuntu-latest` 2765 tests in
  8 projects, on `windows-latest` 3203 in 11 (UserData.Tests 150 on both), none failed or skipped.
- **Open for later tickets** (also noted in those tickets): 086 (the `typo` kind, its cache in `DeleteAll`), 090 (the
  `logs` folder; close the log file around "delete all"), 096 (the UI of import, export and delete all; per-record
  removal APIs are still its own).
