# 108 — The retroactive pair with Russian and Ukrainian both installed [cloud]

| Field | Value |
|---|---|
| Milestone | M7 — App, UI, onboarding |
| Environment | `cloud` |
| Size | M |
| Status | Done |
| Blocked by | 037 |
| Blocks | 104 |

## Goal
With the retroactive pair on and US, Russian and Ukrainian installed, `z ljvf␣` at session start gives `z дома␣`, as it did
in 093's manual round (the user's setup), though ticket 037 makes it `я дома␣` with US and Russian only. Found in 037
(2026-12-21), opened at the user's request.

## Scope
**In**
- Reproduce on the real packs: `z ljvf␣` and `d gfhrt␣` with the three layouts installed, at session start and after
  Russian labels or a manual switch to Russian. Measured in 037 at session start: both end with US kept and the short
  word as typed.
- Name the rule that stops it. Hypothesis, not checked: `дома` types alike on the Russian and the Ukrainian layout and
  is a word of both lexicons, so the conversion names no target language (ARCHITECTURE §5.4 step 8, *identical text*),
  and step 9 asks for one ("same direction", ADR-0006, ticket 030).
- Where a fix changes ADR-0006, ADR-0026, ADR-0047 or ADR-0048, propose a new ADR first and stop for the user's decision.

**Out:** short words converted on their own (039); the ru/uk tie-break itself (ADR-0026) beyond what the pair needs.

## References
ADR-0006, 0026, 0036, 0047, 0048, 0055; ARCHITECTURE §5.4 steps 8, 9; tickets 030, 037.

## Projects and interfaces
`Core` (`DecisionPolicy`'s pair); golden suite; `data/eval/regression`; EvalHarness.

## Acceptance criteria
- [x] The cause is named in the notes, with the reproduction.
- [x] The user's decision on whether, and where, the pair converts a short word when the long word's language is left
      open; its golden cases with the three layouts installed. ADR-0055, option B: a short word that is one word in every
      language left converts, one of a single language converts and tells the language. Golden `pair/no-target-language*`
      (4), `pair/z-ljvf-with-ukrainian`, `pair/d-gfhrt-with-ukrainian`; `RetroactivePairTests` (18 more).
- [x] 037's forbidden cases still stay as typed with the three layouts installed. Golden `forbidden/pair-*-with-ukrainian` (7)
      and the same on the real packs (`data/eval/regression/pair-three-layouts.tsv`).
- [x] EvalHarness: `pair` false positives and wrong-language conversions within ADR-0023's targets.

## Test plan
Core tests and golden pairs on the fake platform; regression cases on the real packs; EvalHarness gate split.

## Definition of Done (CLAUDE.md)
- [x] Acceptance criteria restated, tests listed, task list created
- [x] Tests written first and observed failing for the right reason (16: 8 unit and 5 golden cases on the missing rule, 3
      replay cases on the pair that was not judged; the cases that expect nothing of the pair passed, as they should)
- [x] Smallest change that makes them pass
- [x] `dotnet build -warnaserror` and `dotnet test` fully green: 3,883 tests on Linux in 8 projects (3,850 before)
- [x] EvalHarness gates (below; CI's quality gates)
- [x] Self-review against this ticket, ARCHITECTURE and CLAUDE.md; no dead code or untracked TODOs
- [x] Docs updated; commit message references `#108`
- [x] Report: what was done, test counts, deferred items, open questions

## Implementation notes (2026-12-23)
- **Reproduced** on the real packs (the SHA-256s of `docs/packs/README.md`), EvalHarness regression run with the pair on and US,
  Russian and Ukrainian installed: at session start `z ljvf␣` → `z дома␣`, `d gfhrt␣` → `d парке␣`, `yt nfr␣` → `yt так␣`,
  US kept. After `ghbdtn␣` (a Russian label) or the user's switch to Russian or to Ukrainian, `z` and `d` convert.
- **Cause:** the ticket's hypothesis holds. `дома`, `парке` and `так` are words of both lexicons typed alike, one text candidate
  with two layouts; at session start the conversion names no target language, and `DecisionPolicy.WithPair` returned at once.
- **ADR-0055 (decision of the user, 2026-12-23, option B after the measurement below).** Option A, only the short words both
  languages share, was recommended for never choosing a language; the user chose that the short word tells it too.
- **Design:** `DecisionPolicy.PairTextOf` picks the short word's text: as before where the conversion names its language, else
  the best by score, accepted where every layout left types it or where it is of one language of those left.
  `ScoredPair.Narrow` narrows the conversion to that language once the pair passes its set; the policy and EvalHarness's
  `Replay` both use it, so that the replayed history gets the label the engine records. `ScoredPair.TargetLanguage` may be
  `null`, `ScoredPair.Pair` holds scored layouts. Nothing changes where the conversion names its language.
- **Measured** (gate split, set `pair`, `master` against this branch): short words right / wrong en→ru 37,666 / 1 → 38,733 / 1,
  en→uk 32,867 / 0 → 35,119 / 0, the other directions unchanged; raw recall en→ru 88.92 → 89.40 %, en→uk 88.97 → 89.97 %;
  wrong conversions en→ru 15, en→uk 16 (0.58 and 0.66 per 10,000), unchanged; pairs in clean text en 1 (0.35 per 100,000
  words, target ≤ 1; 037's `b (cyt`), ru and uk 0, unchanged. Authored sets: no wrong conversion or false positive more.
- **Gate:** `eval gate` on `normal.verified` passed; regression set 108 cases (17 new), 0 failures. Golden suite on the real
  packs: 2 new differences, both new cases whose words the fixture has otherwise (`не` is Ukrainian too, `вы` leads `ві`).
- **Calibration:** `pair`'s thresholds are unchanged. `calibrate-short` on the calibration split: the replay decides every token
  as the engine did, `short.verified` found as committed. In the grid search a pair's told language is not yet in the
  history of the cells it did not replay; the best cells are replayed exactly, as for the rest of the search.
- **Checked by mutation** (each failing a test, then reverted): the guard for a language the token's text is not of; every
  layout left; the single language; the best text; the layout and the language not narrowed; the thresholds; the replay's
  narrowing.
- **Stability self-check** (`docs/TEST-STABILITY.md` §1): the new tests replay keystrokes on fake time or call the policy; no
  thread, timer, wall clock or session state of their own: no check applies. **Repeated runs** (§2): Core.Tests
  `RetroactivePairTests`, `GoldenSuiteTests`, `ScoredTokenTests` (324 tests) and EvalHarness.Tests `CalibrationTests` 10 of 10
  each, with Platform.Fake.Tests running beside them.
- **CI:** [run 51277552370](https://github.com/AlexLikholay/lang-switcher/actions/runs/51277552370) (push) on `86bca5e`: all 9 jobs
  green (both test jobs, packs, the five quality gates, perf gate); on `windows-latest` 4937 tests in 11 projects, on
  `ubuntu-latest` 3883 in 8, none failed or skipped.
- **Not checked:** no manual round in a real application on Windows.
