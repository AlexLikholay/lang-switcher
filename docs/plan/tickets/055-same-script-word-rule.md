# 055 — A word of a same-script language stays as typed [cloud]

| Field | Value |
|---|---|
| Milestone | M4 — EvalHarness, calibration, CI gates |
| Environment | `cloud` |
| Size | M |
| Status | Done — targets open in 056 |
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
- [x] ADR accepted by the user before the code changes. ADR-0036, accepted on 2026-12-08 after a prototype measurement.
- [x] The rule covered by unit and golden cases, both directions (ru on uk, uk on ru).
- [x] Calibration re-run; gate-split metrics per set and direction reported against ADR-0023's targets (below).

## Test plan
Unit tests of the policy; golden cases; EvalHarness calibration and gate runs.

## Definition of Done (CLAUDE.md)
- [x] Acceptance criteria restated, tests listed, task list created
- [x] Tests written first and observed failing for the right reason (12 Core cases and 1 harness case converted the word instead of `OtherLanguageWord`)
- [x] Smallest change that makes them pass
- [x] `dotnet build -warnaserror` and `dotnet test` fully green (no skipped tests): 2511 tests on Linux (Core.Tests 1211, EvalHarness.Tests 190; 2491 before)
- [x] EvalHarness gates: run on the gate split (below; the targets 056 works on are still open)
- [x] Self-review against this ticket, ARCHITECTURE and CLAUDE.md; no dead code or untracked TODOs
- [x] Docs updated (ADR-0036, ARCHITECTURE §5.4, §11.1, §17, CONTEXT, RISKS R10, `docs/eval/CALIBRATION.md`, ticket 054, ticket status, ROADMAP board); commit message references `#055`
- [x] Report: metrics per set and direction, test counts, deferred items, open questions

## Implementation notes (2026-12-08)
- **Decided here** (ADR-0036, with the user): the rule covers every other enabled language with a pack, not only the
  current layout's script (equivalent with the v1 packs; one predicate, which 081 reuses); a reason of its own,
  `NoActionReason.OtherLanguageWord`, after `Veto`; no context-history label; the retroactive pair's short word passes
  the same test; a token it leaves as typed is not correctable (ADR-0023 amended), a class of its own in the report.
  The user accepted the cost after a prototype measurement (ADR-0036): about one English word in 165 typed on a
  Ukrainian layout, one in 370 on a Russian one, no longer corrected at the thresholds of 052.
- **Design:** `DecisionPolicy.IsWordOf(language, pack, core)` is the word test of one language (lexicon at the pack's
  `minVetoFreq` or more, or the user lexicon); the veto applies it to the current language, `IsWordOfAnotherEnabledLanguage`
  to every other enabled language with a pack: on the as-typed core (ends the decision as the veto does, unless the
  filter blocked every candidate), in `Judge` on each candidate's core keys rendered in the current layout, and on the
  pair's short word. The engine labels only `Veto`, unchanged. EvalHarness: `Correctability.OtherLanguageWord`, judged
  after the veto on both cores, the other languages being those of the installed layouts with a pack.
- **Tests:** `DecisionPolicyTests` (ru on uk, uk on ru, the other language's user lexicon, its minimum veto frequency,
  a disabled language, an enabled one without an installed layout, one without a pack, a candidate's core, the veto and
  the filter first), `EngineOnTheFakePlatformTests.AWordOfAnotherEnabledLanguage_RecordsNothing`,
  `RetroactivePairTests.AShortWordWhoseAsTypedCoreIsAWordOfAnotherEnabledLanguage_IsKept`, golden cases
  `forbidden/eshche-russian-word-on-ukrainian`, `forbidden/tato-ukrainian-word-on-russian`,
  `forbidden/eshche-russian-user-word-on-ukrainian`, `uk-en/eshche-russian-disabled`, and the classifier's two cases.
  Checked by mutation: labelling the language as a veto does fails the history test.
