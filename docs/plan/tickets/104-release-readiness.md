# 104 — v1 release readiness [win]

| Field | Value |
|---|---|
| Milestone | M8 — Packaging, signing, release |
| Environment | `windows-local` (manual checks in real applications) |
| Size | S |
| Status | Todo |
| Blocked by | 019, 036, 037, 038, 039, 054, 084, 087, 092, 095, 096, 098, 099, 101, 102, 105, 106, 107, 108, 109, 112, 113, 114, 115, 116, 117, 124, 126, 132, 133, 134, 135, 136, 137, 138, 139, 140 |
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
- **From 087 (ADR-0046):** on Windows 10, with a hint pending and after a sign-out, the icon changes, the tooltip has no words, and neither `HKCU\Control Panel\NotifyIconSettings` nor `TrayNotify`'s `IconStreams` holds them.

- **From 086 (2026-12-16):** the user database is at schema 2 (`typo_exceptions`). A build of an earlier schema sets a newer
- **From 090:** the privacy sentinel is `PrivacySentinelTests` (E2E); the forced crash is `AppProcessTests.AForcedCrash_…` (`--test`, stdin `crash <text>`). WER's `LocalDumps`, which an administrator may set under HKLM, are configured apart from the rest of WER (Windows' documentation): the exclusion cannot stop them; say so in the release notes or the privacy statement.
- **From 093's manual round (2026-12-21, decision of the user):** 036–039, 099 and 105–107 must be done before v1: the journal window and the tray icon, one-letter words in the pair, safe short words, the typo hint popup, undo on the second Backspace and its window's length, the longer journal.
- **From the manual round after 108 (2026-12-23, decision of the user):** 112–117 must be done before v1: short words an English
  abbreviation blocks, several short words in a row, Ukrainian greetings and chat phrases, the selected word into the dictionary,
  typos in neighbouring words and a smarter choice between typo fixes.
- **From 039 (ADR-0049):** the input gate now holds the boundary after 2 printable keys (it was 3), so the Space after every
  2-letter word waits for the decision; check in the manual round that typing short words feels no slower, and that listed
  short words (`щл␣` → `ok␣`, `yf␣` → `на␣`) convert in real applications, the first word of a chat message included. The
  `LF` line feed of technical text is no case the corpora hold (`lf␣` → `да␣`, kept by the user's decision).
- **From 019:** WER's `LocalDumps` key, present on some machines (an administrator's, or a product's such as Service Fabric's on `windows-latest`), turns local dumps on for every application, and the WER exclusion did not always stop them (3 of 200 forced crashes). The app's crash handler now ends the process without a crash (`TerminateProcess`, exit code 4), so an unhandled managed exception leaves no dump anywhere; a crash that never reaches the handler (a stack overflow, a fault inside the runtime) still goes to WER, where on such a machine a dump may be written. Say so in the release notes or the privacy statement, and check the sentinel on the installed build's forced crash.
  database aside (`user.db.newer-*`) and starts with empty user data, so a downgrade loses the user's data in the app (the
  file is kept): say so in the release notes, with "export your data first".

- **From 096 (2026-12-28):** About names each pack source's licence and attribution, not the full licence texts (SCOWL, Lebedev, MPL 1.1,
  CC BY-SA 4.0): settle with H5 whether they must ship too. `THIRD-PARTY-NOTICES.txt` is checked against the app's packages by a test.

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
