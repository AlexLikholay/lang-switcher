# 050 — EvalHarness core [cloud]

| Field | Value |
|---|---|
| Milestone | M4 — EvalHarness, calibration, CI gates |
| Environment | `cloud` |
| Size | M |
| Status | Todo |
| Blocked by | 020, 032, 046 |
| Blocks | 051, 052, 053 |

## Goal
`tools/EvalHarness` replays clean and synthetically broken text through the real engine on the fake platform with real packs, and reports the ADR-0023 metrics.

## Scope
**In**
- CLI: `eval run --corpus <dir> --packs <dir> --thresholds <file> --split calibration|gate --out <report>`.
- Clean mode: text typed in its own layout; every engine action is an FP.
- Broken mode: the true layout's key sequence rendered in each other installed layout; expected conversion back to the true language; wrong-language conversions counted separately.
- Correctable-token classification (ADR-0023); per-direction recall over correctable tokens; raw recall; per-reason `NoAction` counters; decision-latency histogram.
- Regression set: `data/eval/regression/*.tsv` plus the 032 golden suite run against real packs.
- Output: JSON (machine) and Markdown (human) reports; deterministic results.
- **From 020:** type corpora with `FakePlatform` and `KeystrokeScript.Type(text, layout)` through the committed snapshots; a run is deterministic (one thread, fake time). A script is built in memory before it plays, so build one per document or sentence; a character a layout cannot type without Caps Lock or a dead key throws.
- **From 021:** publish a classified focus that is no password field (`FakePlatform.Focus.Publish`) before the script plays: until then the engine buffers nothing.
- **From 023:** `NoActionReason` gives each no action its reason, in step order: count them per direction. The length rule on both cores costs recall for three-letter words with an ambiguous edge key (`это` typed `'nj`; ARCHITECTURE §5.4 step 2, decision of 2026-12-02): the report shows how much.
- **From 024:** the policy decides with `Thresholds` (`Thresholds.Parse` of `--thresholds`), a `FocusSnapshot` and an `AppProfile`: publish a focus whose `CanReadText` matches the path the run measures (`verified` or `unverified`). New reasons to count: `VerificationRequired`, `InsufficientEvidence`; `Ambiguous` is now a low Margin.
- **From 025:** the engine keeps a context history per focus context and the last manual layout per script, which change the scores (`contextPrior`) and break ties: replay each focus context's tokens in order through the engine, so that the history builds as in use, or report at session start too; the user's own layout switches are scripted (`KeystrokeScript.SwitchLayout`), the engine's are not manual.
- **From 026:** the engine counts, through `IDiagnosticsSink`, every no action by its `NoActionReason` (new: `VerifyMismatch`, `VerifyUnavailable`, `GateTimeout`, `InternalError`), each candidate the token filter blocks by its `TokenFilterReason`, and each correction's `CorrectionOutcome` (`Applied`, `NotInserted`, `Partial`, `SwitchUnconfirmed`); it times `EngineMetric.Verification` beside `Decision`, `Injection` and `LayoutSwitch`. `NotInserted` and `Partial` are outcomes, not no-action reasons.
- **From 032:** the golden suite is `tests/golden/golden-pairs.tsv` (102 cases, format in `tests/golden/README.md`): each case's script, setup and outcome (surface text, current layout, the last no action or correction outcome counted). Its parser and runner are test code of Core.Tests (`tests/LangSwitcher.Core.Tests/Golden/`, using `TestSupport`): share them with EvalHarness (linked sources, as `tests/Shared/` does) rather than copy them, and replace the fixture lexicon (`tests/golden/lexicon.tsv`, unlisted strings −4.5 per character and word end) by a provider of the real packs. Cases whose expectation rests on the fixture's scores (`forbidden/oeg-rare-word`, the `ghbdsn` cases with `word=ru:привыт`) will differ: list the differences, never change an expectation to match a pack.
- **From 041:** lookups try the exact form, then the lower-cased form (apostrophes unified), and the user lexicon matches in any case, so capitalised and ALL CAPS words are vetoed, eligible and scored as their lower-case forms: report FP and recall for capitalised tokens separately, so that the effect of this rule on the real packs shows.

- **From 045:** frequency classes are `1 + ⌊log₂(count per 2³⁰ corpus tokens)⌋` of the form's join key (lower case, `ё` as `е`), 0 for a form no frequency list has; `minVetoFreq` is 0, so every lexicon form vetoes. Forms with apostrophes have no count (the OpenSubtitles lists split `don't`, `п'ять` at the apostrophe) and are in class 0, and the uk corpus is small (5.2M tokens, much of it Russian: 4.0 % of uk forms have a count, `Київ` none): report recall for words in class 0 separately, per language. Measure the character-model weight choice (the key's corpus count, at least 1; ticket 042) on the real packs.
- **From 046:** CI's Linux job keeps the real packs as the `language-packs` artifact of each run (`en.lspack`, `ru.lspack`, `uk.lspack`, their `*.attribution.txt` and the validation report); locally `LangPackBuilder build` makes them into `artifacts/packs/` (commands in `docs/packs/README.md`, which also gives their SHA-256: a build that differs is not the measured pack). Load them through `PackLexiconProvider` with `new PackSectionReaders()`, as `LangPackBuilder report` does.

**Out:** corpora (051); calibration (052); CI gating (054).

## References
ARCHITECTURE §11.1; ADR-0015, ADR-0023; CONTEXT: EvalHarness, correctable token, wrong-language rate, recall.

## Projects and interfaces
`tools/EvalHarness`, `tests/EvalHarness.Tests`; uses `Core`, `LanguagePacks`, `Platform.Fake`.

## Acceptance criteria
- [ ] On fixture corpora with hand-computed expectations, every metric matches exactly.
- [ ] Two runs with the same inputs produce identical reports.
- [ ] Throughput reported (words/second); 300k words per language finish within the CI time budget (value recorded).
- [ ] The golden suite runs against real packs; differences from fixture-lexicon results are listed for review.

## Test plan
Unit tests of metric computation and correctable-token classification; fixture-corpus end-to-end tests; determinism test.

## Definition of Done (CLAUDE.md)
- [ ] Acceptance criteria restated, tests listed, task list created
- [ ] Tests written first and observed failing for the right reason
- [ ] Smallest change that makes them pass
- [ ] `dotnet build -warnaserror` and `dotnet test` fully green (no skipped tests)
- [ ] EvalHarness gates: the harness itself; first baseline report attached (no gate yet)
- [ ] Self-review against this ticket, ARCHITECTURE and CLAUDE.md; no dead code or untracked TODOs
- [ ] Docs updated (ticket status, ROADMAP board); commit message references `#050`
- [ ] Report: what was done, test counts, first metrics, deferred items, open questions
