# 004 — OS-neutral primitives and ports [cloud]

| Field | Value |
|---|---|
| Milestone | M0 — Skeleton & guardrails |
| Environment | `cloud` |
| Size | M |
| Status | Done |
| Blocked by | 001, 002 |
| Blocks | 010, 011, 013, 014, 020, 040 |

## Goal
Define the complete OS-neutral contract (primitives, platform ports, phase-2 seams, Core data ports) so that the Windows lane and the Core lane can proceed in parallel.

## Scope
**In — `Platform.Abstractions`**
- Primitives: `LayoutId`, `FocusContextId`, `ScanCode` (incl. extended flag), `KeyKind`, `ModifierState`, `KeyDirection`, `Keystroke` (ADR-0021), `InputEvent` family (keystroke, mouse-down, foreign input, layout changed, undo requested, gate force-opened), `LayoutInfo` (id, BCP-47 language, `LayoutMap`), `LayoutMap` (lookup `(ScanCode, ModifierState) → string?`, dead-key flag), `FocusSnapshot` (id, process name, `PasswordStatus`, elevated, can read text/selection), `PasswordStatus` (`Unknown` is the default value), `GateArming`, `GateRelease` (epoch, optional new layout), `ReplacementPlan` (backspaces, text, boundary kind, target layout, expected text), `InjectionResult`, `VerifyResult`.
- Ports: `IKeyboardSource` (incl. `SetArming`), `ILayoutService`, `IFocusContextProvider`, `ITextVerifier`, `ISelectionReader`, `ITextInjector`, `IClipboardBridge`, `IDiagnosticsSink` (enums and numbers only, no strings from tokens; moved here from Core, see the notes); phase 2: `ICaretLocator`, `IOverlayPresenter`.

**In — `Core` data ports:** `ILexiconProvider`, `ILexicon`, `ICharModel`, `ILanguageInfo` (language, script, alphabet, in-word chars, `minVetoFreq`), `IUserStore` (synchronous in-memory reads; async writes), `ISuggestionProvider` (phase 2). Time comes from the BCL `TimeProvider`.

**Out:** any implementation.

## References
ARCHITECTURE §3, §5, §6, §12, §15; ADR-0001, ADR-0019, ADR-0021, ADR-0024; CONTEXT (all terms used).

## Projects and interfaces
`src/LangSwitcher.Platform.Abstractions`, `src/LangSwitcher.Core` (interfaces only), `tests/LangSwitcher.Core.Tests`.

## Acceptance criteria
- [x] Every public type and member is XML-documented (warnings as errors enforce it). `GenerateDocumentationFile` now covers Core as well as Platform.Abstractions; a removed doc comment fails the build with CS1591 in either assembly (demonstrated, then reverted).
- [x] Architecture tests (002) green: no Windows types, no references. 41 of 41; rules 6–8 now inspect real types instead of holding vacuously.
- [x] `default(FocusSnapshot)` reports `PasswordStatus.Unknown` and no capabilities (most restrictive). `FocusSnapshotTests.Default_IsTheMostRestrictiveSnapshot`.
- [x] `ScanCode` distinguishes Right Ctrl from Left Ctrl (same code, extended flag). `ScanCodeTests`.
- [x] `ReplacementPlan` rejects invalid input (negative backspaces; empty plan). `ReplacementPlanTests`, plus null texts, an undefined boundary kind and the default layout id.
- [x] `IDiagnosticsSink` has no method that accepts a string. `DiagnosticsSinkTests`: an allow-list (enum-constrained generic parameters and numbers), so a later string, char, span or object parameter fails.
- [x] Terms match CONTEXT; any new term is added to CONTEXT first. Added before the code: foreign input, in-word character, dead key, closing key, gate epoch, focus snapshot, content-free diagnostics; the layout-map and input-gate entries are sharpened.

## Test plan
Unit tests for value semantics (equality, defaults, validation), `LayoutMap` lookup on a hand-built map, `ScanCode` extended-flag round-trip. No golden pairs yet.

## Definition of Done (CLAUDE.md)
- [x] Acceptance criteria restated, tests listed, task list created
- [x] Tests written first and observed failing for the right reason (first missing types; then, with the types in place but no validation, exactly the 46 validation cases failed with "No exception was thrown")
- [x] Smallest change that makes them pass
- [x] `dotnet build -warnaserror` and `dotnet test` fully green (no skipped tests)
- [x] EvalHarness gates: n/a
- [x] Self-review against this ticket, ARCHITECTURE and CLAUDE.md; no dead code or untracked TODOs
- [x] Docs updated (ARCHITECTURE §15 rewritten from the code, §9, CONTEXT, ticket status, ROADMAP board); commit message references `#004`
- [x] Report: what was done, test counts, deferred items, open questions

