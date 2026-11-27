# 095 — Settings: app profiles and exclusions [win]

| Field | Value |
|---|---|
| Milestone | M7 — App, UI, onboarding |
| Environment | `windows-local` |
| Size | S |
| Status | Todo |
| Blocked by | 031, 093 |
| Blocks | 104 |

## Goal
Users can see the built-in app profiles and override them per application (ADR-0008, ADR-0024).

## Scope
**In**
- List of built-in profiles (read-only, overridable) and user overrides.
- Per app: `mode` (normal/strict/disabled), `verification` (required/preferred), `passwordUnknown` (block/allow, with a warning when set to allow).
- Pick a process from running applications or type its name.
- Overrides saved via the settings store and applied live.

**Out:** editing the built-in file itself.

## References
ARCHITECTURE §6, §10; ADR-0008, ADR-0010, ADR-0024.

## Projects and interfaces
`App` (profiles page), `App.Tests`.

## Acceptance criteria
- [ ] Overriding an app to `disabled` stops corrections there immediately (E2E).
- [ ] Setting `passwordUnknown: allow` requires a confirmation that explains the risk.
- [ ] Removing an override restores the built-in behaviour.
- [ ] Strings localised.

## Test plan
`App.Tests`; `RequiresDesktop` E2E for live application.

## Definition of Done (CLAUDE.md)
- [ ] Acceptance criteria restated, tests listed, task list created
- [ ] Tests written first and observed failing for the right reason
- [ ] Smallest change that makes them pass
- [ ] `dotnet build -warnaserror` and `dotnet test` fully green on Windows incl. `RequiresDesktop`
- [ ] EvalHarness gates: n/a
- [ ] Self-review against this ticket, ARCHITECTURE and CLAUDE.md; no dead code or untracked TODOs
- [ ] Docs updated (ticket status, ROADMAP board); commit message references `#095`
- [ ] Report: what was done, test counts, deferred items, open questions
