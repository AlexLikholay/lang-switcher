# 094 — Settings: hotkeys [win]

| Field | Value |
|---|---|
| Milestone | M7 — App, UI, onboarding |
| Environment | `windows-local` |
| Size | S |
| Status | Done |
| Blocked by | 074, 085, 093 |
| Blocks | 097 |

## Goal
Every hotkey is re-assignable with conflict detection (ADR-0014).

## Scope
**In**
- Editor for: manual conversion (default double Right Ctrl; alternatives double Right Shift, Pause), convert selection, pause, add last word (unassigned by default).
- Key capture via 074's raw capture mode; conflict detection via 074's helper and against our own assignments.
- Reset to defaults.
- **From 028:** the double-tap interval is `ManualConversionHotkey`'s constructor parameter (`DefaultInterval` 300 ms); the engine creates it with the default until the settings pass one.
- **From 074 (ADR-0040):** the engine takes the double-tap key and interval as `EngineSettings.ManualConversionKey`
  (`RightCtrl`, `RightShift`, or null for Pause) and `EngineSettings.DoubleTapInterval`; Pause and the chords are bindings
  of `IKeyboardSource.SetHotkeys` (090 composes them). Capture keys with `WindowsKeyboardSource.Capture()`: a `KeyCapture`
  whose `Keys` give each physical keystroke with the modifiers held (scan code, kind, direction), swallowed from every
  window and the engine, no hotkey firing meanwhile; dispose it when the editor stops listening (it ends by itself after
  30 s, `CaptureLongestDuration`). A chord is the modifiers held at a non-modifier key-down and that key; translate its scan
  code to the settings' key name. Check conflicts with `HotkeyRegistration.Check(chord)` (`Free`, `Taken`,
  `Unavailable`); our own chords are not registered, so check them against each other too.

- **From ADR-0035 (2026-12-08):** the *accept typo fix* hotkey (unassigned by default), a swallowed chord of 074 that
  sends `Engine.AcceptTypoFix()` (085). The manual-conversion hotkey also accepts a typo hint (its text comes first
  in the cycle).
- **From 061:** `UserSettings.Hotkeys`: `ManualConversion` (`ManualConversionTrigger`), `DoubleTapInterval` (150–600 ms, whole ms; pass it to `ManualConversionHotkey`), and the chords `ConvertSelection`, `Pause`, `AddLastWord`, `AcceptTypoFix` as text (`HotkeyChord.IsValid`: `Ctrl+Alt+Shift+Win+Key` in that order; a key other than F1–F24 and Pause needs Ctrl, Alt or Win), null when unassigned. Conflict detection between them is this ticket's; translate 074's captured keys to that text.

- **From 085 (2026-12-15):** the accept typo fix chord is bound with `HotkeyBinding(Hotkey.AcceptTypoFix, chord)` through `IKeyboardSource.SetHotkeys`; the engine accepts the pending hint on `HotkeyPressed(AcceptTypoFix)` and does nothing without one. The manual-conversion hotkey also accepts a hint: its text comes first in the cycle.

- **From 093 (2026-12-21):** a page is a `SettingsPage` (App `Settings/`) added to `SettingsViewModel.Pages`, with its
  `DataTemplate` in `SettingsWindow.axaml`; its controls read `SettingsContext.Settings` each time and save with
  `Save(settings => settings with { … }, nameof(Property))`. The trigger and the interval already reach the running engine:
  `AppHost` hands every change of `Hotkeys.ManualConversion` or `DoubleTapInterval` to `Engine.ApplySettings`, which makes
  the double-tap detector anew; the chords follow `SetHotkeys` as before. The settings window is an ordinary window with
  the focus, so a key capture opened from it takes the keys from it too; the engine sees the window as any other focus
  (no built-in profile for the app itself yet).

- **From 115 (2026-12-25, ADR-0073):** one chord more, *add selection* (`UserSettings.Hotkeys.AddSelection`, `Hotkey.AddSelection`,
  unassigned by default): it adds the selected word to the user lexicon. Until this page it can be assigned only in `settings.json`
  (`hotkeys.addSelection`), though the addition window already names the hotkey where the tray's entry cannot read a selection.

**Out:** onboarding (097).

## References
ARCHITECTURE §5.6, §10; ADR-0014.

## Projects and interfaces
`App` (hotkey page), `App.Tests`.

