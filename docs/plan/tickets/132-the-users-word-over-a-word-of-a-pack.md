# 132 — The user's word may outweigh a word of a pack [win]

| Field | Value |
|---|---|
| Milestone | M7 — App, UI, onboarding |
| Environment | `windows-local` |
| Size | M |
| Status | Todo |
| Blocked by | 096 |
| Blocks | 104, 136 |

## Goal
A word the user added by hand does what the user expects of it: where they say so, it wins against a real word typed by the same keys, and it tells the layout.

## Found (the manual round of 096, 2026-12-29; reproduced on the engine with the real packs)
- **A.** `цуві` added as Ukrainian; `weds␣` on US stays: `weds` is a word of the en pack (class 9), and the veto holds against a user's word (ADR-0043, ADR-0066: no boost for a blocked word).
- **B.** `кава` added as Russian, a word of the uk pack as well: `rfdf␣` becomes `кава`, but the layout stays US, as the text is one of two languages (ADR-0026), until the history or the last
  manual layout tells which. Enter ends that say (ADR-0062). Without the user's word the layout did switch, to Ukrainian: adding the word made it worse.

## Decisions of the user (2026-12-30)
- **A:** a check box beside a word of the dictionary. On: the word outweighs the pack's word, and the user is warned which real word it may spoil, by name (`weds`). Off: the ordinary rules, and the app says so openly.
- **B:** where nothing else tells the language, the one the user added the word to decides.

## Scope
**In**
- An ADR first (amends 0043, 0066 for A, 0026 for B), accepted by the user before the code.
- Core: A at the veto and at a word of another enabled language; B as the last step of the tie-break, after the history and the last manual layout. Exceptions, the token filter, password fields and verification hold as before.
- `UserData`: the choice stored with the entry (a migration of the schema), exported and imported (an optional field; files of format 1 are read as before).
- App: the box in the dictionary's rows and where a word is added; the real words named are found by typing the word's keys in the other usable layouts and looking each result up in its pack.

**Out:** learned entries (135); words of two letters or fewer, unless the ADR takes them in.

## To settle in the ADR (proposed)
- The box is off by default, and shown only where there is a real word to spoil: elsewhere it would change nothing. The page then says that the word always works.
- Whether a word added from the tray or by a hotkey only names the clash and points to the settings (proposed), or asks at once.
- Where both `weds` and `цуві` are the user's own words, what was typed stays.
- A word the user turned on is no false positive (ADR-0043), but measure how often the real words it spoils come in clean text, so that the warning is honest.

## References
ADR-0005, 0013, 0026, 0043, 0062, 0066, 0073; ARCHITECTURE §5.4, §8, §10; tickets 033, 060, 062, 096, 115, 123.

## Projects and interfaces
`Core` (`DecisionPolicy`, `ScoredToken`, `IUserStore`), `UserData`, `App`; Core, UserData, App and E2E tests.

## Acceptance criteria
- [ ] With the box on `weds␣` becomes `цуві␣` and the layout Ukrainian; with it off it stays, and the page says why, naming `weds`.
- [ ] `rfdf␣` with `кава` added as Russian switches to Russian where nothing else tells the language; a history of Ukrainian still wins.
- [ ] The choice survives a restart, an export and an import; an old database and an old file are read.
- [ ] Without user data every decision is as before (EvalHarness: no change).

## Test plan
Core tests on the fake platform, golden cases, UserData migration and round trip, `App.Tests`; repeated runs per `docs/TEST-STABILITY.md` §2.

## Definition of Done (CLAUDE.md)
- [ ] Acceptance criteria restated, tests listed, task list created
- [ ] Tests written first and observed failing for the right reason
- [ ] Smallest change that makes them pass
- [ ] `dotnet build -warnaserror` and `dotnet test` fully green on Windows incl. `RequiresDesktop`
- [ ] EvalHarness gates
- [ ] Self-review against this ticket, ARCHITECTURE and CLAUDE.md; no dead code or untracked TODOs
- [ ] Docs updated; commit message references `#132`
- [ ] Report: what was done, test counts, deferred items, open questions
