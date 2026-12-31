# 139 — An earlier word corrected once the next one tells the language [cloud]

| Field | Value |
|---|---|
| Milestone | M7 — App, UI, onboarding |
| Environment | `cloud` |
| Size | M |
| Status | In progress (ADR-0080 proposed) |
| Blocked by | 138 |
| Blocks | 104 |

## Goal
`Ті хорошо␣` typed on the Ukrainian layout becomes `Ты хорошо␣`: the word after it tells the language. Wish of the user, 2026-12-30, on what 137 left. It blocks the release (104) by the user's decision: v1 offers all three languages at once.

## Found (2026-12-30, after 137)
- Of the words that stay (the table of 138), a sign of the language stands only after 1,611 of 5,664 ru on uk and 1,880 of 4,042 uk on ru: `ты` 713, `мері` 519, `і` 159, `є` 173.
- **What goes back today:** two letters go with the *converted* word after them (ADR-0078, `ті забіл` → `ты забыл`), and up to four short words with any conversion (ADR-0057). A word typed right (`хорошо`) converts nothing, so nothing goes with it,
  and a longer word (`біла вібрала`) never goes with another.
- An upper bound: it asks only that the sign is there, within three words, not that the word leads its twin by enough.

## From 138 (2026-12-30)
- The word that takes the ones before it along (scope 1) is a *telling word* (ADR-0079, `DecisionPolicy.LanguageToldBy`): names, words in ALL CAPS and languages without an installed layout are out already.
- A word *after* a telling word gives way now. Left: 3,564 words ru on uk and 3,537 uk on ru (both splits), so measure "Found" again before the prototypes: `eval run --same-script` counts them.

## Scope
**In:** measure on prototypes, then an ADR accepted by the user before the code (amends ADR-0006, ADR-0057, ADR-0078):
1. A word typed right that only the other language has (138) as the word that takes the ones before it along, though it converts nothing itself.
2. A longer twin word going with a converted word after it.
3. How far back: the word right before, or a run as ADR-0057's.
4. What the user sees and can undo: text already read changes, and the layout switches after a word that was right. One undo restores all of it.

**Out:** words of another script; typos.

## References
ADR-0006, 0045, 0050, 0055, 0057, 0058, 0070, 0072, 0078; ARCHITECTURE §5.4 step 9, §5.5; tickets 030, 113, 116, 137, 138.

## Projects and interfaces
`Core` (`DecisionPolicy`, `Engine`, `TokenBuffer`, the journal), `EvalHarness`, `data/eval/regression/`.

## Acceptance criteria
- [ ] The measurement per variant, both splits, with 138 in place: what is won beyond it, false positives, wrong conversions, quotations.
- [ ] As the ADR decides: `Ті хорошо␣`; `ті люди␣` and Ukrainian text stay; one undo restores the text and the layout (regression cases on the real packs).
- [ ] The gates pass; no threshold target is loosened. If 138 leaves too little to win, the notes say so with numbers, and nothing is built.

## Test plan
Core tests, undo and verification included; regression cases; both splits of EvalHarness.

## Definition of Done (CLAUDE.md)
- [ ] Acceptance criteria restated, tests listed, task list created
- [ ] Tests written first and observed failing for the right reason
- [ ] Smallest change that makes them pass
- [ ] `dotnet build -warnaserror` and `dotnet test` fully green
- [ ] EvalHarness gates
- [ ] Self-review against this ticket, ARCHITECTURE and CLAUDE.md; no dead code or untracked TODOs
- [ ] Docs updated; commit message references `#139`
- [ ] Report: what was done, test counts, deferred items, open questions
