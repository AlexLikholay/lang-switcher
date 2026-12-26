# 129 — The timing of the keys as a sign of a slip [cloud]

| Field | Value |
|---|---|
| Milestone | M9 — Typo correction |
| Environment | `cloud` |
| Size | M |
| Status | Done |
| Blocked by | 117 |
| Blocks | – |

## Goal
More slips of a fast hand are corrected in the mode `auto` (idea 3 of ticket 117), with no more wrong fixes.

## Found (ticket 117, 2026-12-26)
- `Keystroke.TimestampMs` is there already. Two letters swapped within a few tens of ms, or a neighbouring key hit almost with the right one, is a slip; a slow, even word is not.
- *Upper bound:* were every slip (a swap, a neighbouring or doubled letter) known for sure and given 5 more points of Evidence and Margin, synthetic typo recall would rise from 62 to 80 % (en), 63 to 78 (ru), 65 to 79 (uk).
- No corpus has times, so nothing measured says how well the times tell a slip.

## Proposed design of the measurement (2026-12-26; the user chose to measure first and decide after)
**Data.** KeyRecs (Zenodo 7886743, CC BY 4.0): 99 people on desktop keyboards copying known English texts, with the time of every key, mistakes and Backspaces included.
Used for evaluation only, pinned by SHA-256, never shipped. Left out: Aalto's 136M Keystrokes (research and non-commercial use only, ADR-0018); KDUA-Mobile (Ukrainian, CC BY 4.0, but phones).
No desktop set in Russian or Ukrainian was found, so that the times carry over to them is an assumption: they come from the hand, not the language.

**First look** (throwaway script, no engine; words of 5 letters or more). Slips the typist corrected, against the same measure in words typed right; an interval is relative to the median of its own word:

| Slip | Slips | Mean evidence, log2 | What the times show |
|---|---|---|---|
| Extra neighbouring letter | 136 | 3.4 | 43 % within 20 ms of its neighbour, against 0.04 % of neighbouring pairs typed right |
| Doubled letter | 53 | 1.3 | few, spread both ways |
| Swap | 115 | 0.5 | a little faster; within 20 ms only 3 % |
| Letter left out | 155 | 0.5 | a longer gap |
| Extra distant letter | 116 | 0.5 | a little faster |
| Wrong neighbouring letter | 193 | 0.3 | almost nothing |
| Wrong distant letter | 102 | 0.0 | nothing |

Slips left in the text agree but are few (43 extra neighbouring letters, 18 swaps). So the ticket's idea holds for one kind only: two neighbouring keys pressed almost together.

**Steps**
1. One sign is measured: an extra letter whose key neighbours one beside it, both pressed within T ms. T and the bonus are chosen on half of the people and checked on the other half, with times rounded to the 16 ms steps Windows may give.
2. The typo tokens of both splits get times drawn from KeyRecs for their kind of edit, clean tokens those of words typed right; the decisions are replayed with the bonus (as ticket 117 did). The calibration split chooses, the gate split is read after.
3. **It pays** if synthetic typo recall rises by 1 point or more in every language, with no more clean corrections or wrong fixes than today. Then the ADR, accepted by the user, and the term. Otherwise the numbers are recorded here and no code changes.

**Expected:** about 1 to 2 points of synthetic typo recall (a rough estimate from the shares above), not the 14 to 18 of the upper bound.

## Result of the measurement (2026-12-26; the user then asked for the ADR)
Throwaway code, not committed: every token the typo stage scored on both splits, decided again with a bonus. Without a bonus the replay gives ADR-0074's numbers (gate split 60.9 / 66.4 / 66.9 %, 7 / 8 / 5 clean words).

**The sign.** An extra letter and a neighbouring key within 20 ms: 76 of 179 slips (42 %, 95 % interval 35 to 50), by 41 of 71 people, against 8 of 19,278 neighbouring pairs typed right (0.04 %).
Both halves of the people agree (corrected slips 41 and 46 %, slips left in the text 35 and 43 %); any limit from 20 to 40 ms finds the same slips. On a 16 ms clock: 43 % against 0.09 %.

**What it gives.** Instead of drawing times, each decision was weighed by those shares (its expected value). Bonus 5, change against today, en / ru / uk:

| The bonus counts in | Split | Synthetic typo recall, points | Clean words changed | Wrong fixes, typo mode | Wrong fixes, combined |
|---|---|---|---|---|---|
| Evidence and Margin | calibration | +2.4 / +1.8 / +1.7 | under +0.01 | 0 / 0 / 0 | ru→uk +0.4, en→ru −0.4 |
| Evidence and Margin | gate | +2.5 / +1.7 / +1.7 | under +0.01 | −0.8 / 0 / 0 | ru→uk +0.4 |
| **Evidence alone** | calibration | +2.1 / +1.4 / +1.4 | under +0.01 | 0 / 0 / 0 | 0 |
| **Evidence alone** | gate | +2.2 / +1.4 / +1.4 | under +0.01 | 0 / 0 / 0 | ru→uk +0.4 |