## Acceptance criteria
- [x] Assigning a chord already used by another of our hotkeys is refused with a message.
- [x] A chord registered by another process is reported as a conflict.
- [x] A new assignment takes effect immediately (E2E) and persists across restart.
- [x] Strings localised.

## Test plan
`App.Tests`; `RequiresDesktop` E2E for capture and live assignment.

## Definition of Done (CLAUDE.md)
- [x] Acceptance criteria restated, tests listed, task list created
- [x] Tests written first and observed failing for the right reason
- [x] Smallest change that makes them pass
- [x] `dotnet build -warnaserror` and `dotnet test` fully green on Windows incl. `RequiresDesktop`
- [x] EvalHarness gates: n/a
- [x] Self-review against this ticket, ARCHITECTURE and CLAUDE.md; no dead code or untracked TODOs
- [x] Docs updated (ticket status, ROADMAP board); commit message references `#094`
- [x] Report: what was done, test counts, deferred items, open questions

## Implementation notes (2026-12-27)
- **Decision of the user (2026-12-27):** a chord that another application or Windows registered is refused with a message, not
  assigned with a warning: the hook would swallow it before that application.
- **Design:** ARCHITECTURE §10, ticket 094's bullet. App: `Settings/HotkeysPage.cs` (`HotkeysPage`, `TriggerChoice`,
  `HotkeyRow`), `ISettingsHost.CaptureKeys` and `CheckHotkey`, `SettingsPage.Leave`, `HotkeyBindings.TextOf`; 24 texts in
  en/ru/uk. Nothing changed in Core or Platform.Windows: 090 and 093 already apply the hotkeys live.
- **Chosen without asking, for the user to object to:** Esc cancels; the page is the last of the navigation; a chord Windows
  cannot check is assigned with a note; a chord an application uses without registering it (Ctrl+C) is not warned about;
  Ctrl+Pause cannot be assigned, as the keyboard sends another key for it (Break).
- **Tests:** App.Tests 326 → 370 (`HotkeysPageTests` 29, `HotkeyBindingsTests` +14, `SettingsWindowTests` +1), written first
  against stubs: 35 failed for that; the 7 that expect no chord passed on the stub, which had none. E2E.Tests 59 → 61
  (`HotkeySettingsTests`), written with the code. Solution: 5960 tests in 11 projects on the dev machine, none failed or skipped.
- **Changed tests:** the lists of the pages have *Hotkeys*; `FakeSettingsHost` has captures and a conflict check;
  `AppSession.RestartApp` is new.
- **Checked by mutations:** 5 (our own conflict, Pause as the trigger, a taken chord, the window's deactivation, a key posted
  after the capture ended), each caught, then reverted.
- **Stability self-check** (`docs/TEST-STABILITY.md` §1):
  - *Published is not idle:* the E2E tests wait until the row has stopped listening, which the test's own thread does, and
    for the engine's state.
  - *Leave the session as found:* each test unregisters its hotkey, ends its capture and its app; the window test closes its window.
  - *Failures name their cause:* the waits print the row's message and the session's state.
  - *Fakes keep their own time:* the view-model tests have no time; their posted work runs when the test says so.
  - *Start before subscribe, timing bounds, allocation counts, build residue, spread repeats, cold first paths, the last input
    before a window comes to the front, record before publish:* not applicable.
- **Repeated runs** (§2), 50 on `windows-latest` each at `3d1acbc`, 0 failures: App.Tests' hotkeys page, bindings and settings
  classes, 109 tests ([52086114345](https://github.com/AlexLikholay/lang-switcher/actions/runs/52086114345)); the two E2E tests ([52086117347](https://github.com/AlexLikholay/lang-switcher/actions/runs/52086117347)).
- **CI:** [run 52086115323](https://github.com/AlexLikholay/lang-switcher/actions/runs/52086115323) (push) on `3d1acbc`: all 9 jobs green (both test jobs, packs, five quality gates, perf
  gate); on `windows-latest` 5960 tests in 11 projects, on `ubuntu-latest` 4781 in 8, none failed or skipped.
- **Looked at:** the page rendered on the headless platform in Russian and Ukrainian. Not checked by hand with a physical
  keyboard in the real window (096: the
  round of every setting, decision of the user).
- **Open for later tickets** (also noted there): 096, 097.
