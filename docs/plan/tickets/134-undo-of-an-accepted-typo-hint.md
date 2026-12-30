# 134 — Two Backspaces undo an accepted typo hint [win]

| Field | Value |
|---|---|
| Milestone | M7 — App, UI, onboarding |
| Environment | `windows-local` |
| Size | S |
| Status | Todo |
| Blocked by | 096 |
| Blocks | 104 |

## Goal
A typo fix the user accepted by a key is taken back as an automatic correction is.

## Found (the manual round of 096, 2026-12-29; reproduced on the engine with the real packs)
`z d ghfrt␣` gives the hint `я в парке`, in the mode `auto` too. Once accepted, by *accept typo fix* or by the manual conversion key, two Backspaces only delete (`я в парк`): the undo window opens after an
automatic correction only (ADR-0025, ADR-0050), and accepting closes it (ADR-0072). After *accept typo fix* the manual conversion key does nothing either, so only the journal brings the text back.
An automatic one (`zr cghhfdb␣` → `як справи`) is undone as expected.

## Scope
**In:** an ADR, accepted by the user before the code (the user agreed to the direction on 2026-12-30): accepting a hint opens an undo window of the usual length, which restores all the text the hint replaced, its layout and its label; the third Backspace (ADR-0051) as after any undo.
**Out:** the other steps of a conversion cycle, which the key itself takes back by going round.

## To settle in the ADR
- Accepted by the manual conversion key, the text is also the first of a conversion cycle: whether the window opens there too (proposed: yes, for the hint's text only; the next press of the key closes it).
- Whether such an undo counts for the rule of undos (ADR-0043): proposed, no, as the app corrected nothing by itself.

## References
ADR-0025, 0035, 0043, 0050, 0051, 0072; ARCHITECTURE §5.6, §5.7; tickets 085, 105, 109, 116.

## Projects and interfaces
`Core` (`Engine`), `Platform.Windows` only if the gate needs it; Core and E2E tests.

## Acceptance criteria
- [ ] After either key, two Backspaces within the window give `z d ghfrt` and the US layout; after the window, or after another key, they delete.
- [ ] A hint that came back with a conversion (`lj,bhq день`) is undone to the text before the hint was accepted.

## Test plan
Core tests on the fake platform; one `RequiresDesktop` E2E test; repeated runs per `docs/TEST-STABILITY.md` §2.

## Definition of Done (CLAUDE.md)
- [ ] Acceptance criteria restated, tests listed, task list created
- [ ] Tests written first and observed failing for the right reason
- [ ] Smallest change that makes them pass
- [ ] `dotnet build -warnaserror` and `dotnet test` fully green on Windows incl. `RequiresDesktop`
- [ ] EvalHarness gates
- [ ] Self-review against this ticket, ARCHITECTURE and CLAUDE.md; no dead code or untracked TODOs
- [ ] Docs updated; commit message references `#134`
- [ ] Report: what was done, test counts, deferred items, open questions
