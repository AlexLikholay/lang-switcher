# 084 — Typo calibration and CI gates [cloud]

| Field | Value |
|---|---|
| Milestone | M9 — Typo correction |
| Environment | `cloud` |
| Size | M |
| Status | Done |
| Blocked by | 054, 080, 082, 083 |
| Blocks | 098, 104 |

## Goal
Calibrate the `typo.*` and `combined.*` sets and the edit weight under ADR-0035's targets, and make CI fail on any
breach.

## Scope
**In**
- `eval calibrate` records the typo and combined modes beside clean and broken, then searches the edit weight `w5` on a
  grid and each new set's thresholds. The layout weights and sets stay as calibrated (052–056); a typo decision must
  not change a layout decision.
- **Targets** (calibration split; ADR-0035):
  - `typo.auto.*`: FP ≤ 1/30,000 clean words; wrong-fix ≤ 1 per 1,000 typo tokens; the highest lowest typo recall;
  - `combined.auto.*`: FP ≤ 1/100,000 clean words; wrong-fix ≤ 1 per 1,000;
  - `typo.hint` and `combined.hint`: ≤ 1 hint per 1,000 clean words, at most their `auto` sets.

  The authored sets, the OOV set of 080 included, count as clean text.
- If the `combined.auto` sets cannot meet their targets at any point of the grid, they are set at their bounds so that
  combined corrections stay hints. Report it; ADR-0035 already says so.
- **Gates** in the job of 054, on the gate split:
  - each FP target above;
  - wrong-fix ≤ 1 per 1,000 typo tokens for `auto`;
  - typo recall of `typo.auto.verified` ≥ 60 % per language.

  Combined recall and hint rates are reported only. A gate failing on `master` after calibration is reported, never
  loosened (CLAUDE.md).
- `thresholds.json` committed with its provenance; `calibration.md` gains the typo sections.
- **From 054 (2026-12-09):** the gates run in `.github/workflows/ci.yml`, job `quality-gate` (a matrix over the threshold
  sets, on the `language-packs` artifact; `Quality gate (normal.verified)` gates): `eval run --set <set> --split gate`
  writes `report.json`, and `eval gate --report <corpora> --authored <authored>` (`tools/EvalHarness/QualityGate.cs`)
  checks it on the counts and fails with exit 3; a rate with nothing counted fails. Add the typo gates there (new checks
  in `QualityGate`, or `gate` options for the typo report), and the typo sets to the matrix if they are run apart. Each
  `eval run` of the gate split takes about 2.5 min on the runner.
- **From 080 (2026-12-13):** `report.json` has `typo` (per language) and `combined` (per direction) with `typoTokens`,
  `correctable`, `correctableCorrected`, `recallPercent`, `corrected`, `wrongFixes`, `wrongFixesPer1k`, `hints`,
  `hintsPer1k`, `kinds`, `notCorrectable`; each clean language has `typoCorrections`, `typoCorrectionsPer10k`,
  `typoHints`, `typoHintsPer1k` (`null` where nothing was counted). The OOV authored set is
  `data/eval/authored/<language>/oov-words.txt`. On the gate split there are about 28,000 (en), 39,000 (ru) and 34,000
  (uk) typo tokens, 75–83 % correctable; a run of the gate split now takes about 5.5 min in the cloud container (3 min
  before 080). Calibration's recording (`Recording`) does not type the typo modes yet.

