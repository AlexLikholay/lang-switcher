# 115 — Add the selected word to the dictionary [win]

| Field | Value |
|---|---|
| Milestone | M7 — App, UI, onboarding |
| Environment | `windows-local` |
| Size | S |
| Status | Done |
| Blocked by | 033, 072, 093 |
| Blocks | 104 |

## Goal
The user selects a word in any application and adds it to the user lexicon, not only the last word typed (the user's wish, 2026-12-23).

## The context menu
The user asked for an entry in the right-click menu. Each application draws its own text menu, and Windows has no way known to us to add
an entry to all of them (Explorer's menus are for files); confirm it against Microsoft's documentation first. Proposed instead, both from the selection
reader that manual conversion of a selection uses already:
- a tray menu entry "Add selected word to dictionary" beside "Add last word to dictionary";
- a hotkey, unassigned by default, set on the hotkeys page (094).

## Scope
**In**
- An engine command that reads the selection (UIA, else the Ctrl+Insert bridge of 072) and adds one word as a `manual` entry.
- The word's language: the script and the current layout, and where Russian and Ukrainian both fit, the rule asked below.
- Feedback that the word was added, or why not (nothing selected, several words, no letters, already there), content-free in the log.
- Texts in en/ru/uk; a stored hotkey; a note for 094.

**Out:** the lexicon's editor and removal (096).

## To ask the user before code
- Is the tray entry plus a hotkey right, as the application's own menu is out of reach?
- A selected word typed in the wrong layout (`ghbdtn`): add it as it stands (proposed), or its conversion?
- The language of a word both Cyrillic layouts can type: the current layout's (proposed), or ask.
- Several words selected: refuse (proposed), or add each.

## Notes
- The tray menu takes the foreground, so the selection must be read in the window the user came from. If that cannot be done safely, the
  hotkey alone remains.
- Password fields and excluded applications: nothing is read (ADR-0010, 0024). The word is stored as ADR-0027 allows and never logged.

## References
ADR-0010, 0011, 0013, 0024, 0027, 0040, 0043; ARCHITECTURE §5.6, §8, §10; tickets 029, 033, 072, 074, 091, 094, 096.

## Projects and interfaces
`Core` (an engine input), `Platform.Abstractions` (`Hotkey`), `UserData` (hotkey setting), `App` (tray menu, resx); Core, App and E2E tests.

## Acceptance criteria
- [x] A word selected in Notepad and in a browser is added by the hotkey, and by the tray entry if it is kept; it then vetoes and converts
      as a user-lexicon word. On a real Edit control: E2E `WordAdditionTests` (hotkey, veto, conversion), `PrivacySentinelTests.…AddedFromTheTray…`
      (the menu, with the mouse). **By hand in Notepad and a browser: with 096** (decision of the user), noted there.
- [x] No selection, several words, a password field and an excluded application add nothing, and the user sees why where it is safe to say.
      `WordAdditionTests` (Core), `AdditionWindowTests.EveryOutcome_…`; E2E `InAPasswordField_NothingIsAdded`.
- [x] The selection and the clipboard are left as they were. E2E `TheSelectedWord_IsAdded_…`; the bridge's restoring: ticket 072's tests.
- [x] The word is in no log (privacy sentinel). `PrivacySentinelTests.TheSentinel_SelectedAndAddedFromTheTray_IsOnDiskOnlyAsTheUserLexiconEntry`.

## Test plan
Core tests on the fake platform; `App.Tests` headless; `RequiresDesktop` E2E; repeated runs per `docs/TEST-STABILITY.md` §2.

## Definition of Done (CLAUDE.md)
- [x] Acceptance criteria restated, tests listed, task list created
- [x] Tests written first and observed failing for the right reason
- [x] Smallest change that makes them pass
- [x] `dotnet build -warnaserror` and `dotnet test` fully green on Windows incl. `RequiresDesktop`
- [x] EvalHarness gates
- [x] Self-review against this ticket, ARCHITECTURE and CLAUDE.md; no dead code or untracked TODOs
- [x] Docs updated; commit message references `#115`
- [x] Report: what was done, test counts, deferred items, open questions

## Implementation notes (2026-12-25)
- **Decisions of the user (2026-12-25):** ADR-0073: the tray's entry and a hotkey, as Microsoft's documentation confirms that only the
  Shell's own menus can be extended; the word as it stands; the language **asked** wherever several fit (not the current layout's);
  several words refused; the question and the outcome in a small window by the tray; the manual round together with 096.
- **Chosen without asking, for the user to object to:** a field of unknown password status is read, as manual conversion does; from the tray
  the clipboard is never used, so an application without a readable selection has the hotkey only; a run with a digit (`mp3`) is no word.
- **Design:** ARCHITECTURE §5.6 and §10, ticket 115's bullets. Core: `SelectedWord`, `WordAddition`, `WordAdditionOutcome`,
  `Engine.AddSelectionToDictionary`, `AddWordToDictionary`, `WordAdditionChanged`. App: `Additions/`, `ByTheTray` (shared with the journal's window).
- **Tests:** Core.Tests 2519 → 2590 (`SelectedWordTests`, `WordAdditionTests`; 66 of the first 69 failed against stubs, the other three expect
  nothing to happen or a refusal the stub had), App.Tests 313 → 326, UserData.Tests 200 → 201, E2E.Tests 55 → 59; the App and E2E tests were written with their code.
  5724 in 11 projects. Changed tests: the menu's items and texts, the settings' fields; `JournalTests` clicks the menu through `TrayMenu`, as
  the journal's entry is no longer the middle one.
- **Checked by mutations** (13, each reverted): two survived at first (another readable field in front after the menu; a field that becomes a
  password field before its reading) and got tests.
- **Stability self-check** (`docs/TEST-STABILITY.md` §1):
  - *Published is not idle, cold first paths:* the E2E tests wait for the readable focus and for the outcome counted or the entry on disk; a
    reading that ends at its deadline finds nothing selected, and the setup asks again, as a user would.
  - *Fakes keep their own time:* the Core and view-model tests run on fake time.
  - *Leave the session as found:* each test closes its windows and its app; the clipboard is not touched.
  - *Failures name their cause:* the waits print the session's state, the app's windows or its log.
  - *Timing bounds, allocation counts, build residue, spread repeats, start before subscribe, record before publish:* not applicable, but for the
    outcome, which is counted before it is published.
- **Repeated runs** (§2): Core.Tests' two classes and UserData.Tests 10 of 10 locally beside LangPackBuilder.Tests; at `6a7c090`, 50 `windows-latest` runs
  each, 0 failures: App.Tests' addition, tray, hotkey and journal window classes ([51842127492](https://github.com/AlexLikholay/lang-switcher/actions/runs/51842127492)); the four new E2E tests and
  `JournalTests.TheMenusItem_…` ([51842130693](https://github.com/AlexLikholay/lang-switcher/actions/runs/51842130693)).
- **CI:** [run 51842126941](https://github.com/AlexLikholay/lang-switcher/actions/runs/51842126941) (push) on `6a7c090`: all 9 jobs green (both test jobs, packs, quality gates, perf gate); on `windows-latest`
  5724 tests in 11 projects, on `ubuntu-latest` 4591 in 8, none failed or skipped.
- **Not checked by hand:** everything in real applications, and the menu opened by a real right click on the icon (096, 098).
- **Open for later tickets** (also noted there): 094, 096, 098, 099.
