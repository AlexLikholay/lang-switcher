# 106 — The undo window's length as a setting [win]

| Field | Value |
|---|---|
| Milestone | M7 — App, UI, onboarding |
| Environment | `windows-local` |
| Size | S |
| Status | Todo |
| Blocked by | 093, 105 |
| Blocks | 104 |

## Goal
The user chooses how long the undo window stays open, for example 5 s instead of 3 (the user's wish, 2026-12-21), in the
settings window, applied live.

## Scope
**In**
- `EngineSettings` and `UserSettings` get the length; 3 s stays the default. The range and step are asked of the user
  before code (proposed: 1 to 10 s, whole seconds) and recorded in 105's ADR or an amendment of it.
- The engine takes it through `Engine.ApplySettings` (093); `EngineConfiguration.Changed` compares it.
- A control on the Correction page; texts in en/ru/uk.
- An E2E test of 105's rule on Windows: Backspace then `.` keeps the correction, two Backspaces undo it.

**Out:** separate lengths per correction kind.

## References
ADR-0025 and 105's ADR; ARCHITECTURE §4.1 (live apply), §5.6, §10; ticket 093's notes.

## Projects and interfaces
`Core` (`EngineSettings`, undo window), `UserData`, `App` (`Settings/CorrectionPage`, `EngineConfiguration`), resx;
`Core.Tests`, `App.Tests`, `E2E.Tests`.

## Acceptance criteria
- [ ] The length set in the window applies at once, without a restart (Core and E2E).
- [ ] A stored value out of range is refused as other engine settings are (`AppDiagnostic.EngineSettingsInvalid`), and
      the window offers only the range.
- [ ] E2E: 105's two cases in a real control.

## Test plan
Core tests on fake time; `App.Tests` headless; `RequiresDesktop` E2E; repeated runs per `docs/TEST-STABILITY.md` §2.

## Definition of Done (CLAUDE.md)
- [ ] Acceptance criteria restated, tests listed, task list created
- [ ] Tests written first and observed failing for the right reason
- [ ] Smallest change that makes them pass
- [ ] `dotnet build -warnaserror` and `dotnet test` fully green on Windows incl. `RequiresDesktop`
- [ ] Self-review against this ticket, ARCHITECTURE and CLAUDE.md; no dead code or untracked TODOs
- [ ] Docs updated; commit message references `#106`
- [ ] Report: what was done, test counts, deferred items, open questions
