# 026 — Correction flow [cloud]

| Field | Value |
|---|---|
| Milestone | M2 — Core on the fake platform + golden pairs |
| Environment | `cloud` |
| Size | M |
| Status | Done |
| Blocked by | 020, 024, 025 |
| Blocks | 027, 028, 030, 031, 032, 090 |

## Goal
The engine side of ARCHITECTURE §5.5: verify → inject → switch → replay, with journal, arming and fail-open behaviour.

## Scope
**In**
- On `Convert`: `ITextVerifier` (30 ms budget) → `Mismatch` aborts (`NoAction(VerifyMismatch)`); `Unavailable` continues only if the `unverified` set was used.
- `ReplacementPlan` → `ITextInjector`; then `ILayoutService.SwitchToAsync` (≤ 50 ms); then `OpenGate` with the epoch; replay under the new layout.
- Gate epoch check: watchdog fired before injection → `NoAction(GateTimeout)`.
- `NoAction` path opens the gate immediately.
- Correction journal: last 20 entries, in memory only.
- Context history update; arming publication (`SetArming`) when state or token length changes.
- Fail-open: any exception → open the gate, `NoAction(InternalError)`, engine keeps running.
- Content-free reason counters via `IDiagnosticsSink`.

- **From 012:** a `BoundaryHeld` (or `UndoRequested`) can arrive while an earlier closing is still held: the gate keeps it and the keys after it behind the earlier closing, opens closings in order, and a release for a later closing waits for the earlier ones (decision of 2026-11-29). `ReplayClosingKey: false` drops the closing key's key-up too. Keys typed during a hold are reported at once, with modifiers from the gate's modelled key state. Undo pending applies to the next non-modifier key-down only, so a publication must follow every correction that opens an undo window.
- **From 013:** `ApplyAsync` sends a plan only under the first closing the gate holds: inject for a later closing after opening the earlier ones (otherwise `NotInserted`). `NotInserted` also means the platform refused the plan as unsafe (decisions of 2026-11-29): foreign input passed during the hold (until the gate holds nothing), the foreground window changed since the closing key, or Ctrl, Alt or Win was down; the closing key is then still the gate's, so open with `ReplayClosingKey: true`. `Partial` leaves the text unknown. Once any event of a plan reached the target, the gate never replays its closing key (whatever `ReplayClosingKey` says, the watchdog included), so the boundary is never typed twice; `GateTimeout` means the watchdog replayed everything already. The fake injector (020) should follow the same rules.
- **From 014:** the engine already injects under the closing's epoch, switches (50 ms) on `Applied` and opens the gate without the closing key, for the target if the switch was confirmed; no action and every other result open it with the closing key (`GateTimeout`: the opening does nothing; `Partial`: the gate does not replay the key). Inputs are handled one at a time, a correction's awaits included, so a later closing is decided after the earlier one's opening. This ticket adds verification, the reasons and their counters (`GateTimeout`, `VerifyMismatch`, `InternalError`), what `Partial` means, the journal, context history, arming and per-input fail-open: today a fault ends `Engine.Run`.
- **From 015:** the engine has a second constructor with an `IDiagnosticsSink` and a `TimeProvider` and records `EngineMetric.Decision`, `Injection` and `LayoutSwitch`; the reason counters go to the same sink (the four-argument constructor reports nothing). The tracer host arms the gate itself (its allowlist) and disarms it for good when `Run` ends; arming publication here takes that over. ADR-0031: `ILayoutService.Current` is the layout of the thread with the keyboard focus, which need not be the foreground window's (Notepad on Windows 11); a wrong current layout renders the token in the wrong layout, which verification should catch (RISKS R27).
- **From 020:** `FakePlatform` gives every port on one fake clock and one text surface; `EngineOnTheFakePlatformTests` (Core.Tests) runs the slice on it. Arm the gate with `Keyboard.SetArming` until the engine publishes arming. The engine is faster than the user except where it awaits fake time, so: verification reads the surface (`Ok`, `Mismatch` after the surface's `AutoCorrect`; `Unavailable` with `CanReadText = false` or a `Delay` beyond the 30 ms timeout); the switch timeout comes from `Layouts.SwitchLatency` or `RefusesSwitches` with the script's `Wait`; the watchdog fires before injection when a test moves `Time` 150 ms inside the decision (e.g. `TestLexicons.WhileLookingUp`), the source then reports `GateForceOpened` and a plan under that epoch gives `GateTimeout`; `Injector.RefusesPlans` gives `NotInserted`. `Partial` is not simulated: add it here if the tests need it.
- **From 021:** the engine takes an `IFocusContextProvider` (the constructors' third argument) and follows it while it runs: its current snapshot first, then each one it publishes, as a `FocusInput` engine input in the channel's order, from whichever thread the provider reports on. The buffer keeps nothing while the focus is not classified or is a password field, so arming publication can follow the same snapshots. At a held boundary the buffer ends the token first and the policy decides on `TokenBuffer.Previous`. Tests: `FakePlatform.Focus.Publish(snapshot)` before the run, `KeystrokeScript.Focus(snapshot)` and `KeystrokeScript.ForeignInput()` during it (foreign input is content-free: the surface gets nothing, and `FakeTextInjector` does not refuse a plan after it, so add 013's refusal here if the tests need it); the engine tests use `TestSupport/FocusSnapshots` and `StubFocusContextProvider`.
- **From 022:** `Decision.NoAction` carries a `NoActionReason` (`Filtered`; 023 names the rest) and the token filter gives each blocked candidate a `TokenFilterReason`, both content-free enums: count them through the same sink.
- **From 023:** `NoActionReason` names every no action of the policy, in step order (`UnknownLayout`, `Incomplete`, `DeadKey`, `NoPack`, `NotRendered`, `ShortWord`, `Filtered`, `Veto`, `NoCandidate`, `Exception`, `NotEligible`, `Ambiguous`; `Unspecified` is gone): count them as they are.
- **From 024:** `NoActionReason` gains `VerificationRequired` and `InsufficientEvidence` (step 7), before `Ambiguous`: count them too. `Decision.Convert` does not say which threshold set decided; the policy knows it (`AppProfile.ThresholdSetFor`), so continuing on `Unavailable` only for the unverified set needs it on the decision. The engine decides with the focus snapshot it followed last (the one the token was typed in: a change of focus ends the token) and `AppProfile.Default`.
- **From 025:** the engine updates the context history already (ARCHITECTURE §5.5, ADR-0026): after a plan the platform `Applied`, the decision's `Decision.Convert.TargetLanguage` where it names one (null when the tie-break did not tell between the text's languages), before the layout switch; a token vetoed as a word of the current language records that language; nothing else. Keep recording only once a correction is applied when verification comes in: a `VerifyMismatch` or `GateTimeout` records nothing. The journal can take the target language from the decision. The tie-break ends in the reasons there were (`Ambiguous`, `InsufficientEvidence` for the text it picks): count them as they are.

**Out:** undo (027), manual conversion (028), states/profiles (031).

## References
ARCHITECTURE §4.1, §5, §5.5; ADR-0004, ADR-0008, ADR-0009, ADR-0016, ADR-0021; CONTEXT: correction, replacement plan, verification.

## Projects and interfaces
`Core` (correction orchestrator, journal), `Core.Tests` on `Platform.Fake`.

## Acceptance criteria
- [x] Golden E2E on the fake platform: `ghbdtn␣` → surface `привет␣`, layout ru; `rfr` typed during the hold is rendered under ru (`как`). `CorrectionFlowTests.GhbdtnAndSpace_BecomesPrivetAndSpace_AndRfrTypedDuringTheHold_IsRenderedUnderRussian` (the surface reads `привет как `, the journal holds the correction, no manual arming).
- [x] Verifier `Mismatch` (surface autocorrected) → surface unchanged, `VerifyMismatch`. `CorrectionFlowTests.WhenTheApplicationCorrectedTheTextItself_VerificationMismatches_AndTheTextIsLeftAsItIs`, `AMismatchedCorrection_RecordsNoLanguageInTheContextHistory`, `AMismatch_AbortsAConversionOnTheUnverifiedSet_Too`, `WhenTheWatchdogOpenedTheGateBeforeVerification_VerificationMismatches`.
- [x] Verifier `Unavailable`: decision on the `verified` set → abort; on the `unverified` set → proceeds. `CorrectionFlowTests.WhereVerificationCannotTell_AConversionOnTheVerifiedSet_IsAborted` (no text access; an answer after 31 ms), `WhereVerificationCannotTell_AConversionOnTheUnverifiedSet_GoesOn`, `WhereTheFocusCannotReadItsText_TheVerifierIsNotAsked_AndTheUnverifiedSetsConversionGoesOn`; `DecisionPolicyTests.AConversionNeedsVerification_WhereAVerifiedSetDecided`; `EngineTests.TheVerifier_IsAskedForTheAsTypedText_Within30Ms`.
- [x] Switch timeout → text corrected, held keys replayed after the timeout, diagnostic counted. `CorrectionFlowTests.WhenTheSwitchIsNotConfirmed_TheTextStaysCorrected_AndTheHeldKeysAreReplayedAfterTheTimeout` (`CorrectionOutcome.SwitchUnconfirmed`).
- [x] Watchdog before injection → `GateTimeout`, surface shows only the user's own keys. `CorrectionFlowTests.WhenTheWatchdogOpenedTheGateBeforeTheInjection_NothingIsInjected_GateTimeout`.
- [x] Fault injection in scoring → gate opened, typing preserved, engine processes the next token. `CorrectionFlowTests.AFaultWhileScoring_OpensTheGate_KeepsTheTyping_AndTheEngineGoesOn` (`InternalError` counted, the token after the fault is incomplete); `EngineTests.AFaultOfTheInjector_…`, `AFaultOfTheLayoutSwitch_…`, `AFaultOfTheKeyboardSource_StillEndsTheRun_AndTheGateIsDisarmed`; E2E `TracerHostTests.WhenADecisionFaults_TheEngineOpensTheGate_AndGoesOn_AndNoKeyStaysDown` (Windows, CI).
- [x] Journal keeps exactly the last 20 corrections; no persistence API exists. `CorrectionFlowTests.TheJournal_KeepsExactlyTheLast20Corrections`; `CorrectionJournalTests` (6, among them `TheJournal_HasNoPersistenceApi`: no members beyond `Record`/`Entries`/`Capacity`, no serialization attributes, no `System.IO` types; `AnEntry_ShowsNoTextWhenItIsPrinted`).

## Test plan
Replayed keystroke streams through the fake platform with scripted verifier/switch/watchdog outcomes; golden pairs above.

## Definition of Done (CLAUDE.md)
- [x] Acceptance criteria restated, tests listed, task list created
- [x] Tests written first and observed failing for the right reason (against stubs that compiled: no verification, no journal entries, no arming, faults ending `Run`)
- [x] Smallest change that makes them pass
- [x] `dotnet build -warnaserror` and `dotnet test` fully green (no skipped tests): 1370 tests on Linux in 8 projects, 1802 on Windows in 11 (CI)
- [x] EvalHarness gates: n/a (EvalHarness arrives in 050)
- [x] Self-review against this ticket, ARCHITECTURE and CLAUDE.md; no dead code or untracked TODOs
- [x] Docs updated (ARCHITECTURE §4.1, §5.1, §5.5; CONTEXT: gate arming, correction journal, content-free diagnostics, verification; tickets 027, 028, 030, 031, 032, 050, 071, 090, 092; ROADMAP board); commit message references `#026`
- [x] Report: what was done, test counts, deferred items, open questions

## Implementation notes (2026-12-04)
- **Decisions (user, 2026-12-04)**, asked before the tests were written:
  - *Arming* only for a classified focus whose password status is `NotPassword`; `Unknown` is not armed (ADR-0024's safer reading; 031's profiles may allow it).
  - *No verifier call* where the focus snapshot cannot read its text (`CanReadText = false`): the result is `Unavailable` at once.
  - *A watchdog that fired during verification* is treated as a fault of the correction: nothing is written (the boundary was replayed, so verification mismatches; on an unreadable focus the injection gives `GateTimeout`).
  - *Fail-open also resets the token buffer*: the token after a fault is incomplete, so no decision is made on text whose start the engine may have lost.
- **Read from the docs, not decided anew:** `Unavailable` on a verified set aborts with a reason of its own (`VerifyUnavailable`), as the ticket names only `VerifyMismatch`; `Decision.Convert` carries the `ThresholdSetId` that decided (024's note); only an applied correction records history and journal (025's note); `NotInserted` and `Partial` are outcomes, counted as `CorrectionOutcome`, not no-action reasons.
- **Design** (Core internal unless said):
  - `NoActionReason` gains `VerifyMismatch`, `VerifyUnavailable`, `GateTimeout`, `InternalError`; `EngineMetric.Verification`; `CorrectionOutcome` (`Applied`, `NotInserted`, `Partial`, `SwitchUnconfirmed`).
  - `Decision.Convert(TargetLanguage, Plan, ThresholdSet)` with `NeedsVerification`; `DecisionPolicy` takes an `IDiagnosticsSink` and counts the token filter's `TokenFilterReason` of each blocked candidate.
  - `CorrectionJournal` (capacity 20, oldest first, a copy on read, memory only) of `CorrectionJournalEntry` records whose `ToString` shows lengths only.
  - `Engine` takes an `ITextVerifier` (both constructors; null refused): `ConvertAsync` verifies (30 ms), injects, switches, records history and journal, opens the gate; `PublishArming` from each followed focus snapshot, on change; disarms when `Run` ends; per-input fail-open (`FailOpen`). `TokenBuffer.ForgetPrevious` (after `Partial`) and `ResetAfterFault`.
  - Tracer host: `TracerVerifier` (always `Unavailable`) and `TracerKeyboard` (records the engine's arming for `IsArmed`); the host no longer arms the gate itself.
- **Tests:** Core.Tests 644 (`CorrectionFlowTests` 16, `CorrectionJournalTests` 6, `EngineTests` more for faults, arming and the verifier, `TokenBufferTests` 2, policy tests now assert the threshold set); App.Tests `TracerKeyboardTests`, `TracerVerifierTests`; the E2E fault case now expects the engine to go on (fail-open per input), the old "a fault ends the engine" case was replaced, as the ticket asks.
- **Checked:** 15 mutations, each failing the tests meant for it, then reverted (no verification, no Mismatch check, Unavailable proceeding on a verified set, StrictVerified not verified, no journal entry, no history, arming of `Unknown`, no disarm, fault ending `Run`, no buffer reset, no counters, …), except `ForgetPrevious` on `Partial`: unobservable in the engine until 027/028 read the previous token; covered by `TokenBufferTests`.
- **Known limitations** (each owned by the ticket named): the journal has no keys and no undo entries (027, 092); no platform verifier yet, so on Windows every conversion goes through `Unavailable` (071, 090); `Partial` is not simulated by the fake injector beyond the stubs.
- **CI:** [run 47312191388](https://github.com/AlexLikholay/lang-switcher/actions/runs/47312191388) (push) on `671f15f`: both jobs green (Linux 74 s, Windows 172 s); on `ubuntu-latest` 1370 tests in 8 projects, on `windows-latest` 1802 in 11, none failed or skipped.
- **Open for later tickets** (also noted in those tickets): 027, 028, 030, 031, 032, 050, 071, 090, 092.
