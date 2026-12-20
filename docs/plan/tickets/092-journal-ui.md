# 092 — Correction journal window [win]

| Field | Value |
|---|---|
| Milestone | M7 — App, UI, onboarding |
| Environment | `windows-local` |
| Size | S |
| Status | Done |
| Blocked by | 085, 091 |
| Blocks | 104 |

## Goal
Show the last 20 corrections with **Undo** and **Never like this** (ARCHITECTURE §10).

## Scope
**In**
- Window listing the in-memory journal (as-typed → result, language direction, time); nothing is persisted.
- **Never like this** → exception (source `manual`) via the engine.
- **Undo** from the journal per ADR-0028: enabled only when UIA verification confirms the corrected text is still immediately before the caret in the same focus context; it then restores the as-typed text (an exception only under the rule of undos, ADR-0043). Otherwise disabled; only **Never like this** is offered.
- **From 026:** `Engine.Journal` (internal `CorrectionJournal`, capacity 20, oldest first, in memory only) gives `CorrectionJournalEntry` records: time, focus context, source layout, target language and layout, whether the switch was confirmed, the as-typed text, the text, the boundary. Entries hold typed content: never log them (their `ToString` shows lengths only). There is no read model or event for a UI yet, and no undo or "never like this" entries (027).
- **From 027:** `CorrectionJournalEntry` now also holds `SourceLanguage`, `UndoExceptions` (what "Never like this" records: core keys, from, to, one for each language of the text's layouts) and `IsUndo`. An undo is journalled as an entry of its own (`IsUndo`; `AsTyped` is the correction's text it took back, `Text` the as-typed text it restored, `TargetLayout` the layout it switched back to, `UndoExceptions` empty). Journal Undo (ADR-0028) can build its plan as `Engine.UndoAsync` does.
- **From 029:** a selection's conversion is not journalled (decision of 2026-12-04).
- **From 028:** the journal also records manual conversions (`CorrectionJournalEntry.IsManual`, the text a conversion cycle ended on in place of the text before its first press, no undo exceptions); decide what Undo and "never like this" mean for them (ADR-0028 speaks of corrections).

- **From ADR-0035 (2026-12-08):** two tabs, *Layout* and *Typos*, by `CorrectionJournalEntry.Kind` (085); a
  combined correction is a typo entry. "Never like this" on a typo entry records a typo exception (085), on a layout
  entry the exceptions it records today.

- **From 085 (2026-12-15):** `CorrectionJournalEntry.Kind` tells the tabs; a typo entry has `TypoException` (the as-typed core and its language). Manual conversions that kept a typo text and accepted typo hints are typo entries with `IsManual`. "Never like this" is `Engine.NeverLikeThis(entry)` (internal, an engine input from any thread): a typo entry (a combined one included, decision of the user 2026-12-15) records its typo exception, a layout entry its `UndoExceptions`, each with source `manual`; an undo entry records nothing. There is still no read model or change event of the journal for a UI.

- **From 091 (2026-12-19):** the menu's item is there, disabled (`TrayApplication.axaml`): bind a command. The app has no window yet; the lifetime shuts down only explicitly (`TrayUi`), so a window may close freely and must be released then (no field keeps it). `AppTrayHost.IsTray` takes every Avalonia window of the process for the tray's menu: the language shown stays the last app's while the journal is in front. Texts go into `TextKey` and the three `Strings*.resx`.

- **From 033 (2026-12-20, ADR-0043):** an undo records no exception by default, so **Never like this** here is the only way to forbid an unwanted conversion at once. An undo from the journal must follow the same rule: it counts for the rule of undos (`Engine.CountUndo`) and removes the correction's label, nothing more.

**Out:** tray (091).

## References
ARCHITECTURE §10; ADR-0008, ADR-0011, ADR-0014, ADR-0028.

## Projects and interfaces
`App` (journal view), `App.Tests`.

## Acceptance criteria
- [x] Shows exactly the engine's last 20 corrections, newest first. `JournalWindowCommandsTests.TheItems_…`, `JournalViewModelTests.TheRows_…`.
- [x] **Never like this** creates an exception; the same key sequence is not converted afterwards (E2E). `JournalTests.AClickOnNeverLikeThis_…`, with a mouse click on the real window.
- [x] **Undo** per ADR-0028: enabled and restoring the text when verification confirms it is right before the caret; disabled when the caret moved, the focus changed, or verification is unavailable (a test for each case). `JournalTests.AClickOnUndo_…`, `Undo_IsDisabled_…`; the cases: `JournalWindowCommandsTests.OnceTheTextBeforeTheCaretIsAnother_…`, `WhereTheReadingGivesNoAnswer_…`, `APressWhileTheReadingGivesNoAnswer_…`.
- [x] Closing the window releases it (memory check). `JournalWindowTests.Closed_…` (window, view model and row collected); 34 MB private working set after it was opened and closed (`JournalTests.TheMenusItem_…`, budget 80 MB).
- [x] All strings localised (en/ru/uk). `UiTextsTests`, `NoHardCodedTextTests`.

## Test plan
`App.Tests` view-model tests; `RequiresDesktop` E2E for "Never like this" and Undo.

