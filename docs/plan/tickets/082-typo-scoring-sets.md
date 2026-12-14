# 082 — Typo scoring, threshold sets and automatic typo correction [cloud]

| Field | Value |
|---|---|
| Milestone | M9 — Typo correction |
| Environment | `cloud` |
| Size | M |
| Status | Todo |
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
- [ ] Unit tests: a neighbouring-key substitution scores above a distant one; two candidates with equal scores are
      `Ambiguous`; a candidate below `typo.hint` is no hint; between the sets it is a hint; above `auto` in `Auto`
      it converts.
- [ ] `Thresholds.Parse` rejects a typo set that breaks an ordering rule, and a file without the typo members.
- [ ] Golden cases: `пирвет␣` in Russian → `привет␣` with `TypoMode.Auto`, unchanged with `Hint`; forbidden cases
      from 080's OOV set stay as typed.
- [ ] EvalHarness reports typo recall, wrong-fix rate and clean-text FP with the provisional sets; layout metrics
      unchanged.
- [ ] Decision p99 < 5 ms with typo tokens on the real packs.

## Test plan
Core.Tests unit tests, golden cases, replayed keystroke streams on the fake platform; EvalHarness run (numbers in the ticket's notes).

## Definition of Done (CLAUDE.md)
- [ ] Acceptance criteria restated, tests listed, task list created
- [ ] Tests written first and observed failing for the right reason
- [ ] Smallest change that makes them pass
- [ ] `dotnet build -warnaserror` and `dotnet test` fully green (no skipped tests)
- [ ] EvalHarness gates: layout gates unchanged; typo metrics reported
- [ ] Self-review against this ticket, ARCHITECTURE and CLAUDE.md; no dead code or untracked TODOs
- [ ] Docs updated (ARCHITECTURE §5.7, §11, CONTEXT, `data/thresholds/README.md`, ticket status, ROADMAP board); commit message references `#082`
- [ ] Report: metrics, latency, test counts, deferred items, open questions
