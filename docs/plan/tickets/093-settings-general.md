# 093 — Settings: shell, languages, feedback [win]

| Field | Value |
|---|---|
| Milestone | M7 — App, UI, onboarding |
| Environment | `windows-local` |
| Size | M |
| Status | Done |
| Blocked by | 033, 034, 061, 085, 091 |
| Blocks | 094, 095, 096 |

## Goal
The settings window shell and its general pages.

## Scope
**In**
- Settings window (unloaded when closed) with navigation for the pages of 094–096.
- Languages: enabled languages = installed layouts ∩ available packs; toggles.
- Feedback: icon flash, sound.
- Retroactive pair rule toggle (default off).
  - **From 030:** the toggle is `EngineSettings.RetroactivePairCorrection` (Core). The engine reads its settings only when it is created (ticket 030 needed no more); applying the toggle live needs a way to hand the engine new settings, an engine input as the commands are, which this ticket adds.
- UI language; autostart; update check opt-in (default off).
- **From ADR-0035 (2026-12-08):** typo correction: the mode (`off`, `hotkey`, `hint` default, `auto`) with one line
  explaining each, and *hide hint text* (default off). Applied live as an engine input, as the retroactive pair toggle.
- Changes persisted through the settings store (061) and applied live.
- **From 061:** the view models change `SettingsStore.Current` with `with` and call `Save` (synchronous; invalid settings throw `ArgumentException`); `Changed` (raised on the saving thread, after the write, only when something changed) is where the live application starts. Fields: `EnabledLanguages` (ordered, may be empty), `Feedback.Flash`/`Sound`, `RetroactivePairCorrection`, `UiLanguage` (`System` default), `Autostart`, `UpdateCheck`, `TypoCorrection`, `HideHintText`.

- **From 085 (2026-12-15):** map `UserSettings.TypoCorrection` (`TypoCorrectionMode`) to `EngineSettings.TypoMode` (`Off`, `Hotkey`, `Hint`, `Auto`); the engine reads it when it is created. App profiles cap it per application (`typo: hint|off`, `strict` caps at hint), so the setting is the user's ceiling, not what every app does.
- **From 090:** `AppHost` applies the hotkey chords and autostart live on `SettingsStore.Changed`; the engine's settings (enabled languages, trigger, interval, typo mode, retroactive pair, profiles; `EngineConfiguration.For`) are read when the engine is created, so applying them live needs a new engine (or the engine's own live update): decide which here.

- **From 091 (2026-12-19):** the menu's Settings item is there, disabled (`TrayApplication.axaml`): bind a command. The tray applies `UiLanguage` and `Feedback` live already; a view model gets its texts from `UiTexts.For`. The sound must be easy to turn off (the user, 2026-12-19; it is off by default); its volume could be a setting too, as it is the app's own wave (`CorrectionSound`): decide here. `AppTrayHost.IsTray` takes every Avalonia window of the process for the tray's menu: a window the user types in needs to be told from it.
- **From 092 (2026-12-20):** `JournalWindow` shows how a window is opened once (`ShowOnly`), follows the app through a host of its own and is released when closed (`JournalWindowTests.Closed_…`). Its style that takes no focus is the journal's alone: the settings need the keyboard.

- **From ADR-0043 (2026-12-20):** two switches for automatic exceptions, both off by default: after N undos with Backspace (N from 1 to 10, 3 by default; 033: `UserSettings.ExceptionRules.AfterUndos` and `.Undos`, which the engine reads when it is created, `EngineSettings.UndosBeforeException`) and after a corrected word is deleted in another way (034: `UserSettings.ExceptionRules.AfterDeletion`, `EngineSettings.ExceptionAfterDeletion`; its line should say that the word must be selected whole). One line explains each; they hold for layout and typo corrections alike.

**Out:** hotkeys (094), profiles (095), lexicon/data/about (096).

## References
ARCHITECTURE §8, §10; ADR-0006, ADR-0013, ADR-0017.

## Projects and interfaces
`App` (settings views and view models), `App.Tests`.

## Acceptance criteria
- [x] View-model tests: each control reads and writes its setting; invalid states impossible (e.g. disabling every language shows a warning and keeps the engine paused).
- [x] Only languages with both an installed layout and a pack can be enabled.
- [x] Changes apply without restart (E2E: disabling ru stops en→ru corrections).
- [x] Window released after close; strings localised.

## Test plan
`App.Tests`; one `RequiresDesktop` E2E for live application.

## Definition of Done (CLAUDE.md)
- [x] Acceptance criteria restated, tests listed, task list created
- [x] Tests written first and observed failing for the right reason
- [x] Smallest change that makes them pass
- [x] `dotnet build -warnaserror` and `dotnet test` fully green on Windows incl. `RequiresDesktop`
- [x] EvalHarness gates: n/a
- [x] Self-review against this ticket, ARCHITECTURE and CLAUDE.md; no dead code or untracked TODOs
- [x] Docs updated (ticket status, ROADMAP board); commit message references `#093`
- [x] Report: what was done, test counts, deferred items, open questions

## Implementation notes (2026-12-21)
- **Decisions of the user (2026-12-21):** (1) changed engine settings reach the running engine as an engine input
  (`Engine.ApplySettings`), not through a new engine, so the journal, the context histories and the counters in memory stay;
  (2) every pack next to the app is mapped at the start, so a language enabled later finds its pack (ARCHITECTURE §4.1 amended);
  (3) with no language enabled the app pauses the engine and resumes it once one is enabled, where it paused it; the tray's
  pause item is disabled meanwhile; (4) the correction sound keeps one toggle and the volume of Windows' system sounds.
