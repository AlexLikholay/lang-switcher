# 097 — Onboarding wizard [win]

| Field | Value |
|---|---|
| Milestone | M7 — App, UI, onboarding |
| Environment | `windows-local` |
| Size | M |
| Status | Todo |
| Blocked by | 091, 094 |
| Blocks | 100 |

## Goal
A first-run wizard that sets the user up safely: privacy explained, languages detected, the manual hotkey verified on this keyboard (ADR-0014).

## Scope
**In**
- Steps: privacy promise (offline, nothing typed is stored); detected layouts and available packs → enabled languages; **"press Right Ctrl"** check via raw capture (Copilot-key laptops may lack it) with alternatives (double Right Shift, Pause); autostart opt-in; update check opt-in (default off); finish → `Active`.
- Re-runnable from the tray menu.
- **From 074 (ADR-0040):** the "press Right Ctrl" check opens `WindowsKeyboardSource.Capture()` and waits for a keystroke
  of kind `RightCtrl` on `KeyCapture.Keys`; every key the user presses meanwhile is swallowed from every window, so dispose
  the capture as soon as the step ends (it ends by itself after 30 s). The alternatives are saved as
  `ManualConversionTrigger` (094/090 apply them: double Right Shift as `EngineSettings.ManualConversionKey`, Pause as a
  binding). A test can press Right Ctrl as test input on a source that takes test input (`WindowsHotkeyTests`).
- **From 094 (2026-12-27):** `ISettingsHost.CaptureKeys(onKey, onEnded)` (`AppSettingsHost`) wraps the key capture with
  callbacks, and `HotkeysPage.Choose` refuses Pause where another hotkey or application has it, with its message; the
  wizard's alternatives need the same check. End the capture when the step or the window is left (`SettingsPage.Leave`).
- **From ADR-0035 (2026-12-08):** one sentence on typo hints (the tray icon, the hotkey) and where to change the mode;
  no extra choice in the wizard: the default `hint` stays.

**Out:** —

## References
ARCHITECTURE §5.6, §10; ADR-0011, ADR-0014, ADR-0017.

## Projects and interfaces
`App` (wizard), `App.Tests`.

## Acceptance criteria
- [ ] Runs only on first start (flag in settings) or on demand.
- [ ] If no Right Ctrl event is captured within the step, the wizard offers the alternatives and saves the choice.
- [ ] Update check stays off unless explicitly enabled.
- [ ] Wizard result is reflected in settings and the engine state (view-model tests).
- [ ] Strings localised.

## Test plan
`App.Tests`; `RequiresDesktop` E2E for the Right Ctrl check (simulated key with the test marker); manual run on a laptop without Right Ctrl if available.

## Definition of Done (CLAUDE.md)
- [ ] Acceptance criteria restated, tests listed, task list created
- [ ] Tests written first and observed failing for the right reason
- [ ] Smallest change that makes them pass
- [ ] `dotnet build -warnaserror` and `dotnet test` fully green on Windows incl. `RequiresDesktop`
- [ ] EvalHarness gates: n/a
- [ ] Self-review against this ticket, ARCHITECTURE and CLAUDE.md; no dead code or untracked TODOs
- [ ] Docs updated (RISKS R19, ticket status, ROADMAP board); commit message references `#097`
- [ ] Report: what was done, test counts, deferred items, open questions
