# 084 — Typo calibration and CI gates [cloud]

| Field | Value |
|---|---|
| Milestone | M9 — Typo correction |
| Environment | `cloud` |
| Size | M |
| Status | Todo |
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
- [ ] Calibrated sets committed; gate-split metrics per set, language and direction reported against the targets.
- [ ] The CI gate fails on a throwaway branch with `typo.auto` lowered (run link in the report; branch deleted).
- [ ] Layout gates unchanged by the calibration (same `report.json` layout metrics).

## Test plan
`EvalHarness.Tests` for the search and the gate's reading of `report.json`; calibration and gate runs; one red CI demonstration.

## Definition of Done (CLAUDE.md)
- [ ] Acceptance criteria restated, tests listed, task list created
- [ ] Tests written first and observed failing for the right reason
- [ ] Smallest change that makes them pass
- [ ] `dotnet build -warnaserror` and `dotnet test` fully green (no skipped tests)
- [ ] EvalHarness gates: all green on the gate split
- [ ] Self-review against this ticket, ARCHITECTURE and CLAUDE.md; no dead code or untracked TODOs
- [ ] Docs updated (ARCHITECTURE §11.1, `tools/EvalHarness/README.md`, RISKS R28, ticket status, ROADMAP board); commit message references `#084`
- [ ] Report: metrics per set, language and direction, test counts, deferred items, open questions
