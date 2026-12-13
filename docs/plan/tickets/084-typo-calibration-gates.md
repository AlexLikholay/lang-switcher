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
