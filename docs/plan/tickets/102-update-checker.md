# 102 — Opt-in update checker [win]

| Field | Value |
|---|---|
| Milestone | M8 — Packaging, signing, release |
| Environment | `windows-local` (touches `App`) |
| Size | S |
| Status | Todo |
| Blocked by | 100 |
| Blocks | 104 |

## Goal
The only networked component: an isolated, opt-in check for new versions, notification only by default (ADR-0011, ADR-0017).

## Scope
**In**
- `LangSwitcher.Updates`: query GitHub Releases through Velopack's update manager; returns "new version available" with version and link.
- Off by default; enabled only by the user (onboarding or settings). Notification only; downloading/applying (delta updates) only if the user enables it separately.
- No other network calls anywhere; nothing typed or stored is sent.

**Out:** —

## References
ARCHITECTURE §9, §14; ADR-0011, ADR-0017, ADR-0020.

## Projects and interfaces
`src/LangSwitcher.Updates`, `tests/LangSwitcher.Updates.Tests`, `App` (wiring, tray notification).

## Acceptance criteria
- [ ] With the setting off, no network connection is attempted (test with a fake HTTP handler asserting zero calls; architecture rule: only `Updates` uses `System.Net.*`).
- [ ] With the setting on, a newer release produces a notification; same or older → nothing.
- [ ] Network failure → silent, diagnostic counted, no retry storm.
- [ ] Requests carry no user data beyond what the update protocol requires (reviewed and listed in the report).

## Test plan
`Updates.Tests` with a fake HTTP handler; architecture test; manual check against a real pre-release.

## Definition of Done (CLAUDE.md)
- [ ] Acceptance criteria restated, tests listed, task list created
- [ ] Tests written first and observed failing for the right reason
- [ ] Smallest change that makes them pass
- [ ] `dotnet build -warnaserror` and `dotnet test` fully green on Windows incl. `RequiresDesktop`
- [ ] EvalHarness gates: n/a
- [ ] Self-review against this ticket, ARCHITECTURE and CLAUDE.md; no dead code or untracked TODOs
- [ ] Docs updated (ticket status, ROADMAP board); commit message references `#102`
- [ ] Report: what was done, test counts, deferred items, open questions
