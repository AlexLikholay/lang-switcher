# 012 — Input gate: arming, hold, replay, watchdog [win]

| Field | Value |
|---|---|
| Milestone | M1 — Tracer bullet & technical spikes |
| Environment | `windows-local` |
| Size | M |
| Status | Done |
| Blocked by | 011 |
| Blocks | 015, 074, 075 |

## Goal
Hold-and-replay at hook level (ADR-0008) with gate arming and an epoch (ADR-0021), so that a correction can never interleave with the user's typing and a stuck engine can never eat keys.

## Scope
**In**
- `SetArming(armed, undoPending)`; hook-side printable-key counter that mirrors the buffer reset rules (spec table written in this ticket, reused by 021).
- Armed boundary with ≥ 3 printable keys: swallow its key-down (and matching key-up), close the gate, queue later physical keys (incl. auto-repeat).
- `OpenGate(release)`: replay the closing key first if `release.ReplayClosingKey`, then the queued keys as scan codes (`KEYEVENTF_SCANCODE`) with the replay marker; bump the epoch; a stale epoch does nothing (contract of 004). *Refined by ADR-0030: only keys that type text go back by scan code.*
- Gate watchdog: not reopened within 150 ms → replay held keys unchanged (boundary first), bump the epoch, emit a `GateForceOpened` event.
- Undo pending: swallow the next Backspace and emit `UndoRequested`. Per the 004 contract the Backspace closes the gate like a boundary (`UndoRequested` carries its epoch), so keys typed during the undo are queued.
- **From 011:** the classifier takes the modifiers from Windows' key state, which never sees a swallowed key. Keys queued while the gate is closed need modifiers from the state at closing plus the queued modifier keys (Shift, Ctrl, Alt, AltGr, Win, Caps Lock). AltGr's synthetic Left Ctrl (scan code `0x21D`) belongs to its Right Alt: hold and drop it with it, since replaying Right Alt makes Windows send a new one.

**Out:** decisions (014/026), injection (013), hotkey swallowing (074).

## References
ARCHITECTURE §4.1, §5, §5.1; ADR-0004, ADR-0008, ADR-0016, ADR-0021, ADR-0030; CONTEXT: input gate, gate arming, printable-key count, shortcut.

## Projects and interfaces
`Platform.Windows` (`IKeyboardSource.SetArming`, `OpenGate`), `Platform.Windows.Tests`, `tests/Shared`.

