# 052 — Threshold calibration [cloud]

| Field | Value |
|---|---|
| Milestone | M4 — EvalHarness, calibration, CI gates |
| Environment | `cloud` |
| Size | M |
| Status | Todo |
| Blocked by | 024, 050, 051 |
| Blocks | 054, 098 |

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
- [ ] `thresholds.json` produced, validated by the 024 parser, committed.
- [ ] On the gate split: `normal.verified` FP ≤ 1/10,000; `normal.unverified` and `strict.*` ≤ 1/30,000; `pair` ≤ 1/100,000; wrong-language ≤ 1/10,000; correctable recall ≥ 90 % per direction.
- [ ] If any target is unreachable, the ticket stops and reports the numbers and options. Targets are never loosened (CLAUDE.md).
- [ ] Re-running calibration on the same inputs yields identical thresholds.

## Test plan
Unit tests of the optimiser on synthetic score distributions with a known optimum; full calibration run; gate-split evaluation. Golden suite re-run with calibrated thresholds.

## Definition of Done (CLAUDE.md)
- [ ] Acceptance criteria restated, tests listed, task list created
- [ ] Tests written first and observed failing for the right reason
- [ ] Smallest change that makes them pass
- [ ] `dotnet build -warnaserror` and `dotnet test` fully green (no skipped tests)
- [ ] EvalHarness gates: run on the gate split; all targets met
- [ ] Self-review against this ticket, ARCHITECTURE and CLAUDE.md; no dead code or untracked TODOs
- [ ] Docs updated (RISKS R10/R13, ticket status, ROADMAP board); commit message references `#052`
- [ ] Report: metrics per set and direction, test counts, deferred items, open questions
