# 131 — A Space missed, doubled or typed one key early [cloud]

| Field | Value |
|---|---|
| Milestone | M9 — Typo correction |
| Environment | `cloud` |
| Size | M |
| Status | In progress: ADR-0076 waits for the user |
| Blocked by | 117 |
| Blocks | – |

## Goal
Measure, then decide, whether the engine may put a Space right (`приве ткак` → `привет как`, `вобщемто`).

## Found (ticket 117, 2026-12-26)
- Among the corrections of the real-typo sources, 10 % in ru, 6 % in uk and 1 % in en differ in Spaces alone.
- The others out of reach today, share en / ru / uk: two edits in words of 8 letters or more 10 / 3 / 2 %, 4-letter words 2 / 2 / 1 %. A wrong first letter is 1 and 3 % in en and ru; the 40 % of uk
  are not looked into: most may be grammar (`у`/`в`), not typos.
- 4-letter words at ticket 117's sets change 15 more English words of clean text, over the limit alone.

## Scope
**In:** a measurement on the calibration split, synthetic and real, of one kind at a time; an ADR, accepted by the user, with the one that pays, or the numbers why none does.
**Out:** words of fewer than 5 letters.

## References
ADR-0035, 0045, 0072, 0074; ARCHITECTURE §5.7; tickets 116, 117.

## Projects and interfaces
`EvalHarness`, `Core` (`DecisionPolicy`, `TokenBuffer`).

## Acceptance criteria
- [ ] The measurement, and the decision of the user.

## Test plan
EvalHarness on both splits; Core tests if something is built.

## Definition of Done (CLAUDE.md)
- [ ] Acceptance criteria restated, tests listed, task list created
- [ ] Tests written first and observed failing for the right reason
- [ ] Smallest change that makes them pass
- [ ] `dotnet build -warnaserror` and `dotnet test` fully green
- [ ] EvalHarness gates
- [ ] Self-review against this ticket, ARCHITECTURE and CLAUDE.md; no dead code or untracked TODOs
- [ ] Docs updated; commit message references `#131`
- [ ] Report: what was done, test counts, deferred items, open questions

## Measurement (2026-12-26)
- **Result:** ADR-0076 (proposed), with the table of the kinds. A Space one key early or late pays; a missed, added or doubled one does not as an automatic correction.
- **How:** a throwaway command, not committed, scored every token and pair of neighbours of both splits outside the engine (1 pair in 8 with a slip of each kind, in each layout); a second one played such slips through today's engine
  in `auto` (every 8th pair of some 600 documents a language). It gets 0 to 1 % of the moved Spaces fully right in the layout typed in.
- **The shares under *Found*:** most of the real corrections that differ in Spaces are not slips. In Ukrainian most are Spaces around punctuation or grammar (`то ж`, `не зважаючи`); in Russian they are misspellings (`вобщем`, `небыло`, `тоесть`).
- **KeyRecs** (Zenodo 7886743, CC BY 4.0, as in ticket 129) gave how often each slip stays in a text. It does not enter the repository.
- **Baseline** before any change: 4,707 tests in 8 projects on Linux, none failed or skipped.
