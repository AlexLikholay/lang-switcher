# 096 — Settings: lexicon, data, about/licences [win]

| Field | Value |
|---|---|
| Milestone | M7 — App, UI, onboarding |
| Environment | `windows-local` |
| Size | M |
| Status | Todo |
| Blocked by | 046, 060, 062, 086, 093 |
| Blocks | 104 |

## Goal
Users can review and manage everything the app stores about them, and see all licences (ADR-0013, ADR-0018).

## Scope
**In**
- User lexicon editor: manual and learned entries shown separately; add, remove; learned entries reviewable and deletable.
- Exceptions list: view, delete.
- Import/export (062) with a per-line error report.
- **Delete all my data** with an explicit confirmation stating it cannot be undone.
- About: version, Apache-2.0 notice, each pack's sources and licences (generated in 046), third-party notices.
- **From 046:** each pack comes with `<language>.attribution.txt` (`PackAttribution.Text` of its manifest): per source, "name, version (licence)" and its attribution, a blank line between sources, no labels (show it under About's own, localised headings). The ledger is also in every pack's manifest (`sources[]`, `licenses[]`), so About can make the same text from the loaded pack. The ru pack's `LicenseRef-Lebedev` awaits its legal check (human task H5) before it ships.

- **From ADR-0035 (2026-12-08):** three lists, each with add, remove and its import/export: *layout exceptions* (shown
  as the words their keys type), *typo exceptions* (086; source shown: manual, undo, ignored) and the *user lexicon*.
  A typo exception offers "add to my words" in one click (a user-lexicon entry, `manual`).

- **From 060:** the store (`SqliteUserStore`) lists manual and learned entries (`Words(UserLexiconSource)`) and the
  exceptions (`Exceptions()`, keys as `ExceptionKey(ScanCode, ModifierState)` to render through a layout map: Shift and
  Caps Lock are not stored, so show the lower-case rendering), in the order added, with `CreatedAt`. It has no removal
  API: add `RemoveWord` / `RemoveException` there (cache first, then a queued `DELETE`), unless 062 did. The records'
  `ToString` prints no content (ADR-0011); display the fields themselves. Add Microsoft.Data.Sqlite (MIT), SQLitePCLRaw
  (Apache-2.0) and SQLite (public domain) to the third-party notices.

- **From 062:** export with `UserDataTransfer.Export(store, stream, hint)`: `hint` renders an exception's keys (lower
  case, in the source language's layout) for the file's comment; import with `UserDataTransfer.Import(store, stream)`,
  whose `UserDataImportReport` gives a `Failure` (nothing imported: `Unreadable`, `NotUtf8`, `TooLarge`) or the counts
  `Added` and `AlreadyPresent` and the `Errors` (line number and `UserDataLineError`): localise the kinds. "Delete all my
  data" is `UserDataEraser.DeleteAll(dataDirectory, userStore, settingsStore)`; it raises `SettingsStore.Changed` (the
  defaults), and `DeleteAllResult.IsComplete` is false when a file could not be deleted (say so; trying again is safe).

- **From 086 (2026-12-16):** typo exceptions: `SqliteUserStore.TypoExceptions()` / `TypoExceptions(TypoExceptionSource)`
  (`UserTypoException`: language, word as its lower-cased lookup form, source, `CreatedAt`; `ToString` content-free), add
  with `AddTypoException(language, word, TypoExceptionSource.Manual)`, remove with `RemoveTypoException(language, word)`
  (memory at once, then a queued `DELETE`; the pattern for `RemoveWord`/`RemoveException`). "Add to my words" is
  `AddWord(language, word, UserLexiconSource.Manual)`, leaving the typo exception as it is unless the UI removes it. Import
  and export carry them as the kind `typo`; "delete all my data" removes them.
  It did not add `RemoveWord` / `RemoveException`: removing records one by one is still this ticket's.

