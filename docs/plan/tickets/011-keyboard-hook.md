# 011 — Low-level keyboard hook [win]

| Field | Value |
|---|---|
| Milestone | M1 — Tracer bullet & technical spikes |
| Environment | `windows-local` |
| Size | M |
| Status | Done |
| Blocked by | 003, 004 |
| Blocks | 012, 015, 070, 073, 075 |

## Goal
A dedicated hook thread with `WH_KEYBOARD_LL` turns physical key events into OS-neutral `InputEvent`s within budget, ignores our own injected input, and never blocks or loses a key. Also determine whether CI can run `RequiresDesktop` tests.

## Scope
**In**
- Hook thread with its own message loop; callback does only: classify, enqueue (lock-free), return.
- Classification (ADR-0021): scan code with extended flag, `KeyKind`, `ModifierState` incl. Caps Lock toggle state; AltGr's synthetic Left Ctrl folded into `AltGr`.
- Own events recognised by `LLKHF_INJECTED` + `dwExtraInfo` markers (correction, replay) and ignored; other injected input → `ForeignInput`.
- An explicit, internal test seam: a test-only marker that the hook treats as physical input (so tests can drive it with `SendInput`).
- Catch-all: any exception → `CallNextHookEx`, counted as a content-free diagnostic.
- Callback timing instrumentation (histogram, content-free).
- **CI probe:** run the `RequiresDesktop` tests on `windows-latest`; configure the CI filter accordingly and record the outcome in ADR-0020's consequences note in `ci.yml` and in RISKS (R16).

**Out:** gate (012), mouse hook (073), hook watchdog (075).

## References
ARCHITECTURE §4.1, §5.1; ADR-0002, ADR-0016, ADR-0020, ADR-0021.

## Projects and interfaces
`Platform.Windows` (`IKeyboardSource.Events`), `Platform.Windows.Tests`, `.github/workflows/ci.yml`.

