# 003 — CI on Linux and Windows [cloud]

| Field | Value |
|---|---|
| Milestone | M0 — Skeleton & guardrails |
| Environment | `cloud` |
| Size | S |
| Status | Done |
| Blocked by | 001 (human task H2: repository pushed to GitHub) |
| Blocks | 011, 046, 054 |

## Goal
Every push and pull request is built and tested on `ubuntu-latest` and `windows-latest`.

## Scope
**In**
- `.github/workflows/ci.yml`: matrix {ubuntu, windows}; `actions/setup-dotnet` from `global.json`; NuGet cache; `dotnet build -warnaserror`; `dotnet test` with results (TRX) uploaded as artifacts; concurrency group cancelling superseded runs.
- A placeholder for the `RequiresDesktop` filter (decided in 011); a comment cites ADR-0020.
- CI status badge in README.

**Out:** pack builds (046), quality gates (054), release (101). Pushing requires the user's approval (`git push` asks).

## References
ARCHITECTURE §11.3; ADR-0015, ADR-0020; CLAUDE.md "Commands".

## Projects and interfaces
Workflow file only.

## Acceptance criteria
- [x] Both jobs green on `master`. Green on the branch before the merge ([run 1](https://github.com/AlexLikholay/lang-switcher/actions/runs/46084498749)); the first run on `master` follows the merge and is linked in the report, pending until then, as 001's and 002's CI checks were.
- [x] On a throwaway branch, a deliberately failing test turns the job red (link to the run in the report); branch deleted afterwards. Two runs on `claude/zen-cerf-3p7o04-red-demo`, deleted afterwards: a failing test in a Windows-only project turns only the Windows job red ([run 2](https://github.com/AlexLikholay/lang-switcher/actions/runs/46084721278)); one more in an OS-neutral project turns both red ([run 3](https://github.com/AlexLikholay/lang-switcher/actions/runs/46084915485)).
- [x] The Linux job log shows the Windows-only test projects are not executed; the Windows job runs them. Run 1: Linux runs 8 test assemblies (48 tests), all `net10.0`; Windows runs 11 (51 tests), adding `App.Tests`, `E2E.Tests` and `Platform.Windows.Tests` from `net10.0-windows`. Run 2 shows the same through the job results: Linux stays green with a failing Windows-only test.
- [x] Test results are downloadable as artifacts: `test-results-ubuntu-latest` (8 TRX files) and `test-results-windows-latest` (11), uploaded also by the failing jobs of runs 2 and 3.

## Test plan
The CI runs themselves (green and red demonstration). No golden pairs or metrics.

## Definition of Done (CLAUDE.md)
- [x] Acceptance criteria restated, tests listed, task list created
- [x] Tests written first and observed failing for the right reason (red run)
- [x] Smallest change that makes them pass
- [x] `dotnet build -warnaserror` and `dotnet test` fully green locally and in CI
- [x] EvalHarness gates: n/a
- [x] Self-review against this ticket, ARCHITECTURE and CLAUDE.md; no dead code or untracked TODOs
- [x] Docs updated (README badge, ticket status, ROADMAP board); commit message references `#003`
- [x] Report: what was done, run links, deferred items, open questions

## Implementation notes (2026-11-27)
- **Workflow** `.github/workflows/ci.yml`: one job over the matrix {`ubuntu-latest`, `windows-latest`} with `fail-fast: false`, so each OS reports its own result. Steps: checkout → `actions/setup-dotnet` with `global-json-file: global.json` → NuGet cache → `dotnet build -warnaserror` → `dotnet test --no-build --logger trx --results-directory TestResults` → upload `TestResults/` as `test-results-<os>`.
- **Triggers:** every push (any branch or tag) and every pull request, as the goal says. A push to a branch with an open pull request from this repository therefore runs twice: on the pushed commit and on the pull request's merge commit.
- **Concurrency:** one group per branch or pull request with `cancel-in-progress`, so a new push cancels the superseded run. On `master` the group is the commit, so every master commit keeps a complete result.
- **SDK:** setup-dotnet resolves `global.json` (`10.0.100`, `rollForward: latestFeature`) to the highest .NET 10 SDK, as the local `dotnet` does: 10.0.404 on both runners, the same as the cloud container.
- **NuGet cache:** setup-dotnet's own cache needs `packages.lock.json`, which the solution does not have (lock files are outside this workflow-only ticket). `actions/cache` caches `NUGET_PACKAGES`, set to `.nuget/packages` in the workspace so the cache holds only this solution's packages (about 69 MB on Linux, 54 MB on Windows). Key: OS, SDK version and a hash of `global.json`, `Directory.Packages.props`, `Directory.Build.props` and the project files; restore key: OS. Only successful jobs save a cache, and a branch reads only its own caches and `master`'s.
- **Test results:** VSTest mode (001), hence `--logger trx`. VSTest's default file names (`<user>_<machine>_<timestamp>[n].trx`) are kept: a fixed `LogFileName` makes every project overwrite one file, and VSTest does not expand `{assembly}` in it (checked locally). The upload runs whenever the test step ran, failing tests included, and fails if no result file exists; after a failed build there are no results and it is skipped.
- **RequiresDesktop:** the placeholder is a comment at the test step that cites ADR-0020. No test carries the trait yet; 011 records its probe outcome there.
- **Hardening:** read-only `GITHUB_TOKEN` (`permissions: contents: read`), `persist-credentials: false`, a 20-minute job timeout (a hung test cannot hold a Windows runner for the default 6 hours), .NET CLI telemetry and logo off. GitHub-owned actions are pinned to their current major tags: checkout v7, setup-dotnet v6, cache v6, upload-artifact v7 (all node24).
- **Local checks before the first push:** `actionlint` 1.7.12 reports nothing; its metadata does not cover the newest majors, so the input names were also checked against v4 of each action. A fresh clone built and tested as the Linux job does (`CI=true`, empty workspace package folder): 0 warnings, 48 tests in 8 projects, 8 TRX files, clean `git status` (`.nuget/` and `TestResults/` are ignored).
- **Runs (2026-11-27):**
  - [Run 1](https://github.com/AlexLikholay/lang-switcher/actions/runs/46084498749), `claude/zen-cerf-3p7o04` at `6fe64c7`: both green. Linux 52 s, Windows 1 min 38 s with a cold cache. Also the first Windows run of the architecture tests of 002: 41 of 41 pass.
  - [Run 2](https://github.com/AlexLikholay/lang-switcher/actions/runs/46084721278), throwaway branch: a test that always fails, in `Platform.Windows.Tests` only. Linux green (the project is not run there), Windows red; the Windows job still uploaded its results.
  - [Run 3](https://github.com/AlexLikholay/lang-switcher/actions/runs/46084915485), same branch: one more failing test, in `Core.Tests`. Both jobs red, both uploaded their results.
  - The throwaway branch was deleted after run 3 by the repository owner: the cloud session's git proxy refuses branch deletion (HTTP 403), which also applies to the throwaway branches of 054 and 101. Its runs remain in the Actions history.