- **Expectations changed by the ADR** (the outcome of each is the ADR's; reported to the user):
  `DecisionPolicyTests.AWordOfTheCurrentLanguagesUserLexicon_Vetoes` (a word of the ru user lexicon typed on US stays
  as typed with `OtherLanguageWord` instead of converting); `EvaluationTests` `EnglishTypedInACyrillicLayout_…(uk)` and
  `RussianTypedInUkrainian_BreaksOnlyEto` (the reason `NotEligible` became `OtherLanguageWord`; what is corrected and
  wrong is unchanged).
- **Calibration** (`docs/eval/CALIBRATION.md`; same packs and corpora as 052; 4 recordings, 17 minutes on 4 vCPUs):
  `charModel` 1 → 1.5, `act` 12.25 → 12.5 (`pair` 12.75), `margin` 9.25 unchanged; every target met on the
  calibration split. The binding constraint is now wrong-language en→uk (24 of a cap of 24.13), no longer uk→ru/ru→uk.
- **Gate split** (`eval run --set …`; every set measured the same, as their thresholds are equal; per 10k words):

  | Set | FP en | FP ru | FP uk | Target |
  |---|---|---|---|---|
  | `normal.verified` | 0.14 (4) | 0 | 0.45 (11) | ≤ 1 ✅ |
  | `normal.unverified`, `strict.*` | 0.14 | 0 | 0.45 | ≤ 0.33 ❌ uk (052: 0.41) |
  | `pair` (pair conversions in clean text) | 0 | 0 | 0 | ≤ 0.1 ✅ |

  | Direction | Recall % (052) | Wrong / 10k (052) |
  |---|---|---|
  | ru→en | 97.59 (97.36) | 0.04 (0.04) |
  | uk→en | 97.64 (97.37) | 0 (0) |
  | en→ru | 97.66 (95.83) | 0.35 (0.27); pair 0.42 |
  | uk→ru | **72.85** (67.72) | **0** (0.69) |
  | en→uk | **89.60** (88.69) | **1.62** (1.41) |
  | ru→uk | **79.25** (75.44) | **0.08** (0.95) |

  Recall of ru→en and uk→en is over fewer correctable tokens (534 and 1,386 are `OtherLanguageWord` now). Counted as
  tokens corrected, English typed on Russian lost 63 corrections (185,663 → 185,600) and on Ukrainian 620 (185,938 →
  185,318) against 052's thresholds without the rule: the recalibration won back much of the prototype's loss (519 and 1,154).
  Authored sets: no FP in any language, every set. Regression set: 36 cases, 0 failures. Golden suite on the real
  packs: 5 of 106 differ from the fixture's outcomes (052: 1): `pair/ds-with-ukrainian-vi` as before, and four cases
  whose Russian text is a fixture-only word (`привыт`, class 15): on the real packs `привіт` now scores at least
  `T_margin` over it, so `ghbdsn` converts to `привіт` with no tie-break (`ru-uk/ghbdsn-after-switch-to-russian`,
  `forbidden/ghbdsn-session-start`, `forbidden/ghbdsn-history-expired`, `forbidden/ghbdsn-other-focus`); a review
  list, not failures (050).
- **Targets still open** (ADR-0023, gate split): recall uk→ru, ru→uk, en→uk; wrong-language en→uk 1.62; FP of the
  stricter sets in uk 0.45. The wrong-language conversions this ticket was about (uk→ru, ru→uk) are gone; what is left
  is mostly Ukrainian forms whose Russian twin has a far higher class (`гонці` → `гонцы`), ticket 056.
- **CI:** [run 48147341386](https://github.com/AlexLikholay/lang-switcher/actions/runs/48147341386) (push) on `911a3d0`:
  both jobs green (Linux 6.5 min, Windows 2.2 min); on `ubuntu-latest` 2511 tests, on `windows-latest` 2946, none
  failed or skipped. `perf-check` passed against the baseline (decision p99 42.4 µs, +5.2 %; not gated until 054).
  After the fix of 053's flaky test (below): [run 48161075968](https://github.com/AlexLikholay/lang-switcher/actions/runs/48161075968)
  (push) and [run 48161088584](https://github.com/AlexLikholay/lang-switcher/actions/runs/48161088584) (pull request) on
  `b3b5001`, both jobs green in each.
- **Found in the pull request's CI** (a flaky test of 053, not of this change): on `windows-latest`
  `PerfCliTests.Perf_WritesEveryMetric_ForTheRunnerClassAndRoundsGiven` failed once (passed on the push run of the same
  commit): off Linux `eval perf` measured the packs' memory as the working set's growth, which Windows can trim while
  the packs load, so the metric came out negative and `perf.json` was rejected. Off Linux it is now the packs' file
  sizes (the body checksum reads every page, which is what `/proc/self/smaps` shows on Linux); CI measures on Linux, so
  the baseline is unchanged.
- **Open for later tickets:** 054 (the thresholds and metrics above), 056 (the open targets), 081 (reuse
  `IsWordOfAnotherEnabledLanguage` with the veto's test for "no word of any enabled language").
