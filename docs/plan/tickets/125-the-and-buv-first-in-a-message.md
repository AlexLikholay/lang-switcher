# 125 — `The` and `був` as the first word of a message [cloud]

| Field | Value |
|---|---|
| Milestone | M7 — App, UI, onboarding |
| Environment | `cloud` |
| Size | S |
| Status | Done |
| Blocked by | 118, 119, 123 |
| Blocks | – |

## Goal
First in a message `Еру␣` and `еру␣` (Russian or Ukrainian layout) become `The␣` and `the␣`, and `,ed␣` (US) becomes `був␣`. Wish of the user, 2026-12-25, from the manual round of 118, 119 and 123.

## Found (2026-12-25, the packs of 118)
- **`The`.** wordfreq has `the` 53,703 times per million words and the Ukrainian `еру` 2.8. In the corpora of both splits and the authored sets `The` is the first word of 1,153 English documents, `Еру` of none
  of 37,923 Ukrainian ones; in the middle of them `еру` stands 4 times. The lead is 17.3 and ADR-0066 asks for 17.5.
- **A lower act or a higher class everywhere is not safe.** With `the` one class higher (a prototype pack) the regression case `в еру технологій␣` became `в the технологій␣`.
  Of the blocked words of the same keys an act of 17.25 would add only `the` and `ctn` → `сет`.
- **`,ed`.** `був` leads `ed` by 7.9 and the act is 10.75, so it converts after Ukrainian only (ADR-0067). `,ed` stands nowhere in 567,569 English words. A lower act for every leading letter key is not
  safe: `<tr` → `Бек` leads by 6.1 to 6.6.

## Scope
**In**
- `the` first in a message or at a sentence start, from the ru and uk layouts; the middle of a sentence stays as ADR-0066 has it. Compare a list (as ADR-0056 and ADR-0063) with a lower act at a sentence start.
- `був` for `,ed` first in a message, as an exception of its own and not by the act of all such words; what follows an English word stays.
- A new ADR (amends ADR-0066 and ADR-0067) with the measurement, accepted by the user before code.

**Out:** `dbl`, `Іру` and `:bd`, whose cost the user accepted in the same round.

## References
ADR-0056, 0063, 0064, 0066, 0067; ARCHITECTURE §5.4 steps 2, 4, 5; `docs/eval/BLOCKED-WORDS.md`; tickets 112, 119, 120, 123.

## Projects and interfaces
`Core` (`DecisionPolicy`), `data/sources`, possibly `LangPackBuilder`, `EvalHarness` (replay), `data/eval/regression`.

## Acceptance criteria
- [x] The ADR with false positives, wrong conversions and recall before and after.
- [x] `Еру␣`, `еру␣` and `,ed␣` first in a message convert; `в еру технологій`, `word ,ed`, `,the` and `<tr` stay (regression cases on the real packs).
- [x] `blocked-words/stays-eru-first` and `leading-letter-key/stays-buv-first`, which hold today's rule, change only as the ADR decides.
- [x] The gates pass; no threshold target is loosened.

## Test plan
Core tests, regression cases on the real packs, the gate split with both sets, the chat phrases.

## Definition of Done (CLAUDE.md)
- [x] Acceptance criteria restated, tests listed, task list created
- [x] Tests written first and observed failing for the right reason
- [x] Smallest change that makes them pass
- [x] `dotnet build -warnaserror` and `dotnet test` fully green
- [x] EvalHarness gates
- [x] Self-review against this ticket, ARCHITECTURE and CLAUDE.md; no dead code or untracked TODOs
- [x] Docs updated; commit message references `#125`
- [x] Report: what was done, test counts, deferred items, open questions

## Implementation notes (2026-12-25)
- **Decided by the user (ADR-0069):** `the` from a list, at a sentence start with no Russian or Ukrainian label; `був` and `Був` from a list, anywhere but after English. The second goes beyond the ticket's wording: in the
  corpora `був` is first in no message, but the second word after `я`, `це`, `ти` in 123, and `Z ,ed dljvf␣` gave `Z ,ed вдома␣`.
- **What changed:** `DecisionPolicy.DecideSentenceStartWord` and the set after a leading letter key; `ScoredToken` (a preferred word needs the margin there), which the replay shares; `Calibrator`; `sentenceStartWords` takes longer
  words in the builder and the pack reader; en lists `the`, uk `був` (new bytes of both packs). No threshold.
- **Regression cases:** 335 → 349. `stays-eru-first` and `stays-buv-first` held the rule the ADR changes and are now `the-first-on-russian` and `buv-first`; 11 of the 349 fail on the engine and packs before.

### Measured on the gate split, before → after
- **`pair`:** ru→en 550 more (raw recall 91.60 → 91.80 %), uk→en 550 (91.41 → 91.60 %), en→uk 211 (95.18 → 95.27 %), as in the prototypes. False positives 5, 5, 9 and wrong conversions 3, 0, 16, 0, 17, 2 unchanged.
- **`normal.verified`:** raw recall ru→en 84.28 → 84.48 %, uk→en 82.55 → 82.74 %, en→uk 76.94 → 77.00 %; false positives 4, 5, 9 and wrong conversions 3, 0, 15, 0, 17, 2 unchanged.
- `eval gate` passed with both sets; authored sets: no false positive. Chat phrases whole en→uk 175 → 176 (`pair`), none wrong. Golden suite on the real packs: 35 differences of 263, as before.
- `eval calibrate-short`: every token of the calibration split decided by the replay as by the engine, `short.verified` as committed (17.5 / 30).
- **Tests:** 4376 on Linux in 8 projects (4339 before), none failed or skipped. 22 of the new ones failed before the code changed.
- **Checked by mutation:** 14 in Core and the calibrator; two survived at first and got tests.
- **Stability self-check** (`docs/TEST-STABILITY.md` §1): keystrokes on fake time, memory and files; no thread, timer or wall clock of their own: no check applies. **Repeated runs** (§2), four projects beside each other: Core.Tests
  `BlockedWordTests`, `LeadingLetterKeyTests`; EvalHarness.Tests `CalibrationTests`; LangPackBuilder.Tests `SourceManifestTests`, `RepositorySourcesTests`; LanguagePacks.Tests `PackRejectionTests`: 10 of 10 each.
- **Known cost:** `Еру технологій` first in a message becomes `The технологій`; `I ,ed` becomes `I був` (ADR-0069).
- **CI:** [run 51794260115](https://github.com/AlexLikholay/lang-switcher/actions/runs/51794260115) (push) on `2952172`: all 9 jobs green (both test jobs, packs, the five quality gates, perf gate); 5468 tests in 11
  projects on `windows-latest`, 4376 in 8 on `ubuntu-latest`, none failed or skipped.
