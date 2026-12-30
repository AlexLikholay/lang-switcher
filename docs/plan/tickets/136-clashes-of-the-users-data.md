# 136 — Look for more clashes of the user's words and exceptions [cloud]

| Field | Value |
|---|---|
| Milestone | M7 — App, UI, onboarding |
| Environment | `cloud` |
| Size | M |
| Status | Todo |
| Blocked by | 132, 133, 135 |
| Blocks | 104 |

## Goal
Find the cases like those of 096's round before users do: where a word, an exception or a typo exception of the user's does not do what the settings say (wish of the user, 2026-12-29).

## Scope
**In**
- A systematic run on the engine with the real packs: for a sample of words of each pack and of words no pack has, each kind of the user's data (a word with and without 132's box, an exception, a typo exception, two of them at once),
  each layout typed in, each typo mode, a history of each language and none. The settings' texts, turned into rules, are the oracle: a user's word is never converted away; its keys in another layout convert to it
  but for the cases the page names; an exception stays as typed, without a hint; removing a record brings the first behaviour back.
- The neighbours: the retroactive pair, a mistyped word before a converted one, a moved Space, short words, twins of Russian and Ukrainian, capitals, apostrophes, disabled languages, a layout removed.
- Each kind of clash found: a golden case, and a fix here where it is small, else a ticket of its own put to the user.

**Out:** decisions without user data, which the gates of EvalHarness measure.

## References
ADR-0013, 0035, 0043, 0066, 0070, 0072, 0073, 0076; `tests/golden/README.md`; tickets 050, 096, 132, 133, 135.

## Projects and interfaces
`EvalHarness` (a mode, or a throwaway command: decide by whether it is worth repeating), `tests/golden/`, `Core` for small fixes.

## Acceptance criteria
- [ ] The run and its table of clashes, by kind and with an example, recorded here; each one fixed, or a ticket, or named as intended with the text that says so.

## Test plan
Golden cases for each clash; the run itself repeated after the fixes.

## Definition of Done (CLAUDE.md)
- [ ] Acceptance criteria restated, tests listed, task list created
- [ ] Tests written first and observed failing for the right reason
- [ ] Smallest change that makes them pass
- [ ] `dotnet build -warnaserror` and `dotnet test` fully green
- [ ] EvalHarness gates
- [ ] Self-review against this ticket, ARCHITECTURE and CLAUDE.md; no dead code or untracked TODOs
- [ ] Docs updated; commit message references `#136`
- [ ] Report: what was done, test counts, deferred items, open questions
