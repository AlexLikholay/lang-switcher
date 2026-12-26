# 117 — A smarter choice between typo fixes [cloud]

| Field | Value |
|---|---|
| Milestone | M9 — Typo correction |
| Environment | `cloud` |
| Size | M |
| Status | Done |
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
  current layout wins over the other Cyrillic language while no history tells it.

**Out:** phrases (116); a network or a neural model (ADR-0011, and the perf budgets of ARCHITECTURE §11.2).

## References
ADR-0011, 0023, 0027, 0035, 0038, 0041; ARCHITECTURE §5.7, §11.1; `docs/eval/CALIBRATION.md`; tickets 080–084, 088, 089.

## Projects and interfaces
`EvalHarness` (calibration, `misses`), `Core` (`TypoEditTerm`, `ScoredToken`, `DecisionPolicy`), `data/thresholds`; golden suite.

## Acceptance criteria
- [x] A table: each idea alone and the chosen set, with typo recall (synthetic, real), wrong fixes, false positives and latency, per language. ADR-0074; latency for the chosen set only, as the ideas were replayed.
- [x] The ADR, accepted by the user. ADR-0074 (2026-12-26, before the code). Its decision 8 and the changed margins came while building and were accepted the same day.
- [x] `пирвет␣` and `gbhdtn␣` → `привет␣` in `auto` on the real packs: `data/eval/regression/typo-evidence.tsv`.
- [x] Real typo recall rises in every language. No target of ADR-0023, 0035 or 0041 is loosened; the gates pass on the held-out split.
- [x] Candidate generation stays under its budget (ARCHITECTURE §5.7, RISKS R29): p99 57 / 243 / 241 µs of 1 ms.
- [x] An idea that pays but does not fit this session has its own ticket: 129, 131; 130 for the gate.

## Test plan
Core tests of the terms; calibration tests on fixtures; EvalHarness on both splits, real typos included; perf gate.

## Definition of Done (CLAUDE.md)
- [x] Acceptance criteria restated, tests listed, task list created
- [x] Tests written first and observed failing for the right reason
- [x] Smallest change that makes them pass
- [x] `dotnet build -warnaserror` and `dotnet test` fully green
- [x] EvalHarness gates
- [x] Self-review against this ticket, ARCHITECTURE and CLAUDE.md; no dead code or untracked TODOs
- [x] Docs updated; commit message references `#117`
- [x] Report: what was done, test counts, deferred items, open questions

## Implementation notes (2026-12-26)
- **Decisions of the user:** ADR-0074 as a whole, on the condition that the first word of a field leaves layout conversion as it is. It does: `broken`, `phrases` and `messages` of `eval run` are the same before and after but for
  the typo counters, and so are the clean false positives that are no typo correction.
- **How the ideas were measured:** a throwaway command dumped every token the typo stage scored on both splits with its candidates and terms; the ideas were replayed on that. Values from the calibration split, the gate split read after.
- **The cause of the margin of 17** was one word (`депутатфы`), in ru→uk, where layout conversions alone fill the share of wrong fixes.
- **Added while building (ADR-0074, decision 8), accepted by the user:** a fix in the other Cyrillic language is a rival, and a history strongly of a language without a fix keeps the word. Without it CI's limit broke (ru→uk 1.06 per 1,000), and
  phrases at session start went into the wrong language more often than before: that was 116's note. Now uk→ru 15 → 0 and ru→uk 7 → 5 wrong of some 2,900 phrases.
- **Other values than the ADR proposed:** `typo.auto` margin 9.75, not 11.5; `combined.auto` margin 13.25, not 12, both the calibration's. Clean words changed: 20, not 17.
- **Core:** `TypoEditTerm` (a value per kind), `ScoredTypo.Letters` and `TitleCase`, `ScoringWeights.Length` and `Capital`, `ScoredToken.TypoRivals` and `Twins` in `AnalyseTypos`, the first word of a field by `Convert.Otherwise`. Thresholds format 6.
- **EvalHarness:** `eval calibrate-typo`; a grid of three weights; the recording in parallel parts; a fix into the original's text is right whatever layout types it, as `eval run` counts.
- **Gate split:** ADR-0074, *Found while building it*. Both gated sets pass. Golden cases that end otherwise on the real packs: 41 → 17, none of the 17 new. Regression set 411 cases, 0 failures.
- **Expectations changed, each by the ADR:** golden `forbidden/typo-Пирвет` is now after another word, and first in a field the word is corrected (5 new golden cases); in `typo-neighbours.tsv` `lj,bhq` is corrected by itself, so six cases use `kexti ljvf` for the
  word that needs the next one; `RealTypoModeTests` expects `привт` to stay beside `привіт`; four tests of ties and orders have new classes; the edit term's own tests.
- **Corpus typo list:** 42 entries (en 12, ru 12, uk 18), reviewed in their sentences from the clean corrections of both splits at Evidence 17.5 and Margin 5. Names, slang, variants and dialect were left out.
- **Speed** (cloud container, five pairs against the perf reference): passed; decision p50 +15.6 %, p99 +10.9 % (336 µs).
- **Tests first:** Core.Tests 2,590 → 2,647, EvalHarness.Tests 500 → 513; each new one seen failing on stubs or the old behaviour, but for those that expect nothing to change.
- **Stability self-check** (`docs/TEST-STABILITY.md` §1): fakes, fake time and synthetic recordings; no thread, wall clock or session state of their own: no check applies. The recording's parts run in parallel and are joined in order. **Repeated runs** (§2): the changed classes
  of Core.Tests (636 tests) and EvalHarness.Tests (111 tests), 10 of 10 each, beside each other and LanguagePacks.Tests.
- **Linux:** 4,661 tests in 8 projects, none failed or skipped (4,591 before).
- **Known limits:** a mistyped word first in a field that is corrected with the next word only (ADR-0072) does not have the new sentence start; Russian stands at 8 clean corrections of 8 allowed.
- **Not checked:** no manual round in a real application on Windows; 098 has a note.
- **CI:** [run 51919902300](https://github.com/AlexLikholay/lang-switcher/actions/runs/51919902300) (push) on `75297d5`: all 9 jobs green (both test jobs, packs, the five quality gates, perf gate); on
  `windows-latest` 5,794 tests in 11 projects, on `ubuntu-latest` 4,661 in 8, none failed or skipped. The commits after it change docs only.
