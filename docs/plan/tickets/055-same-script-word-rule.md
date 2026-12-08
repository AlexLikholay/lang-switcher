# 055 — A word of a same-script language stays as typed [cloud]

| Field | Value |
|---|---|
| Milestone | M4 — EvalHarness, calibration, CI gates |
| Environment | `cloud` |
| Size | M |
| Status | Todo |
| Blocked by | 052 |
| Blocks | 054, 081 |

## Goal
Stop the wrong-language conversions of text that is already right on screen: a Russian word typed on a Ukrainian layout (or the reverse) whose letters both layouts type alike is converted to Latin text today (`еще` → `tot`, `башт` → `,fin`). Propose the rule as an ADR first, since it changes the veto of ADR-0005.

## Scope
**In**
- An ADR (`docs/adr/NNNN-*.md`): where the as-typed core is not a word of the current language but is a word (lexicon or user lexicon) of another enabled language whose script is the current layout's, nothing converts (a reason of its own, or `Veto`; the ADR decides). The governing principle favours it: the text the user sees is a word.
- The rule in `DecisionPolicy` (ARCHITECTURE §5.4 step 4), tests first: unit cases, golden cases (`tests/golden/golden-pairs.tsv`), replayed streams.
- Its effect on the context history (does it label the history, as a veto does?) decided in the ADR.
- Re-run `eval calibrate` and the gate split for every set; report the change in wrong-language rate and recall; commit the new thresholds if they change.
- **From 052:** on the calibration split at the calibrated thresholds, wrong-language conversions uk→ru 20 and ru→uk 23 (caps 28 and 24), most of them this case (`еще`, `башт`, `еге`, `берут`, `пгт`, `філії` → Latin); wrong-language is the constraint that keeps `act` and `margin` high (FP is far under its caps), so removing it should let the search lower them and raise recall (uk→ru 67.7 %, ru→uk 75.4 % on the gate split). Diagnose with `eval calibrate` (report in `calibration.md`) and `eval run --set …`.

- **From ADR-0035 (2026-12-08):** typo correction (081) never edits a word of *any* enabled language. Keep the test
  of "word of another enabled language" reusable for it (one predicate in `DecisionPolicy`).

**Out:** frequency data (056).

## References
ARCHITECTURE §1.1, §5.4 steps 4–5; ADR-0005, ADR-0023, ADR-0026; RISKS R10.

## Projects and interfaces
`src/LangSwitcher.Core` (`DecisionPolicy`, `NoActionReason`), `docs/adr`, `tests/LangSwitcher.Core.Tests`, `tests/golden`, `data/thresholds/thresholds.json`.

## Acceptance criteria
- [ ] ADR accepted by the user before the code changes.
- [ ] The rule covered by unit and golden cases, both directions (ru on uk, uk on ru).
- [ ] Calibration re-run; gate-split metrics per set and direction reported against ADR-0023's targets.

## Test plan
Unit tests of the policy; golden cases; EvalHarness calibration and gate runs.

## Definition of Done (CLAUDE.md)
- [ ] Acceptance criteria restated, tests listed, task list created
- [ ] Tests written first and observed failing for the right reason
- [ ] Smallest change that makes them pass
- [ ] `dotnet build -warnaserror` and `dotnet test` fully green (no skipped tests)
- [ ] EvalHarness gates: run on the gate split
- [ ] Self-review against this ticket, ARCHITECTURE and CLAUDE.md; no dead code or untracked TODOs
- [ ] Docs updated (ADR, ARCHITECTURE §5.4, CONTEXT, RISKS R10, ticket status, ROADMAP board); commit message references `#055`
- [ ] Report: metrics per set and direction, test counts, deferred items, open questions
