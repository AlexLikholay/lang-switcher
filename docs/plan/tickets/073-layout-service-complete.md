# 073 — Layout service complete + mouse reset [win]

| Field | Value |
|---|---|
| Milestone | M6 — Full Platform.Windows |
| Environment | `windows-local` |
| Size | M |
| Status | Done |
| Blocked by | 010, 011, 013, 017 |
| Blocks | 090 (077 is not needed: ADR-0034) |

## Goal
Complete `ILayoutService` (list changes, user-initiated switch detection, per-app setting) and add the mouse button-down reset trigger.

## Scope
**In**
- Layout-list change detection → rebuild maps → publish. A layout whose map 010 left empty because a dead key was pending at build time (ARCHITECTURE §5.2) is rebuilt later too, not only on the next list change.
- `LayoutChanged` with `IsUserInitiated` (feeds the last manual layout per script; our own `SwitchToAsync` reports `false`).
- Honour "Let me use a different input method for each app window" as measured in spike 017.
- Undo/manual paths: restore a previous layout via `SwitchToAsync`.
- `WH_MOUSE_LL` on the hook thread: button-down only → `MouseDown` input event; minimal callback.

- **From 012:** a mouse button down and the user's layout switch reset the hook's printable-key count as well (CONTEXT; spec table `tests/Shared/PrintableKeyCountSpec.cs`): reset the `InputGate`'s counter for them on the hook thread, where `WH_MOUSE_LL` runs too.
- **From 013:** a mouse button down while the gate holds keys may move the caret before the correction lands: refuse corrections then as after foreign input (`InputGate` marks input that passed ahead of held keys until the gate holds nothing). `WindowsLayoutService.InputMethodPerAppWindow` reads the per-app setting; how both values behave is measured (ARCHITECTURE §5.5 step 4): with it on, a foreground change can bring another layout. `Current` already names a layout installed after the snapshot by the §5.2 rule; `SwitchToAsync` switches only to layouts in `Installed`.
- **From 015:** `Current` and `SwitchToAsync` act on the thread with the keyboard focus (ADR-0031): in Notepad on Windows 11 the user's Alt+Shift changed only the text control's thread, not the top-level window's, so detect user-initiated switches on the focus thread. The tracer has no mouse reset: a click mid-word leaves the token as typed, and the next boundary could correct over the wrong characters (the manual check typed whole words).
- **From 017** ([report](../../spikes/017-layout-switching.md#for-073-layout-service-complete)):
  - **Console windows (user decision, 2026-12-01):** read the layout of a classic console window, and confirm a switch in it, on conhost's thread.
    - **Why:** `GetWindowThreadProcessId` on a `ConsoleWindowClass` window names a thread of the console's client (cmd.exe), whose `GetKeyboardLayout` is 0, while the window and its layout belong to conhost.
    - **Today:** `Current` has no layout in a console, so the engine stays silent. `SwitchToAsync` returns `false` after its timeout, although its request switches the console (60 of 60; confirmed on conhost's thread at p50 1.5–1.6 ms).
    - **How the spike found the thread:** `EnumThreadWindows` over the threads of conhost.exe, cached per window. See the report's open question.
  - **User-initiated switches:** Windows' switch hotkey (Alt+Shift, Win+Space; physical or injected) sends no `WM_INPUTLANGCHANGEREQUEST`. It changes only the focus thread's layout; Notepad's top-level thread and ApplicationFrameHost's thread for UWP applications keep theirs. The window then gets `WM_INPUTLANGCHANGE`, which another process cannot see. Detect the user's switch on the focus thread's layout.
  - **Our own switch** moves every thread of the focus thread's process that has a layout in 14 of 15 applications; in Word only the focus thread. Confirm on the focus thread, as now.
  - **Per-app setting:** either value switches the same way: 900 requests measured with each. The 50 ms budget holds; the slowest confirmed switch took 28.7 ms (Windows Terminal, setting off).
  - **No fallback:** ADR-0034; 077 is not needed.
- **From 025:** the engine follows `LayoutChanged` input events with `IsUserInitiated: true` into the last manual layout of the script of the layout's language (`ILexiconProvider.LanguageInfoFor(language).Script`); a layout not in `Installed` changes nothing. So report `true` only for the user's own switches, never for `SwitchToAsync`'s or a layout-list change. Until then the Windows platform reports no layout change, and only the context history breaks a same-script tie there.
- **From 057:** the fake platform now holds the user's switch during a hold in its place, as the gate holds the switch hotkey's keys on Windows. On Windows the engine reads `Current` when it decides: make sure a token typed after a held switch hotkey is not decided before the replayed hotkey has changed the focus thread's layout (the switch happens in the target, after the replay); and the switch's `LayoutChanged` (a buffer reset trigger) is reported after the keys typed after it, which the hook reported when they were typed.

**Out:** a layout-switch fallback: none, ADR-0034.

## References
ARCHITECTURE §5.2, §5.5 step 4; ADR-0003, ADR-0009, ADR-0026, ADR-0031, ADR-0034; spike 017 ([report](../../spikes/017-layout-switching.md)).

## Projects and interfaces
`Platform.Windows` (`ILayoutService`, mouse hook), `Platform.Windows.Tests`.

## Acceptance criteria
- [x] Loading and unloading a layout in the test (`LoadKeyboardLayout`/`UnloadKeyboardLayout`) → list-changed event and correct maps.
- [x] A user-style switch (simulated hotkey with the test marker) → `IsUserInitiated = true`; our own switch → `false`.
- [x] `RequiresDesktop`: click in the test window → `MouseDown`; mouse move → nothing.
- [x] Mouse callback p99 < 0.5 ms.
- [x] `RequiresDesktop`: in a classic console window (`conhost.exe`), `Current` names the console's layout and `SwitchToAsync` to another layout is confirmed (From 017).

## Test plan
`RequiresDesktop` integration tests; timing measurement.

## Definition of Done (CLAUDE.md)
- [x] Acceptance criteria restated, tests listed, task list created
- [x] Tests written first and observed failing for the right reason
- [x] Smallest change that makes them pass
- [x] `dotnet build -warnaserror` and `dotnet test` fully green on Windows incl. `RequiresDesktop`
- [x] EvalHarness gates: the token buffer's change (a user's switch mid-token) touches the engine; CI's quality gate jobs run them
- [x] Self-review against this ticket, ARCHITECTURE and CLAUDE.md; no dead code or untracked TODOs
- [x] Docs updated (ARCHITECTURE §4.1, §5.1, §5.2, §5.5; CONTEXT; RISKS R8 and measurements; tickets 075, 090, 091; ticket status, ROADMAP board); commit message references `#073`
- [x] Report: what was done, test counts, deferred items, open questions

## Implementation notes (2026-12-11)
- **Decisions (user, 2026-12-11)**, asked before the tests were written:
  - *A user's switch seen late is safe in Core and the gate.* Windows makes the user's switch after the hotkey, and the
    platform sees it only then (no process is told), so its `LayoutChanged` can come after keys typed after the hotkey.
    Core: a user's switch while the token being typed has keys leaves the rest of it incomplete, as a focus change does
    (`TokenBuffer`; the reset-trigger theory `AResetTrigger_StartsACompleteToken` now leaves out the user's switch, as it
    left out the focus change). Gate: after a held *switch chord* (CONTEXT) it holds no boundary until it holds nothing,
    so a token typed after the chord is never decided in the layout read before the switch (From 057).
  - *The list-changed event is on the Windows class only* (`WindowsLayoutService.InstalledChanged`); the port is unchanged.
  - *A foreground change that brings another layout* is reported, `IsUserInitiated: false` (the port's docs widened).
- **Measured before writing code** (dev machine, Windows 11 26H2; RISKS log): injected Alt+Shift switches the test
  window's thread after 1.8–2.5 ms and cycles through a layout loaded with `KLF_NOTELLSHELL`, so the hotkey test runs on
  the CI runner too; a letter in the same `SendInput` call is typed in the new layout (4 of 4), so the gate's replay of a
  held chord types what the user typed; reading the focus thread's layout takes 1.1 µs at the median. conhost's thread
  was first found by enumerating the console hosts' threads (12–63 ms, too slow for a 50 ms switch: the first
  `SwitchToAsync` in a console timed out); the window's default IME window names it in about 5 µs, checked with
  `EnumThreadWindows`.
- **Design** (Platform.Windows):
  - `HookThread` installs `WH_MOUSE_LL` (a button down reaches the handler, `OnMouseButtonDown`; every mouse callback is
    timed, `MouseTimings`) and a 250 ms USER timer (`OnTick`); without either the source does not start.
  - `InputGate`: a mouse button down is reported, resets the count, ends undo pending, and while keys are held refuses
    corrections until the gate holds nothing (`InjectionRefusedMouseDown`); at each physical key-down and tick it asks its
    `ILayoutWatch` and reports a change before the key, the user's resetting the count and undo pending; the switch-chord
    rule (`CouldSwitchLayouts`; the grave accent only where `HKCU\Keyboard Layout\Toggle` says so, `SwitchHotkeys`).
  - `LayoutChangeTracker` (pure): the user's switch is a change of the focus thread's layout that `SwitchToAsync` did not
    ask for within 1 s and that did not come within 100 ms of the focus moving to the thread; a move to a thread with
    another layout is not the user's.
  - `WindowsLayoutService` (now `IDisposable`): an immutable snapshot replaced when the list read every 250 ms changes,
    keeping built maps and building new ones, and retrying maps a pending dead key left empty (`InstalledChanged`);
    `Current` and `SwitchToAsync` read the focus through `FocusInput`, a console through `ConsoleHostThreads`; its
    `LayoutWatch`, used by one keyboard source at a time, raises `Changed` off the hook thread, in order.
  - `WindowsKeyboardSource(diagnostics, layouts)` replaces the one-argument constructor; `MouseCallbackTimings`.
    The tracer host takes the layout service (`TracerHost.Start(keyboard, layouts, ...)`).
- **Tests:** Core.Tests 1239 (+3: a user's switch between tokens, mid-token, after an emptied incomplete token, and the
  engine's own switch; one theory row moved). Platform.Windows.Tests 608 (+43): `LayoutChangeTrackerTests` 14,
  `InputGateResetTests` 21, `HookThreadTests` +1 (the tick), and `RequiresDesktop`: a click and moves, the mouse callback's
  p99, the keyboard callback's p99 with the layout read, the user's hotkey and the service's own switch, a classic
  console, a layout loaded and unloaded, a map built once no dead key is pending. E2E.Tests 14 (+1: a click in the middle
  of a word leaves it as typed, From 015). Test support: mouse input (`TestInput.Click`, `MoveMouse`), `TestConsole`.
  Solution: 3457 tests on Windows, none skipped.
- **Measured with the tests** (RISKS log): mouse callback p99 1 µs over 1,020; keyboard callback with the layout read p99
  140 µs over 1,000 (87 µs without, 10,000); `SwitchToAsync` in a classic console confirmed after 1.1–2.9 ms.
- **Not measured:** with the per-app setting off, how soon after activation a thread takes the session's layout; the
  tracker's 100 ms settling covers it, and the CI runner (setting off) runs the hotkey test.
- **CI:** [run 48817283067](https://github.com/AlexLikholay/lang-switcher/actions/runs/48817283067) (push) on `3ed3c79`: every job green (Windows 3.1 min, Linux 2.8 min, the five quality gates and
  the perf gate); on `windows-latest` 3457 tests, none failed or skipped, the `RequiresDesktop` ones included, so the
  hotkey, mouse and console tests pass with the per-app setting off too; on `ubuntu-latest` 2768.
- **Open for later tickets** (also noted in those tickets): 075 (reinstall the mouse hook with the keyboard hook; the
  tick), 090 (compose the source with the layout service, dispose the service), 091 (`Changed`, `InstalledChanged`).
- **Open questions:** none.