## Implementation notes (2026-11-28)
- **Decision (user, 2026-11-28): `IDiagnosticsSink` lives in Platform.Abstractions, not Core.** Platform.Windows also counts diagnostics (011 hook faults, 072 locked clipboard, 075 hook reinstalls) and may reference only Abstractions; one port keeps one content-free pipeline for the App (090). Its API has no Core types: `Count<TEvent>(TEvent)` and `RecordDuration<TMetric>(TMetric, TimeSpan)`, generic over `struct, Enum`, so each component names its events with its own enum and no string can be passed.
- **Layout:** one namespace per assembly (`LangSwitcher.Platform.Abstractions`; Core's data ports in `LangSwitcher.Core`), one type per file except the closed `InputEvent` family. Tests in `tests/LangSwitcher.Core.Tests/PlatformAbstractions` (there is no Abstractions test project, §3): 98 new tests, 99 in the project.
- **Refinements of the §15 sketch** (§15 now shows the real signatures):
  - `PasswordStatus` is declared `Unknown = 0` first, so its default is `Unknown` (the sketch listed `Password` first, which would have made it the default).
  - `Keystroke.Mods` → `Modifiers`. `ScanCode(byte MakeCode, bool IsExtended)` with `Value`/`FromValue` in the `0xE0xx` form; other prefixes (E1) are rejected.
  - `KeyKind` flattens ADR-0021's groups (`Space`/`Enter`/`Tab`, one value per modifier key incl. Caps Lock); `IsBoundary()`, `IsModifier()` and `ToBoundaryKind()` give the groups. `BoundaryKind { None, Space, Enter, Tab }` is the type of a plan's re-emitted boundary; `None` is the default, so an unset boundary never opens an undo window.
  - **Held keys carry the gate epoch.** The family adds `BoundaryHeld(Keystroke, GateEpoch)` (the "Boundary" message of §5 and the "boundaries" of the old sketch) and `UndoRequested(Keystroke, GateEpoch)`: the undo Backspace closes the gate like a boundary, so keys typed while the undo is injected cannot interleave (ADR-0008's reason; 012 implements it). `KeystrokeEvent` is named so because `Keystroke` is the primitive.
  - `GateRelease` gains `ReplayClosingKey`: after no action (or a failed injection) the held boundary must still reach the target, after a correction the injector already re-emitted it (§5, §5.5 step 3).
  - `ITextInjector.ApplyAsync(plan, GateEpoch? heldGate)`: the platform can refuse a stale epoch atomically with the injection (`InjectionStatus.GateTimeout`, ADR-0021, R9) instead of the engine checking first and racing the watchdog. `InjectionResult` reports status, requested and inserted events (013).
  - `ILexiconProvider` has `LanguageInfoFor`, `LexiconFor`, `CharModelFor` (the sketch's `For` had no way to reach `ICharModel` and `ILanguageInfo`).
  - `IUserStore`: `ContainsWord`, `HasException` (token core's keystrokes, Shift/Caps ignored), `AddWord`, `AddException`; writes are `void`, update the in-memory view at once and persist in the background, so Core cannot await storage (ADR-0027). Learning counters are not part of it.
  - `IClipboardBridge.CopySelectionAsync(timeout)`; `ISuggestionProvider.PredictNextWord(language, previousWords)` as the phase-2 seam only.
- **Semantics fixed here:** `default(FocusSnapshot)` = focus not classified (its constructor requires an id; an unreadable process name is empty, not null). `LayoutMap` accepts only Shift/AltGr/Caps Lock entries, so a key with Ctrl, Alt or Win held renders nothing; entries are ordered by scan code, then modifiers (deterministic snapshots, 010). `ReplacementPlan` is a sealed record whose `ToString` shows lengths only (it holds typed text). `VerifyResult` and `InjectionStatus` default to their "nothing verified/inserted" values. `ICharModel.LogProb` is a natural logarithm, not length-normalised.
- **Open for later tickets:** the casing of lexicon word forms is part of the pack format (041); `ILexicon` lookups are exact. Ordering between `IFocusContextProvider.Changed` and the input stream is left to 070/021.
