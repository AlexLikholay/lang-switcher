# 089 — English gaps of typo correction: British spellings, contractions without an apostrophe [cloud]

| Field | Value |
|---|---|
| Milestone | M9 — Typo correction |
| Environment | `cloud` |
| Size | M |
| Status | Todo |
| Blocked by | 084 |
| Blocks | — |

## Goal
Take out of English typo correction the two kinds of false positives ticket 084 found that are neither real misspellings
nor names (ADR-0041, decision of the user of 2026-12-15: tickets of their own, not 084's), so that `typo.auto` can come
down and typo recall rise towards ADR-0035's 60 %.

## Scope
**In**
- **British spellings.** The en lexicon is SCOWL's en_US: `centre`, `travelling`, `behaviour`, `favourite`, `colour`,
  `organised`, `realise`, `metres` are no words of it, so the typo stage turns them into their US forms (about 40 % of the
  en clean typo corrections at act 14 on the calibration split, ticket 084's notes). Add British forms to the en pack (for
  example LibreOffice's `en_GB` Hunspell dictionary from the same SCOWL source and licence, pinned like `en_US`), measure
  the pack's size and load time (RISKS R12), and check what the larger lexicon does to the layout metrics (a word of en
  vetoes more: recall ru→en, uk→en, and FP) on the gate split; recalibrate if the layout gates move.
- **Contractions without an apostrophe.** `thats`, `theres`, `heres`, `Theyre`, `youre`, `arent`, `havent`, `elses` are
  turned into `that`, `there`, `here`, `There`, `your`, `agent`, `haven`, `else`: a word with its apostrophe left out,
  corrected into another word (Evidence 25–27). Decide a rule (an ADR amending ADR-0035), for example: no typo candidate
  where inserting an in-word character of the pack (the apostrophe) into the as-typed core gives a word of the lexicon —
  the engine never adds the apostrophe either.
- Recalibrate the typo sets (`eval calibrate`, ticket 084's method) and report typo recall against ADR-0035's 60 %; if it
  is met on the gate split, make it a gate again (ADR-0041).

**Out:** names and slang the lexicons lack (no data), real-typo data (088).

## References
ADR-0012, ADR-0035, ADR-0041; tickets 045, 084; RISKS R12, R28.

## Projects and interfaces
`data/sources/en.json`, `tools/LangPackBuilder`, `src/LangSwitcher.Core` (typo stage), `tools/EvalHarness`,
`data/thresholds/thresholds.json`.

## Acceptance criteria
- [ ] British forms are words of the en pack, pinned and licensed; the layout gates hold on the gate split.
- [ ] Contractions without an apostrophe get no typo candidate (a golden case each for `thats` and `theres`), by an ADR.
- [ ] The typo sets recalibrated; typo recall per language reported against 60 %.

## Test plan
LangPackBuilder tests for the source; Core tests and golden cases for the rule; calibration and gate runs.

## Definition of Done (CLAUDE.md)
- [ ] Acceptance criteria restated, tests listed, task list created
- [ ] Tests written first and observed failing for the right reason
- [ ] Smallest change that makes them pass
- [ ] `dotnet build -warnaserror` and `dotnet test` fully green (no skipped tests)
- [ ] EvalHarness gates: all green on the gate split
- [ ] Self-review against this ticket, ARCHITECTURE and CLAUDE.md; no dead code or untracked TODOs
- [ ] Docs updated; commit message references `#089`
- [ ] Report
