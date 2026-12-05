# 052 — Threshold calibration [cloud]

| Field | Value |
|---|---|
| Milestone | M4 — EvalHarness, calibration, CI gates |
| Environment | `cloud` |
| Size | M |
| Status | Done — targets open in 055, 056 |
| Blocked by | 024, 050, 051 |
| Blocks | 054, 055, 056, 057, 098 |

## Goal
Calibrate scoring weights and every threshold set on the calibration split under the FP targets of ADR-0023, and commit `data/thresholds/thresholds.json`.

## Scope
**In**
- `eval calibrate`: search weights and `(T_act, T_margin)` per set (`normal.verified`, `normal.unverified`, `strict.verified`, `strict.unverified`, `pair`) maximising correctable recall subject to the set's FP target and the wrong-language target.
- Deterministic output with provenance (pack SHA-256s, corpus hashes, harness version).
- Evaluate on the gate split; report.
- May compare SCOWL sizes (045 parameter) and `minVetoFreq` sensitivity; changes to builder defaults are separate commits.
- **From 024:** `thresholds.json` format 1 is read strictly (`Thresholds.Parse`, `data/thresholds/README.md`): unknown members are rejected, so provenance needs format 2 and its reader in Core. Every weight and threshold positive and finite; each `unverified` threshold at least its `verified` one, each `strict` one at least the `normal` one; `pair` is not ordered against the others. The committed values are conservative guesses on a scale of frequency classes and nats per symbol. A decision does not expose its Evidence and Margin: calibration needs them per token, content-free.
- **From 025:** `contextPrior` (`w3`) now has a source: the share of the language's labels in the context history of the focus, 0 to 1, on the as-typed text too (the current language's). Its committed value, 1, is a guess; calibrate it with the others on replayed streams, where the history builds as in use.
- **From 042:** the character-model term `logP(w)/(n+1)` (case-folded model, Witten–Bell) is about −2.0 to −2.4 nats for held-out real words and −3.9 to −4.3 for the same words shuffled on the fixtures (`CharModelQualityTests`): calibrate `w2` on the real packs.

