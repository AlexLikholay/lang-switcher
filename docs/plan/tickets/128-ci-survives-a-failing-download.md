# 128 — CI survives a server that fails for a while [cloud]

| Field | Value |
|---|---|
| Milestone | M0 — Skeleton & guardrails |
| Environment | `cloud` |
| Size | S |
| Status | Done |
| Blocked by | 046 |
| Blocks | – |

## Goal
A `503` of `raw.githubusercontent.com` that lasts up to about two minutes fails no CI run, and a pack that cannot be built fails the step that builds it.

## Found (2026-12-25, in the pull request of ticket 118)
- `Language packs` failed twice on unchanged code ([51753976405](https://github.com/AlexLikholay/lang-switcher/actions/runs/51753976405), [51782413448](https://github.com/AlexLikholay/lang-switcher/actions/runs/51782413448)): the
  Hunspell dictionaries answered 503. The gates were skipped with it. The reference check of ticket 044 failed the same way in [51782408435](https://github.com/AlexLikholay/lang-switcher/actions/runs/51782408435), and once in ticket 123.
- The builder gave up at the first answer; `compare.sh` tried again for a few seconds only and downloaded its dictionaries in every run.
- The cache of the pack sources has a key made of all manifests, so a change of `en.json` alone downloaded everything again.
- The build step pipes into `tee` without `pipefail`: it passed without its packs, and the next step failed with "the build is offline".

## Scope
**In:** retries with waits in the builder's downloader and in `compare.sh`; the caches; `pipefail` in the build step.
**Out:** a mirror of the sources; `perf-rate.yml` (a change of it starts 80 jobs; the builder's retries reach it anyway).

## References
ADR-0012, 0018; ARCHITECTURE §7.3; `data/sources/README.md`; tickets 043, 044, 046, 123.

## Acceptance criteria
- [x] A download that fails for the moment is tried again, any other answer is final: `SourceCacheTests`.
- [x] A checksum is still checked on every file, downloaded or cached. Nothing in that check changed.
- [x] The step that builds the packs fails when a pack cannot be built.
- [x] CI is green.

## Test plan
`SourceCacheTests` on a handler that fails; `curl` and `pipefail` tried by hand; CI.

## Definition of Done (CLAUDE.md)
- [x] Acceptance criteria restated, tests listed, task list created
- [x] Tests written first and observed failing for the right reason
- [x] Smallest change that makes them pass
- [x] `dotnet build -warnaserror` and `dotnet test` fully green
- [x] Self-review against this ticket, ARCHITECTURE and CLAUDE.md; no dead code or untracked TODOs
- [x] Docs updated; commit message references `#128`
- [x] Report: what was done, test counts, deferred items, open questions

## Implementation notes (2026-12-25)
- **`SourceCache`:** 408, 429, a 5xx status and no answer are tried again after 2, 8, 20, 40 and 60 s (130 s in all, 6 attempts). `eval fetch` downloads through it, so it gains the same. An answer that breaks off in the
  middle of a file is not tried again.
- **`compare.sh`:** 7 retries of `curl` after 1 to 64 s.
- **CI:** the reference dictionaries are cached; the pack sources fall back to the newest earlier cache, whose files are found by their SHA-256; `set -o pipefail`.
- An outage longer than two minutes still fails a run whose files are in no cache.
- **Tests:** 4336 on Linux in 8 projects (4329 before), none failed or skipped. The new tests did not compile before the code; with the retries taken out 6 of them fail.
- **Checked by mutation:** 4 in `SourceCache`, each failing a test. By hand: `curl` got its file after four 503 of a local server; without `pipefail` a failing build before `tee` went on, with it the script ends.
- **Stability self-check** (`docs/TEST-STABILITY.md` §1): the tests give the cache a wait that returns at once; no timer, thread or wall clock: no check applies. **Repeated runs** (§2): LangPackBuilder.Tests 10 of 10 with
  EvalHarness.Tests beside them.
- **CI:** [run 51783883185](https://github.com/AlexLikholay/lang-switcher/actions/runs/51783883185) (push) on `a549115`: all 9 jobs green (both test jobs, packs, the five quality gates, perf gate); 5428 tests in 11 projects on
  `windows-latest`, 4336 in 8 on `ubuntu-latest`, none failed or skipped. It saved the first cache of the reference dictionaries. `master` with ticket 118 was merged after it; the pull request's run covers the two together.
