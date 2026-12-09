# 054 — CI quality gates [cloud]

| Field | Value |
|---|---|
| Milestone | M4 — EvalHarness, calibration, CI gates |
| Environment | `cloud` |
| Size | S |
| Status | Done |
| Blocked by | 003, 046, 052, 053, 055, 056, 058, 059 |
| Blocks | 084, 101, 104 |

## Goal
CI fails on any breach of the ADR-0023 gates: FP, wrong-language rate, correctable recall, absolute budgets, and > 20 % performance regression.

## Scope
**In**
- CI job on pull requests and `master`: build packs (cached), fetch corpora (cached), run EvalHarness on the gate split and the regression set, run the perf comparator; publish the report as an artifact and a job summary.
- Fail conditions exactly as ADR-0023.
- Document in the workflow that the job should be required for merging (human task H8).
- **From 046:** the packs are built in the Linux job of `ci.yml` (steps "Cache the pack sources" … "Upload the language packs"): the source cache `data/downloads/` is keyed by the source manifests, the builder runs in Release (about 6 s, 17 s and 29 s for en, ru, uk in the cloud container), a second build is compared by SHA-256, and `report` validates them. Reuse those steps (or the `language-packs` artifact) rather than building the packs again.
- **From 050:** `eval run --corpus <dir> --packs <dir> --thresholds data/thresholds/thresholds.json --split gate --out <dir> --golden tests/golden/golden-pairs.tsv --regression data/eval/regression` (`tools/EvalHarness/README.md`) writes `report.json` (the gate's input: per language `falsePositivesPer10k`, per direction `wrongPer10k` and `recallPercent`, `null` where nothing was counted) and `report.md` (for the job summary); it exits 0 whatever the metrics, so the gate reads the JSON. The golden suite's differences on the real packs are a review list, not a failure; the regression set's are failures. Throughput is in ticket 050's notes.
- **From 051:** the gate's corpus is fetched, not committed: `eval fetch --manifests data/eval/corpora --out eval/corpora` downloads about 140 MB from `en/ru/uk.wikipedia.org`, `raw.githubusercontent.com` and `object.pouta.csc.fi` into the source cache `data/downloads/` (cache it under a key of the manifests' hashes, as 046 caches the pack sources; `--offline` then reads the cache only). The gate split of the fetched corpora holds 243k–284k clean words per language; `report.md`'s clean table has a new `Switched` column, `report.json` a `switched` count. The authored sets (`data/eval/authored`) are committed and run as a corpus of their own: decide whether the gate covers them. CI already runs `eval check --manifests data/eval/corpora` (the licence policy of the corpus manifests) on every push.

- **From 052:** `data/thresholds/thresholds.json` is calibrated (format 2 with its provenance); `eval run --set normal.verified|normal.unverified|strict.verified|strict.unverified|pair` measures each set (`inputs.set` in `report.json`; `pair`'s false positives are the `Pair.Converted` counter of clean text). At the calibrated thresholds the gate split misses three targets (ticket 052's report): recall uk→ru 67.7 %, ru→uk 75.4 %, en→uk 88.7 %; wrong-language en→uk 1.41 per 10k; FP of the stricter sets uk 0.41 per 10k (target 0.33). 055 and 056 work on them, so this gate is blocked by them: it would fail on `master` today. The authored sets have no false positive at these thresholds.

- **From 055 (2026-12-08):** ADR-0036 leaves a word of another enabled language as typed
  (`NoAction(OtherLanguageWord)`); the report's correctable classes gain `OtherLanguageWord`. Recalibrated:
  `charModel` 1.5, `act` 12.5 (`pair` 12.75), `margin` 9.25. On the gate split the targets still missed: recall
  uk→ru 72.9 %, ru→uk 79.2 %, en→uk 89.6 %; wrong-language en→uk 1.62 per 10k; FP of the stricter sets uk 0.45 per
  10k (target 0.33). Wrong-language uk→ru and ru→uk are 0 and 0.08. Still blocked by 056 (and 058).