## Acceptance criteria
- [x] Pure classifier table tests: Right vs Left Ctrl; AltGr sequence yields `AltGr` and no Left Ctrl keystroke; Space/Enter/Tab/numpad Enter → `Boundary`; arrows/Home/End/PgUp/PgDn → `Navigation`; Delete, Escape, Backspace; Caps Lock state reflected. `KeyEventClassifierTests` (76): a 42-row table of what Windows 11 reports (virtual key, scan code, flags), including the numpad with Num Lock off (navigation, Delete) and on (`Other`); modifiers held before the key; the measured AltGr sequence (`Classify_FoldsAltGrsLeftCtrlIntoAltGr`), Left Ctrl held across AltGr, Right Alt without AltGr, AltGr forgotten once Windows has Right Alt up; the Caps Lock toggle; own, foreign and test input; timestamps across the tick-count wrap. `KeyboardStateReaderTests` (11).
- [x] `RequiresDesktop`: keys sent with the test marker to a test window arrive as `Keystroke`s in order; events with our correction/replay markers are not emitted; other injected events produce `ForeignInput`. `WindowsKeyboardSourceTests`: `TestInput_ArrivesAsKeystrokesInOrderAndReachesTheWindow` (16 events: Shift+A, Space, Right Ctrl, numpad Enter, Left, Backspace, F24, with kinds, scan codes and modifiers; the window receives the same keys in order), `OwnInput_IsNotReported_OtherInjectedInputIsForeign`, `TestInput_IsForeignForTheProductSource`, `CapsLock_TheToggleIsReflectedInTheFollowingKeys`, `AltGr_IsFoldedOnALayoutThatHasIt` (Ukrainian (Enhanced): AltGr+г types ґ; no Left Ctrl keystroke), `Dispose_RemovesTheHookAndEndsTheEvents`.
- [x] Callback p99 < 0.5 ms over 10,000 events (measured in test; value reported). `Callback_P99IsUnderHalfAMillisecondOver10000Events`: p50 37 µs, p99 95–105 µs, p99.9 166–195 µs (3 runs each in Debug and Release); max 2.3–3.0 ms in a fresh process (the first callback, JIT), 0.55 ms once warm. Passed in CI too.
- [x] Fault injection (classifier throws) → the key still reaches the test window; diagnostic counted. `AFaultInTheClassifier_LetsTheKeyThroughAndReportsForeignInput`: the window receives A down and up, `CallbackFault` is counted twice, and each fault reports `ForeignInput` (decision below).
- [x] CI decision recorded: `RequiresDesktop` runs in CI, or is filtered out in CI with the reason in the workflow. They run, unfiltered: `windows-latest` has an interactive desktop ([run 46203522498](https://github.com/AlexLikholay/lang-switcher/actions/runs/46203522498): 216 of 216 `Platform.Windows.Tests`, none skipped). Recorded in `ci.yml` and RISKS R16.

## Test plan
Unit (classifier, Windows-only project), `RequiresDesktop` integration with a test window, timing measurement. No golden pairs.

## Definition of Done (CLAUDE.md)
- [x] Acceptance criteria restated, tests listed, task list created
- [x] Tests written first and observed failing for the right reason (first the missing types; then all 110 new tests against `NotImplementedException` skeletons; then, with the hook working, the desktop tests caught a stale key state: Shift, Caps Lock and AltGr missing, see the notes)
- [x] Smallest change that makes them pass
- [x] `dotnet build -warnaserror` and `dotnet test` fully green on Windows incl. `RequiresDesktop`: 421 tests in 11 projects, none skipped; CI green on Linux and Windows
- [x] EvalHarness gates: n/a
- [x] Self-review against this ticket, ARCHITECTURE and CLAUDE.md; no dead code or untracked TODOs
- [x] Docs updated (RISKS R16, ticket status, ROADMAP board); commit message references `#011`
- [x] Report: what was done, test counts, timings, CI decision, deferred items, open questions

## Implementation notes (2026-11-29)
- **Decision (user, 2026-11-29): a failing callback reports foreign input.** The key reaches the target (fail-open), but the engine never sees it, so its token buffer no longer matches the text and a later correction could delete the wrong characters. The source therefore queues `ForeignInput`, a buffer reset trigger, and then counts `KeyboardHookDiagnostic.CallbackFault`. CONTEXT's *foreign input* now covers this; *own input* and *test input* were added before the code.
- **Measured before writing code** (a spike on the dev machine, Windows 11 26H2 build 10.0.26300.9974):
  - `SendInput` returns only after the low-level hooks have seen its events, so a test reads them right after sending.
  - AltGr (Ukrainian (Enhanced)): Windows sends a synthetic Left Ctrl (virtual key `A2`, scan code `0x21D`) before Right Alt goes down and again before it goes up. For an injected Right Alt it is flagged injected but carries no marker. The window receives it as Ctrl. Windows also sends a lone synthetic Left Ctrl up when the foreground changes while an AltGr layout is active, so the tests compare only the keys they sent.
  - Right Shift is flagged `LLKHF_EXTENDED` although it sends no E0 prefix (its `WM_KEYDOWN` has no extended bit); the classifier clears the flag. Num Lock keeps it: it is what tells Num Lock (`E0 45`) from Pause (`45`).
  - In the callback, `GetKeyState` returns Windows' state after the previous event, from every source. `GetKeyboardState` alone returns a stale table and is current only after `GetKeyState`: the spike called them in that order, and the first run of the desktop tests, which called only `GetKeyboardState`, saw no Shift, Caps Lock or AltGr. The first user32 call of a callback costs about 20 µs at the median in a burst (about 4 µs at typing pace); later ones under 2 µs; `CallNextHookEx` 0.1–0.2 µs. This relies on undocumented behaviour: RISKS R25, checked by the desktop tests on every run.
- **Modifiers come from Windows' key state, not from tracking the events**: one read per event (about 20–40 µs) buys a state that heals by itself after keys released where the hook could not see them (secure desktop, a removed hook), includes other programs' input and the "Shift turns Caps Lock off" setting, and needs no initial value. The classifier tracks only which Left Ctrl and Right Alt belong to AltGr, and drops that once Windows has Right Alt up.
- **Design** (Platform.Windows; internal except `WindowsKeyboardSource`):
  - `HookThread`: a background thread at `ThreadPriority.Highest` (Windows holds every key until the callback returns) that creates its message queue, installs `WH_KEYBOARD_LL` with an `[UnmanagedCallersOnly]` callback (no delegate to keep alive; AOT-safe) and runs `GetMessage`. The callback times the handler into `CallbackTimingHistogram`, swallows any exception (one reaching Windows would end the process) and always returns `CallNextHookEx`. `Dispose` posts `WM_QUIT` and joins; the thread unhooks.
  - `KeyEventClassifier` (pure; behind `IKeyEventClassifier` so a test can inject a fault): own input is injected input with the correction or replay marker, not from a lower integrity level; other injected input is foreign, except test input for a source created for tests (`acceptsTestInput`); AltGr's Left Ctrl is recognised before the injected flag. The kind comes from the virtual key; `Printable` is a non-extended make code of the 48-key alphanumeric block of 010; everything else is `Other` (numpad digits and operators with Num Lock on, Insert, Print Screen, Pause, Num Lock, Applications, media and IME keys). The 32-bit event time is unwrapped in signed 32-bit steps.
  - `KeyboardStateReader`: `GetKeyState`, then `GetKeyboardState`, into `KeyStates` (the eight left/right modifier keys and the Caps Lock toggle).
  - `InputEventQueue`: a `ConcurrentQueue` of values (a keystroke, or another event) and a one-slot waiter swapped with `Interlocked.Exchange`; the consumer's continuation runs on the thread pool. Queueing takes no lock (`ConcurrentQueue` locks only to add a segment while more than 32 events wait). A keystroke becomes a `KeystrokeEvent` only when read, so the hook allocates nothing for it. One consumer; a second one is refused.
  - `InputMarkers`: correction `0x4C53000000000001`, replay `…0002`, test `…7E57`: above the user-mode address range of 64-bit Windows and beyond 32 bits, so neither a pointer nor a small number another program passes can match.
  - `CallbackTimingHistogram`: 1 µs buckets up to 1 ms, one beyond, and the maximum; recorded without locks by the hook thread. 075 exposes it to diagnostics.
  - `WindowsKeyboardSource.SetArming` and `OpenGate` throw `NotSupportedException` naming ticket 012.
- **Tests:** `Platform.Windows.Tests` gains 110 (216 in the project); the solution has 421 on Windows. `KeyEventClassifierTests` 76, `KeyboardStateReaderTests` 11, `InputEventQueueTests` 7 (one producer thread with 100,000 events), `CallbackTimingHistogramTests` 8, `WindowsKeyboardSourceTests` 8 (`RequiresDesktop`, collection "Keyboard input" with parallelization off). Test infrastructure: `TestWindow` (own thread; takes the foreground through `AttachThreadInput`; records key messages and characters; activates a layout and reads Caps Lock on its thread), `TestInput` (`SendInput` by scan code, one call per batch, each batch releases what it presses, nothing is sent unless the window is in the foreground), `InputEventReader` (reads with timeouts), `RecordingDiagnosticsSink`. F24 ends each batch; no application reacts to it.
- **CI:** [run 46203522498](https://github.com/AlexLikholay/lang-switcher/actions/runs/46203522498) on `2cc0771`: both jobs green in 1 min 45 s; on `windows-latest` all 216 `Platform.Windows.Tests` passed, the 9 `RequiresDesktop` ones included. `ci.yml` keeps running them unfiltered and says what to do if a runner image loses the desktop.
- **Open for later tickets** (also noted in those tickets):
  - 012: the gate swallows keys, and Windows' key state never sees a swallowed key. Keys queued while the gate is closed need modifiers from the state at closing plus the queued modifier keys (Shift, Ctrl, Alt, AltGr, Win, Caps Lock). AltGr's synthetic Left Ctrl belongs to its Right Alt: held and dropped with it, since replaying Right Alt makes Windows send a new one.
  - 021: `Other` keys can type text without a layout-map entry (numpad digits and operators with Num Lock on); unless an `Other` key-down resets the buffer or marks the token unconvertible, the buffer drifts from the text.
  - 075: the first callback in a process pays JIT (2–3 ms measured); a warm-up, ReadyToRun or Native AOT (publish mode, ticket 100) would remove it. No resync of modifiers is needed after a hook reinstall: they are read from Windows.
