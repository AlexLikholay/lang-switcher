# 014 — Tracer Core slice [cloud]

| Field | Value |
|---|---|
| Milestone | M1 — Tracer bullet & technical spikes |
| Environment | `cloud` |
| Size | M |
| Status | Done |
| Blocked by | 004, 010 |
| Blocks | 015, 020, 021 |

## Goal
The thinnest real Core path: key sequence → render → tiny-lexicon decision → `ReplacementPlan`, running in the single-threaded engine actor loop. M2 thickens this; nothing here is throwaway.

## Scope
**In**
- Minimal token buffer: printable keys append, Backspace pops, any other key resets.
- `Render(K, LayoutMap)`.
- Engine actor loop: consumes `Channel<EngineInput>` on one thread; awaited port calls resume on that thread (single-threaded continuation context).
- Tracer decision policy: convert iff `Render(K, Lc)` is not in the current language's lexicon and exactly one other layout's rendering is in its lexicon; else `NoAction`.
- Tests load layout-map snapshots (010) and use an in-test lexicon.

**Out:** segmentation, filters, veto thresholds, scoring, context (M2); any hard-coded dictionary in product code (the tracer's tiny dictionary lives in the 015 composition).

## References
ARCHITECTURE §5.3, §5.4 (subset), §15; ADR-0003, ADR-0004, ADR-0016.

## Projects and interfaces
`Core` (buffer, render, engine loop, decision policy), `Core.Tests`; uses `Platform.Fake` snapshot reader.

## Acceptance criteria
- [x] Golden: US-layout keys `ghbdtn` + Space with lexicon {ru: привет, en: hello} → `Convert(ru)`, plan = 6 backspaces + `привет` + Space. `DecisionPolicyTests.GhbdtnTypedOnUs_ConvertsToRussianPrivet` (plan: 6 backspaces, `привет`, Space, target `00000419`, expected text `ghbdtn`); through the loop, `EngineTests.GhbdtnAndSpaceOnUs_IsCorrectedToPrivet_AndTheLayoutSwitchedToRussian`: the plan injected under the closing's epoch, the switch to Russian with a 50 ms timeout, the gate opened without the Space, for Russian.
- [x] Golden: Russian-layout keys `руддщ` + Space → `Convert(en)` with `hello`. `DecisionPolicyTests.RuddshchTypedOnRussian_ConvertsToEnglishHello`, `EngineTests.RuddshchAndSpaceOnRussian_IsCorrectedToHello_AndTheLayoutSwitchedToUs`.
- [x] Golden (forbidden): `hello` + Space in US → `NoAction`. `DecisionPolicyTests.HelloTypedOnUs_IsNoAction`; `EngineTests.HelloAndSpaceOnUs_IsLeftAlone_AndTheSpaceReplayed` (nothing injected or switched, the gate opened with the Space); a word of the current language is left alone even when another layout renders a word (`AWordOfTheCurrentLanguage_IsNoAction_EvenWhenAnotherLayoutRendersAWord`).
- [x] `ghbdtnn` + Backspace + Space still converts. `EngineTests.GhbdtnnBackspaceAndSpace_StillConverts`: 6 backspaces, expected text `ghbdtn`.
- [x] All engine work and awaited continuations run on the engine thread (asserted). `EngineTests.EngineWorkAndAwaitedContinuations_RunOnTheEngineThread`: the events come from thread-pool threads and every injection and switch completes on one, over two corrections; every port call (gate openings, injections, switches, layout reads, lexicon lookups) is on the engine thread, and the test checks that the deliveries and completions did come from other threads. Without the engine's synchronization context it fails: the gate is opened on a pool thread (demonstrated, then reverted).
- [x] Runs on Linux. Core.Tests (net10.0): 170 tests on Linux, 71 of them new; CI runs them on both runners.

## Test plan
Unit tests (buffer, render with snapshots), replayed keystroke streams through the loop with stub ports, the golden pairs above.

## Definition of Done (CLAUDE.md)
- [x] Acceptance criteria restated, tests listed, task list created
- [x] Tests written first and observed failing for the right reason (first the missing types; then all 71 new tests against `NotImplementedException` skeletons; after the implementation, three mutations each failed exactly the test meant for them: no engine context, an unrenderable as-typed text taken for an unknown word, a current language without a pack taken for an empty lexicon)
- [x] Smallest change that makes them pass
- [x] `dotnet build -warnaserror` and `dotnet test` fully green (no skipped tests): 274 tests on Linux in 8 projects; Core.Tests 25 more runs in Debug and Release, and 18 parallel runs of the engine tests, all green; CI green on Linux and Windows ([run 46279985974](https://github.com/AlexLikholay/lang-switcher/actions/runs/46279985974): 627 tests on `windows-latest` in 11 projects, none skipped)
- [x] EvalHarness gates: n/a (EvalHarness arrives in 050); golden pairs green
- [x] Self-review against this ticket, ARCHITECTURE and CLAUDE.md; no dead code or untracked TODOs
- [x] Docs updated (ARCHITECTURE §4.1, §5.3, §5.5, CONTEXT, RISKS R21, tickets 015, 020, 021, 023, 026, 027, ticket status, ROADMAP board, README); commit message references `#014`
- [x] Report: what was done, test counts, deferred items, open questions

## Implementation notes (2026-11-29)
- **Read from the docs, not decided anew** (no ADR changes):
  - *The loop applies a correction itself*: inject under the closing, switch on success, open the gate. 015 is blocked by 014 only and wires "010–014", and the ticket's scope has awaited port calls; 026 thickens the same path (verification, reasons, journal, fail-open).
  - *The engine publishes no gate arming*: arming belongs to 026 ("arming publication") and 031 ("only `Active` arms"). The tracer host of 015 arms the source by its allowlist rule.
  - *"Any other key resets" is read with ADR-0021 and CONTEXT*: modifier-only presses and key-ups change nothing, a shortcut resets, and so do the non-key reset triggers the source reports (mouse down, foreign input, the user's layout switch). The buffer therefore gives every row of the 012 spec table, now linked into Core.Tests; 021 keeps it green.
  - *No `NoAction` reasons yet*: M2 names and counts them (022, 023, 025, 026, 031).
- **Design** (Core; `Engine` public, the rest internal, `InternalsVisibleTo` Core.Tests):
  - `Engine(IKeyboardSource, ILayoutService, ITextInjector, ILexiconProvider)`. `Run(CancellationToken)` runs once, on the calling thread, which the host gives it: it installs `EngineSynchronizationContext` there and pumps it until the loop ends: when the keyboard source's events end, or the token is cancelled (`Run` then returns normally, after the correction in progress). Any other exception ends the run and `Run` rethrows it; the gate watchdog replays what is held (fail-open per input is 026's).
  - `EngineSynchronizationContext`: posted callbacks in a `ConcurrentQueue`, one `SemaphoreSlim` permit per post and one when the loop's task completes; `Send` is refused and `CreateCopy` returns the context itself, so no engine work can run on another thread. No `lock` in Core, no thread of its own (architecture rule 6 still green).
  - The loop reads `Channel<EngineInput>` (unbounded, one reader) with `WaitToReadAsync` on the captured context, so a write wakes the engine thread without a thread-pool hop. The keyboard source's events are pumped into the channel by an async loop on the same thread (`KeyboardInput`, the only engine input so far). Each input is handled to its end, awaits included, before the next one: a closing's opening comes before the next input is decided, so 013's "inject for a later closing only after opening the earlier ones" holds by construction.
  - At a `BoundaryHeld` the engine copies the token, ends it, reads `ILayoutService.Current` and `Installed` (the layout the keys were typed in), and decides. `Convert` → `ApplyAsync(plan, epoch)`; on `Applied` → `SwitchToAsync(target, 50 ms)` → `OpenGate(epoch, ReplayClosingKey: false, target if confirmed, else null)`. `NoAction` and every other result → `OpenGate(epoch, ReplayClosingKey: true, null)` (for `GateTimeout` it does nothing; for `Partial` the gate does not replay the key, ticket 013). An `UndoRequested`, which the engine never asks for yet, is released with its Backspace, and the buffer takes a key back. A boundary the gate did not hold ends the token without a decision.
  - `TokenBuffer.Apply(InputEvent)`; `Keys` is a span of the printable key-downs. `Rendering.Render(keys, map)`: one map entry per key; `null` when a key types nothing in the layout or is a dead key there (the text is unknown). `Decision` = `NoAction` | `Convert(ReplacementPlan)`.
  - `DecisionPolicy` holds the tracer rule: convert iff the as-typed text is not in the current language's lexicon and exactly one other installed layout's rendering is in its language's lexicon. No action also when the current layout is not installed, its language has no pack (RISKS R21), or it does not render the keys; a layout whose language has no pack is no candidate. Lookups are exact; `Backspaces` = the as-typed text's length (ARCHITECTURE §5.5 step 3).
- **Tests** (Core.Tests gains 71, 170 in the project; the solution has 274 on Linux): `TokenBufferTests` 34 (the spec table's 31 rows), `RenderingTests` 10, `DecisionPolicyTests` 13, `EngineTests` 14. Test support (`TestSupport/`): `Layouts` (the committed snapshots, copied next to the tests), `Typing` (text → keystrokes through the inverse map), `TestLexicons` (the in-test lexicon), stub ports `ScriptedKeyboardSource`, `StubLayoutService`, `StubTextInjector` that record every call with its thread and can deliver or complete from thread-pool threads, `EngineThread` (runs the engine on a thread of the test's, as the host does). Core.Tests references Platform.Fake for the snapshot reader.
- **CI:** [run 46279985974](https://github.com/AlexLikholay/lang-switcher/actions/runs/46279985974) (push) on `815cd5c`: both jobs green (Linux 69 s, Windows 127 s). Core.Tests 170 of 170 on both runners, the engine-thread test included; on `windows-latest` 627 tests in 11 projects, `Platform.Windows.Tests` 351 of 351 with the `RequiresDesktop` ones, none skipped.
- **Known limitations of the slice** (each owned by the ticket named): the platform does not report the user's layout switch yet (073), so a token typed in two layouts is rendered in the one active at the boundary; a capitalised word is looked up as typed (case, §5.4 step 10: M2); identical ru/uk renderings are two candidates, hence no action (ADR-0026: 023, 025); a fault ends the run (026).
- **Open for later tickets** (also noted in those tickets):
  - 015: compose `new Engine(source, layoutService, injector, lexicons)` and call `Run(token)` on a thread of the host's; the host arms the source; the tracer lexicon is an `ILexiconProvider` of the host's.
  - 020: the fakes can replace the stubs of `TestSupport/`; the slice runs on them as it does on the stubs.
  - 021: the buffer already passes the spec table; previous token, focus, dead-key flag and segmentation remain.
  - 023: `DecisionPolicy` is where the length, veto, candidate, exception and eligibility steps replace the tracer rule, with reasons.
  - 026: the apply path exists; verification, reasons and counters, `Partial`, journal, context history, arming and per-input fail-open remain.
  - 027: the undo replaces the release of an `UndoRequested` unchanged.
