# 082 — Typo scoring, threshold sets and automatic typo correction [cloud]

| Field | Value |
|---|---|
| Milestone | M9 — Typo correction |
| Environment | `cloud` |
| Size | M |
| Status | Done |
| Blocked by | 080, 081 |
| Blocks | 083, 084, 085 |

## Goal
Score typo candidates and decide them with their own threshold sets. In `auto` mode, apply the best one through the
correction flow, so that EvalHarness measures typo correction end to end.

## Scope
**In**
- **Edit term** (ARCHITECTURE §5.7 step 3): a plausibility of the edit from its kind and, for substitutions and
  insertions, whether the keys neighbour in the layout map of the current layout (ISO-block positions of their scan
  codes; OS-neutral). The score is §5.4 step 6's plus `w5 · edit`. Evidence is measured against the as-typed text,
  Margin against the second text, typo candidates and as-typed readings alike.
- **Sets** `typo.hint`, `typo.auto.verified`, `typo.auto.unverified` and weight `w5` in `thresholds.json`: a new
  format (`data/thresholds/README.md`), every member required. Checks: `auto` ≥ `hint`, `unverified` ≥ `verified`.
  The values are provisional and conservative until 084 calibrates them; the file says so in its provenance. The path
  is as §5.4 step 7; ALL CAPS takes `unverified`.
- The *scored token* carries the typo candidates' terms, so that `ScoredToken.Choose` decides them and calibration
  can replay them (ticket 052's design).
- **Decision:** `Convert` for a typo correction (its kind: typo); a new `Hint(as-typed, suggestion)` outcome where
  only `typo.hint` is met. `EngineSettings.TypoMode` (`Off`, `Hotkey`, `Hint`, `Auto`; default `Hint`) picks what
  applies:
  - `Auto` converts through §5.5 (verification, injection, undo window, journal with the kind);
  - the hint is only reported to the observer and counted here; 085 publishes it.
- EvalHarness runs the typo modes with `TypoMode.Auto` and counts hints, so 080's metrics fill in.
- Decision latency (`EngineMetric.Decision`) on the real packs with typo tokens: p99 < 5 ms on the CI runner
  (ADR-0015).
- **From 080 (2026-12-13):** the harness counts hints from the engine's diagnostics under the counter name `Typo.Hint`
  (`Counters.TypoHint` in `tools/EvalHarness/Metrics.cs`): add the content-free diagnostic for a hint and map it to that
  name in `Evaluation.EvalSink` (as `NoActionReason` is mapped), so that `hints`, `hintsPer1k` and the clean texts'
  `typoHints` fill in. Typo corrections are counted from the surface: a typo token turned into its original is corrected,
  into any other text a wrong fix; a clean token changed into a text no installed layout types with its keys is a typo
  correction (FP). With today's engine (080's run, gate split) the typo modes show 0 corrections and 0 hints, and 1–12
  wrong fixes per mode (0.04–0.57 per 1,000 typo tokens): layout conversions of typo tokens into another layout's word.