**Out:** raising the recall target (a later decision on data).
- **From 082 (2026-12-15):** the typo sets and `w5` are in `thresholds.json` (format 3) with provisional values (`typo.hint`
  14/6, `typo.auto.verified` 24/7, `typo.auto.unverified` 26/8, `w5` 2; `provenance.typo` says so), which
  `EvalHarness calibrate` writes unchanged (`ProvisionalTypo` in `Calibrator.cs`; a test checks it equals the committed
  file): replace both when calibrating. Recording keeps only scored tokens with text candidates (`Recording.cs`); a
  typo-only scored token is replayable with `ScoredToken.ChooseTypo`/`AnalyseTypos` (best typo, Evidence, Margin). The
  clean passes run with `TypoMode.Auto` and count every change as a false positive (decision of 2026-12-15); `eval misses`
  lists clean typo corrections with their Evidence and Margin. What the gate split shows (`normal.verified`): at
  `typo.auto.verified` act 14 recall was 71–73 % but clean typo corrections 7.2 / 3.2 / 3.3 per 10,000 words (en / ru /
  uk); at 22: 20–29 % and 0.63 / 0.53 / 0.25; at 24 (committed): 12–18 % and 0.35 / 0.30 / 0.12; at 26: 5–9 % and
  0.25 / 0.08 / 0. Most clean "false positives" with high Evidence are real misspellings of the corpus corrected rightly
  (`becouse`, `seperate`, `thouhgt`); the harmful ones are **British spellings the en lexicon lacks** (`favourite`,
  `colour`, `neighbour`, `centre`, `travelling`, `judgement` → their US forms; Evidence 14–19), apostrophe-less
  contractions (`thats`, `theres`, `Theyre` → `that`, `there`, `There`; Evidence 25–27), names (`Jeffs`, `Mayko`) and
  the OOV case `upsert` → `upset` (regression set, failed at act 14). The recall gate (60 %) cannot be met by thresholds
  alone while these count against FP: the en lexicon's British forms are a data question, contractions without an
  apostrophe a rule question; decide them before calibrating.
- **From 083 (2026-12-15):** the `combined` sets are in `thresholds.json` (format 3, each at least the `typo` set of its use)
  with provisional values (`combined.hint` 16/7, `combined.auto.verified` 32/8, `combined.auto.unverified` 34/9;
  `ProvisionalTypo.Combined`, which `calibrate` writes unchanged). Sweep of the gate split (act 24, 28, 32 of
  `combined.auto.verified`): wrong fixes per 1,000 typo tokens 0.98–1.89, 0.65–1.28, 0.46–0.68; recall 37–83 %, 17–75 %,
  5–57 %; clean text identical at all three (no combined correction on clean text). The scored token's `Typos` are now
  typo *texts* (`ScoredTypo[][]`, each candidate with its layout, `Combined` flag), `ChooseTypo` takes the typo and the
  combined sets and `AnalyseTypos` is unchanged in shape: calibration can replay combined texts as typo ones, the set picked
  by `IsCombined`. Typo recall in ru and uk fell by 0.09 points because combined candidates of the other Cyrillic layout
  now compete in the Margin (accepted, 2026-12-15).

## References
ARCHITECTURE §11.1; ADR-0015, ADR-0023, ADR-0035; tickets 052, 054.

## Projects and interfaces
`tools/EvalHarness` (calibrate, run), `data/thresholds/thresholds.json`, `.github/workflows/`.

## Acceptance criteria
- [x] Calibrated sets committed; gate-split metrics per set, language and direction reported against the targets.
- [x] The CI gate fails on a throwaway branch with `typo.auto` lowered (run link in the report; branch deleted).
- [x] Layout gates unchanged by the calibration (same `report.json` layout metrics).

## Test plan
`EvalHarness.Tests` for the search and the gate's reading of `report.json`; calibration and gate runs; one red CI demonstration.

## Definition of Done (CLAUDE.md)
- [x] Acceptance criteria restated, tests listed, task list created
- [x] Tests written first and observed failing for the right reason
- [x] Smallest change that makes them pass
- [x] `dotnet build -warnaserror` and `dotnet test` fully green (no skipped tests)
- [x] EvalHarness gates: all green on the gate split
- [x] Self-review against this ticket, ARCHITECTURE and CLAUDE.md; no dead code or untracked TODOs
- [x] Docs updated (ARCHITECTURE §11.1, `tools/EvalHarness/README.md`, RISKS R28, ticket status, ROADMAP board); commit message references `#084`
- [x] Report: metrics per set, language and direction, test counts, deferred items, open questions

## Implementation notes (2026-12-15)
- **Decisions of the user (2026-12-15):** before calibrating, a diagnosis of the calibration split (`eval misses`, every typo
  set at 14 / 6) showed clean typo corrections en 233, ru 80, uk 79 at act 14 (typo recall ~72 %) against a budget of ~7,
  most at high Evidence real misspellings of the corpora fixed rightly. Chosen: (1) a **corpus typo list** reviewed by hand,
  whose fixes are no false positives; (2) **typo recall reported, not gated**, until the data meet 60 % (both ADR-0041);
  (3) British spellings and contractions without an apostrophe left to **ticket 089**. After the first calibration let two
  typo corrections of the OOV word `upsert` (authored set, calibration split, Evidence 19.3) into en's pooled budget and the
  regression case `authored/oov-en-upsert` failed: (4) the **authored sets are capped apart** in the typo calibration, by
  their own words, as the gate checks them (ADR-0041).
