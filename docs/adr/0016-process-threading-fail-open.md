# ADR-0016: Single process, threading model, fail-open

Status: Accepted · 2026-11-26

## Context
Windows silently removes low-level hooks that exceed `LowLevelHooksTimeout`. GC pauses or slow logic in the callback would degrade the whole system's typing.

## Decision
- One process, single instance (named mutex). Threads: hook thread (LL hooks + message loop + input gate), engine thread (single-threaded actor over a channel), platform worker (UIA client, WinEvent hooks; all calls time-boxed), UI thread (Avalonia).
- The hook callback only classifies, gates and enqueues (< 0.5 ms). It catches all exceptions and passes the key on error.
- **Hook watchdog:** compares `GetLastInputInfo` with the last hook event; reinstalls the hook if input was missed.
- **Gate watchdog:** force-opens the gate after 150 ms, replaying held keys unchanged.
- Any engine failure degrades to "pass-through": the user's typing is never blocked or lost.

## Alternatives rejected
- Multi-process (hook / engine / UI with IPC): better isolation, but complexity not justified given fail-open design.
