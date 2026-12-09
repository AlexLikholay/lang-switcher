# 059 — The remaining quality targets of the gate split [cloud]

| Field | Value |
|---|---|
| Milestone | M4 — EvalHarness, calibration, CI gates |
| Environment | `cloud` |
| Size | M |
| Status | Done |
| Blocked by | 056 |
| Blocks | 054 |

## Goal
Meet the ADR-0023 targets that 052, 055 and 056 left open on the gate split, or show by measurement that one cannot be
met without converting text the user did not want changed, and propose an ADR for it. Opened on 2026-12-08 at the
user's request after ticket 056.

## Scope
**In**
- **From 056 (2026-12-08):** at the thresholds of 056 (`charModel` 0.5, `contextPrior` 4, `act` 11, `margin` 4.5;
  `pair` 11.25 / 5) the gate split misses, per 10k words:
  - recall uk→ru 75.96 % and ru→uk 86.04 % (target ≥ 90 %): most misses are `NoAction.InsufficientEvidence`
    (uk→ru 5,752, ru→uk 9,071 in the engine counters of the `normal.verified` run);
  - wrong-language en→uk 1.29 (31 of 241k words; target ≤ 1). The calibration split meets it (21 of a cap of 24.13), so
    the gate split misses it on held-out text;
  - FP of the stricter sets (`normal.unverified`, `strict.*`) in uk 0.41 (10 FP; target ≤ 0.33 = 1/30,000).
- **From 057 (2026-12-09):** 4 of those 10 uk FP came from the fake platform (a user's switch during a hold took effect at
  once); fixed, the thresholds unchanged: FP of the stricter sets in uk 0.25 (6 FP), **met**. The other targets above are
  unchanged.
- **Diagnose first, with the engine's own decisions:** a diagnostic listing of the tokens behind each miss (direction,
  reason, the two best texts with their terms) from the public evaluation corpora, kept out of the repository and out of
  the app (ADR-0011). 056's offline estimate (word lists only, not the engine) puts most of the en→uk wrong conversions on
  Ukrainian dative or locative forms in `-і` whose Russian twin in `-ы` is a genitive or plural form, more frequent by
  nature, four or more classes higher (`годі` → `годы`, `стороні` → `стороны`, `біла` → `была`, `силі` → `силы`), and on
  rare uk forms still without a count (`дредноуті`, `торпедоносці`). Confirm or refute it for each target.
- **Then propose remedies, measured, never by guess:** for example, how a ru/uk text pair that differs only in letters
  one alphabet has and the other lacks (`і`/`ы`, `ї`/`ъ`, `є`/`э`) is decided at session start and with a context
  history; another context signal; lexicon gaps (`гонці` is no form of the uk Hunspell dictionary). A change to a
  recorded decision (ADR-0005, ADR-0007, ADR-0026, ADR-0036) needs an ADR accepted by the user before the code.
