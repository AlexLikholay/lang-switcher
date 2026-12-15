# 083 — Combined correction: layout plus one edit [cloud]

| Field | Value |
|---|---|
| Milestone | M9 — Typo correction |
| Environment | `cloud` |
| Size | M |
| Status | Todo |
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
- [ ] Unit tests:
  - a combined candidate is found only where no candidate layout is eligible without an edit;
  - it decides with `combined.*`, never `typo.*`;
  - `Thresholds.Parse` rejects a `combined` set below its `typo` set.
- [ ] Golden cases: `gbhdtn␣` on US → `привет␣` with `TypoMode.Auto` and the layout switched to Russian; its undo
      restores `gbhdtn␣` and records the en→ru exception for those keys; then a second `gbhdtn␣` stays as typed.
- [ ] EvalHarness reports combined recall per direction and the wrong-fix rate; layout and typo metrics unchanged.
- [ ] Decision p99 < 5 ms with combined tokens on the real packs.

## Test plan
Core.Tests unit tests, golden cases, replayed keystroke streams; EvalHarness run.

## Definition of Done (CLAUDE.md)
- [ ] Acceptance criteria restated, tests listed, task list created
- [ ] Tests written first and observed failing for the right reason
- [ ] Smallest change that makes them pass
- [ ] `dotnet build -warnaserror` and `dotnet test` fully green (no skipped tests)
- [ ] EvalHarness gates: layout gates unchanged; combined metrics reported
- [ ] Self-review against this ticket, ARCHITECTURE and CLAUDE.md; no dead code or untracked TODOs
- [ ] Docs updated (ARCHITECTURE §5.7, CONTEXT, `data/thresholds/README.md`, ticket status, ROADMAP board); commit message references `#083`
- [ ] Report: metrics, latency, test counts, deferred items, open questions
