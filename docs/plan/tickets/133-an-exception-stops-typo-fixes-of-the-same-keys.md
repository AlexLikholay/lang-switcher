# 133 — An exception also stops the typo fixes of the same keys [cloud]

| Field | Value |
|---|---|
| Milestone | M7 — App, UI, onboarding |
| Environment | `cloud` |
| Size | S |
| Status | Todo |
| Blocked by | 096 |
| Blocks | 104, 136 |

## Goal
What the user made an exception stays as typed, as the settings promise ("What you type stays as it is").

## Found (the manual round of 096, 2026-12-29; reproduced on the engine with the real packs)
With the exceptions `ghbdtn` en → ru and `ghbdsn` en → uk: `ghbdtn␣` gets the hint `привіт`, `ghbdsn␣` the hint `привет`. An exception forbids one direction (ADR-0013), the combined candidates of the other
direction remain (ADR-0035, `TypoStageOf`), and Russian and Ukrainian twins are one letter apart. With both directions made exceptions, or a typo exception for the word, there is no hint.

## Scope
**In:** an ADR, accepted by the user before the code: an exception for a token's core keys from the language typed in, whatever its target, rules out every *combined* candidate of those keys (the user agreed to the direction on 2026-12-30).
The texts of the page where they need it.
**Out:** exact conversions in the other direction, which stay possible (`ghbdtn` en → uk is no word anyway); typo fixes in the layout typed in.

## To settle in the ADR
- Whether it holds for exceptions of both sources (`manual`, `undo`): proposed, yes.
- The retroactive pair, the mistyped word before a converted one (ADR-0072) and the moved Space (ADR-0076) must ask the same question.

## References
ADR-0013, 0025, 0035, 0043, 0072, 0076; ARCHITECTURE §5.7; tickets 083, 086, 096, 116, 131.

## Projects and interfaces
`Core` (`DecisionPolicy`, `IUserStore`), `UserData`; golden cases.

## Acceptance criteria
- [ ] Both cases above give neither a hint nor a correction, in every typo mode; once the exception is removed they do again.
- [ ] Without user data every decision is as before.

## Test plan
Core tests and golden cases first; UserData tests for the new question.

## Definition of Done (CLAUDE.md)
- [ ] Acceptance criteria restated, tests listed, task list created
- [ ] Tests written first and observed failing for the right reason
- [ ] Smallest change that makes them pass
- [ ] `dotnet build -warnaserror` and `dotnet test` fully green
- [ ] EvalHarness gates
- [ ] Self-review against this ticket, ARCHITECTURE and CLAUDE.md; no dead code or untracked TODOs
- [ ] Docs updated; commit message references `#133`
- [ ] Report: what was done, test counts, deferred items, open questions
