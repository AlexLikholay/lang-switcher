# 127 — A word gives way to its twin in a message of the other language [cloud]

| Field | Value |
|---|---|
| Milestone | M7 — App, UI, onboarding |
| Environment | `cloud` |
| Size | M |
| Status | Done |
| Blocked by | 120, 123 |
| Blocks | – |

## Goal
In a message that is clearly Russian, `букві␣` typed on the Ukrainian layout becomes `буквы␣`, and the same from Russian to Ukrainian. Wish of the user, 2026-12-25.

## Found (2026-12-25, the packs of 118)
- `букві` is a word of the uk lexicon (class 9; `у цій букві`), so the veto keeps it. It stays after four and after six Russian words of the same message too: ADR-0066 is about texts of another script only.
- `буквы` is in class 15 of the ru lexicon. From US `,erds␣` gives `буквы␣`, first in a message and after Russian.
- Correctable tokens (ADR-0023) leave vetoed words out. On the gate split the veto keeps 5,845 of 33,565 broken words uk→ru and 4,162 of 77,244 ru→uk; how many of them this rule could win back is not measured.
- **The danger is known:** in 120 "any twin 7.9 ahead wins at a sentence start" changed correct Ukrainian (`Милій мамі` → `Милый мамы`, `Красивій`, `біло`). That rule did not ask for the language of the message.

## Scope
**In**
- Measure: a word of the current language gives way to the text of the same keys in the other language of its script where the history is strongly that language (ADR-0038: at least 4 labels, three quarters of them) and the
  text leads by enough. Several leads; words of both languages stay as they are (ADR-0038).
- Messages of two languages in one field (`eval run --messages`), and quotations of one language in the other, written for the test.
- A new ADR (amends ADR-0005, ADR-0026, ADR-0066), accepted by the user before code, or the notes say with numbers why not.

**Out:** the first words of a message, where nothing tells its language; words that are none in the current language (they convert today); typos.

## References
ADR-0005, 0026, 0036, 0038, 0062, 0063, 0066; ARCHITECTURE §5.4 steps 4, 8, §6; tickets 055, 059, 120, 121, 123.

## Projects and interfaces
`Core` (`DecisionPolicy`, `ScoredToken`), `EvalHarness` (replay, misses), `data/eval/regression`.

## Acceptance criteria
- [x] The measurement per direction: words won back, false positives, wrong conversions, on both splits and in messages of two languages.
- [x] As the ADR decides: `букві` after Russian words converts; first in a message, in Ukrainian text and `Милій мамі` stay (regression cases on the real packs).
- [x] The gates pass; no threshold target is loosened.

## Test plan
Core tests; regression cases on the real packs; the gate split with both sets; `--messages`; the authored sets.

## Definition of Done (CLAUDE.md)
- [x] Acceptance criteria restated, tests listed, task list created
- [x] Tests written first and observed failing for the right reason
- [x] Smallest change that makes them pass
- [x] `dotnet build -warnaserror` and `dotnet test` fully green
- [x] EvalHarness gates
- [x] Self-review against this ticket, ARCHITECTURE and CLAUDE.md; no dead code or untracked TODOs
- [x] Docs updated; commit message references `#127`
- [x] Report: what was done, test counts, deferred items, open questions

## Implementation notes (2026-12-25)
- **ADR-0070, variant A, accepted by the user before the engine changed:** the word gives way where the history is strongly the other language, its newest label is one of it, and the twin has `normal.verified`'s act (10.75).
  Variant B (the user's own switch in the message keeps the word) saves every quotation and gives up every slip.
- **What the gate cannot see:** clean text of one language never has a strong history of the other. The ADR's quotations and slips (72,000 quoted words, 12,000 slips, both splits) were made in a prototype for that: 594 more
  slipped words right, 7 more quoted words changed. The prototype is not in the repository.
- **What changed:** `DecisionPolicy.DecideTwin`; `ScoredToken` picks the twin by the history (`ThresholdSetId.TwinWord`), so the replay and the calibration decide as the engine does. No threshold, weight or pack.
- **Found by a test:** `UndoExceptionsFor` took a vetoed word for one that never converts to a text of its script unless listed, so an undo recorded no exception and the word converted again. It records it now.
- **Beyond the prototype:** `добрій` right after the user's switch gives way too, where only reading tells that it starts no sentence.
- **Known cost:** `Милій мамі`, `біло`, `біла кішка` first in a quotation after Russian words change (ADR-0070).

### Measured on the gate split, before → after
- **`pair`:** uk→ru 23,973 → 24,850 words right (raw recall 71.42 → 74.04 %), ru→uk 66,808 → 67,391 (86.49 → 87.24 %), as in the prototype; the other directions unchanged. False positives en 5, ru 5, uk 9 and wrong conversions
  (3, 0, 16, 0, 17, 2) unchanged. **`normal.verified`:** uk→ru 23,973 → 24,849, ru→uk 65,564 → 66,139; false positives and wrong conversions unchanged.
- `eval gate` passed with both sets; the authored sets have no false positive. The messages of two languages (`--messages`) and the chat phrases do not change.
- `eval calibrate-short`: the replay decides every token of the calibration split as the engine, `short.verified` as committed (17.5 / 30).
- **Regression set** 349 → 367 cases (`twin-word.tsv`, 18 new), 0 failures; 7 of the new ones fail on the engine before. **Golden suite on the real packs:** 35 differences of 263, as before.
- **Tests:** 4411 on Linux in 8 projects (4376 before), none skipped. 16 of the new ones failed before the engine changed.
- **`CharModelBenchmarkTests` failed locally** in both full runs at the end (p99 21 to 27 µs of 20): untouched `master`, run in turn with the branch at the same time, failed alike (25.5 and 24.2 µs against 23.7 and 21.5). It passed in the baseline.
- **Checked by mutation:** 17. Seven survived at first: two showed conditions that changed nothing (removed), five got tests.
- **Stability self-check** (`docs/TEST-STABILITY.md` §1): keystrokes on fake time, memory and files; no thread, timer or wall clock of their own: no check applies. **Repeated runs** (§2), beside each other: Core.Tests `TwinWordTests`,
  EvalHarness.Tests `CalibrationTests`: 10 of 10 each.
- **CI:** [run 51807097333](https://github.com/AlexLikholay/lang-switcher/actions/runs/51807097333) (push) on `b6b3578`: all 9 jobs green (both test jobs, packs, the five quality gates, perf gate); 5503 tests in 11
  projects on `windows-latest`, 4411 in 8 on `ubuntu-latest`, none failed or skipped.
