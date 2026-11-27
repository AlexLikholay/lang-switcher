# 101 — Release pipeline [win]

| Field | Value |
|---|---|
| Milestone | M8 — Packaging, signing, release |
| Environment | `windows-local` (packaging/installer) |
| Size | M |
| Status | Todo |
| Blocked by | 054, 100 |
| Blocks | 103, 104 |

## Goal
A tagged commit produces a complete, verifiable GitHub Release automatically (ADR-0017).

## Scope
**In**
- GitHub Actions workflow on `v*` tags: build, all tests, quality gates (054), packs (046), Velopack package (100), SHA-256 checksums, third-party notices and pack licences, release notes draft; upload to GitHub Releases.
- A signing step behind a flag, disabled until 103 (the first release may be unsigned per ADR-0017).
- Pre-release tags (`-rc`) produce pre-releases.

**Out:** signing (103); winget (103).

## References
ARCHITECTURE §14; ADR-0017, ADR-0018.

## Projects and interfaces
`.github/workflows/release.yml`, `docs/release/`.

## Acceptance criteria
- [ ] A pre-release tag on a throwaway version produces a GitHub pre-release with installer, checksums and notices (link in the report), then is cleaned up.
- [ ] The release job fails if any test or quality gate fails (demonstrated).
- [ ] Artifacts are reproducible from the tag (checksums match a second run, or differences explained).

## Test plan
The workflow runs themselves (green and red); download-and-install smoke test of the produced installer.

## Definition of Done (CLAUDE.md)
- [ ] Acceptance criteria restated, tests listed, task list created
- [ ] Tests written first and observed failing for the right reason (red run)
- [ ] Smallest change that makes them pass
- [ ] `dotnet build -warnaserror` and `dotnet test` fully green on Windows incl. `RequiresDesktop`
- [ ] EvalHarness gates: enforced inside the release workflow; green
- [ ] Self-review against this ticket, ARCHITECTURE and CLAUDE.md; no dead code or untracked TODOs
- [ ] Docs updated (release docs, ticket status, ROADMAP board); commit message references `#101`
- [ ] Report: run links, deferred items, open questions
