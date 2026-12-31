# 138 — Words both layouts type alike tell the language of a message [cloud]

| Field | Value |
|---|---|
| Milestone | M7 — App, UI, onboarding |
| Environment | `cloud` |
| Size | M |
| Status | Done |
| Blocked by | 137 |
| Blocks | 104, 139 |

## Goal
`она біла␣` typed on the Ukrainian layout becomes `она была␣`: `она`, typed alike on both layouts, is a Russian word and no Ukrainian one. Wish of the user, 2026-12-30, on what 137 left. It blocks the release (104) by the user's decision: v1 offers all three languages at once.

## Found (2026-12-30, after 137)
The corpora's documents typed whole on the other Cyrillic layout, the engine's own switches honoured, both splits: 5,664 words stay ru on uk and 4,042 uk on ru. Near each of them (up to four words before, three after) stands:

| The strongest sign near it | ru on uk | uk on ru |
|---|---|---|
| Before it, a word typed alike that only the message's language has (`почему`, `хочешь`) | 3,844 (68 %) | 1,502 (37 %) |
| Only after it, such a word | 1,426 (25 %) | 1,300 (32 %) |
| Only after it, a word with letters the layout types otherwise | 185 (3 %) | 580 (14 %) |
| None | 209 (4 %) | 660 (16 %) |

- **The engine sees these words and forgets them:** they end in `NoAction(OtherLanguageWord)`, which records no label on purpose (ADR-0036: such a label would raise that language's prior against every later text of the field; the history has ended
  with the message since, ADR-0062).
- **An upper bound:** a word of 3 letters or more of one lexicon and not of the other counts, whatever its frequency. How many of the words before could convert is not measured. By the score, `была` leads `біла` by 7.3 and `ты` leads `ті` by 4.3
  without context; a full prior adds 6.
- The words that stay most, ru on uk: `ты` 1,224 (480 with such a word before), `была` 335 (266), `мы` 179 (158).
- **Not worth a rule:** `меры` for `Мері`, 946 of the 4,042: a name in Tatoeba's sentences, and `меры` is a common Russian word.

## Scope
**In:** measure on prototypes, then an ADR accepted by the user before the code (amends ADR-0026, ADR-0036; perhaps ADR-0070, ADR-0078):
1. What such a word records: a label as any other, one of less weight, or one only after two such words. A lower limit of its frequency class.
2. What the label is for: the context prior, the twins of ADR-0070 and ADR-0078, or both; whether it counts against conversions from US.
3. How often clean text has such words of the other language (names, surzhyk, words a lexicon lacks), and what changes there.
4. The measurement above as a mode of `eval run` (a document typed whole on the other layout of its script, switches honoured), reported, not gated: 137's was a prototype and is not in the repository.

**Out:** changing a word before the one just typed (139); one letter (140).

## References
ADR-0026, 0036, 0038, 0062, 0063, 0070, 0078; ARCHITECTURE §5.4 steps 4, 6, 8, §6; tickets 055, 059, 127, 137.

## Projects and interfaces
`Core` (`DecisionPolicy`, `ContextHistories`, `ScoredToken`), `EvalHarness` (recording and replay of the label, the new mode), `data/eval/regression/`.

## Acceptance criteria
- [x] The measurement per variant, both splits: words left, false positives, wrong conversions in every direction, ADR-0070's quotations and slips, `--messages`.
- [x] As the ADR decides: `она біла␣` → `она была␣`; `біла кішка`, `годі`, `Милій мамі` and Ukrainian text with a Russian name in it stay (regression cases on the real packs).
- [x] The gates pass; no threshold target is loosened.

## Test plan
Core tests; regression cases; both splits of EvalHarness with both sets; the authored sets.