- **From 045:** the real scale (`RelativeFrequencyJoin`): class = `1 + ⌊log₂(count · 2³⁰ / corpus tokens)⌋`, 0 without a count; frequent words land at 19–22 (`hello` 20, `привет` 21, `привіт` and `дякую` 20, `люблю` 19), the most frequent at 25–26, one occurrence per million tokens at 11. The committed thresholds assumed a frequent word near 10 (`data/thresholds/README.md`): with weight 1, Evidence is now about 10 higher for a frequent candidate, so recalibrate `w1` and the `act` values on this scale before relying on them. `minVetoFreq` is 0 in every source manifest (every lexicon form vetoes); raising it to 1 would let forms without a corpus count (en 32 %, ru 68 %, uk 96 % of the lexicon) stop vetoing: measure before changing. "SCOWL size" is now the choice of the Hunspell dictionary (en_US = size 60, en_US-large = size 70).
- **From 050:** `Evaluation.Run(documents, setup)` gives the metrics of one threshold file (`CorpusResult`); the decisions use `normal.verified` only (readable field, default profile), so the other sets need runs with the focus or profile changed (`Evaluation`'s focus snapshot). The harness refuses the engine's layout switches, so each token stays broken. On the real packs (synthetic text, report in ticket 050) the class-0 words of uk (`Київ`, `Львів`) fail on `InsufficientEvidence` at the committed thresholds; the golden suite on the real packs differs from the fixture's outcomes in 7 cases (listed in 050). Still open from 045: measure the character-model weight choice (corpus count vs a log scale) with two pack builds.
- **From 051:** the corpora: `eval fetch --manifests data/eval/corpora --out eval/corpora` (about 50 s and 140 MB of downloads into `data/downloads/`, mostly UD Taiga), then `run --corpus eval/corpora --split calibration`; the authored sets are a corpus of their own (`--corpus data/eval/authored`) and the regression set has their 36 forbidden cases (all pass at the committed thresholds). First measurement at the committed thresholds on the gate split (report in ticket 051): clean FP per 10k words en 2.08, ru 0.61, uk 0.82 (target ≤ 1); recall en→uk 89.8 % and ru→uk 85.1 % (target ≥ 90 %); wrong-language en→uk 12.9 per 10k, en→ru 2.7, uk→ru 2.5, ru→uk 1.8 (target ≤ 1). The authored en chat set has 18 FP in 1,562 words (English chat abbreviations that type Russian words in Russian, e.g. `afk` → `фал`); every other authored category has none. Clean mode now types a token its document's layout cannot type in another installed layout after the user's own switch (`Switched`), so mixed text counts toward FP.

**Out:** CI enforcement (054).

## References
ARCHITECTURE §5.4, §11.1; ADR-0005, ADR-0015, ADR-0023.

## Projects and interfaces
`tools/EvalHarness` (calibrator), `data/thresholds/thresholds.json`, `tests/EvalHarness.Tests`.

## Acceptance criteria
- [x] `thresholds.json` produced, validated by the 024 parser, committed. Format 2 with its provenance; `ThresholdsTests.TheCommittedThresholds_AreValid`.
- [ ] On the gate split: `normal.verified` FP ≤ 1/10,000; `normal.unverified` and `strict.*` ≤ 1/30,000; `pair` ≤ 1/100,000; wrong-language ≤ 1/10,000; correctable recall ≥ 90 % per direction. **Not all met** (below); recall was asked of `normal.verified` only (decision of 2026-12-05).
- [x] If any target is unreachable, the ticket stops and reports the numbers and options. Targets are never loosened (CLAUDE.md). Reported on 2026-12-05; the user chose to commit the calibrated thresholds with the targets recorded as open, and to follow up in 055, 056 and 057.
- [x] Re-running calibration on the same inputs yields identical thresholds. Two runs of `eval calibrate` gave byte-identical `thresholds.json` and `calibration.md`; `CalibrationTests.Calibration_IsDeterministic`, `CliTests.Calibrate_WritesValidThresholdsWithTheirProvenance_IdenticallyTwice`.

## Test plan
Unit tests of the optimiser on synthetic score distributions with a known optimum; full calibration run; gate-split evaluation. Golden suite re-run with calibrated thresholds.

## Definition of Done (CLAUDE.md)
- [x] Acceptance criteria restated, tests listed, task list created
- [x] Tests written first and observed failing for the right reason (Core: `ScoredTokenTests` 26 of 27 and the format-2 cases of `ThresholdsTests` 16, on `NotImplementedException` stubs). The harness's calibration tests were written after their code and checked by mutation instead (below)
- [x] Smallest change that makes them pass
- [x] `dotnet build -warnaserror` and `dotnet test` fully green (no skipped tests): 2461 tests on Linux (Core.Tests 1193, EvalHarness.Tests 158; 2387 before)
- [ ] EvalHarness gates: run on the gate split; all targets met — run; not all met (below)
- [x] Self-review against this ticket, ARCHITECTURE and CLAUDE.md; no dead code or untracked TODOs
- [x] Docs updated (RISKS R10/R13, ARCHITECTURE §3, §4.1, §5.4, §11.1, CONTEXT, `data/thresholds/README.md`, `tests/golden/README.md`, `tools/EvalHarness/README.md`, `docs/eval/CALIBRATION.md`, tickets 054–057, ticket status, ROADMAP board); commit message references `#052`
- [x] Report: metrics per set and direction, test counts, deferred items, open questions

## Implementation notes (2026-12-05)
- **Decided here** (with the user, 2026-12-05): recall ≥ 90 % is asked of `normal.verified` only, the gated set (ADR-0023, ARCHITECTURE §11.1); FP and wrong-language targets of every set. `pair` is calibrated from runs with the pair rule on, at least `strict.unverified` in both thresholds. The authored sets' calibration split counts as clean text of its language. After the stop report: commit the calibrated thresholds with the open targets recorded (option A), and open tickets for a same-script word rule (055), Ukrainian frequency data (056) and the layout state found below (057).
- **Read from the docs, not decided anew:** the reader keeps format 1 (the tests' fixture thresholds and every format-1 test) and adds format 2, whose `provenance` is required; `FormatVersion` is 2, the format of calibrated values. The user-lexicon weight cannot be calibrated (no corpus has user data): it stays 10, and the lexicon-frequency weight is 1 (the scale; every weight times a constant decides alike with the thresholds times it).
- **Design:**
  - Core: `ScoreTerms`, `ScoredLayout`, `ScoredToken` (`Choose`, `Analyse`, `ConvertTo`), `ScoredPair` (`Passes`, `Analyse`), `ScoreContext`, `ScoreChoice`, `ScoreAnalysis`, `IDecisionObserver`; `DecisionPolicy` decides steps 6 to 8 and the pair's thresholds through them (the private `Choose`, `Pick`, `ScoreOf` and `TieBreakContext` moved there unchanged), and reports every decision to an optional observer (`EngineSettings.Observer`, internal); `Scorer.Terms`. `Thresholds`: format 2, `Provenance` (`ThresholdsProvenance`), `ToJson`. `InternalsVisibleTo("EvalHarness.Tests")`.
  - EvalHarness: `EvalSet` and `run --set`; `Recording` (`RecordedCorpus`, `RecordedRun`, `RecordedDecision`: a veto's label or a scored token, which texts are the token's own text, whether it is correctable), `Replay` (`ReplayParams`, `ReplayMetrics`, `Mismatches`), `ThresholdGrid`, `GridCounts` (every cell's count from marks at rectangle corners), `ThresholdSearch`, `Calibrator`, `CalibrationCommand` (`calibrate`, `calibration.md`).
  - Tests that compute their expectations by hand from the conservative values of 024 (Core's golden suite and scoring cases, the harness's fixture metrics) now read them from `tests/golden/thresholds.json` (`TestThresholds.Fixture`, `Fixture.Thresholds`), unchanged; six of them failed on the calibrated values (two golden cases, a scoring case, three fixture metrics) and none of their expectations changed. `TestThresholds.Committed` reads the calibrated file.
  - The tracer host's words rise from class 12 to 16, so that they convert above the calibrated `normal.unverified` `act` (12.25) with a context-prior weight of 2 against them (ARCHITECTURE §4.1); the Windows E2E tests of ticket 015 check it in CI.
- **Found while building it:**
  - A conversion to the token's own text through another layout (a text that layout types alike, ticket 050's `Санкт-Петербург`) is a correction: the recording keeps which texts are the token's own (`OwnTexts`) instead of asking for the true layout among a text's layouts; `CalibrationTests.AConversionToTheTokensOwnText_InAnotherLayout_IsNoWrongLanguage`.
  - The engine's own conversions change what it sees after them in clean mixed text: once it converts a token typed after the user's switch, the next tokens are decided in another layout (a recording with every threshold `double.Epsilon` gave 75 Russian FP where a recording with realistic thresholds gave 3). The calibration therefore records again with the thresholds it found until they repeat (3 recordings); the cause is ticket 057's.
- **Checked by mutation** (each failing the tests meant for it, then reverted): the grid's sums without the corner subtraction, the search taking the first of equal cells, the replay without a veto's label, with a history of 100 labels, counting a conversion to another layout's same text as wrong. Survived, and why it is kept: removing the ceiling of `normal.verified` (at most the stricter set) changes no test, since a looser FP target never gives higher thresholds at equal recall; the `Thresholds` constructor rejects the disorder it guards against.
- **Calibration** (packs of `docs/packs/README.md`, the same SHA-256; calibration split: 42,043 corpus and 1,812 authored documents; 1,915,252 decisions, 837,701 scored; 3 recordings, about 14 minutes on 4 vCPUs; report `docs/eval/CALIBRATION.md`): weights `lexiconFrequency` 1, `charModel` 1, `contextPrior` 2, `userLexicon` 10; every set `act` 12.25, `margin` 9.25 (`normal.verified` reached the stricter set's ceiling: the binding constraint is wrong-language, not FP).
- **Gate split** (real engine, `eval run --set …`; FP and wrong-language per 10k words):

  | Set | FP en | FP ru | FP uk | Target |
  |---|---|---|---|---|
  | `normal.verified` | 0.14 (4) | 0 | 0.41 (10) | ≤ 1 ✅ |
  | `normal.unverified`, `strict.*` | 0.14 | 0 | 0.41 | ≤ 0.33 ❌ uk |
  | `pair` (pair conversions in clean text) | 0 | 0 | 0 | ≤ 0.1 ✅ |

  | Direction | Recall % | Wrong / 10k |
  |---|---|---|
  | ru→en | 97.36 | 0.04 |
  | uk→en | 97.37 | 0 |
  | en→ru | 95.83 | 0.27 |
  | uk→ru | **67.72** | 0.69 (pair: 0.73) |
  | en→uk | **88.69** | **1.41** |
  | ru→uk | **75.44** | 0.95 (pair: 1.04) |

  Every set measured the same (their thresholds are equal). Authored sets (gate split): no FP in any language. Golden suite on the real packs: 1 of 102 differs from the fixture's outcomes (`pair/ds-with-ukrainian-vi`, as in 050; the other six of 050 are gone); regression set 36 cases, 0 failures.
- **Why the targets are missed** (examples from the calibration split): Ukrainian forms whose Russian twin of the same keys is a word of a far higher class (`гонці` → `гонцы`, `новій` → `новый`, `сестрі` → `сестры`; the uk pack has a count for about 4 % of its forms), and Russian words typed on the Ukrainian layout (or the reverse), right on screen already, converted to Latin text (`еще` → `tot`, `башт` → `,fin`). Lowering the thresholds raises recall and these conversions together. Tickets 055 and 056.
- **CI:** [run 47523911482](https://github.com/AlexLikholay/lang-switcher/actions/runs/47523911482) (push) on `9dc5ea7`: both jobs green (Linux 4.0 min, Windows 2.8 min); on `ubuntu-latest` 2461 tests in 8 projects, on `windows-latest` 2896 in 11 (with the E2E tests of the tracer host, whose words now have class 16), none failed or skipped.
- **Open for later tickets:** 054 (blocked by 055 and 056; the `--set` runs and `inputs.set`; the authored sets have no FP), 055, 056, 057 (above), 090 (the tracer's class), 098 (the calibrated thresholds are those of the real-app matrix).
- **Open questions:** whether `pair` should be required to be at least `strict.unverified` in the file's rules (024's question; the calibration puts it there).
