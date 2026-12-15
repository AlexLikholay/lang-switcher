# 083 — Combined correction: layout plus one edit [cloud]

| Field | Value |
|---|---|
| Milestone | M9 — Typo correction |
| Environment | `cloud` |
| Size | M |
| Status | Done |
| Blocked by | 082 |
| Blocks | 084, 085 |

## Goal
`gbhdtn` on US → `привет`: a typo candidate in a candidate layout's language, decided with the stricter `combined.*`
sets, so that two uncertainties never pass where one would not.

## Scope
**In**
- **Candidates:** for each candidate layout of §5.4 step 5 that interprets the token, passes the token filter and is
  no exception's, its core's rendering edited once under 081's rules. The first letter is the rendering's. The variants
  and Title-case rule are those of the target language; typo exceptions are keyed by the as-typed word of the current
  language. Only where no candidate layout is eligible without an edit (081's rule).
- **Sets** `combined.hint`, `combined.auto.verified`, `combined.auto.unverified` (format of 082). Each is at least
  the `typo` set of the same use. Provisional until 084.
- **Scoring:** as 082, in the target language with its context prior. A combined candidate and a typo candidate of
  the current language compete in one Margin.
- **The layout:** a combined correction switches the layout as a conversion does (§5.5 step 4), with ADR-0026's
  tie-break for identical texts of one script.
- **Undo** of a combined correction records the layout exceptions (core keys, current → target language), as an undo
  does today (ARCHITECTURE §5.6). No typo exception.
- EvalHarness's `combined` mode fills its metrics.
- **From 081 (2026-12-14):** the sentence start is read from the buffer's previous token rendered in the *current*
  layout (ARCHITECTURE §5.7, ticket 081), which agrees with `TypoClassifier`'s document token in typo mode. In combined
  mode the previous token is typed in the wrong layout too (`Ghbdtn/` for `Привет.` on US): decide whether a combined
  candidate reads it rendered in the candidate layout, and align `TypoClassifier.IsSentenceStart` with that. The
  generator (`TypoCandidates`) takes any core and pack: reuse it on each candidate layout's rendering.

**Out:** calibration (084); hints and the hotkey (085).
- **From 082 (2026-12-15):** `DecisionPolicy.DecideTypo` scores the current language's typo candidates into a `ScoredToken`
  with no text candidates (`Typos`: `ScoredTypo` terms and edit term) and decides them with `ScoredToken.ChooseTypo`, whose
  Margin already runs over every text, typo or text candidate. `TypoEditTerm` judges keys in the current layout's map; a
  combined candidate's edit is in the candidate layout's rendering, so judge it in that layout's map. The sets of a combined
  correction are new members of the format 3 `typo` object's sibling (`combined`), which `Thresholds.Parse` must then
  require. Measured with today's engine (gate split, provisional sets): combined uk→ru and ru→uk show 31 and 56 wrong fixes
  (5.0 and 4.0 per 1,000 typo tokens): a Russian word with a typo typed on the Ukrainian layout (and back), whose rendering
  the typo stage corrects into a word of the current language. The combined candidate must win over that, or the stage
  must stand back there.

## References
ARCHITECTURE §5.4, §5.5, §5.6, §5.7; ADR-0026, ADR-0035; ticket 082.

## Projects and interfaces
`src/LangSwitcher.Core` (`DecisionPolicy`, `ScoredToken`, `Thresholds`), `data/thresholds`, `tools/EvalHarness`, their tests, `tests/golden`.

## Acceptance criteria
- [x] Unit tests:
  - a combined candidate is found only where no candidate layout is eligible without an edit;
  - it decides with `combined.*`, never `typo.*`;
  - `Thresholds.Parse` rejects a `combined` set below its `typo` set.
- [x] Golden cases: `gbhdtn␣` on US → `привет␣` with `TypoMode.Auto` and the layout switched to Russian; its undo
      restores `gbhdtn␣` and records the en→ru exception for those keys; then a second `gbhdtn␣` stays as typed.
- [x] EvalHarness reports combined recall per direction and the wrong-fix rate; layout and typo metrics unchanged.
- [x] Decision p99 < 5 ms with combined tokens on the real packs.

## Test plan
Core.Tests unit tests, golden cases, replayed keystroke streams; EvalHarness run.

## Definition of Done (CLAUDE.md)
- [x] Acceptance criteria restated, tests listed, task list created
- [x] Tests written first and observed failing for the right reason
- [x] Smallest change that makes them pass
- [x] `dotnet build -warnaserror` and `dotnet test` fully green (no skipped tests)
- [x] EvalHarness gates: layout gates unchanged; combined metrics reported
- [x] Self-review against this ticket, ARCHITECTURE and CLAUDE.md; no dead code or untracked TODOs
- [x] Docs updated (ARCHITECTURE §5.7, CONTEXT, `data/thresholds/README.md`, ticket status, ROADMAP board); commit message references `#083`
- [x] Report: metrics, latency, test counts, deferred items, open questions

## Implementation notes (2026-12-15)
- **Decisions of the user (2026-12-15):** a combined candidate reads the sentence start on the token before rendered in
  *its* layout (`Ghbdtn/ Rfr` is `Привет. Как`); the typo candidates of the current language keep reading it in the current
  layout. The `combined` sets are a required member of format 3, beside `typo` (no format 4). The small fall in ru and uk
  typo recall that the shared Margin causes is accepted (below). The perf reference moves to this ticket's commit (below).
- **Stage** (`DecisionPolicy.TypoStageOf`): for the current layout and each candidate layout of §5.4 step 5 that no exception
  keeps from the core keys (current → its language), the rules in `TypoReason`'s order (`TypoReasonOf`): as-typed core and
  the layout's core rendering ≥ 5 letters; the token filter passes the layout; as-typed core and the layout's core keys as
  typed no word of an enabled language; no text candidate; Title case at a sentence start read in that layout; no typo
  exception for the as-typed word. `TypoCandidates` is reused on each rendering; `TypoStage.Combined` holds the combined
  candidates (`CombinedTypoCandidate`). With none anywhere, the reason is the latest any layout reached.
- **Scoring** (`ScoredToken.Typos`, now typo *texts* `ScoredTypo[][]`; `ScoredTypo(ScoredLayout, Edit, Combined)`): a
  candidate types the whole token in its layout (edges rendered there); candidates of one text are one text (ADR-0026)
  scoring as their best, each in its language with its prior plus `w5·edit`, the edit judged on its layout's map. All texts
  compete in one Margin; a text with a combined candidate decides with `combined.*` (`ChooseTypo(weights, typo, combined,
  history)`, `IsCombined`). The layouts narrow as a text candidate's (`LayoutsOfTypo`, `Narrow` shared with `ConvertTo`).
- **Decision:** `Convert` with `CorrectionKind.Typo`, `ThresholdSetId.CombinedAuto{Verified,Unverified}`, the target
  language of the narrowed layouts and the layout switched where one other than the current is left;
  `CombinedExceptions` carries the layout exceptions, which the engine journals and its undo records (no typo exception).
- **Thresholds:** `combined` (hint, auto.verified, auto.unverified) required; own orders as `typo`, and each at least the
  `typo` set of its use. Provisional committed values `combined.hint` 16/7, `combined.auto.verified` 32/8,
  `combined.auto.unverified` 34/9 (`ProvisionalTypo.Combined`), from a sweep of the gate split (act 24 / 28 / 32: wrong
  fixes 0.98–1.89 / 0.65–1.28 / 0.46–0.68 per 1,000 typo tokens, recall 37–83 / 17–75 / 5–57 %, clean text identical);
  32 is the lowest that keeps every direction under 1 per 1,000. Fixture (`tests/golden/thresholds.json`): 13/6, 16/7, 16/8.
- **EvalHarness:** combined mode fills in; the sentence start of a typo token is read on the token *played* before
  (`Evaluation.PreviousPlayed`: combined mode leaves out other layouts' tokens), as the engine sees it.
- **`eval run` on the real packs, gate split** (`normal.verified`), against master `4b965b2` run beside it: broken metrics
  identical (only `TypoReason.*` and `Typo.Hint` counters); clean false positives en 14 → 14, ru 9 → 9, uk 11 → 10 (one
  clean typo correction fewer); clean typo hints ru 87 → 90, uk 81 → 78; authored FP 0 / 0 / 0; regression 0 failures;
  gate passed; golden on the real packs lists the 4 new combined cases among its differences, as 082's typo cases are.

  | Mode | Recall before → after | Wrong fixes (/ 1k) before → after | Hints / 1k after |
  |---|---|---|---|
  | en typo | 11.58 → 11.58 % | 7 → 7 (0.25) | 466 |
  | ru typo | 15.04 → 14.95 % | 16 → 16 (0.41) | 479 |
  | uk typo | 17.59 → 17.49 % | 14 → 14 (0.41) | 473 |
  | ru→en combined | 0 → 57.0 % | 4 → 19 (0.68) | 216 |
  | uk→en combined | 0 → 52.9 % | 2 → 13 (0.46) | 246 |
  | en→ru combined | 0 → 37.9 % | 14 → 26 (0.66) | 363 |
  | uk→ru combined | 0.07 → 5.1 % | 31 → 3 (0.49) | 1,085 |
  | en→uk combined | 0 → 36.9 % | 15 → 17 (0.50) | 383 |
  | ru→uk combined | 0.05 → 20.3 % | 56 → 8 (0.57) | 722 |

  082's uk↔ru wrong fixes (the typo stage turning a Russian word typed on the Ukrainian layout into a Ukrainian word, and
  back) are gone as the combined candidate competes in the Margin. The same Margin makes some typo-mode fixes `Ambiguous`:
  ru 4,860 → 4,833, uk 5,032 → 5,005 corrected tokens (accepted). Combined hints per 1,000 typo tokens count every hint of those documents.
- **Decision latency** (`eval perf`, 3 interleaved pairs against master `4b965b2`, cloud container): p50 9.7 → 10.5 µs
  (+8 %), p99 170.9 → 337.7 µs (+93 %): each token the typo stage reaches now also generates in every candidate layout. Far
  under 5 ms (ADR-0015), over the perf gate's 20 %: **decision of the user (2026-12-15)**, the perf reference moves to this
  ticket's implementation commit, in a commit of its own in this pull request (`data/perf/reference.json`).
- **Tests:** written first against stubs (no combined candidates, `ChooseTypo` on the typo sets, no `combined` member):
  20 Core and 2 EvalHarness tests failed for that. Core.Tests 1,394 → 1,437 (`DecisionPolicyCombinedTests` 19,
  `ScoredTokenTypoTests` +3, `ThresholdsTests` combined members and orders, 5 golden cases), EvalHarness.Tests 296 → 297
  (`TypoModesTests`: 082's "combined corrects nothing yet" replaced, as this ticket makes combined typos corrected;
  `TypoClassifierTests.TheSentenceStart_IsReadOnTheTokenPlayedBefore`; `CalibrationTests` provisional combined values).
  Whole suite on Linux 3,005 → 3,049, none failed or skipped. Stability (`docs/TEST-STABILITY.md` §1): no wall-clock bound,
  thread or desktop; engine tests on the fake platform and fake time; failures name the values. §2: the changed classes (Core 379, EvalHarness 59 tests) ran 10 times with
  the in-process runner and LanguagePacks.Tests beside them as load: 10 of 10 green.
- **CI:** [run 49567928951](https://github.com/AlexLikholay/lang-switcher/actions/runs/49567928951) (push) on `098bf71`
  (the reference move on top of `94e38b4`): every job green: build and test on `ubuntu-latest` 3,049 tests and on
  `windows-latest` 3,792, none failed or skipped; Language packs; the five quality gates; Perf gate against the moved
  reference. The runs of the commits before the move (`b25f68d`, `4a89ec9`) failed the Perf gate alone, as measured.
- **Open for later tickets:** 084 (calibrate the combined sets; replay combined texts), 085 (the undo's typo exception only for
  a typo entry without layout exceptions; combined hints and cycle texts).
