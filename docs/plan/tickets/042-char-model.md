# 042 — Character n-gram model [cloud]

| Field | Value |
|---|---|
| Milestone | M3 — Language packs |
| Environment | `cloud` |
| Size | M |
| Status | Todo |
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
- [ ] On a held-out set of real words vs the same words with shuffled letters, ROC AUC ≥ 0.9 per language (fixture corpora; value reported).
- [ ] Round-trip: probabilities after quantization differ from the unquantized model by ≤ 0.1 nats on the test set.
- [ ] Deterministic build (identical bytes).
- [ ] Query p99 ≤ 20 µs.

## Test plan
Unit tests on tiny corpora with hand-computed probabilities; AUC sanity test; benchmarks. No golden pairs.

## Definition of Done (CLAUDE.md)
- [ ] Acceptance criteria restated, tests listed, task list created
- [ ] Tests written first and observed failing for the right reason
- [ ] Smallest change that makes them pass
- [ ] `dotnet build -warnaserror` and `dotnet test` fully green (no skipped tests)
- [ ] EvalHarness gates: n/a
- [ ] Self-review against this ticket, ARCHITECTURE and CLAUDE.md; no dead code or untracked TODOs
- [ ] Docs updated (ticket status, ROADMAP board); commit message references `#042`
- [ ] Report: smoothing choice, metrics, test counts, deferred items, open questions
