# 075 — Hook resilience and latency [win]

| Field | Value |
|---|---|
| Milestone | M6 — Full Platform.Windows |
| Environment | `windows-local` |
| Size | M |
| Status | Done |
| Blocked by | 011, 012 |
| Blocks | 090 |

## Goal
The hook survives everything Windows and the .NET runtime can do to it: silent removal, GC pauses, long sessions — without losing or delaying keys (ADR-0016).

## Scope
**In**
- Hook watchdog: every 2 s compare `GetLastInputInfo` with the last hook event; reinstall and log a content-free event if input was missed.
- Allocation-free callback path (verified); GC configuration evaluated (concurrent/background GC, latency mode) and recorded.
- Callback timing histogram exposed to diagnostics.
- Soak test: 30 min of synthetic typing at ~15 keys/s with corrections, via the test marker.
- Forced removal test: a deliberately slow callback (test-only switch) makes Windows drop the hook; the watchdog restores it.
- **From 011:** the first callback in a process pays JIT (2–3 ms measured); remove it with a warm-up or by the publish mode of ticket 100 (ReadyToRun, Native AOT). Keystrokes already allocate nothing in the callback (`InputEventQueue` queues values). Modifiers need no resync after a reinstall: they are read from Windows' key state.

- **From 012:** the hook thread waits with `MsgWaitForMultipleObjectsEx` (messages, posted work, the gate watchdog's timer) instead of `GetMessage`. Held boundaries and undo requests are queued as values like keystrokes; a replay allocates its batch, outside any callback. The gate reports the duration of every closing (`KeyboardHookMetric.GateClosed`) and counts forced openings, incomplete replays, faults and an unavailable watchdog (`KeyboardHookDiagnostic`).

- **From 015:** `CallbackTimingHistogram` and `WindowsKeyboardSource.CallbackTimings` are public (read side only; the tracer host logs them). In a fresh process the first callbacks of each path pay the JIT: the tracer's manual run in Notepad measured p99 0.74 ms over 407 callbacks (max 3.3 ms), the E2E latency test p99 0.17–0.24 ms over 825 (max 3.6–4.9 ms); a warm-up or the publish mode (100) removes it.

- **From 006:** the first decision of a process is far slower than 015 measured (5.8–8.7 ms on the dev machine): on `windows-latest` (4 vCPUs) the E2E session's first decision took 45–105 ms over 100 runs, 47–58 ms with no other test process beside it, and every later one 0.2–0.4 ms (flake-rate run 48336655943). The gate's watchdog opens a held boundary after 150 ms, so after a start under load the first word can be let through as typed (fail-open), and even unloaded its boundary is held about 50 ms. A warm-up of the decision path before the gate is armed, or the publish mode (ReadyToRun, Native AOT), removes it; measure the first decision too.
- **From 007:** the first verification of a process, and its first selection read, read cold: on `windows-latest` the first read through a control's text path (RichEdit's provider, UIA's Win32 Edit proxy) took 30–58 ms, every later one 3–5 ms, past the 30 ms deadline, so the first verification after a start is `Unavailable` and that conversion does not happen (fail-safe). A warm-up of the read path, or the publish mode, removes it; measure the first read too.
- **From 008:** cold first paths beyond the read: the first UI Automation client of a process took 201 ms to create on `windows-latest`, and its first focus reads failed past UIA's 50 ms timeouts for longer than the provider's 500 ms of reading again, so that focus was classified without capabilities until the focus changes (fail-safe: no verification, no selection); a RichEdit's first copy (OLE) reached the clipboard 110–314 ms after Ctrl+Insert, past the 100 ms clipboard budget (no selection). Both were seen with the test window in the test's own process; measure them against another process after a start.
- **From 073:** the hook thread installs `WH_MOUSE_LL` too (a button down only reaches the gate) and runs a 250 ms USER
  timer, its tick, which reads the layout of the input with the keyboard focus; a hook watchdog that reinstalls the
  keyboard hook must reinstall the mouse hook as well (Windows removes either for the same timeout). The mouse
  callbacks are timed apart (`WindowsKeyboardSource.MouseCallbackTimings`: p99 1 µs measured); the keyboard callback now
  reads the layout at each physical key-down (p99 140 µs over 1,000 callbacks, 87 µs without).

**Out:** gate watchdog (012, done).

## References
ARCHITECTURE §4.1, §11.2; ADR-0016, ADR-0023.

## Projects and interfaces
`Platform.Windows` (hook host, watchdog), `Platform.Windows.Tests` / `E2E.Tests`.

## Acceptance criteria
- [x] Soak: every injected key arrives in the test window, in order; no stuck modifiers; hook never lost for > 2 s. `HookResilienceTests.Soak_EveryKeyArrivesInOrder_NoKeyStaysDown_AndTheHooksAreNeverLost`: words of 3–8 letters, a fifth capitalised with Shift, a sixth with a wrong letter taken back by Backspace, Space and every 20th Enter, at 15 taps/s, the gate armed so that every boundary is held, a simulated engine opening each after 0–30 ms with its closing key and leaving every 25th to the watchdog, an allocation load of about 20 MB/s on another thread. The window and the engine get every key in order, no key is down afterwards (Shift, letters, Space, Backspace, Enter), no reinstall, no foreign input, no fault. 30 s in every `dotnet test` (`LANGSWITCHER_SOAK_MINUTES` sets the minutes); the 30-minute soak on `windows-latest` ([run 49099470982](https://github.com/AlexLikholay/lang-switcher/actions/runs/49099470982), `soak-minutes` 30): 27,100 taps, 55,796 key events, 3,942 boundaries held, 157 force-opened; every key in order, none down after, no reinstall.
- [x] Forced removal → hook reinstalled within 2 s; diagnostic counted. `AHookRemovedSilently_IsReinstalledWithinTwoSeconds_AndTheMissedInputIsForeign`: the test removes both hooks as Windows would (no slow callback gets them removed on this Windows, see the notes); 480–513 ms after the first missed key both are back (11 runs), `HooksReinstalled` counted once, the missed key reported as foreign input, the next keys and a click reported again.
- [x] Callback p99 < 0.5 ms and max reported over the soak; zero allocations per callback (allocation counter). The soak asserts the p99 and prints p50, p99, p99.9 and max: over the 30 minutes on `windows-latest`, 64,374 callbacks, p50 30 µs, p99 85 µs, p99.9 192 µs, max 680 µs, 0 bytes allocated after the first 100 taps; it and `TheCallbacks_AllocateNothing_OnceEachPathRanOnce` (600 taps with holds) assert 0 bytes allocated by the callbacks once each path ran, counted with `GC.GetAllocatedBytesForCurrentThread` around every callback (`WindowsKeyboardSource.CallbackAllocatedBytes`).
- [x] GC settings decision recorded in this ticket (notes below).

## Test plan
`RequiresDesktop` soak and fault-injection tests; allocation test; timing histogram.

## Definition of Done (CLAUDE.md)
- [x] Acceptance criteria restated, tests listed, task list created
- [x] Tests written first and observed failing for the right reason (`HookWatchdogTests` and the gate's `InputTheHooksMissed_*` against skeletons: 7 failures, `NotImplementedException` and a watchdog that never reports; the allocation test found 25,920 bytes over 1,150 callbacks before the queue's change; the measurement of the first callbacks before the warm-up; the warm-up's gate test and the hook thread's call order failed to compile without it)
- [x] Smallest change that makes them pass
- [x] `dotnet build -warnaserror` and `dotnet test` fully green on Windows incl. `RequiresDesktop`
- [x] EvalHarness gates: n/a
- [x] Self-review against this ticket, ARCHITECTURE and CLAUDE.md; no dead code or untracked TODOs
- [x] Docs updated (ARCHITECTURE §4.1, CONTEXT, RISKS R1/R2 and measurements, tickets 090 and 100, ticket status, ROADMAP board, `flake-rate.yml`); commit message references `#075`
- [x] Report: numbers, test counts, deferred items, open questions

## Implementation notes (2026-12-13)
- **Decisions (user, 2026-12-13)**, asked before the code:
  - *The forced-removal test removes the hooks itself.* Measured first (below): on this Windows a slow callback does not get the hook removed. A test-only call (`WindowsKeyboardSource.RemoveHooksSilently`) unhooks both as Windows would, telling no one; the watchdog must find out. Plus a manual check with physical keys.
  - *The watchdog checks at every tick (250 ms)*, not every 2 s: input suspected at one tick is missed at the next, so a hook is back within 250–500 ms, inside the 2 s of the criteria. ARCHITECTURE §4.1 updated.
  - *Missed input is foreign input* (as 011's failing callback): the engine never saw those keys, so its buffer is reset; while the gate holds keys they reached the target ahead of them, so no correction is sent under a closing until the gate holds nothing. CONTEXT's *foreign input* updated.
  - *The soak*: 30 s in `dotnet test`, the ticket's 30 minutes once on `windows-latest`; "with corrections" is Backspace in the typing plus the gate holding and replaying under a simulated engine.
  - *Warm-ups*: 075 warms only the hook's own path; the decision, read and UIA warm-ups are 090's start order or 100's publish mode (noted there).
- **Measured before writing code** (a spike on the dev machine, Windows 11 26H2 build 10.0.26300; `LowLevelHooksTimeout` absent):
  - `SendInput` updates `GetLastInputInfo`, whose time equals the hook's `KBDLLHOOKSTRUCT.time`.
  - A callback slower than the timeout: `SendInput` returns after 300–318 ms and Windows passes the event on without the hook, but does not remove it: not after 15 single timeouts of 1.5 s, 30 in a row of 400 ms (9 of 60 events passed on without the hook), stalls of 6 and 12 s. The manual check with physical keys (20 timeouts of 400 ms, left Shift; the user's Sticky Keys turned off for the second run) gave the same: every key after them reached the hook. Keys passed on during a stall are missed while the hook stays; the watchdog sees them only when no later key reaches the hook (below).
  - Unhooking a handle and installing again works on the same thread.
- **Design** (Platform.Windows, internal):
  - `HookWatchdog` (pure): the tick count at which a hook last saw an event, from either callback; at each check, Windows' last input later than it is suspected, and missed if still later at the next check; it then starts over from that input, so a miss is reported once. Tick counts compared across their wrap. They move every 15.6 ms, so input missed within the tick of the last event seen is found only with the next input (found by the first full run, where the test's missed key came within that tick).
  - `HookThread`: the keyboard and mouse hooks' handles in fields; at each tick, before the handler's tick, `GetLastInputInfo` goes to the watchdog; on a miss both hooks are removed (a hook Windows kept must not see a key twice; no callback runs in between, as callbacks come only while the thread waits) and installed again, `HooksReinstalled` or `HookReinstallFailed` is counted, and the handler is told (`IHookThreadHandler.OnInputMissed`). A hook that cannot be installed is tried again at the next miss. Every minute while callbacks come, the p99 and maximum of each callback since the start are recorded (`KeyboardHookMetric.KeyboardCallbackP99`, `…Max`, `MouseCallbackP99`, `…Max`; the interval is an internal parameter for the test). Each callback adds the bytes it allocated (`AllocatedBytes`).
  - `InputGate.OnInputMissed`: foreign input, as above.
  - `InputEventQueue`: the hook thread wakes the consumer by setting an event (`AutoResetEvent.Set`, a system call); a wait of the thread pool's own wait thread, registered once for the consumer's reading, completes the consumer's task. Two allocations on the hook thread came before it: completing a `RunContinuationsAsynchronously` task there made a work-item object for a consumer awaiting it through `WaitAsync(token)`, as the engine and the tests do (22 bytes per callback on average, found by the allocation test); and queueing a work item to the thread pool from the hook thread, the first fix, sometimes made the pool create a worker thread on the calling thread, 136 bytes (a `Thread` and its start helper) once in 7 of 100 soaks on `windows-latest` ([flake-rate run 49094313547](https://github.com/AlexLikholay/lang-switcher/actions/runs/49094313547)); the hook thread now never enters the thread pool.
  - `HookPathWarmUp`: before the hooks are installed, the hook thread runs its callbacks with a negative code (they pass straight on), its timing and counting, and the handler's `WarmUp`: the gate's paths on a gate of its own, with a classifier, a queue and sinks of its own that keep nothing (typing, a held boundary with a key during the hold and its opening, Shift, Backspace, an arrow, a shortcut, AltGr, foreign and own input, an undo, a mouse button, tick, timer, a miss, stopping). Nothing reaches the engine, the target or the diagnostics, and the gate then behaves as one never warmed (`TheWarmUp_LeavesNoTrace_AndTheGateWorksAfterIt`). First key-down of a cold Debug test process: 8.9–15.6 ms before, 0.65–0.77 ms with the gate warmed, 0.13–0.15 ms with the queue too; the longest of the first 18 callbacks, with the first hold and replay, 0.36–0.51 ms (`TheFirstCallbacksOfASource_AreMeasured`, run alone; reports, does not assert).
- **GC decision**: keep the runtime's defaults: workstation GC, background (concurrent) GC on, latency mode `Interactive`; no setting in `App`. The callbacks allocate nothing, so the hook thread never causes a collection; only other threads' collections can suspend it, and gen0/gen1 collections block whatever the mode. `SustainedLowLatency` only avoids blocking gen2 collections (one in the 30 s soak under a 20 MB/s load: 18 gen0, 2 gen1, 1 gen2 collections, 18 ms paused in all), at the cost of a larger heap against the memory budgets (ARCHITECTURE §11.2); server GC adds a heap and threads per core. The soak's callback p99 stays under the budget with the load (numbers below and in the CI notes).
- **Known limitations (documented, not tracked as risks)**: `GetLastInputInfo` counts input the hooks never see by design, which makes the watchdog reinstall the hooks and reset the buffer needlessly (fail-safe: no correction, at most one reinstall per 250–500 ms while it lasts); not verified on this machine: input to an elevated window (UIPI), the secure desktop, pen and touch that bypass the mouse hook. Keys Windows passes on during a stalled callback while the hook stays are not found when later keys reach the hook.
- **Tests:** `Platform.Windows.Tests` gains 21 (660 in the project): `HookWatchdogTests` 8, `InputGateResetTests` 3 (`InputTheHooksMissed_*`), `InputGateTests` 1 (warm-up), `TestWindowKeyFilterTests` 4 (the test window's filter fixed at the session's start, below), `HookResilienceTests` 5 (`RequiresDesktop`, collection "Keyboard input"). `HookThreadTests` expect the warm-up first.
- **Before the ticket**: the baseline failed one test on the dev machine, `WindowsHotkeyTests.AnAssignedChord_…` (5 of 5): the session's default layout is Ukrainian (Enhanced), so a new test window's thread starts with AltGr and Windows sends it a lone synthetic Left Ctrl up when it takes the foreground (011); `TestWindow.WaitForKeys` now leaves out a Left Ctrl up with no Left Ctrl down before it (commit `1402a65`, its own).
- **GC under the 30-minute soak** (`windows-latest`, an allocation load of 10.9 GB on another thread): 683 gen0, 177 gen1, 8 gen2 collections, 563 ms paused in all; the callbacks' max stayed at 680 µs (p99 85 µs): the defaults hold.
- **CI:** [run 49098864103](https://github.com/AlexLikholay/lang-switcher/actions/runs/49098864103) on `1887e70` green (`Platform.Windows.Tests` 660 of 660, E2E 16 of 16 on `windows-latest`; the quality and perf gates). Repeated runs (TEST-STABILITY §2): the first [flake-rate run 49094313547](https://github.com/AlexLikholay/lang-switcher/actions/runs/49094313547) (100 `windows-latest`, 40 `ubuntu-latest`) found the soak's 136 bytes (7 of 100) and `WindowsFocusContextProviderTests.AHangingUiaProvider_…` failing 2 of 100 ("UIA's read did not end by its timeout while the window hung"; unchanged by this ticket, seen in 008 once, cause not named: left open); after the fix [flake-rate run 49098863081](https://github.com/AlexLikholay/lang-switcher/actions/runs/49098863081), 100 `windows-latest` runs of the solution: 0 failures (`Platform.Windows.Tests` 660 of 660 and E2E 16 of 16 each time); the reinstall 460–531 ms after the missed key, the first key-down of a source 6–377 µs (the first test process of a run included), 0 bytes allocated, every run. The 30-minute soak on `windows-latest` before the fix ([run 49094344884](https://github.com/AlexLikholay/lang-switcher/actions/runs/49094344884)) had the same numbers but 272 bytes (two worker threads).
- **Open for later tickets** (also noted there): 090 logs the reinstall counts and the timings, warms the decision, read and UIA paths in its start order, and sets no GC setting; 100 measures the first callback in the published app.
