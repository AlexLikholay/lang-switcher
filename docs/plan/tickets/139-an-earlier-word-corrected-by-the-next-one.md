# 139 — An earlier word corrected once the next one tells the language [cloud]

| Field | Value |
|---|---|
| Milestone | M7 — App, UI, onboarding |
| Environment | `cloud` |
| Size | M |
| Status | Done |
| Blocked by | 138 |
| Blocks | 104 |

## Goal
`Ті хорошо␣` typed on the Ukrainian layout becomes `Ты хорошо␣`: the word after it tells the language. Wish of the user, 2026-12-30, on what 137 left. It blocks the release (104) by the user's decision: v1 offers all three languages at once.

## Found (2026-12-30, after 137)
- Of the words that stay (the table of 138), a sign of the language stands only after 1,611 of 5,664 ru on uk and 1,880 of 4,042 uk on ru: `ты` 713, `мері` 519, `і` 159, `є` 173.
- **What goes back today:** two letters go with the *converted* word after them (ADR-0078, `ті забіл` → `ты забыл`), and up to four short words with any conversion (ADR-0057). A word typed right (`хорошо`) converts nothing, so nothing goes with it,
  and a longer word (`біла вібрала`) never goes with another.
- An upper bound: it asks only that the sign is there, within three words, not that the word leads its twin by enough.

## From 138 (2026-12-30)
- The word that takes the ones before it along (scope 1) is a *telling word* (ADR-0079, `DecisionPolicy.LanguageToldBy`): names, words in ALL CAPS and languages without an installed layout are out already.
- A word *after* a telling word gives way now. Left: 3,564 words ru on uk and 3,537 uk on ru (both splits), so measure "Found" again before the prototypes: `eval run --same-script` counts them.

## Scope
**In:** measure on prototypes, then an ADR accepted by the user before the code (amends ADR-0006, ADR-0057, ADR-0078):
1. A word typed right that only the other language has (138) as the word that takes the ones before it along, though it converts nothing itself.
2. A longer twin word going with a converted word after it.
3. How far back: the word right before, or a run as ADR-0057's.
4. What the user sees and can undo: text already read changes, and the layout switches after a word that was right. One undo restores all of it.

**Out:** words of another script; typos.

## References
ADR-0006, 0045, 0050, 0055, 0057, 0058, 0070, 0072, 0078; ARCHITECTURE §5.4 step 9, §5.5; tickets 030, 113, 116, 137, 138.

## Projects and interfaces
`Core` (`DecisionPolicy`, `Engine`, `TokenBuffer`, the journal), `EvalHarness`, `data/eval/regression/`.

## Acceptance criteria
- [x] The measurement per variant, both splits, with 138 in place: what is won beyond it, false positives, wrong conversions, quotations.
- [x] As the ADR decides: `Ті хорошо␣`; `ті люди␣` and Ukrainian text stay; one undo restores the text and the layout (regression cases on the real packs).
- [x] The gates pass; no threshold target is loosened. If 138 leaves too little to win, the notes say so with numbers, and nothing is built.

## Test plan
Core tests, undo and verification included; regression cases; both splits of EvalHarness.

## Definition of Done (CLAUDE.md)
- [x] Acceptance criteria restated, tests listed, task list created
- [x] Tests written first and observed failing for the right reason
- [x] Smallest change that makes them pass
- [x] `dotnet build -warnaserror` and `dotnet test` fully green
- [x] EvalHarness gates
- [x] Self-review against this ticket, ARCHITECTURE and CLAUDE.md; no dead code or untracked TODOs
- [x] Docs updated; commit message references `#139`
- [x] Report: what was done, test counts, deferred items, open questions

## Implementation notes (2026-12-31)
- **ADR-0080, variant A, accepted by the user before the code.**
- **What changed:** `DecisionPolicy.DecideTellingWord` gives a telling word that stays the words before it, as before a conversion to its language; `TakesWord` (was `TakesShortWord`) takes longer twins by `normal.verified`, and `WithPair` goes past words
  that are right as they are (`RightTextOf`). `Decision.Convert.LabelsReplaced` and `CorrectionJournalEntry.LabelsReplaced`: the labels of the words taken give way to one, and an undo, from the journal's window too, puts them back. The recording and the replay of
  the calibration do the same. `RetroactivePair.ShortWords` is `Words` now. No threshold, weight or pack.
- **Found on the way:** the first code went past shared words only, the prototype past any word of the language told that both layouts type alike (`он`, names): 114 more words left. The code follows the prototype, whose numbers were accepted; ADR-0080 decision 4 says so.
- **Two longer twins in a row keep each other** (`Милій мамі вообще`, `біла біла она`): each labelled the message Ukrainian. As in the prototype.
- **Changed expectations (ADR-0080):** `TellingWordTests`: `біла она` stayed "until 139", and is `была она` now (`EarlierWordTests`). `CalibrationTests`: `была она была` is right whole; the case of a first `біла` that stays has two of them.
  `DominantTwinTests.AShortTwinThatStays_…`: `мі там біло` gives `мы там было`, so `мі` is more common there.

### Measured, before → after (acceptance criterion 1: the table of variants is in the ADR)
| | Gate split | Calibration split |
|---|---|---|
| Left on screen, ru on uk | 1,780 → 1,029 | 1,784 → 1,117 |
| Left on screen, uk on ru | 1,754 → 1,409 | 1,783 → 1,470 |
| Raw recall uk→ru / ru→uk, `pair` | 83.96 → 86.62 % / 88.92 → 92.07 % | 83.88 → 86.11 % / 88.60 → 91.86 % |
| False positives en, ru, uk | 12, 9, 13, unchanged | 17, 9, 9, unchanged |

- Wrong conversions are unchanged. `eval gate` passes with `pair` and `normal.verified`; the authored sets have no false positive. **Regression set** 470 → 495 cases (`earlier-word.tsv`, 25 new), 0 failures. **Golden suite on the real packs:** 20 differences
  of 285, as before. The replay decides every token of the calibration split as the engine.
- **Tests:** 5009 on Linux in 8 projects (4932 before), none skipped. 26 cases failed before the engine changed.
- **Checked by mutation:** 38 places. The first round showed two conditions that changed nothing, now gone, and gaps that got tests. Four are left: the Margin of a longer twin (no other text of the target language with three layouts), which of two equal labels goes,
  a guard of the replay against a history shorter than the recorded one, and the distance of a pair word in the recording (a word passed is always its own text with these layouts).
- **Stability self-check** (`docs/TEST-STABILITY.md` §1): keystrokes on fake time, memory and files; no thread, timer or wall clock of their own: no check applies. **Repeated runs** (§2), the two projects beside each other: Core.Tests `EarlierWordTests`,
  `ContextHistoriesTests`, `DominantTwinTests`, `TellingWordTests`, `ListedShortWordTests`; EvalHarness.Tests `CalibrationTests`: 10 of 10 each.
- **Not checked:** no manual round in a real application on Windows.
- **CI:** [run 52929726083](https://github.com/AlexLikholay/lang-switcher/actions/runs/52929726083) (push) on `cb51f81`: all 9 jobs green (both test jobs, packs, the five quality gates, perf gate); 6299 tests in 11 projects on `windows-latest`,
  5009 in 8 on `ubuntu-latest`, none failed or skipped.

### Left
- Most left: ru on uk `ты` about 100, uk on ru `Мері` about 950 (by design, ticket 137). `біла вібрала` stays: `вібрала` does not convert after `біла` has labelled the message Ukrainian.
