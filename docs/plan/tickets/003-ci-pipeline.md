# 003 — CI on Linux and Windows [cloud]

| Field | Value |
|---|---|
| Milestone | M0 — Skeleton & guardrails |
| Environment | `cloud` |
| Size | S |
| Status | Todo |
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
- [ ] Both jobs green on `master`.
- [ ] On a throwaway branch, a deliberately failing test turns the job red (link to the run in the report); branch deleted afterwards.
- [ ] The Linux job log shows the Windows-only test projects are not executed; the Windows job runs them.
- [ ] Test results are downloadable as artifacts.

## Test plan
The CI runs themselves (green and red demonstration). No golden pairs or metrics.

## Definition of Done (CLAUDE.md)
- [ ] Acceptance criteria restated, tests listed, task list created
- [ ] Tests written first and observed failing for the right reason (red run)
- [ ] Smallest change that makes them pass
- [ ] `dotnet build -warnaserror` and `dotnet test` fully green locally and in CI
- [ ] EvalHarness gates: n/a
- [ ] Self-review against this ticket, ARCHITECTURE and CLAUDE.md; no dead code or untracked TODOs
- [ ] Docs updated (README badge, ticket status, ROADMAP board); commit message references `#003`
- [ ] Report: what was done, run links, deferred items, open questions
