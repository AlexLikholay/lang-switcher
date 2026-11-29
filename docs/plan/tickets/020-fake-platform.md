# 020 — Fake platform [cloud]

| Field | Value |
|---|---|
| Milestone | M2 — Core on the fake platform + golden pairs |
| Environment | `cloud` |
| Size | M |
| Status | Todo |
| Blocked by | 004, 010, 014 |
| Blocks | 021, 026, 050 |

## Goal
`LangSwitcher.Platform.Fake` lets the real engine run end-to-end on Linux: scripted input, simulated gate, a text surface that applies corrections, and deterministic time.

## Scope
**In**
- `FakeKeyboardSource`: scripted `InputEvent`s; simulates arming, hold, replay and the 150 ms watchdog on a `FakeTimeProvider`.
- `FakeLayoutService` (from snapshots; switch latency and failure configurable; user-initiated changes scriptable).
- `FakeFocusContextProvider`, `FakeTextVerifier` (Ok / Mismatch / Unavailable / delay), `FakeTextInjector`, `FakeSelectionReader`, `FakeClipboardBridge`.
- `FakeTextSurface`: text, caret, selection; applies `ReplacementPlan`s and typed keys; optional app-side "autocorrect" hook for mismatch tests.
- `KeystrokeScript` builder: `Type("ghbdtn ", layout)` via the inverse layout map, `Press(KeyKind…)`, `Click()`, `Wait(ms)`, `SwitchLayout(…)`.
- `Microsoft.Extensions.TimeProvider.Testing` (MIT) for fake time.

- **From 013:** the Windows injector's rules, for `FakeTextInjector` to follow (ARCHITECTURE §5.5 step 3): a plan is sent only under the first closing held; a stale epoch gives `GateTimeout`; `NotInserted` (configurable) stands for a refused plan; once sent, a plan takes the place of its closing key, which no opening replays. `ILayoutService.SwitchToAsync` returns `true` at once for the active layout, `false` for one not installed, and throws for a negative timeout.
- **From 014:** the tracer slice is `new Engine(keyboard, layouts, injector, lexicons)` run with `Run(token)` on a thread of the test's (`Core.Tests/TestSupport/EngineThread`); it stops when the keyboard source's events end. Core.Tests drives it with stub ports (`TestSupport/`: `ScriptedKeyboardSource`, `StubLayoutService`, `StubTextInjector`, `TestLexicons`, and `Typing`, text → keystrokes through the inverse map), which the fakes can replace. The engine reads `Current` at each held boundary, so `FakeLayoutService` changes it on a confirmed switch. A slice test in Platform.Fake.Tests needs a Core reference; in Core.Tests it needs none.

**Out:** engine logic.

## References
ARCHITECTURE §11.3, §15; ADR-0020, ADR-0021; CONTEXT: fake platform.

## Projects and interfaces
`src/LangSwitcher.Platform.Fake`, `tests/LangSwitcher.Platform.Fake.Tests`.

## Acceptance criteria
- [ ] Property test: for every printable character of the en/ru/uk snapshots, `Type(c)` then `Render` returns `c`.
- [ ] Applying the plan (6 backspaces, `привет`, Space) to a surface containing `ghbdtn` yields `привет `.
- [ ] Gate simulation: keys typed during a hold are delivered after `OpenGate`, in order; with no `OpenGate`, the watchdog fires after 150 ms of fake time.
- [ ] The 014 tracer slice runs through the fake platform: `ghbdtn␣` → surface `привет␣`.
- [ ] Architecture rule "App does not reference Platform.Fake" still green.

## Test plan
Unit and property tests of each fake; the tracer slice as an end-to-end smoke test. Golden pair: `ghbdtn → привет`.

## Definition of Done (CLAUDE.md)
- [ ] Acceptance criteria restated, tests listed, task list created
- [ ] Tests written first and observed failing for the right reason
- [ ] Smallest change that makes them pass
- [ ] `dotnet build -warnaserror` and `dotnet test` fully green (no skipped tests)
- [ ] EvalHarness gates: n/a (EvalHarness arrives in 050)
- [ ] Self-review against this ticket, ARCHITECTURE and CLAUDE.md; no dead code or untracked TODOs
- [ ] Docs updated (ticket status, ROADMAP board); commit message references `#020`
- [ ] Report: what was done, test counts, deferred items, open questions
