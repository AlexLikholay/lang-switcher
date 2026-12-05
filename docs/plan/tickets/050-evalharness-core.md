# 050 — EvalHarness core [cloud]

| Field | Value |
|---|---|
| Milestone | M4 — EvalHarness, calibration, CI gates |
| Environment | `cloud` |
| Size | M |
| Status | Done |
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
- [x] On fixture corpora with hand-computed expectations, every metric matches exactly. `EvaluationTests` (one document per language, every direction; each expectation's arithmetic in the test), `CorrectableClassifierTests`, `ReportWriterTests`.
- [x] Two runs with the same inputs produce identical reports. `ReportWriterTests.TwoRunsOnTheSameInputs_GiveIdenticalReports`, `CliTests.Run_WritesTheReports_IdenticallyTwice` (`report.json`, `report.md` byte-identical; the timing files are measured and kept apart).
- [x] Throughput reported (words/second); 300k words per language finish within the CI time budget (value recorded). Synthetic text (decision of 2026-12-05, below): the gate split of about 300k words per language, each typed in 3 modes, ran in 64 s in all (Release, 4 vCPUs).
- [x] The golden suite runs against real packs; differences from fixture-lexicon results are listed for review. 7 of 102 differ (below).

## Test plan
Unit tests of metric computation and correctable-token classification; fixture-corpus end-to-end tests; determinism test.

## Definition of Done (CLAUDE.md)
- [x] Acceptance criteria restated, tests listed, task list created
- [x] Tests written first and observed failing for the right reason (`Keystrokes`, `CorpusTests`, `CorrectableClassifierTests`, `EvaluationTests`: 1 + 26 + 12 failures on `NotImplementedException` stubs; one more on a wrong length-rule cost, then fixed). The report, golden-regression and CLI tests were written after their code; each was checked by mutation instead (an unrounded rate, differences not listed, a timestamp in the report, switches allowed, a bucket bound off by one: each failed the tests meant for it, then reverted)
- [x] Smallest change that makes them pass
- [x] `dotnet build -warnaserror` and `dotnet test` fully green (no skipped tests): 2315 tests on Linux (EvalHarness.Tests 58, Platform.Fake.Tests 690)
- [x] EvalHarness gates: the harness itself; first baseline report below (no gate yet)
- [x] Self-review against this ticket, ARCHITECTURE and CLAUDE.md; no dead code or untracked TODOs
- [x] Docs updated (ARCHITECTURE §3, §11.1; CONTEXT: EvalHarness, evaluation document, broken token, regression set, correctable token; `tools/EvalHarness/README.md`, `data/eval/regression/README.md`; tickets 051–054; ticket status, ROADMAP board); commit message references `#050`
- [x] Report: what was done, test counts, first metrics, deferred items, open questions

## Implementation notes (2026-12-05)
- **Decided here** (with the user, 2026-12-05): a corpus is `<dir>/<language>/*.txt`, each non-empty line an *evaluation document* (one engine, surface and field from session start per line); the split is the first byte of the SHA-256 of the line (below 128 calibration, else gate). Throughput is measured on synthetic text until 051's corpora exist.
- **Decided here** (test infrastructure): the fake layout service refuses the engine's switches, so every token of a document is typed in the mode's layout (otherwise only the first broken token of a line would be broken) while the context history builds; `Outcome.SwitchUnconfirmed` is therefore left out of the counters. Outcomes are read from the surface word by word (corrected, untouched, wrong); the reasons are counted per run. Decision latency is taken on the system's clock through a `TimeProvider` whose timers and time of day stay fake, so the results stay deterministic; the context history reads the same timestamps and expires after 10 minutes, longer than a document. Reports: `report.json`/`report.md` deterministic, `timing.json`/`timing.md` measured.
- **Correctable tokens** are classified with the engine's own segmentation, rendering and token filter (Core gains `InternalsVisibleTo("EvalHarness")`), in the policy's order with the true layout as the candidate. A text that another layout types identically can be converted though the true layout is not eligible (en→ru: `Санкт-Петербург` is eligible in the uk pack, so 4,543 tokens are corrected but not correctable): raw recall counts them.
- **Sharing:** the golden runner and the support it needs (`GoldenCase`, `GoldenRunner`, `Layouts`, `Typing`, `TestUserData`, `RecordingDiagnostics`, `AlwaysArmedKeyboard`) moved to `tests/Shared/Golden`, linked into Core.Tests and EvalHarness; what a case decides with is `GoldenData` (thresholds, lexicons from the setup): the fixture's in Core.Tests (`GoldenFixture`), the real packs with `word=`, `packs=`, `slow`, `fault` in EvalHarness (`GoldenRegression.OnPacks`). The runner runs the engine on a thread of its own (no xUnit in the tool). Platform.Fake gains `KeystrokeScript.Keystrokes`.
- **First run on the real packs** (packs of `docs/packs/README.md`, committed thresholds, synthetic text: 7 authored sentences per language, rotated and paired; not a quality measure, the corpora are 051's): no FP in about 290k clean words per language; no wrong-language conversion; recall over correctable tokens 100 % in every direction but en→uk 98.0 % and ru→uk 92.7 %: the uk class-0 words `Київ`, `Львів` end in `InsufficientEvidence` (class-0 recall 0 %, capitalised recall 50 %); the length rule cost 4,846 tokens en→ru (`'nj`, `,sk`…).
- **Throughput** (Release, cloud container, 4 vCPUs): the gate split of that text, 290k–307k words per language, each typed in 3 modes (2.66M tokens), in 64 s: 43k–48k typed words per second. Decision latency over 2.19M decisions: p50 5.1 µs, p99 38.2 µs, max 15.4 ms (the first, JIT).
- **The golden suite on the real packs** differs from the fixture's outcomes in 7 of 102 cases (expectations unchanged, for review):
  - `ru-uk/ghbdsn-after-switch-to-russian`, `ru-uk/ghbdsn-russian-history`: `привыт` is no word of the real ru pack, so `ghbdsn` becomes `привіт` (uk) rather than the fixture's `привыт`.
  - `forbidden/ghbdsn-session-start`, `forbidden/ghbdsn-history-expired`, `forbidden/ghbdsn-other-focus`: for the same reason there is no ru/uk ambiguity: `привіт` is converted instead of `NoAction(Ambiguous)`.
  - `forbidden/oeg-rare-word`: `щуп` scores higher in the real pack than the fixture's class 1: `oeg` becomes `щуп` (`Applied`, expected `InsufficientEvidence`).
  - `pair/ds-with-ukrainian-vi`: same text `ds␣буду␣`, but the layout stays US (`00000409`) where the fixture switched to Russian.
- **CI:** [run 47506579674](https://github.com/AlexLikholay/lang-switcher/actions/runs/47506579674) (push) on `65eccfd`: both jobs green (Linux 4.7 min, Windows 3.3 min); on `ubuntu-latest` 2315 tests in 8 projects, on `windows-latest` 2750 in 11, none failed or skipped.
- **Open for later tickets:** 051 (corpus format and normalisation of characters the layouts cannot type; notes there), 052 (other threshold sets need runs with another focus or profile; the class-0 uk words; the character-model weight choice of 042/045, which needs corpora), 053 (timing numbers above), 054 (the JSON fields to gate; exit 0 whatever the metrics).

