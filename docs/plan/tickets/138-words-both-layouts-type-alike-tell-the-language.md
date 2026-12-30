# 138 — Words both layouts type alike tell the language of a message [cloud]

| Field | Value |
|---|---|
| Milestone | M7 — App, UI, onboarding |
| Environment | `cloud` |
| Size | M |
| Status | In progress (ADR-0079 proposed) |
| Blocked by | 137 |
| Blocks | 104, 139 |

## Goal
`она біла␣` typed on the Ukrainian layout becomes `она была␣`: `она`, typed alike on both layouts, is a Russian word and no Ukrainian one. Wish of the user, 2026-12-30, on what 137 left. It blocks the release (104) by the user's decision: v1 offers all three languages at once.

## Found (2026-12-30, after 137)
The corpora's documents typed whole on the other Cyrillic layout, the engine's own switches honoured, both splits: 5,664 words stay ru on uk and 4,042 uk on ru. Near each of them (up to four words before, three after) stands:

| The strongest sign near it | ru on uk | uk on ru |
|---|---|---|
| Before it, a word typed alike that only the message's language has (`почему`, `хочешь`) | 3,844 (68 %) | 1,502 (37 %) |
| Only after it, such a word | 1,426 (25 %) | 1,300 (32 %) |
| Only after it, a word with letters the layout types otherwise | 185 (3 %) | 580 (14 %) |
| None | 209 (4 %) | 660 (16 %) |

- **The engine sees these words and forgets them:** they end in `NoAction(OtherLanguageWord)`, which records no label on purpose (ADR-0036: such a label would raise that language's prior against every later text of the field; the history has ended
  with the message since, ADR-0062).
- **An upper bound:** a word of 3 letters or more of one lexicon and not of the other counts, whatever its frequency. How many of the words before could convert is not measured. By the score, `была` leads `біла` by 7.3 and `ты` leads `ті` by 4.3
  without context; a full prior adds 6.
- The words that stay most, ru on uk: `ты` 1,224 (480 with such a word before), `была` 335 (266), `мы` 179 (158).
- **Not worth a rule:** `меры` for `Мері`, 946 of the 4,042: a name in Tatoeba's sentences, and `меры` is a common Russian word.

## Scope
**In:** measure on prototypes, then an ADR accepted by the user before the code (amends ADR-0026, ADR-0036; perhaps ADR-0070, ADR-0078):
1. What such a word records: a label as any other, one of less weight, or one only after two such words. A lower limit of its frequency class.
2. What the label is for: the context prior, the twins of ADR-0070 and ADR-0078, or both; whether it counts against conversions from US.
3. How often clean text has such words of the other language (names, surzhyk, words a lexicon lacks), and what changes there.
4. The measurement above as a mode of `eval run` (a document typed whole on the other layout of its script, switches honoured), reported, not gated: 137's was a prototype and is not in the repository.

**Out:** changing a word before the one just typed (139); one letter (140).

## References
ADR-0026, 0036, 0038, 0062, 0063, 0070, 0078; ARCHITECTURE §5.4 steps 4, 6, 8, §6; tickets 055, 059, 127, 137.

## Projects and interfaces
`Core` (`DecisionPolicy`, `ContextHistories`, `ScoredToken`), `EvalHarness` (recording and replay of the label, the new mode), `data/eval/regression/`.

## Acceptance criteria
- [ ] The measurement per variant, both splits: words left, false positives, wrong conversions in every direction, ADR-0070's quotations and slips, `--messages`.
- [ ] As the ADR decides: `она біла␣` → `она была␣`; `біла кішка`, `годі`, `Милій мамі` and Ukrainian text with a Russian name in it stay (regression cases on the real packs).
- [ ] The gates pass; no threshold target is loosened.

## Test plan
Core tests; regression cases; both splits of EvalHarness with both sets; the authored sets.

## Definition of Done (CLAUDE.md)
- [ ] Acceptance criteria restated, tests listed, task list created
- [ ] Tests written first and observed failing for the right reason
- [ ] Smallest change that makes them pass
- [ ] `dotnet build -warnaserror` and `dotnet test` fully green
- [ ] EvalHarness gates
- [ ] Self-review against this ticket, ARCHITECTURE and CLAUDE.md; no dead code or untracked TODOs
- [ ] Docs updated; commit message references `#138`
- [ ] Report: what was done, test counts, deferred items, open questions
