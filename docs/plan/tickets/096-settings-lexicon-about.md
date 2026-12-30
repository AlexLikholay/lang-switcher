# 096 — Settings: lexicon, data, about/licences [win]

| Field | Value |
|---|---|
| Milestone | M7 — App, UI, onboarding |
| Environment | `windows-local` |
| Size | M |
| Status | Done |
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
- [x] Adding a word to the en user lexicon vetoes converting it away from en (E2E).
- [x] Deleting a learned entry removes it from the store.
- [x] Export then import round-trips through the UI.
- [x] "Delete all my data" leaves no app-written files in the data directory and resets the UI to defaults.
- [x] About lists every pack's sources and licences; strings localised.

## Test plan
`App.Tests`; `RequiresDesktop` E2E for veto and delete-all.

## Definition of Done (CLAUDE.md)
- [x] Acceptance criteria restated, tests listed, task list created
- [x] Tests written first and observed failing for the right reason (the store's; those of the pages were written after their code and checked by mutations)
- [x] Smallest change that makes them pass
- [x] `dotnet build -warnaserror` and `dotnet test` fully green on Windows incl. `RequiresDesktop`
- [x] EvalHarness gates: n/a
- [x] Self-review against this ticket, ARCHITECTURE and CLAUDE.md; no dead code or untracked TODOs
- [x] The manual round of every setting made with the user by the checklist ("From 094"), its results recorded here
- [x] Docs updated (ticket status, ROADMAP board); commit message references `#096`
- [x] Report: what was done, test counts, deferred items, open questions

## Implementation notes (2026-12-28)
- **Design:** ARCHITECTURE §8 and §10, ticket 096's bullets; CONTEXT: *Third-party notices*. UserData: `RemoveWord`, `RemoveException`; the export's
  hint is asked for the exception. Core: `SelectedWord` is public. LanguagePacks: `PackAttribution` (moved from the builder),
  `PackLexiconProvider.ManifestFor`. App: four pages, `WritingPause`, `UsersWindow`, `LicenceFiles`, `THIRD-PARTY-NOTICES.txt`; 69 texts in en/ru/uk.
- **Why the tray's "add selected word" read nothing ("From 099"):** after a click on the icon the taskbar has the foreground, and Windows gives it
  back to the taskbar once the menu closes, never to the user's window; the engine waited its second for the focus and said
  `NotReadable`. Reproduced on the dev machine with a test window and with Notepad. 115's E2E test asked the menu to open without the
  taskbar in front. Fixed: the app brings the user's window back (`UsersWindow`); the new E2E test fails without it. A real right
  click on the icon itself, and through the overflow of hidden icons, is still to be checked by hand (the round).
- **Chosen without asking, for the user to object to:** import and export have one file for the three lists (the decision of 2026-12-09, ticket 062; ADR-0035's
  note could be read as a file for each); the engine is paused while a word is written in a list's box, so the tray shows *Paused* then;
  "delete all my data" also empties the correction journal; a single record is deleted without asking; the notices and licences are in English.
- **After "delete all my data"** the only file in the data directory is the new, empty-started diagnostics log (ticket 090 opens it again).
- **Tests:** UserData.Tests 202 → 206 (`RemovalTests`), App.Tests 419 → 471 (`UserDataPagesTests`, `SettingsWindowTests` +4, `WritingPauseTests`,
  `UsersWindowTests`), E2E.Tests 63 → 67 (`UserDataSettingsTests` 3, `WordAdditionTests` +1). Whole suite 6082 in 11 projects (6022 before).
- **Changed tests:** the lists of the pages have the four new ones; the export's hint in `UserDataTransferTests` takes the exception; `TrayMenu.ClickAsync` can start from the taskbar.
- **Checked by mutations:** 9 in the App and 1 in `AppTrayHost`, each caught, then reverted.
- **Local runs:** two full runs, each with one failure. The first: `FocusSchedulingTests.AFocusChangeWithoutAWinEvent_IsFoundByPolling_AndCounted`, a
  timing bound on code this ticket does not touch (seen 1 in 100 before, ticket 008), green in the two runs after it. The second, on the final product code: the new
  tray test, whose search for the added word matched any file (an empty key sequence), so it never opened the menu; corrected, it passes. That run had not
  been repeated whole on the dev machine after the correction; CI's was.
- **Architecture tests:** ArchUnitNET cannot read the static constructor Avalonia's compiler makes for a nested boolean binding (`List.IsEmpty`); the lists
  give their empty text instead (`UserDataList.EmptyText`).
- **Stability self-check** (`docs/TEST-STABILITY.md` §1):
  - *Published is not idle:* the E2E tests wait for the engine's state, the decision counted or the entry on disk.
  - *Cold first paths:* corrections are typed until corrected; the tray's reading is asked again, as a user would.
  - *The last input before a window comes to the front:* the tray test sends its window a key before it brings the taskbar to the front.
  - *Leave the session as found:* each session ends its app; the window tests close their windows; the stores' directories are deleted.
  - *Failures name their cause:* the waits print the session's state, the app's windows or its log.
  - *Start before subscribe, timing bounds, allocation counts, build residue, spread repeats, fakes' time, record before publish:* not applicable.
- **Repeated runs** (§2): the store's three classes 10 of 10 locally beside LangPackBuilder.Tests; 50 on `windows-latest` each, 0 failures: App.Tests' new and settings
  classes at `12c5ee5` ([52318946134](https://github.com/AlexLikholay/lang-switcher/actions/runs/52318946134)); `UserDataSettingsTests` and `WordAdditionTests` at `1648ed1`
  ([52332754687](https://github.com/AlexLikholay/lang-switcher/actions/runs/52332754687)). Before that: the tray test's own fault failed all 50 at `12c5ee5` ([52318953485](https://github.com/AlexLikholay/lang-switcher/actions/runs/52318953485)); then
  `AWordNoPackHas_OnceAdded_IsConvertedTo` (ticket 115) failed 1 of 50 twice, for two causes in its setup, both beside a busy service of the
  runner: the field's first reading through UI Automation failed after 2.6 s and is not made again before the focus moves ([52325197135](https://github.com/AlexLikholay/lang-switcher/actions/runs/52325197135):
  the setup now starts the app anew); a selection's reading past its deadline still held the UIA thread, and the four attempts after it
  were refused at once ([52329136396](https://github.com/AlexLikholay/lang-switcher/actions/runs/52329136396): each attempt now waits for the thread). No assertion changed.
- **CI:** [run 52332756434](https://github.com/AlexLikholay/lang-switcher/actions/runs/52332756434) (push) on `1648ed1`: all 9 jobs green (both test jobs, packs, quality gates, perf gate); on `windows-latest`
  6082 tests in 11 projects, on `ubuntu-latest` 4795 in 8, none failed or skipped.
- **Looked at:** the four pages rendered on the headless platform in Russian, one in Ukrainian.
- **Manual round** (the user, 2026-12-29 and 2026-12-30, by `docs/testing/settings-round.md`): every section `ok`, a real right click on the tray's icon included, but for what follows; Pause was not tried (the keyboard has none).
  All of it was looked into on the engine with the real packs. English had been left off by the user during the round, which is why `help` was refused.
  - **Fixed here:** *add last word* took anything (`mp3`, `foo@bar.com`) and said nothing: it now follows the rules of a selected word and tells what became of it, as does implicit learning, silently. An import took words with digits and of
    other letters (`OtherLetters`; the file format itself is as it was). The languages offered in the lists: those with an installed layout and a pack, live. A word some languages have already is asked for the others only.
    Texts: no word (its language may be off), nothing selected (VS Code gives an empty selection), the typo mode *by hotkey*, the presses of the manual conversion key, what the dictionary does.
  - **Tickets of their own:** 132 (a user's word against a word of a pack, and the layout it tells), 133 (an exception and typo fixes), 134 (undo of an accepted hint), 135 (implicit learning off by default), 136 (a search for more such clashes),
    137 (`мі` → `мы` and other Russian and Ukrainian twins); VS Code's selection: noted in 098.
  - **Tests:** Core.Tests +7, UserData.Tests +1, App.Tests +3, written first and seen to fail. One expectation changed by the user's decision: a word added to one language is no longer asked for that one (`WordAdditionTests`).
  - **A fault of the tray test's own:** `FromTheTray_OpenedInTheTaskbar_…` failed in one of two CI runs on `a5c1ec6` ([52728808680](https://github.com/AlexLikholay/lang-switcher/actions/runs/52728808680)). After an attempt whose reading found nothing, the next one took the window that told so, open for 4 s,
    for its own and judged the foreground before the menu's entry ran. Shown with a first attempt that selects nothing: 8 of 8 fail ([52730944482](https://github.com/AlexLikholay/lang-switcher/actions/runs/52730944482)), with the wait for that window to close 0 of 8
    ([52730948866](https://github.com/AlexLikholay/lang-switcher/actions/runs/52730948866)). No assertion changed. *Published is not idle* (`docs/TEST-STABILITY.md` §1).
  - **Repeated runs after the round:** the changed Core and UserData classes 10 of 10 locally; 50 on `windows-latest` each, 0 failures: `UserDataPagesTests` and `AdditionWindowTests` ([52728926170](https://github.com/AlexLikholay/lang-switcher/actions/runs/52728926170)), `WordAdditionTests`
    with the tray test's fix ([52732687406](https://github.com/AlexLikholay/lang-switcher/actions/runs/52732687406)). The desktop tests on the dev machine before that fix: 151, all passed.
  - **CI after the round:** [run 52732684162](https://github.com/AlexLikholay/lang-switcher/actions/runs/52732684162) (push) on `11040b0`: all 9 jobs green; 6093 tests on `windows-latest` in 11 projects, 4803 on `ubuntu-latest` in 8, none failed or skipped.
- **Open for later tickets** (noted there): 098 (a field whose first reading failed), 100 (the licence files, the runtime's notices), 104 (whether the packs' full licence texts must ship).