- **From 081 (2026-12-14):** `DecisionPolicy.TypoStageOf` returns a `TypoStage` (a `TypoReason`, or the
  `TypoCandidate`s: word in the core's case, `TypoEdit` kind, position in the as-typed core) for every token §5.4 left
  alone; the observer sees it (`IDecisionObserver.Decided`'s `typo`), the decision is unchanged. Score its candidates
  against the as-typed readings and turn the stage's result into `Convert`/`Hint`. `IsoKeyboard` (scan-code
  neighbours, `tools/EvalHarness/IsoKeyboard.cs`) was not moved: the edit term is its first Core user, so move it here
  and let the harness use Core's. The stage already costs decision latency: `eval perf` p50 +30 %, p99 +173 % against
  master (55 → 153 µs, the typo modes' tokens); the perf reference was moved to 081's commit for it (data/perf), so the
  scores come on top of that. `eval perf` reports `typoCandidates.<language>.p99`/`.max` (55–250 µs p99).

**Out:** combined candidates (083); calibration (084); hint lifecycle, hotkey, undo learning, profiles (085).

## References
ARCHITECTURE §5.4 steps 6–7, §5.5, §5.7; ADR-0023, ADR-0035; CONTEXT *Threshold set*, *Scored token*, *Typo candidate*; tickets 024, 026, 052.

## Projects and interfaces
`src/LangSwitcher.Core` (`DecisionPolicy`, `ScoredToken`, `Thresholds`, `Decision`, `EngineSettings`, `Engine`), `data/thresholds`, `tools/EvalHarness`, their tests, `tests/golden`.

## Acceptance criteria
- [x] Unit tests: a neighbouring-key substitution scores above a distant one; two candidates with equal scores are
      `Ambiguous`; a candidate below `typo.hint` is no hint; between the sets it is a hint; above `auto` in `Auto`
      it converts.
- [x] `Thresholds.Parse` rejects a typo set that breaks an ordering rule, and a file without the typo members.
- [x] Golden cases: `пирвет␣` in Russian → `привет␣` with `TypoMode.Auto`, unchanged with `Hint`; forbidden cases
      from 080's OOV set stay as typed.
- [x] EvalHarness reports typo recall, wrong-fix rate and clean-text FP with the provisional sets; layout metrics
      unchanged.
- [x] Decision p99 < 5 ms with typo tokens on the real packs.

## Test plan
Core.Tests unit tests, golden cases, replayed keystroke streams on the fake platform; EvalHarness run (numbers in the ticket's notes).

## Definition of Done (CLAUDE.md)
- [x] Acceptance criteria restated, tests listed, task list created
- [x] Tests written first and observed failing for the right reason
- [x] Smallest change that makes them pass
- [x] `dotnet build -warnaserror` and `dotnet test` fully green (no skipped tests)
- [x] EvalHarness gates: layout gates unchanged; typo metrics reported
- [x] Self-review against this ticket, ARCHITECTURE and CLAUDE.md; no dead code or untracked TODOs
- [x] Docs updated (ARCHITECTURE §5.7, §11, CONTEXT, `data/thresholds/README.md`, ticket status, ROADMAP board); commit message references `#082`
- [x] Report: metrics, latency, test counts, deferred items, open questions

## Implementation notes (2026-12-15)
- **Decisions of the user (2026-12-15):** one thresholds format, 3: format 2's members with `weights.edit` and `typo`
  (`hint`, `auto.verified`, `auto.unverified`), every member required, `provenance` optional (present for calibrated values)
  and, when present, with a `typo` member naming where the typo values come from; formats 1 and 2 are no longer read
  (`tests/golden/thresholds.json` and the committed file moved to 3). The edit term is 0 for a plausible edit and −1 for a
  distant key, weighed by `w5`. EvalHarness runs clean, typo and combined passes with `TypoMode.Auto` (a clean token's change
  is a false positive whatever made it) and broken passes with `TypoMode.Hint`.
- **Scoring** (`ScoredToken.Typos`, `ScoredTypo`, `ScoredToken.ChooseTypo`/`AnalyseTypos`): a typo candidate scores
  `S(w) + w5·edit` in the current language with its context prior; Evidence against the as-typed core, Margin against every
  other text (typo or text candidate, +∞ with none). Auto set met → `TypoChoice.Auto`, else `typo.hint` met → `Hint`, else
  `None` with `TypoReason.InsufficientEvidence` or `Ambiguous` (counted). `TypoEditTerm` (Core) judges substitutions and
  extra letters on the current layout's map with `IsoKeyboard`, moved from EvalHarness to Core (`AreNeighbours` added; the
  harness's generator uses Core's).
- **Decision** (`DecisionPolicy.DecideTypo`, only in `Hint` and `Auto`): the auto set is `typo.auto.unverified` where the
  profile's set for the path is unverified (ALL CAPS included), else `typo.auto.verified` (`ThresholdSetId.TypoAuto*`,
  `TypoAutoVerified` needing verification). `Auto` + auto set → `Decision.Convert` (kind `CorrectionKind.Typo`, target
  language the current one, no layout switch, edges kept); otherwise a met set → `Decision.Hint(reason, as-typed,
  suggestion)`, which the engine counts as `TypoDiagnostic.Hint` and treats as the reason's no action. The journal records
  the kind (an undo carries its correction's). `EngineSettings.TypoMode` defaults to `Hint`; the policy's own default is
  `Off`, so that 081's stage tests keep §5.4's decision.
- **Provisional values** (committed `thresholds.json`, `ProvisionalTypo` in `Calibrator.cs`, which `calibrate` writes
  unchanged): `w5` 2, `typo.hint` 14/6, `typo.auto.verified` 24/7, `typo.auto.unverified` 26/8. Chosen from a sweep of the
  gate split (act 14, 22, 24, 26 of `typo.auto.verified`): 14 gave 71–73 % recall but 7.2 / 3.2 / 3.3 clean typo
  corrections per 10,000 words (en / ru / uk), failing the layout gate's FP ≤ 1/10,000 and the OOV case `upsert`; 24 is the
  lowest value near ADR-0035's FP target (1/30,000). Details and the false positives found (British spellings missing from
  the en lexicon, apostrophe-less contractions, names): 084's note *From 082*.
- **`eval run` on the real packs, gate split** (41,478 documents, `normal.verified`), against master `258f9d9` run beside it:
  broken metrics identical (only the new `Typo.Hint` and `TypoReason.*` counters); clean false positives that are not typo
  corrections unchanged (en 4, ru 1, uk 8); authored sets FP 0 / 0 / 0 on both; regression set 73 cases, 0 failures; gate
  passed. Typo metrics:

  | Mode | Typo tokens | Correctable | Recall | Wrong fixes (/ 1k) | Hints / 1k |
  |---|---|---|---|---|---|
  | en typo | 28,020 | 20,915 | 11.6 % | 7 (0.25) | 467 |
  | ru typo | 39,113 | 32,323 | 15.0 % | 16 (0.41) | 480 |
  | uk typo | 34,237 | 28,610 | 17.6 % | 14 (0.41) | 477 |
  | ru→en combined | 28,020 | 20,712 | 0 | 4 (0.14) | 3.8 |
  | uk→en combined | 28,020 | 20,712 | 0 | 2 (0.07) | 2.1 |
  | en→ru combined | 39,113 | 31,735 | 0 | 14 (0.36) | 0.9 |
  | uk→ru combined | 6,145 | 5,338 | 0.07 % | 31 (5.04) | 590 |
  | en→uk combined | 34,237 | 27,911 | 0 | 15 (0.44) | 1.4 |
  | ru→uk combined | 14,124 | 11,660 | 0.05 % | 56 (3.96) | 239 |

  Clean text: typo corrections en 10 (0.35 / 10k), ru 8 (0.30), uk 3 (0.12); typo hints en 202 (0.71 / 1k), ru 87 (0.33),
  uk 81 (0.33). Combined uk↔ru wrong fixes are the typo stage correcting a Russian word typed on the Ukrainian layout (and
  back) into a word of the current language: 083's note. Golden suite on the real packs: `typo/пирвет-auto` converts,
  `typo/ПИРВЕТ-auto` and `typo/пирвет-unreadable` do not (the unverified set, 26), listed among the suite's differences
  as the existing real-pack differences are.
- **Decision latency** (`eval perf`, 3 interleaved pairs against master `258f9d9`, cloud container): decision p50 9.0 →
  8.9 µs, p99 151.5 → 146.7 µs (−5 %, noise): scoring a handful of typo candidates costs nothing measurable; p99 far under
  5 ms (ADR-0015). Perf check passed.
- **Tests:** written first against stubs (`ChooseTypo` returning nothing: 16 failed for that); the format, edit-term,
  golden and harness tests were checked by breaking the rule they cover (the auto branch: 5 golden cases failed; the
  `Typo.Hint` mapping: 1). Core.Tests 1,329 → 1,394 (`ThresholdsTests` format 3, `TypoEditTermTests` 11,
  `ScoredTokenTypoTests` 10, `DecisionPolicyTypoScoringTests` 15, 10 golden cases), EvalHarness.Tests 293 → 296
  (`TypoModesTests`: the 080 test "no typo corrected" replaced, as the ticket makes typos corrected; hint counting;
  `CalibrationTests` provisional values; `EvaluationTests.TotalDecisions` leaves out `Typo.Hint`, counted beside its no
  action). Whole suite on Linux 2,937 → 3,005, none failed or skipped. Stability (`docs/TEST-STABILITY.md` §1): no
  wall-clock bound, thread or desktop; engine tests on the fake platform and fake time; failures name the values. §2: the
  changed classes (Core 347, EvalHarness 107 tests) ran 10 times with LanguagePacks.Tests as load: 10 of 10 green.
- **CI:** [run 49543934546](https://github.com/AlexLikholay/lang-switcher/actions/runs/49543934546) (push) on `c3bee6c`:
  every job green: build and test on `ubuntu-latest` 3,005 tests and on `windows-latest` 3,748, none failed or skipped;
  Language packs; the five quality gates; Perf gate against the reference (081's commit).
- **Open for later tickets:** 083 (combined candidates, edit term in the candidate's layout, the uk↔ru wrong fixes), 084
  (calibrate `w5` and the typo sets; British spellings and contractions before the recall gate), 085 (publish the hint,
  profiles, the undo's typo exception).
