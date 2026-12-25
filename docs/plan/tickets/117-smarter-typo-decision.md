# 117 — A smarter choice between typo fixes [cloud]

| Field | Value |
|---|---|
| Milestone | M9 — Typo correction |
| Environment | `cloud` |
| Size | M |
| Status | Todo |
| Blocked by | 084, 088, 089 |
| Blocks | 104 |

## Goal
More real typos are corrected automatically without more wrong fixes. The user (manual round of 2026-12-23): `пирвет` and `gbhdtn` give only
a hint in the mode `auto`, and the choice should weigh how often each candidate is used.

## Found (2026-12-23, real packs)
- **Frequency counts already, and is not trusted enough.** The score's frequency class is log₂ of a word's frequency. `привет` is in class 18
  and its rival `пирует` in 7, about 2,000 times rarer. `typo.auto` asks for a margin of 17, about 130,000 times if frequency alone made
  it. Lowering that margin in a sweep, `пирвет` and `gbhdtn` were corrected at 9 and not at 13; `человке` (`человек` 20, `человеке` 15) at 5.
- **Why it is so high:** one pair of numbers guards everything: the calibration takes the most recall under the caps for false positives
  and wrong fixes. ru→uk and en→ru combined stand at their cap of wrong fixes.
- **The edit term knows two values,** plausible or distant. A swap (`пирвет`) and a left out letter weigh the same.
- **Real typos are not the ones calibrated on** (088, gate split): typo recall 13 % ru, 11 % uk, 6 % en on real typos against 35, 39 and
  31 % on synthetic ones. Of 933 real ru typo tokens 223 were out because the word is capitalised where no sentence start is known, mostly
  the first of its field.

## Scope
**In:** measure each idea alone on the calibration split, synthetic and real typos apart, before choosing; then a new ADR (amends ADR-0035)
with the ones that pay, accepted by the user before code.

1. **Odds between fixes apart from evidence for a typo.** The margin between two typo fixes gets a threshold of its own, apart from the one
   against the as-typed text and a layout conversion.
2. **Edit probabilities by kind** instead of two values: swap, doubled letter, neighbouring key, left out letter, other substitution; taken
   from counts of the real typo corpora, on documents not used for the gate.
3. **Key timing.** `Keystroke.TimestampMs` is there already: two letters swapped within a few tens of ms, or a neighbouring key hit almost
   together with the right one, is a slip of a fast hand; a slow, even word is not. Only this token's times in memory, nothing stored.
   The corpora have no times, so it needs a design for measuring it; it may only support a fix the text already allows, never be the only reason.
4. **The first word of a field as a sentence start,** where the field was read as empty before it (shared with 112).
5. **What is out of reach today,** measured only, each a later ticket if it pays: 4-letter words, a wrong first letter, two edits in words of
   8 letters or more, a Space missed, doubled or typed one key early (`приве ткак`).
6. **The user's own typos:** a hint accepted N times for the same word is corrected automatically from then on. It stores what the user
   typed, so it needs ADR-0027's list of records amended: decision of the user.

- **From 116 (ADR-0072):** the typo-phrase mode (`eval run --typo-phrases`) shows wrong fixes ru→uk 2.4 and uk→ru 5.2 per 1,000 phrases at session start: the typo set of the
  current layout wins over the other Cyrillic language while no history tells it. `cghfbd` alone stays a hint or less.

**Out:** phrases (116); a network or a neural model (ADR-0011, and the perf budgets of ARCHITECTURE §11.2).

## References
ADR-0011, 0023, 0027, 0035, 0038, 0041; ARCHITECTURE §5.7, §11.1; `docs/eval/CALIBRATION.md`; tickets 080–084, 088, 089.

## Projects and interfaces
`EvalHarness` (calibration, `misses`), `Core` (`TypoEditTerm`, `ScoredToken`, `DecisionPolicy`), `data/thresholds`; golden suite.

## Acceptance criteria
- [ ] A table: each idea alone and the chosen set, with typo recall (synthetic, real), wrong fixes, false positives and latency, per language.
- [ ] The ADR, accepted by the user.
- [ ] `пирвет␣` and `gbhdtn␣` → `привет␣` in `auto` on the real packs, or the notes say with numbers why not.
- [ ] Real typo recall rises in every language. No target of ADR-0023, 0035 or 0041 is loosened; the gates pass on the held-out split.
- [ ] Candidate generation stays under its budget (ARCHITECTURE §5.7, RISKS R29).
- [ ] An idea that pays but does not fit this session has its own ticket.

## Test plan
Core tests of the terms; calibration tests on fixtures; EvalHarness on both splits, real typos included; perf gate.

## Definition of Done (CLAUDE.md)
- [ ] Acceptance criteria restated, tests listed, task list created
- [ ] Tests written first and observed failing for the right reason
- [ ] Smallest change that makes them pass
- [ ] `dotnet build -warnaserror` and `dotnet test` fully green
- [ ] EvalHarness gates
- [ ] Self-review against this ticket, ARCHITECTURE and CLAUDE.md; no dead code or untracked TODOs
- [ ] Docs updated; commit message references `#117`
- [ ] Report: what was done, test counts, deferred items, open questions
