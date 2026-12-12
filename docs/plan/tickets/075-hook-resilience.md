# 075 — Hook resilience and latency [win]

| Field | Value |
|---|---|
| Milestone | M6 — Full Platform.Windows |
| Environment | `windows-local` |
| Size | M |
| Status | Todo |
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
- [ ] Soak: every injected key arrives in the test window, in order; no stuck modifiers; hook never lost for > 2 s.
- [ ] Forced removal → hook reinstalled within 2 s; diagnostic counted.
- [ ] Callback p99 < 0.5 ms and max reported over the soak; zero allocations per callback (allocation counter).
- [ ] GC settings decision recorded in this ticket.

## Test plan
`RequiresDesktop` soak and fault-injection tests; allocation test; timing histogram.

## Definition of Done (CLAUDE.md)
- [ ] Acceptance criteria restated, tests listed, task list created
- [ ] Tests written first and observed failing for the right reason
- [ ] Smallest change that makes them pass
- [ ] `dotnet build -warnaserror` and `dotnet test` fully green on Windows incl. `RequiresDesktop`
- [ ] EvalHarness gates: n/a
- [ ] Self-review against this ticket, ARCHITECTURE and CLAUDE.md; no dead code or untracked TODOs
- [ ] Docs updated (RISKS R1/R2, ticket status, ROADMAP board); commit message references `#075`
- [ ] Report: numbers, test counts, deferred items, open questions
