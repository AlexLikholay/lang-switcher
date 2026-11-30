# 017 — Spike: layout switching across apps [win]

| Field | Value |
|---|---|
| Milestone | M1 — Tracer bullet & technical spikes |
| Environment | `windows-local` (manual checks in real applications) |
| Size | S |
| Status | Todo |
| Blocked by | 013 |
| Blocks | 073, 077 |

## Goal
Measure how reliably `WM_INPUTLANGCHANGEREQUEST` switches the layout in real applications, and decide whether the hotkey-emulation fallback (ARCHITECTURE §5.5 step 4, §16) is kept.

## Scope
**In**
- Prototype under `spikes/layout-switch/` using 013's `SwitchToAsync`.
- Applications as in 016, plus a UWP/WinUI app (Settings, Calculator) and a console window; both values of "Let me use a different input method for each app window".
- Per app: success rate, confirmation latency p50/p95, side effects.
- Fallback feasibility: read the user's switch hotkey (registry), emulate it, confirm, repeat; note side effects (flyouts, stray modifier state).
- Output `docs/spikes/017-layout-switching.md` with a **decision**: keep the fallback → 077 implements it; drop it → write the ADR in this ticket and mark 077 "Not needed".

- **From 013:** `WindowsLayoutService.SwitchToAsync` posts the request to the foreground window (top-level; posting it to a focused child Edit control also switches, measured) and polls the foreground thread about every millisecond on a high-resolution timer; `WindowsLayoutService.InputMethodPerAppWindow` reads the setting. Measured in test windows on the dev machine, both values: every thread of the switched process follows at once; with the setting on another process keeps its layout even once active, off it takes the new layout when it becomes active (RISKS measurements log). A window that does not pass the request to `DefWindowProc` gives `false` at the timeout. Not measured: console windows (`GetKeyboardLayout` of a console's thread), UWP/WinUI, elevated windows (UIPI drops the posted request).
- **From 015:** Notepad on Windows 11 types in a control (`RichEditD2DPT`) on a thread of its own; the user's Alt+Shift changed only that thread's layout, while the top-level window's thread kept another (ADR-0031). `Current` now reads, and `SwitchToAsync` posts to and confirms on, the thread with the keyboard focus (`GetGUIThreadInfo` → `hwndFocus`); in Notepad 5 switches were confirmed, p50 3.5 ms, max 5.5 ms. Record for each application whether the focus window's thread is the foreground window's, and which layout each has after the user's and our switch (the sampling idea of 015: foreground window, focus window, their threads and layouts every 100 ms).
- **From 016:**
  - **Same thread:** the focus window (`GetGUIThreadInfo`) was on the foreground window's thread in Word, Chrome, Edge, Firefox, Telegram, VS Code, Slack, Discord, Windows Terminal (an `InputSite` window), Swing and KeePassXC.
  - **Another thread:** Notepad.
  - **No focus window:** a conhost window's thread reports none.
  - **Measuring tool:** `spikes/uia` measures with a hotkey in the focused application; its measure loop can be reused.

**Out:** product code.

## References
ARCHITECTURE §5.5, §16; ADR-0009.

## Projects and interfaces
None in the solution; `spikes/layout-switch/`, `docs/spikes/`.

## Acceptance criteria
- [ ] Results table for every listed app installed on the dev machine.
- [ ] Decision recorded; ADR written if the fallback is dropped; ARCHITECTURE §16 item resolved.
- [ ] Ticket 077 updated (scope confirmed, or status "Not needed" with the ADR reference).
- [ ] RISKS R8 updated.

## Test plan
Measurement protocol (≥ 30 switches per app and setting), scripted and documented; no product tests. No golden pairs.

## Definition of Done (CLAUDE.md)
- [ ] Acceptance criteria restated, measurement plan listed, task list created
- [ ] Measurement script written first and checked on one app
- [ ] Smallest prototype that answers the question
- [ ] `dotnet build -warnaserror` and `dotnet test` of the solution still green
- [ ] EvalHarness gates: n/a
- [ ] Self-review; prototype clearly marked throwaway
- [ ] Docs updated (spike report, ADR if any, ARCHITECTURE §16, RISKS, ticket status, ROADMAP board); commit message references `#017`
- [ ] Report: findings, decision, open questions
