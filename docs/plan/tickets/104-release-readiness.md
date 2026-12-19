# 104 — v1 release readiness [win]

| Field | Value |
|---|---|
| Milestone | M8 — Packaging, signing, release |
| Environment | `windows-local` (manual checks in real applications) |
| Size | S |
| Status | Todo |
| Blocked by | 019, 054, 084, 087, 092, 095, 096, 098, 101, 102 |
| Blocks | 103 |

## Goal
A final, evidence-based go/no-go for the first public release.

## Scope
**In** — checklist with evidence links:
- All CI gates green on the release commit; EvalHarness report attached.
- Real-app matrix (098) re-run on the release candidate.
- Privacy audit: sentinel test (090) green on the installed build; manual review of the logs folder after a day of use; no network traffic with the update check off (verified with a network monitor).
- Performance budgets re-measured on the reference machine (memory, cold start, hook and decision latency).
- Licences: human task H5 (Lebedev) resolved, or the ru pack ships without that source; pack licences in About; third-party notices complete.
- Docs: README status and usage, ARCHITECTURE current, all ADRs indexed, release notes.
- Typo correction (ADR-0035): its gates green (084), its rows of the matrix (098), the sentinel test with hints (087).

- **From 086 (2026-12-16):** the user database is at schema 2 (`typo_exceptions`). A build of an earlier schema sets a newer
- **From 090:** the privacy sentinel is `PrivacySentinelTests` (E2E); the forced crash is `AppProcessTests.AForcedCrash_…` (`--test`, stdin `crash <text>`). WER's `LocalDumps`, which an administrator may set under HKLM, are configured apart from the rest of WER (Windows' documentation): the exclusion cannot stop them; say so in the release notes or the privacy statement.
- **From 019:** the forced-crash test found a dump of the app in `%LOCALAPPDATA%\CrashDumps` on `windows-latest` at 090's merge; 019 names why and decides what the app promises where Windows writes a dump regardless. Use its outcome for the release notes or the privacy statement.
  database aside (`user.db.newer-*`) and starts with empty user data, so a downgrade loses the user's data in the app (the
  file is kept): say so in the release notes, with "export your data first".

**Out:** signing (103, after the first release).

## References
ARCHITECTURE §2, §9, §11, §14; ADR-0011, ADR-0015, ADR-0017, ADR-0018, ADR-0023, ADR-0027.

## Projects and interfaces
`docs/release/v1-readiness.md`.

## Acceptance criteria
- [ ] Every checklist item has evidence (link, report, measurement) in `docs/release/v1-readiness.md`.
- [ ] Any failed item blocks the release and has a ticket.
- [ ] The user explicitly approves the go decision (recorded).

## Test plan
Re-run of automated suites and gates on the release candidate; manual protocols referenced above.

## Definition of Done (CLAUDE.md)
- [ ] Acceptance criteria restated, checklist listed, task list created
- [ ] Automated suites re-run first; failures investigated before anything else
- [ ] Smallest fixes only (each via its own ticket if non-trivial)
- [ ] `dotnet build -warnaserror` and `dotnet test` fully green on Windows incl. `RequiresDesktop`
- [ ] EvalHarness gates: run on the release candidate and green
- [ ] Self-review against this ticket, ARCHITECTURE and CLAUDE.md
- [ ] Docs updated (readiness report, README, ticket status, ROADMAP board); commit message references `#104`
- [ ] Report: go/no-go with evidence, open questions
