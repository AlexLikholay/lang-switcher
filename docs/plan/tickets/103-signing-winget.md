# 103 — Code signing and winget [win]

| Field | Value |
|---|---|
| Milestone | M8 — Packaging, signing, release |
| Environment | `windows-local` (packaging/installer) |
| Size | S |
| Status | Todo |
| Blocked by | 101, 104 (human task H7: SignPath Foundation application approved) |
| Blocks | — |

## Goal
Signed releases (mandatory before broad promotion: keylogger-like AV heuristics) and a winget package (ADR-0017).

## Scope
**In**
- Enable the signing step of the release workflow with SignPath Foundation (after the first release, as the programme requires).
- Verify signatures of the executable and the installer (`signtool verify /pa`).
- winget manifest for the signed release; submission PR prepared (submitting is the user's action).
- Note in README: how to verify the signature and checksums.

**Out:** —

## References
ARCHITECTURE §14, §16; ADR-0002, ADR-0017.

## Projects and interfaces
`.github/workflows/release.yml`, `docs/release/SIGNING.md`, winget manifest.

## Acceptance criteria
- [ ] A signed pre-release passes `signtool verify` for the executable and the installer.
- [ ] The winget manifest validates locally (`winget validate`) and installs the signed build in a clean VM.
- [ ] SmartScreen/Defender behaviour on a clean VM recorded (RISKS R15).

## Test plan
Signature verification; winget validation and install in a VM; AV/SmartScreen observation.

## Definition of Done (CLAUDE.md)
- [ ] Acceptance criteria restated, tests listed, task list created
- [ ] Verification steps defined first and observed failing on an unsigned build
- [ ] Smallest change that makes them pass
- [ ] `dotnet build -warnaserror` and `dotnet test` fully green on Windows incl. `RequiresDesktop`
- [ ] EvalHarness gates: run in the release workflow; green
- [ ] Self-review against this ticket, ARCHITECTURE and CLAUDE.md
- [ ] Docs updated (SIGNING.md, README, RISKS, ticket status, ROADMAP board); commit message references `#103`
- [ ] Report: verification output, VM results, open questions
