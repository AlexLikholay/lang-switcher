# 112 — Short words an English abbreviation blocks, at a sentence start [cloud]

| Field | Value |
|---|---|
| Milestone | M7 — App, UI, onboarding |
| Environment | `cloud` |
| Size | M |
| Status | In progress (ADR-0056 proposed, awaiting the user's decision) |
| Blocked by | 037, 039, 108 |
| Blocks | 113, 104 |

## Goal
At the start of a sentence `vs` typed on US becomes `мы` and `vb` becomes `ми`; in the middle `vs` stays. The user's reasoning
(manual round of 2026-12-23): English `vs` hardly ever starts a sentence, `мы` and `ми` often do, and a user who writes Cyrillic
and wants `vs` in the middle switches the layout by themselves.

## Found on the real packs (2026-12-23, replayed by EvalHarness, US, Russian and Ukrainian installed)
- `vs␣`, `vb␣` stay (`ShortWord`); with the pair on, `vs gjikb␣` → `vs пошли␣` and `vb gsikb␣` → `vb пішли␣`. The en lexicon
  (Hunspell en_US) holds the as-typed form as a word, so the pair's condition (d) of ADR-0006 keeps it, as it kept the letters
  before 037.
- The same with the pair on, before `ghbdtn` or `ghbdsn`: `ns` (`ты`), `pf` (`за`), `ye` (`ну`) stay.
- **Only with a capital, so exactly at a sentence start:** `zr cghfdb␣` → `як справи␣`, but `Zr cghfdb␣` → `Zr справи␣`;
  `nb ghbdsn␣` → `ти привіт␣`, but `Nb` stays. `Zr` and `Nb` look like the chemical symbols of the same dictionary (not checked
  in the source list).
- `docs/eval/SHORT-WORDS.md` (038), calibration split: `vs` stands in clean en text 4 times (gate split: 20) and would win back
  412 `мы`; `vb` 0 and 1,101 `ми`; `zr` 0 and 1,062 `як`; `pf` 0 and 1,330 `за` (uk) and 854 (ru); `ns` 0 and 744 `ты`.

## Scope
**In**
- Measure, before any rule: for each 1–2 letter word of the en pack that types a word of ru or uk, its clean occurrences and what
  it would win back, split into sentence start and elsewhere, and into lower case and capitalised.
- Propose a new ADR (it amends ADR-0006 and perhaps ADR-0049) and stop for the user's decision. Two parts to weigh apart:
  - *data:* abbreviations and symbols that are no words in running text (`Zr`, `Nb`, `Pf`) no longer block, as 037 did for letters;
  - *context:* a word that is real English (`vs`) blocks in the middle of a sentence, not at a known sentence start.
- What a *known sentence start* is: ADR-0035's (the previous token ends in `.`, `!`, `?`, `…`, or Enter) leaves out the first word of
  a field. Ask the user whether a field read as empty before the word counts too.

**Out:** several short words in a row (113).

## To ask the user before code
- On its own (`vs␣` → `мы␣`) or only with the word after it (`vs gjikb␣` → `мы пошли␣`). The first is what the user described; the
  second is safer, as the long word confirms the language. `vs` was kept off ADR-0049's list by the user's decision of 2026-12-21.
- `vs` and a Ukrainian layout: `vs` types `мі` there, `vb` types `ми`; on a Russian layout `vb` types `ми`, no Russian word.

## References
ADR-0006, 0035 (sentence start), 0036, 0045, 0047, 0049; ARCHITECTURE §5.4 steps 2, 4, 9; `docs/eval/SHORT-WORDS.md`; tickets 037–039.

## Projects and interfaces
`EvalHarness` (`short-words`), `Core` (`DecisionPolicy`), possibly `LangPackBuilder` and `data/sources/en.json`; golden suite;
`data/eval/regression`.

## Acceptance criteria
- [ ] The measurement is in `docs/eval/SHORT-WORDS.md`; the ADR is accepted by the user.
- [ ] `Zr cghfdb␣` → `Як справи␣` with the pair on and the real packs, as `zr cghfdb␣` already does.
- [ ] `vs` and `vb` at a known sentence start as the ADR decides; `hello vs ghbdtn␣`-like text in the middle keeps `vs`.
- [ ] Forbidden cases: English sentences that start with a listed short word or abbreviation stay as typed.
- [ ] EvalHarness: every gate passes, false positives of short words within ADR-0049's target; before and after per direction.

## Test plan
Core and golden tests on the fake platform; regression cases on the real packs; EvalHarness gate split.

## Implementation notes
- **Measured (2026-12-23):** `docs/eval/SHORT-WORDS.md`, *Blocked by position and case*; prototypes on the gate split in ADR-0056.
- **Found:** `ns` is not blocked by the en lexicon (it holds only `NS`): with the three layouts `ты` misses the `pair` Margin over `ті`, though the
  long word has named Russian. `ye` misses the `pair` Evidence.

## Definition of Done (CLAUDE.md)
- [ ] Acceptance criteria restated, tests listed, task list created
- [ ] Tests written first and observed failing for the right reason
- [ ] Smallest change that makes them pass
- [ ] `dotnet build -warnaserror` and `dotnet test` fully green
- [ ] EvalHarness gates
- [ ] Self-review against this ticket, ARCHITECTURE and CLAUDE.md; no dead code or untracked TODOs
- [ ] Docs updated; commit message references `#112`
- [ ] Report: what was done, test counts, deferred items, open questions
