# 013 — SendInput injector + basic layout switch [win]

| Field | Value |
|---|---|
| Milestone | M1 — Tracer bullet & technical spikes |
| Environment | `windows-local` |
| Size | M |
| Status | Todo |
| Blocked by | 004 |
| Blocks | 015, 017, 073 |

## Goal
Apply a `ReplacementPlan` atomically with `SendInput`, and switch the foreground window's layout with confirmation.

## Scope
**In**
- `ITextInjector.ApplyAsync`: one `SendInput` call with N × Backspace, the target text via `KEYEVENTF_UNICODE` (surrogate pairs handled), then the boundary re-emitted as a real key (Space/Enter/Tab); every event carries the correction marker; result reports inserted vs requested events. With a `heldGate` epoch the batch is sent only while that closing is still held, checked atomically against the gate watchdog; a stale epoch sends nothing and returns `GateTimeout` (contract of 004, ADR-0021).
- `ILayoutService.SwitchToAsync`: `PostMessage(WM_INPUTLANGCHANGEREQUEST)` to the foreground window; poll `GetKeyboardLayout` of the foreground thread until confirmed or timeout (≤ 50 ms); returns `false` on timeout, never throws; reads the "different input method for each app window" setting and documents behaviour for both values.
- `ILayoutService.Current` (010 left it `NotSupportedException`): the layout of the foreground thread, as the `LayoutId` of its `Installed` entry (ARCHITECTURE §5.2); the default value when it cannot be determined.

- **From 012:** the input gate lives on the hook thread (`InputGate`, the `HookThread`'s handler). Inject there too, as posted work (`HookThread.Post`), so that the injection is atomic with the watchdog and comes after the replays the engine asked for earlier; inject only under the *first* closing's epoch (a later closing's keys have not reached the target yet). After injecting the boundary, mark the closing key consumed, so that a forced opening does not replay it a second time. Foreign input passes while the gate is closed, ahead of the held keys: decide whether it must refuse the injection. `NativeMethods` already has `SendInput` and the `INPUT` structures (`SendInputReplayer`).

**Out:** fallback hotkey emulation (017/077); user-switch detection and list changes (073).

## References
ARCHITECTURE §5.5; ADR-0002, ADR-0009, ADR-0021.

## Projects and interfaces
`Platform.Windows` (`ITextInjector`, `ILayoutService.SwitchToAsync`), `Platform.Windows.Tests`.

## Acceptance criteria
- [ ] `RequiresDesktop`: a test Edit containing `ghbdtn` + plan (6 backspaces, `привет`, Space) ends as `привет ` (read back via `WM_GETTEXT`).
- [ ] Text containing `ʼ` (U+02BC), `ї`, `ґ` and a non-BMP character is injected exactly.
- [ ] Enter boundary in a multiline Edit produces a newline (real key semantics).
- [ ] A second LL hook in the test sees every injected event with the correction marker.
- [ ] Switching the test window to the Russian layout is confirmed within 50 ms; an unreachable target returns `false` within the timeout.

## Test plan
`RequiresDesktop` integration tests with a test window; unit tests for plan → `INPUT[]` translation (Windows-only project). No golden pairs.

## Definition of Done (CLAUDE.md)
- [ ] Acceptance criteria restated, tests listed, task list created
- [ ] Tests written first and observed failing for the right reason
- [ ] Smallest change that makes them pass
- [ ] `dotnet build -warnaserror` and `dotnet test` fully green on Windows incl. `RequiresDesktop`
- [ ] EvalHarness gates: n/a
- [ ] Self-review against this ticket, ARCHITECTURE and CLAUDE.md; no dead code or untracked TODOs
- [ ] Docs updated (ticket status, ROADMAP board); commit message references `#013`
- [ ] Report: what was done, test counts, switch latency, deferred items, open questions
