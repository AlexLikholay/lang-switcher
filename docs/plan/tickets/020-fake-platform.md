# 020 — Fake platform [cloud]

| Field | Value |
|---|---|
| Milestone | M2 — Core on the fake platform + golden pairs |
| Environment | `cloud` |
| Size | M |
| Status | Done |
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
- [x] Property test: for every printable character of the en/ru/uk snapshots, `Type(c)` then `Render` returns `c`. `KeystrokeScriptTests.TypingACharacter_RendersIt`: all 476 characters of the five committed snapshots (US, Russian, Ukrainian, Russian (Typewriter), Ukrainian (Enhanced)), each typed through its layout's inverse map and rendered by the text surface under that layout.
- [x] Applying the plan (6 backspaces, `привет`, Space) to a surface containing `ghbdtn` yields `привет `. `FakeTextSurfaceTests.Apply_TurnsGhbdtnIntoPrivetAndASpace`.
- [x] Gate simulation: keys typed during a hold are delivered after `OpenGate`, in order; with no `OpenGate`, the watchdog fires after 150 ms of fake time. `FakeKeyboardSourceTests.KeysTypedDuringAHold_ReachTheSurfaceAfterTheGateOpens_InOrder` (reported at once, on the surface only after the opening: `abc de`) and `WithoutAnOpening_TheWatchdogReplaysEverything_After150MsOfFakeTime` (`GateForceOpened` with the closing's epoch at exactly 150 ms, then `abc de`); also closings in turn, stale releases, undo requests, the watchdog of a later closing.
- [x] The 014 tracer slice runs through the fake platform: `ghbdtn␣` → surface `привет␣`. `EngineOnTheFakePlatformTests.GhbdtnAndSpaceOnUs_BecomesPrivetAndSpace_AndTheLayoutRussian` (Core.Tests: the real engine, the golden lexicon, layout then Russian); also `руддщ␣` → `hello␣`, `hello␣` unchanged, and `ghbdtn␣rfr␣` with a 5 ms switch → `привет как ` (`rfr` held during the switch and replayed under Russian).
- [x] Architecture rule "App does not reference Platform.Fake" still green. Architecture.Tests 41 of 41.

## Test plan
Unit and property tests of each fake; the tracer slice as an end-to-end smoke test. Golden pair: `ghbdtn → привет`.

## Definition of Done (CLAUDE.md)
- [x] Acceptance criteria restated, tests listed, task list created
- [x] Tests written first and observed failing for the right reason (against `NotImplementedException` skeletons all 622 new test cases failed: 605 with the exception, 17 argument checks with it instead of the argument exception; the 58 Platform.Fake and 176 Core tests of before passed. Then one new test failed for a wrong reason, its data: Ukrainian types `ґ` also on the OEM_102 key without a modifier, so it now types `ŋŊ` on a layout built in the test, and `Type_ChoosesTheKeyWithTheFewestModifiers` keeps the Ukrainian case. That test and `APauseAfterTheBoundary_LetsTheEngineDecideBeforeTheWatchdog`, added after the implementation, were seen failing under the mutations they guard: the inverse map's ranking, no yield before a step)
- [x] Smallest change that makes them pass
- [x] `dotnet build -warnaserror` and `dotnet test` fully green (no skipped tests): 904 tests on Linux in 8 projects; 16 mutations of the fakes each failed the tests meant for them (below)
- [x] EvalHarness gates: n/a (EvalHarness arrives in 050)
- [x] Self-review against this ticket, ARCHITECTURE and CLAUDE.md; no dead code or untracked TODOs
- [x] Docs updated (ARCHITECTURE §3, §11.3, CONTEXT: fake platform, keystroke script, text surface, printable-key count; the spec table's summary; tickets 021, 026, 027, 028, 029, 031, 050; README; ticket status, ROADMAP board); commit message references `#020`
- [x] Report: what was done, test counts, deferred items, open questions

## Implementation notes (2026-12-01)
- **Decided here** (test infrastructure; no ADR changes, the docs only describe it: ARCHITECTURE §11.3, CONTEXT):
  - *Determinism: the script plays as the engine reads.* `FakeKeyboardSource.Events` plays the keystroke script on the thread that reads it, the engine thread, and yields before each step, so the engine handles what came before: it is slower than the user only where it awaits fake time. Fake time moves only in the script's `Wait` (1 ms at a time, with a yield after each) or where a test moves it; when the script ends, time runs on until the gate holds nothing and no fake operation waits, then the events end, so the 014 engine stops. An operation that takes fake time (a switch latency, a delay, a timeout) completes through a timer with its continuation posted, never inside `Advance`. Rejected: a test thread pushing input while the engine runs, which needs an "engine is idle" signal the fakes cannot see and races the watchdog.
  - *The slice test lives in Core.Tests* (`EngineOnTheFakePlatformTests`), which already references Platform.Fake. The stubs of `TestSupport/` stay for `EngineTests`, which need deliveries and completions from other threads; the fakes run on one thread.
  - *The surface:* Enter types a line feed; Backspace and Delete remove one UTF-16 unit, as a plan's backspaces count them (ARCHITECTURE §5.5); navigation keys are not modelled (they type nothing; `Select` places the caret); dead keys type nothing (no committed snapshot has one).
  - *`FakePlatform`* wires one clock, one surface and every port, for Core.Tests, EvalHarness and the tickets after this one.
- **Design** (Platform.Fake; every public member documented):
  - `KeystrokeScript`: `Type(text, layout)` through the inverse map: each character's key with the fewest modifiers (none, Shift, AltGr, both; never Caps Lock or a dead key; the lower scan code on a tie), Left Shift and Right Alt pressed around the keys that need them and kept down across consecutive ones, a space, line feed and tab as Space, Enter and Tab; a character it cannot type throws and adds nothing. `Press(kind, modifiers)` for keys that type no text (US scan codes), modifier keys alone included; `Click()`; `Wait(ms)`; `SwitchLayout(id)`. Each keystroke carries the modifiers held before it.
  - `FakeKeyboardSource`: the gate of ARCHITECTURE §5.1 on fake time: arming and undo pending from `SetArming`; the printable-key count (`PrintableKeyCounter`, by the 012 spec table, now linked into Platform.Fake.Tests as well); closings with epochs from 1, the keys held behind them reported at once, closings in turn (a release for a later closing waits for the earlier ones); the 150 ms watchdog of the first closing (`GateForceOpened`, everything replayed); replay under the layout active at the opening. A click reports `MouseDown`, the user's switch `LayoutChanged(…, true)`, both resetting the count; the engine's switches are reported as not user-initiated. Keystrokes are stamped with fake milliseconds since the platform started. `Inject`, for the injector: only under the first closing, `GateTimeout` for a stale or unknown epoch, `NotInserted` behind another closing or when refused, and an applied plan takes the place of its closing key.
  - `FakeLayoutService`: the snapshots given (unique ids, a read-only copy), `Current` changed by confirmed switches and by `SwitchByUser`; `SwitchLatency` (the switch happens then, also after the timeout, which then answers `false`) and `RefusesSwitches` (`false` at the timeout, no switch); 013's rules (the active layout: `true` at once; not installed: `false` at once; a negative timeout throws).
  - `FakeTextSurface`: text, caret (the end of the selection), selection; `Type(key, map)`, `Apply(plan)`, `Select`; `AutoCorrect(textBeforeCaret)` after every key it receives (a plan's text counts as one).
  - `FakeTextInjector` (`RefusesPlans`; a press and a release per key, as on Windows), `FakeTextVerifier` (reads the surface: `Ok`, `Mismatch`; `CanReadText`; a `Delay` beyond the timeout answers `Unavailable` at the timeout), `FakeSelectionReader` (`CanReadSelection`, `Delay`), `FakeClipboardBridge` (`Content` kept, `IsAvailable`, `Delay`), `FakeFocusContextProvider` (`Publish`).
  - Package: `Microsoft.Extensions.TimeProvider.Testing` 10.11.1 (MIT; no dependencies on net10.0), managed centrally.
- **Tests:** Platform.Fake.Tests gains 619 (677 in the project): `KeystrokeScriptTests` 492 (476 property cases and 16 more), `FakeTextSurfaceTests` 38, `PrintableKeyCounterTests` 32, `FakeKeyboardSourceTests` 20, `FakeLayoutServiceTests` 12, `FakeTextInjectorTests` 7, `FakeTextVerifierTests` 7, `FakeSelectionTests` 7, `FakeFocusContextProviderTests` 2, `FakePlatformTests` 2. Core.Tests gains 5 (181 in the project): `EngineOnTheFakePlatformTests`, among them `APauseAfterTheBoundary_LetsTheEngineDecideBeforeTheWatchdog`, which pins the timing model. The solution has 904 tests on Linux.
- **Checked:** 16 mutations of the fakes, each failing the tests meant for it and then reverted: the inverse map's ranking, the release order of modifier keys, a replaced closing key replayed, a 149 ms watchdog, a plan under a later closing, a boundary held below 3 keys, no yield before a step (only the pinning test above), the events ending with the script or while an operation waits, a later closing opened early, the user's switch keeping the count, keys rendered under the first installed layout, undo pending kept, the verifier's and the switch's timeouts ignored, Backspace leaving the caret. The two test projects passed 12 more runs each in Debug and in Release.
- **Known limitations** (documented in the code): foreign input, focus changes and Caps Lock are not scriptable; the injector's refusals of 013 are one switch (`RefusesPlans`), and `Partial` is not simulated; the closing key's key-up is not dropped (it types nothing); the user's switch takes effect at once, even during a hold (lifted by 057: it is held in its place); the fakes are not thread-safe (one thread uses them: the engine's, through the script).
- **CI:** [run 46706955455](https://github.com/AlexLikholay/lang-switcher/actions/runs/46706955455) (push) on `09a81a4`: both jobs green (Linux 85 s, Windows 112 s); on `ubuntu-latest` 904 tests in 8 projects, on `windows-latest` 1319 in 11 (Platform.Windows.Tests 356 and E2E.Tests 13 with their `RequiresDesktop` tests), none skipped; Platform.Fake.Tests 677 and Core.Tests 181 on both runners.
- **Open for later tickets** (also noted in those tickets): 021 (scripting the reset triggers; foreign input and focus changes need a step), 026 (verification, switch timeout, watchdog before injection and refusals on the fakes; `Partial` if needed), 027 (undo pending, the 3 s window by `Wait`), 028 (Right Ctrl alone, plans without a held gate), 029 (selection on the surface), 031 (`FakeFocusContextProvider.Publish`), 050 (corpora typed by script, one per document or sentence).