- **Against step 3:** the 1 point is reached in every language, also at the low end of the interval (35 %: about +1.1 in ru and uk). "No more wrong fixes" holds but for one gate token in ru→uk
  that would go wrong with a chance of 42 % (0.92 → 0.95 per 1,000, limit 1).
- **Evidence alone is the safer form:** the times then never choose between two fixes.
- **All kinds of slips by their times** would add 1 to 1.5 points at most over this one sign: not worth it.
- **In real use less:** the generator makes 20 % extra neighbouring letters; of the slips left in KeyRecs' text they are 12 % (43 of 369), so about +1.3 / +0.8 / +0.8 there. Misspellings, which are not slips, gain nothing.
- **Limits of the data:** English text copied, not composed; that Russian and Ukrainian slips have the same times is assumed. The replay leaves out the history labels of typo corrections, as the calibration does.

## Scope
**In**
- First a design for measuring it, accepted by the user: a data set of key times with a licence the project may use (ADR-0018), or content-free statistics the user agrees to collect on their own machine.
- Only if it pays: an ADR (amends ADR-0074) with the term. The times may support a fix the text already allows, never be the only reason. Only this token's times in memory, nothing stored (ADR-0011, ADR-0027).

**Out:** the times of any key outside the token; a model per user.

## References
ADR-0011, 0018, 0027, 0035, 0074; ARCHITECTURE §5.7; ticket 117.

## Projects and interfaces
`Core` (`TypoEditTerm`, `ScoredTypo`), `EvalHarness`.

## Acceptance criteria
- [x] The design of the measurement, accepted by the user, and its result.
- [x] The ADR and the term, or the notes say with numbers why not. ADR-0075, accepted by the user before the code.

## Test plan
Core tests on scripted times; the calibration and the gate split.

## Definition of Done (CLAUDE.md)
- [x] Acceptance criteria restated, tests listed, task list created
- [x] Tests written first and observed failing for the right reason
- [x] Smallest change that makes them pass
- [x] `dotnet build -warnaserror` and `dotnet test` fully green
- [x] EvalHarness gates
- [x] Self-review against this ticket, ARCHITECTURE and CLAUDE.md; no dead code or untracked TODOs
- [x] Docs updated; commit message references `#129`
- [x] Report: what was done, test counts, deferred items, open questions

## Implementation notes (2026-12-26)
- **Core:** `KeysTogether` (the pair of a core, and the fix it explains), `ScoredTypo.Together`, `ScoringWeights.Together`, added to the Evidence in `ScoredToken.AnalyseTypos`; so the hints, the corrections and `combined.next` have it alike.
  Thresholds format 7. The edges of the token (a dot, a quote) are not the word's keys. Rivals have no sign, as it never counts in a Margin.
- **EvalHarness:** `eval run --key-times`, reported, not in CI. The other runs type keys at one moment, so the sign never shows there.
- **`eval run`, gate split, real packs,** beside `master` `3bfea8b` on the same packs: `report.json` of `normal.verified`, `pair` (messages and phrases with one typo included) and the authored set is the same but for the thresholds' hash
  and the new `keyTimes`; golden and regression too. `eval gate` passes for both sets.
- **The sign in the engine itself** (`--key-times`; the first column is what is corrected of the extra neighbouring letters):

  | | Without | Keys together | Wrong fixes | Gain in typo recall, points (42 % have the sign) |
  |---|---|---|---|---|
  | en | 61.9 % | 87.0 % | 2 → 2 | +2.2 |
  | ru | 69.9 % | 86.3 % | 2 → 2 | +1.4 |
  | uk | 68.7 % | 84.2 % | 0 → 0 | +1.4 |
  | combined, six directions | 60.8 to 89.8 % | 74.9 to 90.0 % | ru→uk 1 → 2, the others the same | up to +1.4 (uk→ru) |

- **Hints on clean text** (open in the ADR): replayed on the gate split, 9 / 14 / 11 more words would be hinted if their neighbouring keys always went down together; with 0.04 % of them, under 0.01 words of some 250,000 per language.
- **Tests first:** seen failing on stubs. Core.Tests 2,647 → 2,683, EvalHarness.Tests 513 → 519. One new example was wrong and was corrected: `п` and `р` are neighbours.
- **Stability self-check** (`docs/TEST-STABILITY.md` §1): scripted times on fake time; no thread, wall clock, allocation or session state: no check applies. **Repeated runs** (§2): the changed classes of Core.Tests (233 tests) and
  EvalHarness.Tests (36), beside each other and LangPackBuilder.Tests: 10 of 10 each.
- **Linux:** 4,703 tests in 8 projects, none failed or skipped (4,661 before).
- **Not checked:** no manual round on Windows; 098 has a note. No Russian or Ukrainian key times.
- **CI:** [run 51929538347](https://github.com/AlexLikholay/lang-switcher/actions/runs/51929538347) (push) on `0dd24e0`: all 9 jobs green (both test jobs, packs, the five quality gates, perf gate); on `windows-latest` 5,836 tests in
  11 projects, on `ubuntu-latest` 4,703 in 8, none failed or skipped. The commit after it changes docs only.