- **From 093 (2026-12-21):** a page is a `SettingsPage` added to `SettingsViewModel.Pages` with its `DataTemplate` in
  `SettingsWindow.axaml`. Every pack next to the app is mapped at the start (`AppData.PackLanguages`, `AppHost.PackLanguages`
  for the ones loaded whole): About can list them and their attributions whether enabled or not. "Delete all my data" raises
  `SettingsStore.Changed` with the defaults, which the window shows and the engine applies (every language enabled again).

- **From 115 (2026-12-25, decision of the user):** the manual round of "add the selected word" is made with this ticket, once the words
  added can be seen in the list. In Notepad, a browser (a field and the page's own text), Word and an application whose selection cannot
  be read (VS Code): the hotkey and the tray's entry, opened by a real right click on the icon; a word of Russian and Ukrainian letters
  (the question, each answer, Cancel, no answer); several words; a password field; the selection and the clipboard afterwards; the
  added word then stays as typed, and is converted to.

- **From 099 (2026-12-28):** in 099's manual round the tray's "add selected word" could not read the word selected in Notepad: 6 of 6 asked in the
  first ten minutes ended `NotReadable`, with 5 `SelectionDiagnostic.NothingSelected`. Find out why before 115's round here.

- **From 094 (2026-12-27, decision of the user):** once this ticket is finished, the user goes through **every setting by hand**, in
  the real window with a physical keyboard, by a checklist (together with 115's round above). Write the checklist in Russian as
  numbered steps, each with its expected result; every setting is changed, seen to work at once, and still there after a restart:
  - *General:* the UI language (each, and the system's), autostart, the update check, the journal's size.
  - *Languages:* each turned off and on; none enabled (the warning, the engine paused).
  - *Correction:* the four typo modes, *hide hint text*, the pair rule, undo with Backspace and its windows, both exception rules.
  - *Feedback:* the flash, the sound.
  - *Hotkeys:* the three manual conversion hotkeys and the interval; each chord assigned, pressed in another application and
    cleared; Esc; keys that make no chord; a chord of another of our hotkeys; one of another application or Windows; another
    window brought to the front while a row listens (typing there works); the reset.
  - *Applications* (095): one picked from the running ones and one typed; excluded (nothing corrected there, the tray says so),
    then removed (corrected again); strict, *typos* off; an unknown password status allowed, cancelled and left without an
    answer; a built-in rule changed and restored.
  - And this ticket's own pages: the lists, import and export, "Delete all my data", About.

**Out:** —

- **From 090:** "Delete all my data" is `AppHost.DeleteAllMyData()`: it closes the diagnostics log, calls `UserDataEraser.DeleteAll` and opens the log again (`DeleteAllResult.EntriesLeft` counts what could not be deleted). Pack load failures: `AppHost.PackFailures`.

## References
ARCHITECTURE §7.1, §8, §10; ADR-0011, ADR-0013, ADR-0018, ADR-0027.

## Projects and interfaces
`App` (lexicon, data and about pages), `App.Tests`.

## Acceptance criteria
- [ ] Adding a word to the en user lexicon vetoes converting it away from en (E2E).
- [ ] Deleting a learned entry removes it from the store.
- [ ] Export then import round-trips through the UI.
- [ ] "Delete all my data" leaves no app-written files in the data directory and resets the UI to defaults.
- [ ] About lists every pack's sources and licences; strings localised.

## Test plan
`App.Tests`; `RequiresDesktop` E2E for veto and delete-all.

## Definition of Done (CLAUDE.md)
- [ ] Acceptance criteria restated, tests listed, task list created
- [ ] Tests written first and observed failing for the right reason
- [ ] Smallest change that makes them pass
- [ ] `dotnet build -warnaserror` and `dotnet test` fully green on Windows incl. `RequiresDesktop`
- [ ] EvalHarness gates: n/a
- [ ] Self-review against this ticket, ARCHITECTURE and CLAUDE.md; no dead code or untracked TODOs
- [ ] The manual round of every setting made with the user by the checklist ("From 094"), its results recorded here
- [ ] Docs updated (ticket status, ROADMAP board); commit message references `#096`
- [ ] Report: what was done, test counts, deferred items, open questions