- **Corpus typo list** (`data/eval/corpus-typos/<language>.tsv`, `CorpusTypoList`): reviewed from every clean typo correction
  of both splits at act 11 / margin 2: 1,147 pairs (en 511, ru 370, uk 266), 458 listed (en 191, ru 126, uk 141); names,
  terms, Latin, slang, dialect and informal forms, contractions, British and other variants and unclear cases were left out.
  `eval run`, `misses` and `calibrate` take `--corpus-typos`; `report.json` gains per clean language `combinedCorrections`,
  `corpusTypoFixes`, `corpusTypoHints` and `inputs.corpusTyposSha256`. A clean change is a typo or combined correction by the
  sets that decided it (`Evaluation.Play` returns each token's decision, `TokenDecision`), replacing 080's surface rule
  (`IsTypoCorrection` and its test removed; `TypoModesTests` checks a layout conversion is neither).
- **Calibration** (`TypoCalibration.cs`, calibrator `084.1`): after the layout loop (unchanged; its thresholds now carry the
  lowest typo sets and `w5` 1), a typo recording types the calibration split in clean, typo and combined mode with the typo
  mode `Hint` and keeps every typo-scored token with its history and each text's outcome (`ScoredTypo.Candidate`, a new
  content-free index of the stage's candidate, tells a token's original); the replay must hint as the engine did (206,831
  tokens, 0 mismatches). For `w5` in 0.5–8: `typo.auto.unverified` then `.verified`, the combined auto sets (at least the
  typo ones; at the grid's bound where no cell meets the targets), then the hint sets; targets at 80 % (ADR-0038). The
  replay keeps the recording's context history: the history label of a typo correction is not replayed; the fixture test
  shows the replay measuring what `eval run` measures. `ProvisionalTypo` is gone; `calibration.md` (copied to
  `docs/eval/CALIBRATION.md`) gains *Typo correction*. A defect found on the way: the report compared the final thresholds,
  typo sets included, with the recording's and said the recordings did not settle (fixed, `CliTests` checks it).
- **Calibrated values** (calibration split): `w5` 8 (the grid's top: recall still rose with it, by 0.8 points from 6; open
  question below), `typo.hint` 11.5 / 0.5, `typo.auto.*` 19.5 / 19, `combined.hint` 11.5 / 0.5, `combined.auto.*` 21 / 20.25;
  every target met; the layout weights and sets as before. The first calibration (authored pooled) had given `w5` 6,
  `typo.auto` 17.75 / 20.5 and typo recall 41–47 % on the gate split.
- **Gate** (`QualityGate`): typo corrections of clean text ≤ 1/30,000 words and combined ones ≤ 1/100,000 per language
  (corpora and authored sets), wrong fixes ≤ 1/1,000 typo tokens per language and combined direction; typo recall, combined
  recall and clean typo hints are rows with the verdict `reported`. CI passes the list to `eval run`.
- **`eval run` on the real packs, gate split** (`normal.verified`, with the list), against master `f3ef785` run beside it:
  gate passed; broken metrics identical; layout false positives of clean text unchanged (en 4, ru 1, uk 8); regression 73
  cases, 0 failures; authored sets FP 0 / 0 / 0.
  | Language | Clean typo corrections (/ 10k) | Combined | Corpus typo fixes | Typo hints / 1k |
  |---|---|---|---|---|
  | en | 10 → 1 (0.04) | 0 | 13 | 0.71 → 0.70 |
  | ru | 8 → 4 (0.15) | 0 | 9 | 0.34 → 0.37 |
  | uk | 2 → 1 (0.04) | 0 | 7 | 0.32 → 0.29 |
  | Mode | Typo tokens | Recall master → 084 | Wrong fixes (/ 1k) | Hints / 1k |
  |---|---|---|---|---|
  | en typo | 28,020 | 11.58 → 30.80 % | 7 → 1 (0.04) | 479 |
  | ru typo | 39,113 | 14.95 → 34.89 % | 16 → 15 (0.38) | 486 |
  | uk typo | 34,237 | 17.49 → 39.34 % | 14 → 12 (0.35) | 439 |
  | ru→en combined | 28,020 | 57.02 → 75.61 % | 19 → 26 (0.93) | 187 |
  | uk→en combined | 28,020 | 52.86 → 75.55 % | 13 → 20 (0.71) | 188 |
  | en→ru combined | 39,113 | 37.86 → 69.44 % | 26 → 26 (0.66) | 250 |
  | uk→ru combined | 6,145 | 5.14 → 43.28 % | 3 → 2 (0.33) | 1,107 |
  | en→uk combined | 34,237 | 36.85 → 67.61 % | 17 → 15 (0.44) | 262 |
  | ru→uk combined | 14,124 | 20.27 → 62.63 % | 8 → 11 (0.78) | 562 |
  Typo recall stays under ADR-0035's 60 % (reported, ADR-0041). The golden suite on the real packs lists 3 more differences
  (17 against 14): `typo/пирвет-auto`, `-enter`, `-undo` now leave `пирвет` as typed (a hint at most), as the real-pack
  Evidence and Margin of `пирвет` → `привет` fall short of 19.5 / 19; the unit golden suite runs on the fixture thresholds.
- **Tests:** written first against stubs (corpus list 17, report/CLI, gate 7, typo calibration 10 + 2, Core index 1,
  `TheCommittedTypoValues_AreCalibrated` until the values were committed; all failed for that). Core.Tests 1,437 → 1,438
  (`EachScoredCandidate_NamesItsCandidateOfTheStage`; `TheCommittedThresholds_AreValid` now expects calibrated values, as its
  comment had foreseen), EvalHarness.Tests 297 → 337 (`CorpusTypoListTests` 20, `TypoCalibrationTests` 12, gate 7, CLI 1,
  report 1; `TheProvisionalTypoValues_AreTheCommittedOnes` replaced by `TheCommittedTypoValues_AreCalibrated`). Whole suite
  on Linux 3,049 → 3,090, none failed or skipped. Stability (`docs/TEST-STABILITY.md` §1): no wall-clock bound, thread or
  desktop; engine runs on the fake platform and fake time; the searches deterministic (`Parallel.For` writes by index);
  failures name the values. §2: the changed classes (EvalHarness 117, Core 131 tests) ran 10 times with the in-process
  runner and LanguagePacks.Tests beside them as load: 10 of 10 green.
- **Run times** (cloud container): `eval calibrate` 674 s (two layout recordings and the typo recording); `eval run` of the
  gate split 285–304 s.
- **CI:** [run 49609987450](https://github.com/AlexLikholay/lang-switcher/actions/runs/49609987450) (push) on `8fb0bef`:
  every job green: build and test on `ubuntu-latest` and `windows-latest`, Language packs, the five quality gates, Perf gate.
  **Red demonstration:** throwaway branch `claude/084-red-typo-gate` (`typo.auto` 12 / 0.5),
  [run 49615706887](https://github.com/AlexLikholay/lang-switcher/actions/runs/49615706887): `Quality gate (normal.verified)`
  failed (exit 3) on the typo checks: typo FP per 10k en 6.31, ru 3.39, uk 2.75 (corpora) and en 5.69, ru 2.74 (authored);
  typo wrong fixes 14.8–16.8 per 1,000; combined wrong fixes ru→en 1.07, ru→uk 4.81, uk→ru 15.6; with them the layout FP rows
  (typo corrections are false positives too) and 2 regression cases. Its Perf gate failed too, on `typoCandidates.en.max`
  alone (+73 %; the thresholds do not reach candidate generation: a maximum's noise, ARCHITECTURE §5.7's note on maxima).
  The branch is deleted by the user (cloud sessions cannot delete branches).
- **Open questions:** `w5` chose the grid's top (8); a wider grid might raise recall a little more (decision for 089's
  recalibration). The replay leaves out the history label of a typo correction; if 089 lowers the sets much, compare the
  replay with `eval run` on the calibration split again.

