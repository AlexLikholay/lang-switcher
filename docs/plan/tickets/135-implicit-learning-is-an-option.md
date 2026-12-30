# 135 — Learning words from manual conversions is an option, off by default [win]

| Field | Value |
|---|---|
| Milestone | M7 — App, UI, onboarding |
| Environment | `windows-local` |
| Size | S |
| Status | Todo |
| Blocked by | 096 |
| Blocks | 104, 136 |

## Goal
No word joins the user's dictionary behind their back.

## Decision of the user (the manual round of 096, 2026-12-29 and 2026-12-30)
Two manual conversions of the same keys add a *learned* entry (ADR-0013). The user finds this hard to understand and hidden: words join without a word said. It becomes an option, off by default; adding a word openly is the ordinary way.

## Scope
**In**
- An ADR (amends 0013), accepted by the user before the code.
- An engine setting and a stored one, applied live; its control on the *Dictionary* page beside the learned words, whose note says what it does and that it is off.
- The learned entries there are stay and work with the option off, and can be deleted as today.

**Out:** the counters, which stay in memory only (ADR-0027); the rules of automatic exceptions, already options (ADR-0043).

## References
ADR-0013, 0027, 0043; ARCHITECTURE §5.6, §8, §10; tickets 028, 060, 061, 093, 096.

## Projects and interfaces
`Core` (`EngineSettings`, `Engine.EndCycle`), `UserData` (`UserSettings`), `App` (`DictionaryPage`, en/ru/uk texts).

## Acceptance criteria
- [ ] By default two manual conversions of one word add nothing; with the option on they do, at once, without a restart.
- [ ] The setting survives a restart and "delete all my data" returns it to off.

## Test plan
Core, UserData and App tests; the tests of learning (028) turn the option on.

## Definition of Done (CLAUDE.md)
- [ ] Acceptance criteria restated, tests listed, task list created
- [ ] Tests written first and observed failing for the right reason
- [ ] Smallest change that makes them pass
- [ ] `dotnet build -warnaserror` and `dotnet test` fully green on Windows incl. `RequiresDesktop`
- [ ] EvalHarness gates
- [ ] Self-review against this ticket, ARCHITECTURE and CLAUDE.md; no dead code or untracked TODOs
- [ ] Docs updated; commit message references `#135`
- [ ] Report: what was done, test counts, deferred items, open questions
