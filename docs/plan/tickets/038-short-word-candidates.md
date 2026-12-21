# 038 — Short words measured for conversion on their own [cloud]

| Field | Value |
|---|---|
| Milestone | M7 — App, UI, onboarding |
| Environment | `cloud` |
| Size | S |
| Status | Todo |
| Blocked by | 052 |
| Blocks | 039, 104 |

## Goal
Data for the user's decision of 2026-12-21: try converting a few short words on their own (`щл` → `ok`, `рш` → `hi`,
`jy` → `он`), but only words the data prove safe. Many pairs that look safe are not: `мы` typed on US is `vs`, `да` is
`lf`, `не` is `yt`, `ок` is `jr`. This ticket lists the candidates and measures each; 039 decides and converts.

## Scope
**In**
- An EvalHarness report of each 1–2 letter word of each pack, rendered in each other enabled layout:
  - the word's frequency class;
  - whether the rendering is a word of any enabled language's lexicon;
  - how often the rendering occurs in each clean corpus (each occurrence would be a false positive);
  - how often the word itself is typed in the wrong layout in the broken mode (what it would win back).
- A candidate list: no lexicon word, no occurrence in any clean corpus, sorted by what it wins back. Written to
  `docs/eval/SHORT-WORDS.md` for the user's review.

**Out:** any engine change (039).

## References
ADR-0006, 0023; ARCHITECTURE §5.4 step 2, §11; `docs/eval/CORPORA.md`.

## Projects and interfaces
`EvalHarness` (a new report command or a section of `eval run`), `EvalHarness.Tests`.

## Acceptance criteria
- [ ] The report exists for en, ru and uk in each direction, reproducible from the pinned packs and corpora.
- [ ] Known unsafe pairs (`vs`, `lf`, `yt`) are listed with their clean occurrences; known safe ones (`щл`, `рш`) are
      among the candidates, or the report says why not.
- [ ] Unit tests of the counting on a fixture corpus.

## Test plan
`EvalHarness.Tests` with fixture packs and corpora; one run on the real data.

## Definition of Done (CLAUDE.md)
- [ ] Acceptance criteria restated, tests listed, task list created
- [ ] Tests written first and observed failing for the right reason
- [ ] Smallest change that makes them pass
- [ ] `dotnet build -warnaserror` and `dotnet test` fully green
- [ ] Self-review against this ticket, ARCHITECTURE and CLAUDE.md; no dead code or untracked TODOs
- [ ] Docs updated; commit message references `#038`
- [ ] Report: what was done, test counts, deferred items, open questions
