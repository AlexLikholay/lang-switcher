# 042 — Character n-gram model [cloud]

| Field | Value |
|---|---|
| Milestone | M3 — Language packs |
| Environment | `cloud` |
| Size | M |
| Status | Done |
| Blocked by | 040 |
| Blocks | 046 |

## Goal
The character model section (order 5, smoothed, quantized) and `ICharModel.LogProb`, used as a supporting signal in scoring.

## Scope
**In**
- Training from a frequency-weighted word list with word-boundary symbols; smoothing method chosen and recorded here (e.g. interpolated Kneser–Ney or Witten–Bell).
- Quantized storage in section `0x03`; reader over the memory-mapped section.
- `LogProb(word)` length-normalised.
- **From 024:** the scorer normalises: it divides `ICharModel.LogProb(word)`, the natural log with the word's end and not normalised as the interface documents, by the word's characters (Unicode scalars) plus one. Keep `LogProb` unnormalised, or the score normalises twice (this ticket's "`LogProb(word)` length-normalised" read as the term of the score), and finite: a value that is not a finite number at most 0 (an unsmoothed −∞) leaves the word without a score, and nothing converts. A language without a character model has no pack for the policy: no candidate, `NoAction(NoPack)` as the current language.
- **From 040:** implement `IPackSectionReaders.ReadCharModel(ReadOnlyMemory<byte>)` (LanguagePacks) over section `0x03` as memory over the mapped file, without copying; the section starts 8-byte aligned. A reader that throws rejects the pack (`SectionUnreadable`).
- **From 041:** `LexiconSection.Read(ReadOnlyMemory<byte>)` is the lexicon reader; there is no production `IPackSectionReaders` yet: add it here, composing `LexiconSection.Read` with this ticket's reader (`PackLexiconSectionTests` composes the lexicon reader with a fake character model the same way). Whether the character model sees words as typed or in a lookup form (case, apostrophes; `LexiconForms`) is this ticket's to decide.

**Out:** sources (045); scoring weights (024/052).

## References
ARCHITECTURE §5.4 step 6, §7.1; ADR-0005, ADR-0012; CONTEXT: character model.

## Projects and interfaces
`LanguagePacks` (char-model builder and reader), `LanguagePacks.Tests`.

## Acceptance criteria
- [x] On a held-out set of real words vs the same words with shuffled letters, ROC AUC ≥ 0.9 per language (fixture corpora; value reported). `CharModelQualityTests` (fixture lists `tests/LangSwitcher.LanguagePacks.Tests/Fixtures/words-{en,ru,uk}.txt`, authored, ~1.1k words each; trained on four fifths, every fifth word held out): en 0.948, ru 0.985, uk 0.970; mean per symbol −2.39 vs −3.88 (en), −1.97 vs −4.26 (ru), −2.20 vs −4.28 (uk) nats.
- [x] Round-trip: probabilities after quantization differ from the unquantized model by ≤ 0.1 nats on the test set. `CharModelQualityTests` (held-out and shuffled words: at most 0.0004 nats per word), `CharModelTests.Quantization_ChangesALogProbByFarLessThanATenthOfANat` (2,000 synthetic forms, within 0.01).
- [x] Deterministic build (identical bytes). `CharModelTests.TheSameInput_GivesIdenticalBytes_InAnyOrder_AndAtAnyScale` (also reversed input and weights × 1000), `Forms_ThatAreOneInTheirLowerCasedForm_AreOneWord`.
- [x] Query p99 ≤ 20 µs. `CharModelBenchmarkTests`: model of 557,923 synthetic Cyrillic forms (random stems, 9.74 MB section), 200k queries (trained forms, capitalised, ALL CAPS, random strings): p99 10–11 µs in the Debug build the tests run in, 7–9 µs in Release, on the 4-core cloud container.

## Test plan
Unit tests on tiny corpora with hand-computed probabilities; AUC sanity test; benchmarks. No golden pairs.

## Definition of Done (CLAUDE.md)
- [x] Acceptance criteria restated, tests listed, task list created
- [x] Tests written first and observed failing for the right reason (the API in place with every member throwing `NotImplementedException`: all 31 new tests failed on it)
- [x] Smallest change that makes them pass
- [x] `dotnet build -warnaserror` and `dotnet test` fully green (no skipped tests)
- [x] EvalHarness gates: n/a (no engine behaviour changes; the packs' models reach the engine with 046 and 090)
- [x] Self-review against this ticket, ARCHITECTURE and CLAUDE.md; no dead code or untracked TODOs
- [x] Docs updated (ARCHITECTURE §7.1, CONTEXT: character model, RISKS R12, tickets 043, 045, 046, 052, 090, ticket status, ROADMAP board); commit message references `#042`
- [x] Report: smoothing choice, metrics, test counts, deferred items, open questions

## Implementation notes (2026-12-04)
- **Smoothing: interpolated Witten–Bell**, not Kneser–Ney. P(c|h) = (C(h,c) + T(h)·P(c|h′)) / (C(h) + T(h)), h′ the context without its oldest symbol, C the weights seen, T the distinct symbols seen after h; below the empty context, the uniform distribution over the symbols seen and one more, so no word is impossible and `LogProb` is always finite and ≤ 0 (from 024). Witten–Bell takes the fractional counts of a frequency-weighted list as they are; Kneser–Ney estimates its discounts from the n-grams seen once and twice, which weights do not tell. Weights are scaled to average 1 per word, so the model does not depend on their scale and T stays on the scale of a word list.
- **Symbols and case (from 041), decided here:** the model sees one symbol per Unicode scalar, as the scorer counts characters, in the word's **lower-cased form with apostrophes unified** (`LexiconForms.Lowered`), in training and in queries: case says nothing about the language, so `Привет`, `ПРИВЕТ` and `привет` score alike, as they do in the lexicon's class (`GHBDTN` scores as `привет`). A scalar outside the BMP, U+0000 and U+FFFF are one unknown symbol (training refuses them); U+0000 is the boundary, the context of the first symbol and the symbol after the last. Forms that become one word are merged, weights added.
- **`LogProb` stays unnormalised** (from 024): the natural log of the word with its end; the scorer divides by characters + 1.
- **Format** (ARCHITECTURE §7.1): a trie of the contexts seen, most recent symbol first, so a context's parent is the one Witten–Bell backs off to; each context stores its predictions (u16 symbol, u16 value) and the share it leaves to its parent; a value `q` is `−q·step` nats, `step` = the largest magnitude / 65,535 (u16, not a u8 codebook: a word's error stays below 0.001 nats, where 8 bits would add up to tenths over a long word). The representation is exact: an unseen symbol's probability is the share times its probability in the parent. `CharModelSection.Read` checks the structure once (ranges, ascending labels, arcs pointing forward, constants in range), so a lookup stays inside the section, ends and is finite at most 0; a malformed section throws `InvalidDataException`, which rejects the pack (`SectionUnreadable`). `CharModelTests.ACorruptedSection_…` flips bytes 3,000 times: each is rejected or still gives finite log-probabilities ≤ 0.
- **Production `IPackSectionReaders` (from 040, 041):** `PackSectionReaders` composes `LexiconSection.Read` and `CharModelSection.Read`, both over the mapped section without copying (`PackCharModelSectionTests`).
- **Debug build:** the tests run without optimizations, where a property getter is a call; the lookup reads its arrays through fields of a `ref struct` (p99 22 µs → 11 µs in Debug).
- **Test counts:** LanguagePacks.Tests 146 (31 new); whole run on Linux 2027 (1996 before).
- **CI:** [run 47414576969](https://github.com/AlexLikholay/lang-switcher/actions/runs/47414576969) (push) on `b2e6267`: both jobs green (Linux 2 min, Windows 3.5 min); on `ubuntu-latest` 2027 tests in 8 projects, on `windows-latest` 2462 in 11, none failed or skipped.

## Open for later tickets
- **043:** the character-model stage calls `CharModelBuilder.Build(words)`: `(word, weight)` pairs in any order, weights positive and finite, a word may repeat (merged in its lower-cased form); not empty, no U+0000, U+FFFF or character outside the BMP. The bytes are identical for the same input on the same runtime and OS (`Math.Log` may differ in the last bit between platforms): build the packs on one OS (046).
- **045:** the frequency join gives each form its weight (its corpus count, with a floor for forms the frequency list lacks, or a log scale): measure the choice with 050 on real packs; the fixtures weigh every word 1.
- **046:** report the real character-model sections' sizes; 557,923 synthetic forms with random stems give 9.74 MB, more contexts than real words would; flag R12 over 20 MB (pruning rare contexts would shrink it without a format change).
- **052:** the term `logP(w)/(n+1)` is about −2 to −2.4 nats for held-out real words and −3.9 to −4.3 for shuffled ones on the fixtures: calibrate `w2` on the real packs.
- **090:** load the packs with `PackLexiconProvider.Load(paths, new PackSectionReaders(), diagnostics)`.
