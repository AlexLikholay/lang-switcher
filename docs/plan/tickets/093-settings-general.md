# 093 — Settings: shell, languages, feedback [win]

| Field | Value |
|---|---|
| Milestone | M7 — App, UI, onboarding |
| Environment | `windows-local` |
| Size | M |
| Status | Todo |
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
- [ ] View-model tests: each control reads and writes its setting; invalid states impossible (e.g. disabling every language shows a warning and keeps the engine paused).
- [ ] Only languages with both an installed layout and a pack can be enabled.
- [ ] Changes apply without restart (E2E: disabling ru stops en→ru corrections).
- [ ] Window released after close; strings localised.

## Test plan
`App.Tests`; one `RequiresDesktop` E2E for live application.

## Definition of Done (CLAUDE.md)
- [ ] Acceptance criteria restated, tests listed, task list created
- [ ] Tests written first and observed failing for the right reason
- [ ] Smallest change that makes them pass
- [ ] `dotnet build -warnaserror` and `dotnet test` fully green on Windows incl. `RequiresDesktop`
- [ ] EvalHarness gates: n/a
- [ ] Self-review against this ticket, ARCHITECTURE and CLAUDE.md; no dead code or untracked TODOs
- [ ] Docs updated (ticket status, ROADMAP board); commit message references `#093`
- [ ] Report: what was done, test counts, deferred items, open questions