- Re-run `eval calibrate` and the gate split for every set; commit the new thresholds if they change.
- If a target is unreachable on the governing principle, stop and report the numbers and options (an ADR on the
  target itself is the user's decision; targets are never loosened by a code change, CLAUDE.md).

**Out:** the CI gate itself (054); the perf baseline (054); spelling variants (058).

## References
ARCHITECTURE §1.1, §5.4 steps 6–8, §11.1; ADR-0005, ADR-0007, ADR-0023, ADR-0026, ADR-0036, ADR-0037; RISKS R10.

## Projects and interfaces
`tools/EvalHarness`, `src/LangSwitcher.Core` (`DecisionPolicy`, `ScoredToken`), `data/thresholds/thresholds.json`,
`tests/golden`.

## Acceptance criteria
- [x] Each open target's misses explained from the engine's decisions (kinds and counts): `eval misses`, below.
- [x] Every target met on the gate split, or an ADR proposed for the ones that cannot be, with the measurements: ADR-0038,
  accepted by the user; every target met (below).
- [x] Calibration re-run; gate-split metrics per set and direction reported against ADR-0023's targets (below).

## Test plan
Unit and golden cases for any rule; EvalHarness calibration and gate runs; harness tests for any diagnostic output.

## Definition of Done (CLAUDE.md)
- [x] Acceptance criteria restated, tests listed, task list created
- [x] Tests written first and observed failing for the right reason (`MissesTests` and the `misses` CLI cases on a stub
  that listed nothing; 6 cases of `DecisionPolicyTwinTests` on the code before ADR-0038, the 9 others guarding what does
  not change; the golden case `forbidden/csys-unseen-ukrainian-twin` with the rule switched off; the headroom case of
  `CalibrationTests` at 100 % and then at 90 %; the tracer's guard at class 16)
- [x] Smallest change that makes them pass
- [x] `dotnet build -warnaserror` and `dotnet test` fully green (no skipped tests): 2593 tests on Linux (2562 before)
- [x] EvalHarness gates: run on the gate split (below)
- [x] Self-review against this ticket, ARCHITECTURE and CLAUDE.md; no dead code or untracked TODOs
- [x] Docs updated (ADR-0038, ARCHITECTURE §5.4, §6, §11.1, §17, CONTEXT, `tools/EvalHarness/README.md`,
  `docs/eval/CALIBRATION.md`, RISKS R10, ticket 054, ticket status, ROADMAP board and traceability); commit messages
  reference `#059`
- [x] Report: metrics per set and direction, test counts, deferred items, open questions

## Implementation notes (2026-12-09)
- **Diagnosis** (`eval misses`, new: every false positive, wrong conversion and missed correctable token of a run, with
  the engine's reason, the texts and their score terms; written into the output directory only). On the gate split at
  058's thresholds:
  - **Recall uk→ru and ru→uk:** every miss `InsufficientEvidence` (uk→ru 5,749; ru→uk 9,059, and 7 `Ambiguous`). Not rare
    words in the first place: the context history. A Russian text typed on a Ukrainian layout is mostly words of both
    languages, and each veto labelled the history `uk` (48,364 vetoes against 18,178 conversions), so the prior held the
    Russian text below `act`: 4,972 of the 5,749 uk→ru misses had more `uk` labels than `ru`; ru→uk 4,220 of 9,066 more
    `ru`. 056's estimate (rare forms) did not see this cause.
  - **Wrong-language en→uk (31):** 29 Russian `-ы` twins of Ukrainian `-і` forms, 17 whose Ukrainian form is no word of
    the uk lexicon (`общині`, `горці`, `гонці`, `приурочені`, `Музіка`) and 12 whose Ukrainian form has a far lower class
    (`залпі` 0 / `залпы` 11, `цифрі` 7 / `цифры` 15); 2 a `ґ` key at the edge that Russian types as `\` or `/`
    (`Гейґ` → `Гей\`). 22 were typed after `uk` labels only. 056's estimate is confirmed for this target. The 6 uk FP
    are the same case in clean text (`Музіка` → `Музыка`), and the 8 wrong en→ru the mirror (`Полтавщины`).
- **Decided** (ADR-0038, option A chosen by the user with a headroom of 90 %, then 80 % after measuring): a shared word
  stays as typed as `NoAction(SharedWord)` and labels nothing; a conversion against a strong history (4 labels or more,
  three quarters or more) of an unseen twin's language does not happen (`Ambiguous`); the calibrator searches under 80 %
  of each target (version `059.1`). Rejected on measurements (ADR-0038): trusting the history against an eligible twin
  (en→ru wrong 8 → 59), a weaker history (1 label: 49; 2: 25), the current layout's language as a twin (recall uk→ru
  62.6 %), no label for a conversion whose language the history chose (no effect); headroom 90 % (en→ru wrong 1.0008 on
  the gate split, `pair` not met on the calibration split) and 70 % (recall uk→ru of the stricter sets 83.4 %).
- **Tests changed with the decision:** engine and golden cases that built a Ukrainian history from `так`, a word of both
  languages, now use Ukrainian-only words (`дякую`, `привіт`), with the same outcomes; `так` itself is now
  `NoAction(SharedWord)` (`forbidden/tak-shared-word-on-ukrainian`, and `ru-uk/nfr-after-shared-word`: no label, US
  kept), and `Veto` where Russian is not enabled (`forbidden/tak-on-ukrainian-russian-disabled`). The regression set's
  8 shared words (`так`, `мама`, `вода`, `борщ`, `Москва`) expect `SharedWord`. `DecisionPolicyTests`' case of a word of
  both languages expects `SharedWord` (it pinned ADR-0036's `Veto`).
- **Tracer:** its words' class 16 → 19, so that 19 − the context-prior weight 6 reaches the new `normal.unverified` act
  13; `TracerThresholdsTests` now checks that against the committed file.
- **Calibration** (`eval calibrate`, 10 minutes, 2 recordings): `charModel` 0.5 → 2, `contextPrior` 4 → 6;
  `normal.verified` 11 / 4.5 → 10.75 / 5.5; the stricter sets 11 / 4.5 → 13 / 5.5; `pair` 11.25 / 5 → 14.25 / 6.25. Every
  target met on the calibration split at 80 % of its cap.
- **Gate split** (`eval run --set …`; per 10k words; targets: FP ≤ 1 `normal.verified`, ≤ 0.33 the stricter sets,
  wrong ≤ 1, recall ≥ 90 %):

  | Set | FP en | FP ru | FP uk |
  |---|---|---|---|
  | `normal.verified` | 0.14 (4) | 0.04 (1) | 0.33 (8) |
  | `normal.unverified`, `strict.*` | 0.14 (4) | 0 | 0.25 (6) |
  | `pair` | `Pair.Converted` in clean text 0 | | |

  | Direction | Recall `normal.verified` (058) | Recall stricter sets | Wrong / 10k `normal.verified` (058) | Wrong stricter |
  |---|---|---|---|---|
  | ru→en | 99.31 (97.32) | 99.05 | 0.07 | 0.07 |
  | uk→en | 99.31 (97.28) | 99.01 | 0 | 0 |
  | en→ru | 99.77 (99.00) | 99.80 | 0.58 (0.31) | 0.15 |
  | uk→ru | **96.27** (75.97) | 92.31 | 0 | 0 |
  | en→uk | 99.52 (96.76) | 99.28 | **0.62** (1.29) | 0.58 |
  | ru→uk | **98.04** (86.06) | 96.46 | 0.08 | 0.04 |

  `pair`: wrong en→ru 0.62, en→uk 0.62. Authored sets: no FP in any language (both splits). Regression set: 37 cases,
  0 failures. Golden suite on the real packs: 8 of 110 differ from the fixture's outcomes, for review, all of the real
  packs' data and weights: `pair/ds-with-ukrainian-vi` as before; the four `ghbdsn` cases (`привіт` wins over the made-up
  `привыт` by more than the margin now that the character model weighs 2); `forbidden/oeg-rare-word` (`щуп` converts);
  the two `csys` cases (the real uk pack has `сіні`, so the twin is seen and the scores decide).
- **CI:** [run 48315342571](https://github.com/AlexLikholay/lang-switcher/actions/runs/48315342571) (push) on `9fc0c37`:
  both jobs green (Linux 5.1 min, Windows 3.3 min); on `ubuntu-latest` 2593 tests, on `windows-latest` 3029 (with the
  tracer's E2E tests at the new thresholds), none failed or skipped.
- **Open for later tickets:** 054 (the thresholds and metrics above; the gate itself); the 2 wrong en→uk of a `ґ` key at
  a token's edge typed as `\` or `/` in Russian (a name each), left as they are; RISKS R10.
- **Open questions:** none.
