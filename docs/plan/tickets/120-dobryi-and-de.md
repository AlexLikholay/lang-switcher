# 120 — Russian `добрый` against Ukrainian `добрій`, and Ukrainian `де` [cloud]

| Field | Value |
|---|---|
| Milestone | M7 — App, UI, onboarding |
| Environment | `cloud` |
| Size | M |
| Status | Todo |
| Blocked by | 114 |
| Blocks | – |

## Goal
`добрый день` comes out in Russian at the start of a message whatever the layout, and `ти де?`, `де ти?` convert from US. Wishes of the user (manual
round of 114, 2026-12-24).

## Found (replayed on the real packs, pair on)
- **From US, `lj,hsq ltym␣`** is `добрый день` at session start, after English and after Russian labels, but `добрій день` after a single Ukrainian
  one: the context prior is a share, so one label weighs as much as eight (weight 6).
- **From the Ukrainian layout** the same keys type `добрій`, a word of the uk lexicon (a case form of `добра`), so the veto keeps it.
- Corpora, both splits: `добрій` has **no** token in 495,801 uk words; `добрый` has 37 in ru, 11 of them first in a document, 17 before `день`.
- **`nb lt&`** (`ти де?`) and `lt nb&` (`де ти?`): only short words, none listed (ADR-0006, ADR-0049). `де` has 667 uk tokens, 211 first in a document;
  `де ти` 57, `де ви` 23, `ти де` 2. Its keys `lt` have 3 clean en tokens, all `Lt.`; it is no word of the en lexicon.

- **From 121 (ADR-0062, 2026-12-24):** the history now ends with the message, so `lj,hsq ltym␣` as a message of its own is `добрый день` whatever came
  before. What is left of *A* is a Ukrainian word earlier in the same message, and the Ukrainian layout. `eval run --messages` measures both.

- **Measured (2026-12-24, prototypes on both splits):** ADR-0063, proposed, waits for the user. `добрій` is not without a frequency (class 9), so a rule on forms without one
  does not reach it.

## Scope
**In**
- *A:* measure on the calibration split, each alone: a prior that grows with the number of labels; a form without corpus tokens giving way at a sentence
  start to a frequent word of the same script (also from the uk layout, past the veto). List which other pairs each one changes.
- *B:* `де` from en as a listed short word (with the pair it takes `ти` along, ADR-0059) against a sentence-start word (`де ти?` only). Clean tokens of
  `lt`, `Lt.`, code and logs decide.
- A new ADR (amends ADR-0026, 0038, 0049 or 0056), accepted by the user before code.

**Out:** `где` after a Ukrainian history: the unseen twin keeps it on purpose (ADR-0038).

## References
ADR-0006, 0026, 0036, 0038, 0049, 0056, 0059; ARCHITECTURE §5.4 steps 2, 4, 6, 8, 9; `docs/eval/SHORT-WORDS.md`; tickets 039, 059, 112, 114.

## Projects and interfaces
`Core` (`DecisionPolicy`, `ScoredToken`), `data/sources`, `EvalHarness`, `data/thresholds` if the prior changes, `data/eval/regression`.

## Acceptance criteria
- [ ] The ADR with the measurement: recall, false positives and wrong conversions per direction, the chat phrases before and after.
- [ ] `lj,hsq ltym␣` after one Ukrainian word, `добрій день␣` on the Ukrainian layout, `nb lt&␣` and `lt nb&␣` as the ADR decides (regression cases).
- [ ] Ukrainian text stays: `lj,hbq ltym␣`, and Ukrainian after a long Ukrainian history.
- [ ] The gates pass; no threshold target is loosened.

## Test plan
Core tests and golden cases; regression cases on the real packs; EvalHarness gate split.

## Definition of Done (CLAUDE.md)
- [ ] Acceptance criteria restated, tests listed, task list created
- [ ] Tests written first and observed failing for the right reason
- [ ] Smallest change that makes them pass
- [ ] `dotnet build -warnaserror` and `dotnet test` fully green
- [ ] EvalHarness gates
- [ ] Self-review against this ticket, ARCHITECTURE and CLAUDE.md; no dead code or untracked TODOs
- [ ] Docs updated; commit message references `#120`
- [ ] Report: what was done, test counts, deferred items, open questions
