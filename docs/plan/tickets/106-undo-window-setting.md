# 106 — The undo window's settings: its length, undone words corrected again [win]

| Field | Value |
|---|---|
| Milestone | M7 — App, UI, onboarding |
| Environment | `windows-local` |
| Size | S |
| Status | Done |
| Blocked by | 093, 105, 109 |
| Blocks | 104 |

## Goal
The user chooses how long the undo window stays open, for example 5 s instead of 3 (the user's wish, 2026-12-21), in the
settings window, applied live. The user also chooses whether a word they undid may be corrected again (ADR-0050, the user's
decision of 2026-12-22).

## Scope
**In**
- `EngineSettings` and `UserSettings` get the length; 3 s stays the default. The range and step are asked of the user
  before code (proposed: 1 to 10 s, whole seconds) and recorded in an amendment of ADR-0050.
- The engine takes it through `Engine.ApplySettings` (093); `EngineConfiguration.Changed` compares it.
- **From 105:** `EngineSettings.CorrectsUndoneTokens` (off by default) exists and applies live; no stored setting has it yet.
  `UserSettings` and `SettingsStore` get it, `EngineConfiguration.For` and `Changed` map it.
- **From 109:** the option that a third Backspace deletes the undone word, and the length of its window: stored, mapped and
  given controls too, with an E2E test. The engine has them: `EngineSettings.DeletesUndoneText` (off) and `DeletionWindow` (3 s;
  the engine refuses a length outside 1 to 10 s, the store and the control also keep to whole seconds, ADR-0051), both applied
  live. `EngineConfiguration.For` and `Changed` do not map them yet.
- A control for each on the Correction page; texts in en/ru/uk.
- An E2E test of 105's rule on Windows: Backspace then `.` keeps the correction, two Backspaces undo it (`AppSession.Undo`,
  from 105; `PrivacySentinelTests` undo that way already).
- **From 105:** the length counts from the correction, for both Backspaces together (ADR-0050); the engine has it in
  `Engine._undoWindowLength`.

**Out:** separate lengths per correction kind.

## References
ADR-0025, ADR-0050, ADR-0051, ADR-0053; ARCHITECTURE §4.1 (live apply), §5.6, §10; ticket 093's notes.

## Projects and interfaces
`Core` (`EngineSettings`, undo window), `UserData`, `App` (`Settings/CorrectionPage`, `EngineConfiguration`), resx;
`Core.Tests`, `App.Tests`, `E2E.Tests`.

## Acceptance criteria
- [x] The length set in the window applies at once, without a restart (Core and E2E).
      `EngineSettingsLiveTests.TheUndoWindow_ChangedLive_HasItsNewLengthAtTheNextCorrection`,
      `AppHostTests.ALongerUndoWindowSavedInTheSettings_HoldsForTheNextCorrection`.
- [x] With "corrected again" on, `ghbdtn␣`, two Backspaces and a Space give `привет␣`; off, the default, `ghbdtn␣`. Set in the
      window, it applies at once. `AppHostTests.ASpaceAfterAnUndo_CorrectsTheWordAgain_OnlyWhereTheSettingsSaySo`.
- [x] A stored value out of range is refused as other engine settings are (`AppDiagnostic.EngineSettingsInvalid`), and
      the window offers only the range. In the file it takes its default and is counted
      (`SettingsStoreTests.AnInvalidField_…`), the store refuses to save it, and the engine refuses it too
      (`UndoWindowTests.ALengthOutOfRange_IsRefused`); `SettingsWindowTests.TheCorrectionPage_SavesUndosControls_AndOffersOnlyTheRange`.
- [x] E2E: 105's two cases in a real control. `AppHostTests.AfterACorrection_ABackspaceAndAFullStop_KeepIt`,
      `AfterACorrection_TwoBackspacesUndoIt`; 109's: `AThirdBackspace_DeletesTheUndoneWord_WithinTheWindowOfTheSettings`.

## Test plan
Core tests on fake time; `App.Tests` headless; `RequiresDesktop` E2E; repeated runs per `docs/TEST-STABILITY.md` §2.

