# 035 — A token is converted only where it stands alone [win]

| Field | Value |
|---|---|
| Milestone | M7 — App, UI, onboarding |
| Environment | `windows-local` |
| Size | S |
| Status | In progress |
| Blocked by | 021, 033, 071 |
| Blocks | 098 |

## Goal
A word typed right against other text after a click, a caret key, Delete, a shortcut or a focus change is never converted
(`config`, click, `ghbdtn␣` gives `configпривет␣` today).

## Scope
**In**
- ADR-0045: every automatic conversion in a readable field asks that the text stands alone; an unproved token converts on
  `Ok` only.
- The token buffer tells whether a token is proved.

**Out:** undo, manual conversion, accepted hints, selection conversion; punctuation as a proof.

## References
ADR-0045; ADR-0008, 0024, 0043; ARCHITECTURE §5.1, §5.4, §5.5 step 2; CONTEXT: incomplete token, buffer reset trigger.

## Projects and interfaces
`Core` (`TokenBuffer`, `Token`, `Engine`, `DecisionPolicy`'s pair), `Core.Tests`, golden suite; an E2E test. No port changes.

## Acceptance criteria
- [ ] After each reset trigger and after a focus change, keys joined to other text stay as typed; the same word standing alone converts.
- [ ] Text the application completed itself on Tab or Enter: keys joined to it stay as typed.
- [ ] After a bracket already there the word stays as typed; `(ghbdtn␣` typed whole converts.
- [ ] Where the text cannot be read, or verification gives no answer, the first word after a trigger stays as typed and the next one converts; so does a word typed again in place of it.
- [ ] The user's layout switch between tokens costs no correction.
- [ ] An unproved token can still be converted manually and still gives hints and labels.
- [ ] A retroactive pair whose short word joins other text changes neither that text nor the short word.
- [ ] On Windows, in a real control: the join after a click stays as typed, a word standing alone converts.
- [ ] EvalHarness gates green, thresholds unchanged.

## Test plan
Core tests on the fake platform, golden and forbidden cases, `RequiresDesktop` E2E tests; repeated runs per
`docs/TEST-STABILITY.md` §2.

## Definition of Done (CLAUDE.md)
- [ ] Acceptance criteria restated, tests listed, task list created
- [ ] Tests written first and observed failing for the right reason
- [ ] Smallest change that makes them pass
- [ ] `dotnet build -warnaserror` and `dotnet test` fully green on Windows incl. `RequiresDesktop`
- [ ] EvalHarness gates
- [ ] Self-review against this ticket, ARCHITECTURE and CLAUDE.md; no dead code or untracked TODOs
- [ ] Docs updated; commit message references `#035`
- [ ] Report: what was done, test counts, deferred items, open questions