## Definition of Done (CLAUDE.md)
- [x] Acceptance criteria restated, tests listed, task list created
- [x] Tests written first and observed failing for the right reason
- [x] Smallest change that makes them pass
- [x] `dotnet build -warnaserror` and `dotnet test` fully green on Windows incl. `RequiresDesktop`
- [x] EvalHarness gates: n/a
- [x] Self-review against this ticket, ARCHITECTURE and CLAUDE.md; no dead code or untracked TODOs
- [x] Docs updated (ADR if needed, ticket status, ROADMAP board); commit message references `#092`
- [x] Report: what was done, test counts, deferred items, open questions

## Implementation notes (2026-12-20)
- **Decisions of the user (2026-12-20):** (1) the window lies over the others and takes the focus neither when it opens nor when it is clicked, as an ordinary window would leave **Undo** disabled nearly always (ADR-0028 asks for the same focus context); (2) manual conversions and accepted typo hints can be undone under the same verification, which counts for no rule of undos; "Never like this" on an accepted hint records its typo exception (085), and a manual layout conversion has nothing to forbid.
- **Core** (ARCHITECTURE §10): `Engine.JournalItems`, `JournalChanged`, `FollowJournal`, `UndoFromJournal`, `NeverLikeThis(JournalItem)`; `JournalItem`; `CorrectionJournalEntry.Label` (the context-history label an undo removes, whatever was labelled since; `ContextHistories.Remove`), `TokenBuffer.ForgetText`.
- **Stricter than an undo at once:** the text must stand alone before the caret (`итак` ends as `так` does), only the newest entry of the focus can be undone, and none ended by Enter or Tab (ADR-0025).
- **App** (`Journal/`): `IJournalHost`, `AppJournalHost`, `JournalViewModel`, `JournalRow`, `JournalWindow`; the tray's item opens it. Undo entries are shown without buttons, since they are the engine's entries too.
- **Found on the way:** Windows takes the foreground from the user's window before the pressed window answers `WM_MOUSEACTIVATE`, so `MA_NOACTIVATE` is too late; `WS_EX_NOACTIVATE` works, with `WS_EX_APPWINDOW` for the taskbar and Alt+Tab.
- **Tests:** Core.Tests 1746 → 1782 (`JournalWindowCommandsTests` 35, `ContextHistoriesTests` +1), written first against stubs: 36 failed for that. App.Tests 204 → 222 (written with the view model, checked by mutations). E2E.Tests 40 → 44 (`JournalTests`). Whole suite 4486 in 11 projects, none failed or skipped, on the dev machine. Changed tests: `CorrectionFlowTests` names the new member `Label`; `TrayMenuTests` expects the journal's item enabled.
- **Checked by mutations** (each reverted): the stand-alone reading, the second reading at the press, the label removed, the rule of undos for a manual entry, the release, the rows' identity, the buttons' update: each fails a test (two tests were sharpened for it).
- **Stability self-check** (`docs/TEST-STABILITY.md` §1):
  - *Start before subscribe:* the view model subscribes, then reads the entries; the engine publishes anew when the window opens.
  - *Published is not idle:* the E2E tests wait for the button's state, the text or the record they need, never for a time; the menu is clicked once it has stopped moving.
  - *Fakes keep their own time:* the Core tests run on fake time.
  - *Cold first paths:* a reading that misses its 30 ms is made again after 500 ms, so a cold one costs the test no failure.
  - *Timing bounds run alone:* E2E.Tests run `Alone`; the memory budget is no time bound.
  - *Leave the session as found:* each test closes its window; the UI thread of the test process ends with it.
  - *Failures name their cause:* the waits print the session's state, or the app's windows.
  - *Allocation counts, build residue, spread repeats, record before publish:* not applicable.
- **Repeated runs found** (flake-rate on `windows-latest`), each cause named and the setup fixed: a first reading of the text over the verifier's 30 ms left the setup's word as typed (safe: the word is typed again); a reading through UI Automation that never came left the field unreadable (the setup waits for it); a window of Windows Terminal on the runner took the foreground and the click meant for the journal (the click is repeated, the user's window in front, until the journal has the press). The window opened in the middle of the screen: the screens are known only once it is open, so it is placed then.
- **Repeated runs** (`docs/TEST-STABILITY.md` §2), at `e0286ec`, 50 on `windows-latest` each, 0 failures: `JournalTests` ([50682492004](https://github.com/AlexLikholay/lang-switcher/actions/runs/50682492004)); App.Tests' journal classes ([50682496000](https://github.com/AlexLikholay/lang-switcher/actions/runs/50682496000)). The runs before the fixes: [50673843482](https://github.com/AlexLikholay/lang-switcher/actions/runs/50673843482) (1 of 50), [50676488102](https://github.com/AlexLikholay/lang-switcher/actions/runs/50676488102) (3 of 50), [50680817707](https://github.com/AlexLikholay/lang-switcher/actions/runs/50680817707) (1 of 50). The Core classes 10 of 10 locally, with UserData.Tests beside them as load.
- **CI:** [run 50682492839](https://github.com/AlexLikholay/lang-switcher/actions/runs/50682492839) (push) on `e0286ec`: every job green (both test jobs, packs, five quality gates, perf gate); on `windows-latest` 4486 tests in 11 projects, on `ubuntu-latest` 3542 in 8, none failed or skipped.
- **Not checked by hand:** the window beside real applications (Word, browsers, Telegram); left to the matrix (098).
- **Open for later tickets** (also noted there): 093 (the settings window), 098 (the journal in real applications), 100 (the window has no icon of its own: the app has none yet).
