# 127 — A word gives way to its twin in a message of the other language [cloud]

| Field | Value |
|---|---|
| Milestone | M7 — App, UI, onboarding |
| Environment | `cloud` |
| Size | M |
| Status | In progress |
| Blocked by | 120, 123 |
| Blocks | – |

## Goal
In a message that is clearly Russian, `букві␣` typed on the Ukrainian layout becomes `буквы␣`, and the same from Russian to Ukrainian. Wish of the user, 2026-12-25.

## Found (2026-12-25, the packs of 118)
- `букві` is a word of the uk lexicon (class 9; `у цій букві`), so the veto keeps it. It stays after four and after six Russian words of the same message too: ADR-0066 is about texts of another script only.
- `буквы` is in class 15 of the ru lexicon. From US `,erds␣` gives `буквы␣`, first in a message and after Russian.
- Correctable tokens (ADR-0023) leave vetoed words out. On the gate split the veto keeps 5,845 of 33,565 broken words uk→ru and 4,162 of 77,244 ru→uk; how many of them this rule could win back is not measured.
- **The danger is known:** in 120 "any twin 7.9 ahead wins at a sentence start" changed correct Ukrainian (`Милій мамі` → `Милый мамы`, `Красивій`, `біло`). That rule did not ask for the language of the message.

## Scope
**In**
- Measure: a word of the current language gives way to the text of the same keys in the other language of its script where the history is strongly that language (ADR-0038: at least 4 labels, three quarters of them) and the
  text leads by enough. Several leads; words of both languages stay as they are (ADR-0038).
- Messages of two languages in one field (`eval run --messages`), and quotations of one language in the other, written for the test.
- A new ADR (amends ADR-0005, ADR-0026, ADR-0066), accepted by the user before code, or the notes say with numbers why not.

**Out:** the first words of a message, where nothing tells its language; words that are none in the current language (they convert today); typos.

## References
ADR-0005, 0026, 0036, 0038, 0062, 0063, 0066; ARCHITECTURE §5.4 steps 4, 8, §6; tickets 055, 059, 120, 121, 123.

## Projects and interfaces
`Core` (`DecisionPolicy`, `ScoredToken`), `EvalHarness` (replay, misses), `data/eval/regression`.

## Acceptance criteria
- [ ] The measurement per direction: words won back, false positives, wrong conversions, on both splits and in messages of two languages.
- [ ] As the ADR decides: `букві` after Russian words converts; first in a message, in Ukrainian text and `Милій мамі` stay (regression cases on the real packs).
- [ ] The gates pass; no threshold target is loosened.

## Test plan
Core tests; regression cases on the real packs; the gate split with both sets; `--messages`; the authored sets.

## Definition of Done (CLAUDE.md)
- [ ] Acceptance criteria restated, tests listed, task list created
- [ ] Tests written first and observed failing for the right reason
- [ ] Smallest change that makes them pass
- [ ] `dotnet build -warnaserror` and `dotnet test` fully green
- [ ] EvalHarness gates
- [ ] Self-review against this ticket, ARCHITECTURE and CLAUDE.md; no dead code or untracked TODOs
- [ ] Docs updated; commit message references `#127`
- [ ] Report: what was done, test counts, deferred items, open questions
