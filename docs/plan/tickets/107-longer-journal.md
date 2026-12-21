# 107 — A longer correction journal, its size and Clear [win]

| Field | Value |
|---|---|
| Milestone | M7 — App, UI, onboarding |
| Environment | `windows-local` |
| Size | M |
| Status | Todo |
| Blocked by | 092, 093 |
| Blocks | 104 |

## Goal
The journal keeps up to 500 corrections since the app started instead of the last 20, the user can clear it, and can
choose its size in the settings (the user's decision, 2026-12-21). It stays in memory only.

## Scope
**In**
- A new ADR amending ADR-0011 (and the "20 entries" of ADR-0029, ARCHITECTURE §5.5 and §9), written first and accepted by
  the user. It weighs what a longer journal exposes: typed text held in memory longer, and shown to anyone who opens the
  journal; ADR-0029 already keeps crash dumps out of WER.
- Core: the journal's capacity is an engine setting, applied live; a smaller size drops the oldest entries; a *clear*
  command (engine input) empties it.
- Settings: the size on a settings page (the choices asked of the user before code; proposed 20, 100, 500, default
  500); texts in en/ru/uk.
- Journal window: a Clear button; the list stays usable with 500 rows.

**Out:** keeping the journal across restarts (never: ADR-0011, 0027).

## References
ADR-0011, 0027, 0028, 0029; ARCHITECTURE §5.5, §9, §10; tickets 026, 092, 093.

## Projects and interfaces
`Core` (`CorrectionJournal`, `EngineSettings`, an engine input), `UserData`, `App` (journal window, a settings page,
`EngineConfiguration`), resx. `CorrectionJournalTests.TheJournal_HasNoPersistenceApi` keeps holding.

## Acceptance criteria
- [ ] The ADR, accepted by the user.
- [ ] The journal keeps the last N corrections for each allowed N; changing N applies at once and keeps the newest.
- [ ] Clear empties the journal and the window; the engine's undo window is unaffected.
- [ ] No persistence API (the existing test unchanged); typed text never logged (privacy sentinel).
- [ ] The window with 500 rows opens and scrolls without a visible delay (a measured budget in the notes).

## Test plan
Core tests; `App.Tests` headless; an E2E test for Clear; repeated runs per `docs/TEST-STABILITY.md` §2.

## Definition of Done (CLAUDE.md)
- [ ] Acceptance criteria restated, tests listed, task list created
- [ ] Tests written first and observed failing for the right reason
- [ ] Smallest change that makes them pass
- [ ] `dotnet build -warnaserror` and `dotnet test` fully green on Windows incl. `RequiresDesktop`
- [ ] Self-review against this ticket, ARCHITECTURE and CLAUDE.md; no dead code or untracked TODOs
- [ ] Docs updated; commit message references `#107`
- [ ] Report: what was done, test counts, deferred items, open questions
