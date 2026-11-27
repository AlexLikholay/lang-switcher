# 054 — CI quality gates [cloud]

| Field | Value |
|---|---|
| Milestone | M4 — EvalHarness, calibration, CI gates |
| Environment | `cloud` |
| Size | S |
| Status | Todo |
| Blocked by | 003, 046, 052, 053 |
| Blocks | 101, 104 |

## Goal
CI fails on any breach of the ADR-0023 gates: FP, wrong-language rate, correctable recall, absolute budgets, and > 20 % performance regression.

## Scope
**In**
- CI job on pull requests and `master`: build packs (cached), fetch corpora (cached), run EvalHarness on the gate split and the regression set, run the perf comparator; publish the report as an artifact and a job summary.
- Fail conditions exactly as ADR-0023.
- Document in the workflow that the job should be required for merging (human task H8).

**Out:** changing thresholds (052).

## References
ARCHITECTURE §11.1; ADR-0015, ADR-0023; CLAUDE.md (never loosen gates).

## Projects and interfaces
`.github/workflows/`, `tools/EvalHarness`.

## Acceptance criteria
- [ ] Gate job green on `master`.
- [ ] On a throwaway branch: lowered thresholds → job fails on FP; an injected slowdown → job fails on perf (run links in the report; branch deleted).
- [ ] Report visible in the job summary (metrics per set and direction).

## Test plan
The CI runs themselves (green, and two red demonstrations).

## Definition of Done (CLAUDE.md)
- [ ] Acceptance criteria restated, tests listed, task list created
- [ ] Tests written first and observed failing for the right reason (red runs)
- [ ] Smallest change that makes them pass
- [ ] `dotnet build -warnaserror` and `dotnet test` fully green (no skipped tests)
- [ ] EvalHarness gates: enforced by this ticket; green on `master`
- [ ] Self-review against this ticket, ARCHITECTURE and CLAUDE.md; no dead code or untracked TODOs
- [ ] Docs updated (ticket status, ROADMAP board); commit message references `#054`
- [ ] Report: run links, deferred items, open questions