## Definition of Done (CLAUDE.md)
- [x] Acceptance criteria restated, tests listed, task list created
- [x] Tests written first and observed failing for the right reason
- [x] Smallest change that makes them pass
- [x] `dotnet build -warnaserror` and `dotnet test` fully green on Windows incl. `RequiresDesktop`
- [x] Self-review against this ticket, ARCHITECTURE and CLAUDE.md; no dead code or untracked TODOs
- [x] Docs updated; commit message references `#106`
- [x] Report: what was done, test counts, deferred items, open questions

## Implementation notes (2026-12-22, 2026-12-23)
- **Decision of the user (2026-12-22),** ADR-0053: the undo window's length is 1 to 10 s in whole seconds, 3 s by default. An open
  window keeps its length; a changed one holds from the next correction on.
- **Design:** `EngineSettings.UndoWindow`; `UserSettings.Undo` (`UndoSettings`: `WindowSeconds`, `CorrectsUndone`, `DeletesUndone`,
  `DeletionWindowSeconds`), the group `undo` of `settings.json`. The lengths are whole numbers of seconds there, so no fraction can be
  stored. The deletion window's length reaches the engine only while its option is on, as the number of undos does (033).
- **`EngineSettingsInvalid`:** the store refuses or defaults what is out of range, so such a length does not reach the engine from it;
  the count stays the engine's own guard behind the store.
- **Tests:** Core.Tests 1949 → 1961, UserData.Tests 173 → 189, App.Tests 292 → 302, E2E.Tests 48 → 54. Written first against settings
  without effect: 8 failed in Core, the store's and the page's too. The E2E tests of the three settings failed with the mapping in
  `EngineConfiguration` taken out; 105's two guard what already held. Whole suite 4873 in 11 projects, none failed or skipped, on the dev
  machine.
- **An older failure found by the baseline:** both `TrayLanguageTests` (036) failed in every full `dotnet test` on the dev machine and
  passed alone. They are the first of E2E.Tests; in a full run the process first waits about 35 s for the other projects, and Windows
  then lets it bring no window of its own to the front before it had input. Reproduced alone by holding the test run lock for 35 s: both
  failed. The setup now types a key into the test window first, as a person's Alt+Tab or right click is input too: under the same hold
  both pass, and so does the full run. Assertions unchanged; noted in `docs/TEST-STABILITY.md` §1.
- **Looked at:** the correction page rendered on the headless platform in Russian; no manual round in the real window.
- **Stability self-check** (`docs/TEST-STABILITY.md` §1):
  - *Published is not idle:* the E2E tests wait for the recorded correction, for undo pending and for the text before each next key.
  - *Cold first paths:* `AppSession.TypeUntilCorrected` has the first, cold reading in the setup.
  - *The last input before a window comes to the front:* above.
  - *Leave the session as found:* each session stops its app and switches back to US; the window test closes its window.
  - *Failures name their cause:* the E2E waits print the session's state.
  - The others do not apply: the Core tests run on fake time, and no test holds a time budget. The two E2E tests past 3 s wait 3.5 s of a
    window of 10 s.
- **Repeated runs** (§2): Core.Tests and UserData.Tests 10 of 10 each locally, beside each other; at `cf2b19d`, 50 `windows-latest`
  runs each, 0 failures: the six new E2E cases and `TrayLanguageTests` ([51184638492](https://github.com/AlexLikholay/lang-switcher/actions/runs/51184638492)); App.Tests'
  settings, configuration and text classes ([51184638458](https://github.com/AlexLikholay/lang-switcher/actions/runs/51184638458)).
- **EvalHarness gates:** in CI, all five quality gates and the perf gate pass; thresholds unchanged.
- **CI:** [run 51184616733](https://github.com/AlexLikholay/lang-switcher/actions/runs/51184616733) (push) on `cf2b19d`: all 9 jobs green; on `windows-latest` 4873 tests in 11
  projects, on `ubuntu-latest` 3831 in 8, none failed or skipped.
- **Open for later tickets:** none.
