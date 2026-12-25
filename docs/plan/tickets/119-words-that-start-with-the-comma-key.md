# 119 — Words that start with the comma key [cloud]

| Field | Value |
|---|---|
| Milestone | M7 — App, UI, onboarding |
| Environment | `cloud` |
| Size | M |
| Status | Done |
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
- [x] The ADR with the measurement: ADR-0067, accepted by the user before the engine changed.
- [x] `,elm kfcrf␣`, `,sk␣`, `,ed␣` as the ADR decides, on the real packs; English text with a comma before a word stays.
      `data/eval/regression/leading-letter-key.tsv` (36 cases), `LeadingLetterKeyTests`.
- [x] The gates pass; no threshold is loosened.

## Test plan
Core tests and golden cases; regression cases on the real packs; EvalHarness gate split and authored sets.

## Definition of Done (CLAUDE.md)
- [x] Acceptance criteria restated, tests listed, task list created
- [x] Tests written first and observed failing for the right reason
- [x] Smallest change that makes them pass
- [x] `dotnet build -warnaserror` and `dotnet test` fully green
- [x] EvalHarness gates
- [x] Self-review against this ticket, ARCHITECTURE and CLAUDE.md; no dead code or untracked TODOs
- [x] Docs updated; commit message references `#119`
- [x] Report: what was done, test counts, deferred items, open questions

## Implementation notes (2026-12-24)
- **Decided by the user:** the comma and the semicolon key, both with Shift too (variant C), `normal.verified`; then, once `<br` was found, a rest of 1–2 characters after `<` or `:` needs 17.5.
- **The ticket's own wording was not safe.** "Judged by its own keys" alone turns `word ,the` into `word беру` and `,then` into `берут`. The text after the key still weighs, so `,ed` is `був` after Ukrainian only.
- **"Right after white space" needs no check of its own:** a token starts there, and the verifier proves it for an unproved one (ADR-0045).
- **The corpora hid two things.** English text has about 13 such tokens, so the rule was tried on every English word, letter pair, HTML tag and vim command with the key before it. `<br` was missed at first, as the
  corpora have no lower-case `br`; a regression case found it. The wrong `Біл` → `Был` was missed by the prototypes' filtered documents and found by the whole gate split.
- **`CorrectableClassifier` is unchanged:** these words need the normal profile and a readable field, as ADR-0049's and ADR-0066's, which it leaves out too. Raw recall shows the gain.
- **`EvalHarness`:** the replay and the calibration decide these tokens as the engine does; `calibrate-short` decided every token of the calibration split alike and found `short.verified` as committed (17.5 / 30).

### Changed tests, no expectation loosened
- `BlockedWordTests.ATextOfMoreKeysThanTheWord_IsNoneItGivesWayTo` held that `,elm` stays, which this ticket changes; it now shows the same with the quote key (`'njn`, `этот`).
- Golden `pair/sk-ltkfnm`: the same text, but `,sk` converts alone now, so `делать` is typed in Russian and its last outcome is `NoAction(Veto)`. `pair/quote-nj-ltkfnm` keeps the pair with a punctuation key covered.

### Measured on the gate split, before → after
- **`pair`:** en→ru 143 more (raw recall 91.49 → 91.54 %), en→uk 962 (94.77 → 95.18 %), the other directions unchanged. False positives en 5, ru 5, uk 9 unchanged; wrong conversions 3, 0, 16, 0, 2 unchanged, en→uk 16 → 17
  (`Біл`, a name, became `Был`). `eval gate` passed.
- **`normal.verified`:** en→ru 1,184 more (75.84 → 76.31 %), en→uk 1,048 (76.50 → 76.94 %); false positives 4, 5, 9 unchanged; wrong en→uk 16 → 17. `eval gate` passed.
- **Authored sets:** no false positive with either set. **Chat phrases** corrected whole, `pair`: en→ru 176 → 177, en→uk 173 → 175; none wrong.
- **Regression set** 303 cases (36 new), 0 failures. **Golden suite on the real packs:** 35 differences of 263, as before.
- **Tests:** 4329 on Linux in 8 projects (4277 before), none skipped. 17 of the new ones in Core failed before the engine changed.
- **Checked by mutation:** 16 in Core; three survived at first and got tests.
- **Stability self-check** (`docs/TEST-STABILITY.md` §1): keystrokes on fake time and memory; no thread, timer or wall clock of their own: no check applies. **Repeated runs** (§2), the two projects beside each other:
  Core.Tests `LeadingLetterKeyTests`, `BlockedWordTests`, `GoldenSuiteTests`; EvalHarness.Tests `CalibrationTests`: 10 of 10 each.
- **CI:** [run 51682992766](https://github.com/AlexLikholay/lang-switcher/actions/runs/51682992766) (push) on `e254f99`: all 9 jobs green (both test jobs, packs, the five quality gates, perf gate); 5421 tests in 11
  projects on `windows-latest`, 4329 in 8 on `ubuntu-latest`, none failed or skipped.
- **Manual round** (the user, 2026-12-25): with 118 and 123, in the notes of 118. `:bd` → `Жив` is accepted; `,ed` first in a message is ticket 125.
- **Open for later tickets:** the quote key (`'nj`, `это`) and a punctuation key at the end (`vs;`, `між`; `to``, `ещё`) still keep their words (`docs/eval/BLOCKED-WORDS.md`).