- **From 056 (2026-12-08):** ru and uk frequencies now come from wordfreq (ADR-0037; new pack SHA-256s, `docs/packs/README.md`).
  Recalibrated: `charModel` 0.5, `contextPrior` 4, `act` 11 (`pair` 11.25), `margin` 4.5 (`pair` 5). On the gate split
  the targets still missed: recall uk→ru 76.0 %, ru→uk 86.0 %; wrong-language en→uk 1.29 per 10k; FP of the stricter
  sets uk 0.41 per 10k (target 0.33). en→uk recall is 96.7 %. The authored sets have no FP. Still blocked by 058.
  `perf-check` on the new packs ([run 48172083801](https://github.com/AlexLikholay/lang-switcher/actions/runs/48172083801))
  would fail on `lexiconLookup.mean` +28.9 % against the baseline; on one machine the packs cost 5–7 %, so the rest is
  the runner (ticket 056's notes). Decide on the baseline before making the comparator a gate (decision of 2026-12-08:
  not re-measured in 056): measure the runners' spread first (several CI runs of one commit), then choose how the
  baseline is taken (the median of several runs, or base and head measured in one job); a method other than ADR-0023's
  needs an ADR. The targets 056 left open are ticket 059's, which this gate now waits for.
- **From 057 (2026-12-09):** the fake platform holds a user's switch during a hold in its place (it took effect at once);
  thresholds unchanged, `eval calibrate` repeats at the second recording. On the gate split FP uk 0.41 → 0.25 per 10k
  (6 FP), every set: the stricter sets' uk target is met; every other metric is unchanged.
- **From 058 (2026-12-09):** the packs carry spelling variants (new SHA-256s of all three, `docs/packs/README.md`;
  the ru and en lexicon and character-model sections are unchanged). Recalibrated: the same thresholds, only the
  provenance's pack hashes changed. The gate split is within a few tokens of 057's (FP uk 0.2465, recall uk→ru
  75.97 %, ru→uk 86.06 %, wrong-language en→uk 1.29). The regression set gained `spelling-variants.tsv` (37 cases, 0
  failures); its case decides with `thresholds=lowest`.
- **From 059 (2026-12-09):** ADR-0038 (a shared word labels nothing; an unseen twin against a strong history does not
  convert; the calibrator searches under 80 % of each target, version `059.1`). Recalibrated: `charModel` 2,
  `contextPrior` 6; `normal.verified` 10.75 / 5.5, the stricter sets 13 / 5.5, `pair` 14.25 / 6.25. Every ADR-0023
  target is met on the gate split, every set: FP `normal.verified` en 0.14, ru 0.04, uk 0.33 per 10k; the stricter sets
  en 0.14, uk 0.25; recall ≥ 96.27 % (`normal.verified`, lowest uk→ru) and ≥ 92.31 % (the stricter sets, uk→ru); wrong
  ≤ 0.62 per 10k (en→uk). The gate's margins are thin where they are: recall uk→ru of the stricter sets (2.3 points) and
  FP uk of `normal.verified` (0.33 of 1). Regression set 37 cases, 0 failures (8 shared words now expect `SharedWord`).
  `eval misses` lists the tokens behind a failed gate (ticket 059). No blocker left but 059's PR.

- **From 053:** CI's Linux job already fetches the corpora (cache `artifacts/eval-sources`, keyed by the corpus
  manifests; a 429 retried) and runs `eval perf … --runner-class github-ubuntu-latest --runs 7 --out artifacts/perf`
  (step "Measure performance", artifact `perf`), then `eval perf-check --baseline data/perf/baseline.json --current
  artifacts/perf/perf.json --out artifacts/perf/perf-check.md` with its exit code ignored: make that exit code fail the
  job (3: a metric more than 20 % above the baseline or the decision's p99 at or above 5 ms; 1: another runner class or a
  missing metric). For the red demonstration a temporary spin in `Engine` around `EngineMetric.Decision` and in
  `LexiconSection`'s lookup made the comparator fail in the cloud (ticket 053's notes). Reuse the fetched `eval/corpora`
  for the gate's `eval run`.

- **From ADR-0035 (2026-12-08):** 058 changes the packs (spelling variants) and re-runs calibration, so this gate
  waits for it. The typo-correction gates are added to this job by 084.

**Out:** changing thresholds (052); typo-correction gates (084).

## References
ARCHITECTURE §11.1; ADR-0015, ADR-0023; CLAUDE.md (never loosen gates).

## Projects and interfaces
`.github/workflows/`, `tools/EvalHarness`.

## Acceptance criteria
- [x] Gate job green on `master` (green on the branch; on `master` after the merge).
- [x] On a throwaway branch: lowered thresholds → job fails on FP; an injected slowdown → job fails on perf (run links in the report; branch deleted: by the user, as the session cannot delete remote branches).
- [x] Report visible in the job summary (metrics per set and direction).

## Test plan
The CI runs themselves (green, and two red demonstrations).

## Definition of Done (CLAUDE.md)
- [x] Acceptance criteria restated, tests listed, task list created
- [x] Tests written first and observed failing for the right reason (red runs)
- [x] Smallest change that makes them pass
- [x] `dotnet build -warnaserror` and `dotnet test` fully green (no skipped tests)
- [x] EvalHarness gates: enforced by this ticket; green on `master`
- [x] Self-review against this ticket, ARCHITECTURE and CLAUDE.md; no dead code or untracked TODOs
- [x] Docs updated (ticket status, ROADMAP board); commit message references `#054`
- [x] Report: run links, deferred items, open questions

