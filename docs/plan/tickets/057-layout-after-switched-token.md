# 057 — Layout state after converting a token typed after the user's switch [cloud]

| Field | Value |
|---|---|
| Milestone | M4 — EvalHarness, calibration, CI gates |
| Environment | `cloud` |
| Size | S |
| Status | Done |
| Blocked by | 052 |
| Blocks | — |

## Goal
Find out why, after the engine converts a token the user typed after switching layout, the tokens that follow are decided as if typed in another layout, and fix it where it belongs (fake platform or engine).

## Scope
**In**
- **From 052:** in clean mixed text (a Russian document with an English word typed after `KeystrokeScript.SwitchLayout(US)`, then a switch back to Russian), once the engine converts that English token (seen with every weight 1 and every threshold `double.Epsilon`), the following Russian tokens are decided in US: their as-typed core renders as Latin (class 0, about −7 nats per symbol), so they are not vetoed and convert. Recording the Russian clean calibration split with those thresholds gave 75 false positives where realistic thresholds gave 3. `eval calibrate` records again with its own thresholds until they repeat, so calibration is not affected.
- Hypothesis: `FakeLayoutService.RefusesSwitches` makes the engine's `SwitchToAsync` wait its whole confirm timeout (50 ms of fake time); `FakeKeyboardSource` applies the script's `LayoutSwitchStep` at once (`SwitchByUser`) while the gate holds the keys around it, though on Windows the user's switch hotkey is keys the gate holds. Reproduce with a replayed keystroke stream, then decide: a modelling gap of the fake platform (ARCHITECTURE §11.3), or an engine bug in following the layout across a correction whose switch is not confirmed (§5.5). Tests first; an ADR if a recorded decision changes.

**Out:** the real hook's handling of the switch hotkey (073).

## References
ARCHITECTURE §4.1, §5.1, §5.5, §11.3; ADR-0009, ADR-0020, ADR-0021.

## Projects and interfaces
`src/LangSwitcher.Platform.Fake`, `src/LangSwitcher.Core/Engine.cs`, their tests.

## Acceptance criteria
- [x] A replayed stream reproduces it, failing before the fix.
  `CorrectionFlowTests.AfterACorrectionWhoseSwitchIsNotConfirmed_TheTokensTypedAfterTheUsersSwitches_AreDecidedInTheLayoutsTheyWereTypedIn`
  failed before the fix with two journal entries (`как` typed in Russian was decided in US, as `rfr`, and converted).
- [x] Fixed where it belongs, the cause written in the ticket: the fake platform (below).

## Test plan
Replayed keystroke streams on the fake platform.

## Definition of Done (CLAUDE.md)
- [x] Acceptance criteria restated, tests listed, task list created
- [x] Tests written first and observed failing for the right reason (the Core test above; the fake's test with the
  switch's `LayoutChanged` reported during the hold, before the held keys)
- [x] Smallest change that makes them pass
- [x] `dotnet build -warnaserror` and `dotnet test` fully green (no skipped tests): 2526 tests on Linux (2524 before)
- [x] EvalHarness: calibration re-run and the gate split of every set (below)
- [x] Self-review against this ticket, ARCHITECTURE and CLAUDE.md; no dead code or untracked TODOs
- [x] Docs updated (ARCHITECTURE §11.1, §11.3, `tools/EvalHarness/README.md`, `docs/eval/CALIBRATION.md`, tickets 020,
  054, 059, 073, RISKS R10, ticket status, ROADMAP board); commit message references `#057`
- [x] Report: cause, test counts, deferred items, open questions

## Implementation notes (2026-12-09)
- **Cause: a modelling gap of the fake platform** (ARCHITECTURE §11.3), not an engine bug. `FakeKeyboardSource` applied
  the script's `LayoutSwitchStep` at once (`SwitchByUser`), even while the gate held keys before it. EvalHarness refuses
  the engine's switches, so after a conversion the engine waits its whole 50 ms confirm timeout; the corpus scripts have
  no pauses, so fake time stands still and the gate holds everything typed after the conversion's boundary, while each of
  the user's later switches changed the layout at once. When the wait ended, the held keys were replayed under the last
  switch's layout, and the engine, which decides a token in `ILayoutService.Current` (§5.4), decided them in it: Russian
  keys in US, their as-typed core Latin. On Windows the user's switch hotkey is keys the gate holds, so the switch happens
  only when the gate replays it, in its place.
- **Fix:** a user's switch while the gate holds keys is held in its place among them (`Held.Switch`) and happens when the
  opening (or the watchdog) replays it; its `LayoutChanged` is reported then, and its reset of the printable-key count
  comes then too. A switch while the gate holds nothing happens at once, as before. No engine change; no recorded
  decision changes (ticket 020 listed "the user's switch takes effect at once, even during a hold" as a known limitation).
- **Tests:** `CorrectionFlowTests.AfterACorrectionWhoseSwitchIsNotConfirmed_…` (the replayed stream of 052's case:
  Russian text, `ghbdtn` after a switch to US converted with the switch refused, `как` after a switch back, `hello`
  after a switch to US: one correction, two vetoes); `FakeKeyboardSourceTests.TheUsersLayoutSwitchDuringAHold_IsHeldInItsPlace_AndHappensWhenTheGateOpens`.
- **Calibration** (`eval calibrate`, same packs and corpora; 7.5 minutes on 4 vCPUs): byte-identical `thresholds.json`;
  the recordings repeat at the second (4 before). `docs/eval/CALIBRATION.md` differs only in that count.
- **Gate split** (`eval run --set …`, every set; thresholds unchanged, so every set measures the same; per 10k words):
  FP uk 0.41 (10) → **0.25 (6)**, so the stricter sets' uk target (≤ 0.33) is now met; FP en 0.14 (4) and ru 0, recall
  and wrong-language of every direction, `Pair.Converted` in clean text (0), the authored sets (no FP), the regression set
  (36, 0 failures) and the golden suite on the real packs (1 of 106 differs, `pair/ds-with-ukrainian-vi`, as before) are
  unchanged. Still open (059): recall uk→ru 75.96 %, ru→uk 86.04 %; wrong-language en→uk 1.29.
- **CI:** [run 48276153043](https://github.com/AlexLikholay/lang-switcher/actions/runs/48276153043) (push) on `d1e6243`:
  both jobs green (Linux 6.9 min, Windows 3.8 min); on `ubuntu-latest` 2526 tests, on `windows-latest` 2961, none failed
  or skipped.
- **Open for later tickets:** 059 (one target fewer), 054 (the numbers above), 073 (on Windows the engine reads `Current`
  when it decides: a token typed after a held switch hotkey must not be decided before the replayed switch has changed
  the focus thread's layout; and the switch's `LayoutChanged`, a buffer reset trigger, comes after the keys typed after
  it were reported).
- **Open questions:** none.