- **Core** (ARCHITECTURE §10, ticket 093's bullet): `Engine.ApplySettings`, `ApplySettingsCommand`; the decision policies,
  the profiles, the double-tap detector (where its key or interval changed: `ManualConversionHotkey.Has`) and the counters of
  undos (where their number changed: `UndoCounters.Needed`) are made anew; `EngineStateMachine.Restore` takes `Degraded` back
  once every enabled language has a pack; the focus followed is followed anew, so a changed profile applies at once. A typo
  hint ends where the languages or the typo mode change. The unused field `_retroactivePair` went (the policy holds it).
- **App:** `EngineConfiguration.Changed` (only the engine's part is applied; the order of the enabled languages is not the
  engine's), `LanguagesPause`, `AppData.PackFiles`/`PackLanguages`, `AppHost.PackLanguages`/`IsPausedForNoLanguage`,
  `AppDiagnostic.EngineSettingsInvalid`; `Settings/`: `ISettingsHost`, `AppSettingsHost`, `SettingsContext`, `SettingsPage`,
  `GeneralPage`, `LanguagesPage`/`LanguageRow`, `CorrectionPage`/`TypoModeChoice`, `FeedbackPage`, `SettingsViewModel`,
  `SettingsWindow`; 37 texts in en/ru/uk. The tray: `OpenSettingsCommand`, the pause item's guard, `LanguagesWithoutPack`
  only of enabled languages, and the settings window told from the menu by `ForegroundWindow.Handle` (Platform.Windows).
- **Invalid states impossible:** a language without a layout or a pack cannot be turned on (an enabled one can always be
  turned off, with a note of what it lacks); the number of undos is a list of 1–10 (the view model also clamps); a typo mode
  is never unselected but by choosing another; a save the store refuses shows what the store holds.
- **Language names** are the languages' own names from .NET (`CultureInfo.NativeName`, capitalised), not texts: the
  resource test allows no text equal in every language but the app's name.
- **Tests:** Core.Tests 1782 → 1798 (`EngineSettingsLiveTests` 11, `EngineStateMachineTests` +5), written first against a
  stub: 9 failed for that; one passed for the wrong reason and was rewritten. App.Tests 222 → 289 (`SettingsViewModelTests` 26,
  `SettingsWindowTests` 4, `LanguagesPauseTests` 3, `EngineConfigurationTests` +17, `AppDataTests` +2, tray +3 and changed),
  written with the view models and checked by mutations (the availability guard, the clamp: 4 failures). E2E.Tests 44 → 46
  (`AppHostTests.RussianDisabledInTheSettings_…`, `NoLanguageEnabled_…`): with the live application switched off both failed
  (`привет привет`, the engine not paused), restored both passed. Whole suite 4571 in 11 projects, none failed or skipped,
  on the dev machine.
- **Changed tests:** `AppDataTests.OnlyTheEnabledLanguages_AreLoaded` became `EveryPackNextToTheApp_IsLoaded_EnabledOrNot`
  (decision (2)); `TrayMenuTests` expects the settings item enabled and asking; `AppTrayHostTests` passes the user's windows;
  `EngineStatesTests`' `OnClicks` moved to `TestSupport` unchanged.
- **Stability self-check** (`docs/TEST-STABILITY.md` §1):
  - *Start before subscribe:* the view model subscribes, then reads; the pages read the store at each access.
  - *Published is not idle:* the E2E tests wait for the text, the state or the hook's records they need; the settings are
    saved before the keys are typed, and the engine reads its inputs in order.
  - *Fakes keep their own time:* the Core tests run on the fake platform's time.
  - *Leave the session as found:* each window test closes its window; each E2E test's session ends its app.
  - *Failures name their cause:* the E2E waits print the session's state (`Describe`) or the text found.
  - *Timing bounds, allocation counts, build residue, spread repeats, cold first paths, record before publish:* not applicable.
- **Repeated runs found** (flake-rate on `windows-latest`, at `6fa2cbf`): 4 of 50 E2E runs failed in the setup of
  `RussianDisabledInTheSettings_…`: the first, cold reading of the text took 32.3–32.7 ms, over the verifier's 30 ms, or the
  focus was not yet read through UI Automation, so the setup's `ghbdtn` stayed as typed (safe, ADR-0008). The setup now waits
  for a readable focus and types the word again (`AppSession.TypeUntilCorrected`, as 092's journal tests do); the paused test
  has its cold reading in its setup too.
- **Repeated runs** (`docs/TEST-STABILITY.md` §2), 50 on `windows-latest` each, 0 failures: App.Tests' settings, tray,
  configuration, data and pause classes at `6fa2cbf` ([50780134315](https://github.com/AlexLikholay/lang-switcher/actions/runs/50780134315));
  the two E2E tests at `130982f` ([50782590269](https://github.com/AlexLikholay/lang-switcher/actions/runs/50782590269)); the run
  before the fix: [50780138451](https://github.com/AlexLikholay/lang-switcher/actions/runs/50780138451) (4 of 50). The Core classes
  (`EngineSettingsLiveTests`, `EngineStateMachineTests`, `EngineStatesTests`) 10 of 10 locally, with UserData.Tests beside them
  as load.
- **CI:** [run 50782591120](https://github.com/AlexLikholay/lang-switcher/actions/runs/50782591120) (push) on `130982f`: every job
  green (both test jobs, packs, five quality gates, perf gate); on `windows-latest` 4571 tests in 11 projects, on
  `ubuntu-latest` 3558 in 8, none failed or skipped.
- **Looked at:** the four pages rendered on the headless platform in Russian (no manual round in the real tray yet).
- **Not measured:** the memory budget with the settings window open (ARCHITECTURE §11.2: under 150 MB); left to 104's
  budget check.
- **Open for later tickets** (also noted there): 094, 095, 096 (a page is a `SettingsPage`; what already applies live).
