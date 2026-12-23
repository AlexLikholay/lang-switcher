# 119 — Words that start with the comma key [cloud]

| Field | Value |
|---|---|
| Milestone | M7 — App, UI, onboarding |
| Environment | `cloud` |
| Size | M |
| Status | Todo |
| Blocked by | 114 |
| Blocks | – |

## Goal
`,elm kfcrf␣` becomes `будь ласка␣`. More widely, a word whose first key types a comma on US (`б`) is not judged by what is left after it.

## Found (ticket 114, 2026-12-23)
Segmentation splits the leading comma off the as-typed core (ARCHITECTURE §5.4 step 1), and the rest is judged as the word:
- `,elm` → core `elm`, an English word: the veto keeps `будь` (770 tokens of the uk corpora, 31 of the ru ones).
- `,sk` → core `sk`, 2 characters: the length rule keeps `был` (1,762), `,ed` `був` (1,200), `,tp` `без` (326 ru, 270 uk).
- English text hardly ever has a word right after a comma that a Space precedes: about 13 such tokens in 556,548 words of the en corpora,
  most of them typing slips.

## Scope
**In**
- Measure the rule "a leading `,` that the user typed right after white space belongs to the word, so a candidate that types a letter with it
  is judged by its own keys": recall won per direction, false positives on the corpora and authored sets (code, logs: `,x`), and the same for `;` (`ж`).
- A new ADR (amends ADR-0006 or ADR-0036 and ARCHITECTURE §5.4 steps 1, 2, 4), accepted by the user before code.

**Out:** the quote (`'nj` for `это`): it opens English quotations. Trailing punctuation (`it.` for `шею`).

## References
ADR-0005, 0006, 0022, 0036; ARCHITECTURE §5.4 steps 1–4; CONTEXT: ambiguous edge key, as-typed core; tickets 021, 023, 114.

## Projects and interfaces
`Core` (`Segmentation`, `DecisionPolicy`), `EvalHarness` (`CorrectableClassifier`), golden suite, `data/eval/regression`.

## Acceptance criteria
- [ ] The ADR with the measurement.
- [ ] `,elm kfcrf␣`, `,sk␣`, `,ed␣` as the ADR decides, on the real packs; English text with a comma before a word stays.
- [ ] The gates pass; no threshold is loosened.

## Test plan
Core tests and golden cases; regression cases on the real packs; EvalHarness gate split and authored sets.

## Definition of Done (CLAUDE.md)
- [ ] Acceptance criteria restated, tests listed, task list created
- [ ] Tests written first and observed failing for the right reason
- [ ] Smallest change that makes them pass
- [ ] `dotnet build -warnaserror` and `dotnet test` fully green
- [ ] EvalHarness gates
- [ ] Self-review against this ticket, ARCHITECTURE and CLAUDE.md; no dead code or untracked TODOs
- [ ] Docs updated; commit message references `#119`
- [ ] Report: what was done, test counts, deferred items, open questions
