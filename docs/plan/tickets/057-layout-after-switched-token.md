# 057 — Layout state after converting a token typed after the user's switch [cloud]

| Field | Value |
|---|---|
| Milestone | M4 — EvalHarness, calibration, CI gates |
| Environment | `cloud` |
| Size | S |
| Status | Todo |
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
- [ ] A replayed stream reproduces it, failing before the fix.
- [ ] Fixed where it belongs, the cause written in the ticket.

## Test plan
Replayed keystroke streams on the fake platform.

## Definition of Done (CLAUDE.md)
- [ ] Acceptance criteria restated, tests listed, task list created
- [ ] Tests written first and observed failing for the right reason
- [ ] Smallest change that makes them pass
- [ ] `dotnet build -warnaserror` and `dotnet test` fully green (no skipped tests)
- [ ] Self-review against this ticket, ARCHITECTURE and CLAUDE.md; no dead code or untracked TODOs
- [ ] Docs updated (ARCHITECTURE where behaviour changes, ticket status, ROADMAP board); commit message references `#057`
- [ ] Report: cause, test counts, deferred items, open questions