## Implementation notes (2026-12-09)
- **Runner spread, measured first** (the decision 056 left here): the `perf` artifacts of 12 CI runs of one day on the same
  packs, thresholds and engine code against ticket 053's `data/perf/baseline.json`: `decision.p50` −38.6 … +3.6 %,
  `decision.p99` −28.5 … +15.4 %, `lexiconLookup.mean` −33.8 … +16.2 %, `packOpen.uk` −12.9 … +31.6 % (run 48350939558
  would have failed with no change). Hosted runners of one class differ by about 40 % in speed; no baseline taken from
  other runs removes that. In the cloud container two runs of one commit, one after the other, differed by up to 25 %
  (`lexiconLookup.mean`), so a reference and a head measured once each were not enough either.
- **Decided** (with the user; ADR-0039, amends ADR-0023): the perf gate measures the *perf reference*
  (`data/perf/reference.json`, now `cec9062`, master when the gate was made) in the same job as the head, in three pairs
  taken in turn (reference first, head first, reference first; 3 rounds each after a warm-up), and `eval perf-check` takes
  each metric's change as the median of the pairs' changes (new: comma-separated lists of `perf.json` files). The
  reference moves only by a deliberate commit (`data/perf/README.md`); `data/perf/baseline.json` and its test are removed
  (`RepositoryPerfReferenceTests` checks the new file). The quality gate is `normal.verified` (ADR-0023) plus the
  regression set; the authored sets are gated on FP alone; the stricter sets and `pair` are reported, not gated.
- **`eval gate`** (new, `QualityGate.cs`, 13 tests written first and seen failing): reads the `report.json` of the corpora
  (with the regression set) and of the authored sets, refuses another set or split, a missing regression set or a
  missing language or direction (exit 1), checks every limit on the counts, fails a rate with nothing counted, and writes
  a Markdown table (exit 3 on a failure). Paired `perf-check`: 5 tests written first.
- **CI** (`.github/workflows/ci.yml`): the packs moved out of the Linux test job into `Language packs`; on its artifact,
  `Quality gate (<set>)` (a matrix of the five sets, about 2.5–3 min each, with the corpus fetch cached) and `Perf gate`
  (about 5.3 min: the reference's EvalHarness and packs, the packs cached by the commit, and six perf runs). Each writes its
  verdict and reports to the job summary and uploads them (`eval-<set>`, `perf`). The workflow's header names the jobs H8
  should require. The whole run took 7.3 min of wall time.
- **A/A** (the reference and the head have the same engine): run
  [48375817713](https://github.com/AlexLikholay/lang-switcher/actions/runs/48375817713) at most +6.2 %
  (`charModelQuery.mean`), run [48376090454](https://github.com/AlexLikholay/lang-switcher/actions/runs/48376090454) at
  most +7.3 % (`packOpen.ru`); in the cloud container, three pairs at most −8.4 %.
- **Red runs** on the throwaway branch `claude/054-red-demo`:
  - lowered thresholds (`normal.verified` act 3, margin 1), run
    [48376090454](https://github.com/AlexLikholay/lang-switcher/actions/runs/48376090454) on `3f4c8c3`: only
    `Quality gate (normal.verified)` failed: FP en 2.29 per 10k (corpora) and 15.74 (authored), wrong-language en→ru 1.27 and
    en→uk 15.79; every other job green;
  - an injected slowdown (30 % of each decision's time spun before `EngineMetric.Decision` is recorded, each lexicon
    lookup done twice), run [48378010311](https://github.com/AlexLikholay/lang-switcher/actions/runs/48378010311) on
    `a6bdc1c`: only `Perf gate` failed: decision p50 +48.8 %, p99 +47.3 %, lexicon lookup +79.1 %; the other metrics within
    1.2 %; every other job green.
- **Gate split** at the committed thresholds (the green run, as ticket 059's): FP en 0.14, ru 0.04, uk 0.33 per 10k;
  wrong-language ≤ 0.62 per 10k (en→uk); recall ≥ 96.27 % (uk→ru); regression set 0 failures of 37; authored sets no FP.
- **CI:** [run 48379781126](https://github.com/AlexLikholay/lang-switcher/actions/runs/48379781126) (push) on `63dda4e`:
  every job green (tests: Linux 2.6 min, Windows 2.0 min; `Language packs` 1.7 min; quality gates 2.4–4.4 min; `Perf gate`
  3.7 min, A/A within −3.2 … 0.0 %); on `ubuntu-latest` 2612 tests in 8 projects, on `windows-latest` 3050 in 11, none
  failed or skipped.
- **Open for later tickets:** 084 (the typo gates in this job; note there); H8 (make `Language packs`, `Quality gate
  (normal.verified)`, `Perf gate` and both test jobs required); 101 runs these gates in the release workflow.
- **Open questions:** none.

