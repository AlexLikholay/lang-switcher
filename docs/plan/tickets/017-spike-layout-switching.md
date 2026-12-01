# 017 — Spike: layout switching across apps [win]

| Field | Value |
|---|---|
| Milestone | M1 — Tracer bullet & technical spikes |
| Environment | `windows-local` (manual checks in real applications) |
| Size | S |
| Status | Done |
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
- [x] Results table for every listed app installed on the dev machine. See [docs/spikes/017-layout-switching.md](../../spikes/017-layout-switching.md#results-per-application): all 15 applications, each with both values of the per-app setting, 30 requests and 30 emulated hotkey presses per value.
  - **016's applications:** Notepad, Word (installed, not activated), Chrome, Edge, Firefox, Telegram, VS Code, Slack, Discord, Windows Terminal, conhost, Java Swing and KeePassXC.
  - **Added by this ticket:** Calculator and Settings (UWP), and Notepad as administrator.
- [x] Decision recorded; ADR written if the fallback is dropped; ARCHITECTURE §16 item resolved.
  - **Decision:** the fallback is dropped. [ADR-0034](../../adr/0034-no-hotkey-emulation-fallback.md) was accepted by the user on 2026-12-01.
  - **ARCHITECTURE:** §5.5 step 4 and §16 amended, §17 indexed.
- [x] Ticket 077 updated (scope confirmed, or status "Not needed" with the ADR reference). Its status is "Not needed" with ADR-0034, and its not-needed criterion is checked. 073 and 090 no longer list it.
- [x] RISKS R8 updated, R27 as well, and four rows added to the measurements log.

## Test plan
Measurement protocol (≥ 30 switches per app and setting), scripted and documented; no product tests. No golden pairs.

## Definition of Done (CLAUDE.md)
- [x] Acceptance criteria restated, measurement plan listed, task list created
- [x] Measurement script written first and checked on one app (self-test on the tool's own windows, then Notepad with the user)
- [x] Smallest prototype that answers the question
- [x] `dotnet build -warnaserror` and `dotnet test` of the solution still green: 695 of 695 in 11 projects, none skipped, after the docs were written. The spike code is outside the solution. CI green on Linux and Windows ([run 46624814475](https://github.com/AlexLikholay/lang-switcher/actions/runs/46624814475): 695 tests on `windows-latest` in 11 projects and 280 on `ubuntu-latest`, none skipped)
- [x] EvalHarness gates: n/a
- [x] Self-review; prototype clearly marked throwaway
- [x] Docs updated (spike report, ADR-0034, ARCHITECTURE §5.5 step 4, §16, §17, RISKS R8, R27 and measurements, tickets 070, 073, 077, 090, ticket status, ROADMAP board, README); commit message references `#017`
- [x] Report: findings, decision, open questions

## Implementation notes (2026-12-01)
- **Baseline:**
  - **The phantom layout again:** US-International (`F0010409`) was loaded in the session, though it is not in the user's language list. It was unloaded with the user's consent before the run, as in 016.
  - **Then green:** 695 of 695 passed.
  - **Windows was updated meanwhile:** build 26300.10075, where tickets 013–016 ran on 9974.
- **Decisions (user, 2026-12-01):**
  - *The per-app setting's other value is measured in each run.* For the second half of a run the tool turns the setting off for this session only (SPI, no registry write) and restores it at once. That is one round over the applications instead of two.
  - *An elevated application is measured:* Notepad, which the user ran as administrator.
  - *ADR-0034:* no hotkey-emulation fallback, so 077 is not needed.
  - *Console windows go to 073:* it finds conhost's thread for `Current` and `SwitchToAsync`.
- **Prototype** (`spikes/layout-switch/`, throwaway, [README](../../../spikes/layout-switch/README.md)):
  - **What it is:** a .NET 10 console application outside `LangSwitcher.slnx`. It references Platform.Windows to call `WindowsLayoutService.SwitchToAsync` as it is.
  - **Modes:**
    - `measure`: Ctrl+Shift+F9 in the focused application; between runs a sampler records the user's own switches.
    - `selftest`: three windows of its own (accepting, refusing, refusing parent).
    - `hold`: a self-test window kept up for the user's physical keys.
    - `watch`, `hotkeys` and `setting`.
  - **Output:** content-free JSON lines in `spikes/layout-switch/results/`, which is git-ignored.
- **Found while measuring:**
  - **Console windows:**
    - **Round 1 saw no switch** in conhost: it watched the thread `GetWindowThreadProcessId` names, a cmd.exe thread without a layout.
    - **The real thread:** the window is conhost's, found with `EnumThreadWindows`. The tool now watches conhost's thread and adds a "request real thread" phase; round 2 measured conhost again.
    - **The product** has the same blind spot (073).
  - **VS Code** was missed in round 1; round 3 measured it.
  - **The first elevated run** was a console (cmd as administrator). It watched the wrong thread, and its second half stopped when the foreground changed. Elevated Notepad replaced it.
  - **Windows' hotkey and the request:**
    - **The finding:** the self-test showed an emulated hotkey switching a window that refuses the request, which received none. A `hold` run showed the same for the user's physical keys.
    - **Corrected:** ADR-0031's "as Windows itself does" (in ADR-0034). ARCHITECTURE §5.5 now says the request goes to the focus window "whose thread the user's own switch changes".
  - **The user's switches while looking for the next application:** the user switched layouts between runs. The sampler recorded those switches separately and pauses during runs. The runs show no trace of them: every hotkey transition came 10 of 10 times per pair.
- **Measured** (dev machine; RISKS log; report):
  - **Requests:** 900 of 900 switched in 15 applications. `SwitchToAsync` confirmed 840 at p50 1.4–3.2 ms, max 28.7 ms. It did not confirm conhost's 60; on conhost's thread they confirmed at p50 1.5–1.6 ms.
  - **Emulated Alt+Shift:** 900 of 900 at p50 2.9–5.1 ms (Windows Terminal 26–28 ms), with no side effect.
  - **Elevated:** UIPI refused both.
- **Open for later tickets** (also noted in those tickets):
  - **073:**
    - console windows: scope and an acceptance criterion added;
    - the user's switches change only the focus thread and send no request;
    - our request moves the other threads of the process, except in Word.
  - **070:** a console window's client and conhost thread; the process of a UWP application (ApplicationFrameHost or the application's own).
  - **077:** not needed.
- **CI:** [run 46624814475](https://github.com/AlexLikholay/lang-switcher/actions/runs/46624814475) (push) on `43d7d34`.
  - **Both jobs green:** Linux 84 s, Windows 117 s.
  - **Windows:** 695 tests in 11 projects on `windows-latest`, none skipped, the `RequiresDesktop` ones included.
  - **Linux:** 280 tests on `ubuntu-latest`.
  - **Nothing measured on the runner:** the spike ran on the dev machine only, and this ticket changes no solution code.
