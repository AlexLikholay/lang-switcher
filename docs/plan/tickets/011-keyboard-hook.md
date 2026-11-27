# 011 — Low-level keyboard hook [win]

| Field | Value |
|---|---|
| Milestone | M1 — Tracer bullet & technical spikes |
| Environment | `windows-local` |
| Size | M |
| Status | Todo |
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
- [ ] Pure classifier table tests: Right vs Left Ctrl; AltGr sequence yields `AltGr` and no Left Ctrl keystroke; Space/Enter/Tab/numpad Enter → `Boundary`; arrows/Home/End/PgUp/PgDn → `Navigation`; Delete, Escape, Backspace; Caps Lock state reflected.
- [ ] `RequiresDesktop`: keys sent with the test marker to a test window arrive as `Keystroke`s in order; events with our correction/replay markers are not emitted; other injected events produce `ForeignInput`.
- [ ] Callback p99 < 0.5 ms over 10,000 events (measured in test; value reported).
- [ ] Fault injection (classifier throws) → the key still reaches the test window; diagnostic counted.
- [ ] CI decision recorded: `RequiresDesktop` runs in CI, or is filtered out in CI with the reason in the workflow.

## Test plan
Unit (classifier, Windows-only project), `RequiresDesktop` integration with a test window, timing measurement. No golden pairs.

## Definition of Done (CLAUDE.md)
- [ ] Acceptance criteria restated, tests listed, task list created
- [ ] Tests written first and observed failing for the right reason
- [ ] Smallest change that makes them pass
- [ ] `dotnet build -warnaserror` and `dotnet test` fully green on Windows incl. `RequiresDesktop`
- [ ] EvalHarness gates: n/a
- [ ] Self-review against this ticket, ARCHITECTURE and CLAUDE.md; no dead code or untracked TODOs
- [ ] Docs updated (RISKS R16, ticket status, ROADMAP board); commit message references `#011`
- [ ] Report: what was done, test counts, timings, CI decision, deferred items, open questions