## Acceptance criteria
- [x] Unarmed, or armed with < 3 printable keys: the boundary reaches the test window untouched and is not injected (checked with a second LL hook). `WindowsInputGateTests.AnUnarmedBoundary_ReachesTheWindowUntouched`, `AnArmedBoundaryAfterTwoPrintableKeys_ReachesTheWindowUntouched`: the window gets every key in order, and a second hook, installed before the source and so called after it, sees the Space only with the test marker. Unit: `InputGateTests.AnUnarmedBoundary_…`, `AnArmedBoundary_IsHeldOnlyAfterThreePrintableKeys`, `AShortcutBoundary_PassesAndResetsTheCount` (Ctrl, Alt, Win).
- [x] Armed: the boundary is held until `OpenGate`; keys typed during the hold appear after the boundary, in order. `AnArmedBoundary_IsHeldUntilOpenGate_AndTheKeysTypedMeanwhileFollowInOrder` (Space up, a letter, Shift+E, a key auto-repeated twice, F24, typed during the hold: none of them reaches the window before `OpenGate`, all of them do after it, in order, the queued ones reported at once with Shift modelled); `OpenGateWithoutTheClosingKey_ReplaysOnlyTheKeysTypedMeanwhile`; `ABoundaryTypedDuringTheHold_IsHeldInTurn`; `AltGrTypedDuringTheHold_IsReplayedAsAltGr` (Ukrainian (Enhanced): ґ typed after the replayed Space).
- [x] No stuck keys after replay (`GetAsyncKeyState` of all held keys is up). Checked by the desktop tests above for every key they held (Space, letters, Shift, F24, Backspace, Right Alt, Left Ctrl, Ctrl, Alt).
- [x] Watchdog: without `OpenGate`, held keys are replayed unchanged after 150 ms (±20 ms), the epoch increments, `GateForceOpened` is emitted. `Watchdog_ReplaysTheHeldKeysAfter150Ms_AndTheEpochIsStale`: force-opened after 151.2–152.7 ms (the gate's own measurement, `KeyboardHookMetric.GateClosed`; 8 runs, Debug and Release), the window gets the Space and the keys after it in order, opening the stale epoch replays nothing, and the next closing gets the next epoch. Unit: `Watchdog_*` (early firing, nothing held, timer that cannot start).
- [x] Replayed keys carry the replay marker and are not re-emitted as `Keystroke`s. The second hook sees every held key again only with the replay marker; the events after `OpenGate` are only the keys typed after it.
- [x] Counter state machine passes the shared spec table (resets, Backspace pops, modifier-only presses ignored). `PrintableKeyCounterTests.Count_FollowsTheSpecTable`: 31 rows of `tests/Shared/PrintableKeyCountSpec.cs`.
- [x] Undo pending swallows exactly one Backspace. `UndoPending_SwallowsExactlyOneBackspace` (desktop): of three Backspaces, the first is the undo request, the second is held during the undo and replayed, the third passes. Unit: `UndoPending_*` (other keys, shortcut Backspace and foreign input end it; modifier-only presses do not; a new publication arms it again; during a hold it is held in turn).

## Test plan
Unit tests for the counter state machine; `RequiresDesktop` integration tests with a test window (fast typing during hold, auto-repeat, watchdog). No golden pairs.

## Definition of Done (CLAUDE.md)
- [x] Acceptance criteria restated, tests listed, task list created
- [x] Tests written first and observed failing for the right reason (89 new tests against skeletons: 81 with `NotImplementedException` from the gate and the counter, 8 desktop tests with the `NotSupportedException` of the old `SetArming`; the unarmed desktop test passed, as the pass-through it describes already existed. The hook-thread plumbing was a refactor under the 216 green tests of 011; the two new entry kinds of `InputEventQueue` got their test alongside.)
- [x] Smallest change that makes them pass
- [x] `dotnet build -warnaserror` and `dotnet test` fully green on Windows incl. `RequiresDesktop`: 512 tests in 11 projects, none skipped (`Platform.Windows.Tests` 307, 18 of them `RequiresDesktop`); the gate's desktop tests passed 6 more runs in Debug and Release; CI green on Linux and Windows ([run 46243106055](https://github.com/AlexLikholay/lang-switcher/actions/runs/46243106055): 307 of 307 `Platform.Windows.Tests` on `windows-latest`, `RequiresDesktop` included, none skipped)
- [x] EvalHarness gates: n/a
- [x] Self-review against this ticket, ARCHITECTURE and CLAUDE.md; no dead code or untracked TODOs
- [x] Docs updated (ADR-0030, ARCHITECTURE §3, §4.1, §5.1, §5.5, §15, §17, CONTEXT, RISKS R2, R3, R9, R26 and measurements, tickets 013, 015, 021, 026, 073, 074, 075, ticket status, ROADMAP board); commit message references `#012`
- [x] Report: what was done, test counts, deferred items, open questions

## Implementation notes (2026-11-29)
- **Decisions (user, 2026-11-29)**, asked before the tests were written:
  - *Replay by scan code only for text* (ADR-0030, amends ADR-0008 and ARCHITECTURE §5.5): a printable key that is no shortcut goes back by scan code, every other key with the virtual key and scan code the hook reported. Measured first: by scan code Pause comes back as Num Lock (and toggles it), Num Lock as VK `FF`, numpad 0 with Num Lock on as Insert; by virtual key all 11 keys probed came back unchanged.
  - *Function keys and the keys no layout map covers reset the count* (Insert, numpad digits and operators with Num Lock on, Print Screen, Pause, Applications, media keys): CONTEXT's buffer reset triggers now list them, and the spec table makes 021 follow.
  - *A closing key typed while the gate is closed is a closing in turn*: its own epoch, `BoundaryHeld`/`UndoRequested` at once, the earlier closing's replay stops before it, and its 150 ms start once it comes first. Otherwise fast typing such as `ghbdtn hello␣` would come out as `привет руддщ ` with no chance of a correction, the replay running under ru.
  - *Undo pending mirrors the undo window* (ADR-0025): it holds the next non-modifier key-down if that is a Backspace that is no shortcut; any other non-modifier key, Ctrl+Backspace and foreign input end it; a new publication arms it again.
- **Measured before writing code** (a spike on the dev machine, Windows 11 26H2 build 10.0.26300.9974):
  - A swallowed key-down changes neither the async key state nor the Caps Lock toggle, and reaches no window.
  - `SendInput` on the hook thread, outside a callback, works: 4 events in 0.5 ms, 600 in 40 ms; Windows calls the hook for each of them inside the call; input another thread sends meanwhile comes after the whole batch. Hence the gate lives on the hook thread, and opening it is work posted there.
  - A USER timer (`SetTimer`, or `SetCoalescableTimer` without coalescing) asked for 150 ms fired after 149.2–167.5 ms, on the 15.6 ms tick: too close to the 170 ms bound. A high-resolution waitable timer fired after 150.1–151.0 ms, and the hook keeps working when the thread waits with `MsgWaitForMultipleObjectsEx` and `PeekMessage` instead of `GetMessage`.
  - AltGr: a Right Alt replayed by scan code or by virtual key makes Windows send its Left Ctrl (`0x21D`, flagged injected, no marker) inside the call; for a test-marked Right Alt the Left Ctrl looks the same, without the marker.
- **Found by the desktop tests:** a window that has not read a repeated key-down yet gets one `WM_KEYDOWN` with a repeat count for the repeats (the replay sends them in one batch). `TestWindow` now counts a message's repeat count.
- **Design** (Platform.Windows, internal except `WindowsKeyboardSource`):
  - `HookThread` waits for messages, posted work (`Post`, FIFO, outside callbacks) and an optional `WatchdogTimer` with `MsgWaitForMultipleObjectsEx`; its handler (`IHookThreadHandler`) may swallow a key (`HookAction.Swallow`: the callback returns 1 without `CallNextHookEx`). On dispose the handler releases what it holds while the hook is still installed.
  - `InputGate` (the handler; pure but for its ports, unit-tested with fakes): arming published from any thread as one 64-bit value (version and two bits); the printable-key counter; closings and held keys in one list, with the epoch of each closing; key-ups of closing keys settled with them; a modelled key state while it holds keys; replays by `IKeyReplayer`, the watchdog by `IGateTimer`, time by `TimeProvider`. Keys typed during a replay are held behind it and replayed in the next batch; a closing typed then becomes the next one. Diagnostics (content-free): `GateForceOpened`, `ReplayIncomplete`, `GateFault`, `WatchdogUnavailable`, and the duration of every closing, `KeyboardHookMetric.GateClosed`.
  - `PrintableKeyCounter`; `KeystrokeExtensions.IsShortcut`; `SendInputReplayer` (ADR-0030); `WatchdogTimer` (high-resolution waitable timer; stopping it takes back a firing already due, and the gate also checks the time, so an early firing only restarts it).
  - `InputEventQueue` queues held boundaries and undo requests as values too, so the hook allocates nothing for them (075).
  - Fail-open: a timer that cannot start → the boundary passes unheld; a fault in a callback → the key passes as foreign input (even ahead of held keys); a fault while opening → what is held is replayed and the gate opens.
- **Tests:** `Platform.Windows.Tests` gains 91 (307 in the project): `PrintableKeyCounterTests` 32 (the spec table's 31 rows), `InputGateTests` 49, `InputEventQueueTests` 1, `WindowsInputGateTests` 9 (`RequiresDesktop`). Test infrastructure: `tests/Shared/PrintableKeyCountSpec.cs` (linked into the project; 021 links it into Core.Tests), `GateHarness` (fakes for time, timer, replayer, event writer, classifier faults), `KeyEventObserver` (a second LL hook), `TestInterop.GetAsyncKeyState`, `RecordingDiagnosticsSink` records durations, `TestWindow` counts repeat counts.
- **CI:** [run 46243106055](https://github.com/AlexLikholay/lang-switcher/actions/runs/46243106055) (pull request) and [run 46243085765](https://github.com/AlexLikholay/lang-switcher/actions/runs/46243085765) (push) on `f05e7ec`: both jobs green (Linux 48–69 s, Windows 122–126 s); on `windows-latest` all 307 `Platform.Windows.Tests` passed, the 18 `RequiresDesktop` ones included, so the gate's hold, replay and watchdog run on the hosted runner too.
- **Known limitations (documented, not tracked as risks):** keys held during a hold do not get Windows' "Shift turns Caps Lock off" setting in their modelled state; a closing key that never gets its key-up keeps one small record until that key is pressed again; foreign input during a hold passes ahead of the held keys (013 decides whether an injection must then be refused).
- **Open for later tickets** (also noted in those tickets):
  - 013: inject on the hook thread (`HookThread.Post`), atomically with the watchdog, and only under the first closing's epoch; after injecting the boundary, mark the closing key consumed, so that a forced opening does not replay it again; decide what foreign input during the hold means for the injection.
  - 021: link the spec table into Core.Tests; the buffer must give every row's count.
  - 026: closings come in order; a release for a later closing waits for the earlier ones; `ReplayClosingKey: false` drops the closing key's key-up too.
  - 073: on the hook thread, a mouse button down and the user's layout switch reset the counter (`PrintableKeyCounter.Reset`).
  - 074: hotkey swallowing can use `HookAction.Swallow`; the undo Backspace is already swallowed exactly once (012).
  - 075: the closing durations and forced openings are reported; a replay allocates its batch, outside any callback.
