# 004 — OS-neutral primitives and ports [cloud]

| Field | Value |
|---|---|
| Milestone | M0 — Skeleton & guardrails |
| Environment | `cloud` |
| Size | M |
| Status | Todo |
| Blocked by | 001, 002 |
| Blocks | 010, 011, 013, 014, 020, 040 |

## Goal
Define the complete OS-neutral contract (primitives, platform ports, phase-2 seams, Core data ports) so that the Windows lane and the Core lane can proceed in parallel.

## Scope
**In — `Platform.Abstractions`**
- Primitives: `LayoutId`, `FocusContextId`, `ScanCode` (incl. extended flag), `KeyKind`, `ModifierState`, `KeyDirection`, `Keystroke` (ADR-0021), `InputEvent` family (keystroke, mouse-down, foreign input, layout changed, undo requested, gate force-opened), `LayoutInfo` (id, BCP-47 language, `LayoutMap`), `LayoutMap` (lookup `(ScanCode, ModifierState) → string?`, dead-key flag), `FocusSnapshot` (id, process name, `PasswordStatus`, elevated, can read text/selection), `PasswordStatus` (`Unknown` is the default value), `GateArming`, `GateRelease` (epoch, optional new layout), `ReplacementPlan` (backspaces, text, boundary kind, target layout, expected text), `InjectionResult`, `VerifyResult`.
- Ports: `IKeyboardSource` (incl. `SetArming`), `ILayoutService`, `IFocusContextProvider`, `ITextVerifier`, `ISelectionReader`, `ITextInjector`, `IClipboardBridge`; phase 2: `ICaretLocator`, `IOverlayPresenter`.

**In — `Core` data ports:** `ILexiconProvider`, `ILexicon`, `ICharModel`, `ILanguageInfo` (language, script, alphabet, in-word chars, `minVetoFreq`), `IUserStore` (synchronous in-memory reads; async writes), `IDiagnosticsSink` (enums and numbers only, no strings from tokens), `ISuggestionProvider` (phase 2). Time comes from the BCL `TimeProvider`.

**Out:** any implementation.

## References
ARCHITECTURE §3, §5, §6, §12, §15; ADR-0001, ADR-0019, ADR-0021, ADR-0024; CONTEXT (all terms used).

## Projects and interfaces
`src/LangSwitcher.Platform.Abstractions`, `src/LangSwitcher.Core` (interfaces only), `tests/LangSwitcher.Core.Tests`.

## Acceptance criteria
- [ ] Every public type and member is XML-documented (warnings as errors enforce it).
- [ ] Architecture tests (002) green: no Windows types, no references.
- [ ] `default(FocusSnapshot)` reports `PasswordStatus.Unknown` and no capabilities (most restrictive).
- [ ] `ScanCode` distinguishes Right Ctrl from Left Ctrl (same code, extended flag).
- [ ] `ReplacementPlan` rejects invalid input (negative backspaces; empty plan).
- [ ] `IDiagnosticsSink` has no method that accepts a string.
- [ ] Terms match CONTEXT; any new term is added to CONTEXT first.

## Test plan
Unit tests for value semantics (equality, defaults, validation), `LayoutMap` lookup on a hand-built map, `ScanCode` extended-flag round-trip. No golden pairs yet.

## Definition of Done (CLAUDE.md)
- [ ] Acceptance criteria restated, tests listed, task list created
- [ ] Tests written first and observed failing for the right reason
- [ ] Smallest change that makes them pass
- [ ] `dotnet build -warnaserror` and `dotnet test` fully green (no skipped tests)
- [ ] EvalHarness gates: n/a
- [ ] Self-review against this ticket, ARCHITECTURE and CLAUDE.md; no dead code or untracked TODOs
- [ ] Docs updated (ARCHITECTURE §15 if signatures differ from the sketch, CONTEXT, ticket status, ROADMAP board); commit message references `#004`
- [ ] Report: what was done, test counts, deferred items, open questions