## Definition of Done (CLAUDE.md)
- [x] Acceptance criteria restated, tests listed, task list created
- [x] Tests written first and observed failing for the right reason
- [x] Smallest change that makes them pass
- [x] `dotnet build -warnaserror` and `dotnet test` fully green
- [x] EvalHarness gates
- [x] Self-review against this ticket, ARCHITECTURE and CLAUDE.md; no dead code or untracked TODOs
- [x] Docs updated; commit message references `#138`
- [x] Report: what was done, test counts, deferred items, open questions

## Implementation notes (2026-12-30)
- **ADR-0079, variant A, accepted by the user before the code.** Their reason for its known cost: who writes surzhyk hardly installs a Russian layout, and without one nothing converts (`stays-without-a-russian-layout`).
- **What changed:** `DecisionPolicy.LanguageToldBy` tells the language of a *telling word*; the engine labels the history with it, and the label keeps that a telling word gave it until the user's own next switch (`ContextHistories.ForgetTellingWords`);
  `ScoredToken.HasTellingWord` lets a twin word give way where every label is of its twin's language. The recording and the replay of the calibration carry both. No threshold, weight or pack.
- **New:** `eval run --same-script`, the measurement of "Found" as a mode; CI runs it for `pair`, reported.
- **Changed expectations (ADR-0079):** `EngineOnTheFakePlatformTests.AWordOfAnotherEnabledLanguage_RecordsNothing` is now `…_RecordsItsLanguage`: after `еще` on the Ukrainian layout `ghbdsn` becomes `привыт` instead of a tie.
  `ContextHistoriesTests.TheContextHistories_HoldLanguageLabelsAndTimestampsOnly`: a label also holds a flag, still no word.

### Measured, before → after (acceptance criterion 1: the table of variants is in the ADR)
| | Gate split | Calibration split |
|---|---|---|
| Left on screen, ru on uk | 2,813 → 1,780 | 2,851 → 1,784 |
| Left on screen, uk on ru | 2,012 → 1,754 | 2,030 → 1,783 |
| Raw recall uk→ru / ru→uk, `pair` | 76.79 → 83.96 % / 88.33 → 88.92 % | 76.84 → 83.88 % / 87.99 → 88.60 % |
| False positives en, ru, uk | 12, 9, 13, unchanged | 17, 8 → 9, 9 |

- Wrong conversions are unchanged on both splits. `eval gate` passes with `pair` and `normal.verified`; the authored sets have no false positive. **Regression set** 451 → 470 cases (`telling-word.tsv`, 19 new), 0 failures. **Golden suite on the real packs:** 20
  differences of 285, as before. The replay decides every token of the calibration split as the engine.
- **Tests:** 4932 on Linux in 8 projects (4879 before), none skipped. 14 cases of the behaviour failed before the engine changed.
- **Checked by mutation:** 22 places. Of the replay four survived at first and got tests; one is left, which changes nothing (eight labels of one language are a strong history with or without a telling word).
- **Stability self-check** (`docs/TEST-STABILITY.md` §1): keystrokes on fake time, memory and files; no thread, timer or wall clock of their own: no check applies. **Repeated runs** (§2), the two projects beside each other: Core.Tests `TellingWordTests`,
  `ContextHistoriesTests`, `EngineOnTheFakePlatformTests`; EvalHarness.Tests `SameScriptModeTests`, `CalibrationTests`, `CliTests`: 10 of 10 each.
- **Not checked:** no manual round in a real application on Windows.
- **CI:** [run 52849479527](https://github.com/AlexLikholay/lang-switcher/actions/runs/52849479527) (push): all 9 jobs green (both test jobs, packs, the five quality gates, perf gate); 6222 tests in 11 projects on `windows-latest`,
  4932 in 8 on `ubuntu-latest`, none failed or skipped.

### Open for later tickets
- **139:** `ты` is what is left most ru on uk (`Ты` 324, `ты` 234 of 1,784 on the calibration split): after a telling word it reaches 10.3 of the act of 10.75. `Мері` (about 500) is left most uk on ru.
