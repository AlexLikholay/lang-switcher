# 043 — LangPackBuilder pipeline + licence ledger [cloud]

| Field | Value |
|---|---|
| Milestone | M3 — Language packs |
| Environment | `cloud` |
| Size | M |
| Status | Todo |
| Blocked by | 040 |
| Blocks | 044, 045 |

## Goal
`tools/LangPackBuilder` downloads pinned sources with checksum verification, enforces the licence policy, and drives a deterministic build pipeline into a pack.

## Scope
**In**
- CLI: `build --lang <bcp47> --sources data/sources/<lang>.json --out artifacts/packs/`.
- Source manifest format (`data/sources/*.json`): URL, version, SHA-256, SPDX licence, attribution, NC/ND flags.
- Downloader: HTTPS only, checksum verified, cached in `data/downloads/` (git-ignored); offline mode uses the cache only.
- Licence policy: fail on NC or ND terms, missing licence, or unknown SPDX id; the ledger is written into manifest `sources[]` / `licenses[]`.
- Pipeline stages with pluggable adapters: expand → merge → frequency join → build sections (041, 042) → write pack (040).
- A fast CI step that checks the policy on `data/sources/*.json` without downloading.
- List the source hosts in `data/sources/README.md` (input for human task H3).
- **From 040:** the last stage calls `PackWriter.Write(stream, packVersion, manifest, sections)`; it is deterministic and checks the manifest's shape (every `PackSource` needs name, version, license, attribution), not the licence policy, which is this ticket's.
- **From 041:** the lexicon stage calls `LexiconBuilder.Build(entries)`: forms in ascending ordinal order (`string.CompareOrdinal`), each once, not empty, without U+0000, apostrophes as stored. Canonicalise each form with `LexiconForms.Canonicalize` first (`ʼ` and `’` become `'`), merge the forms that become equal (their classes: decide, e.g. the higher), then sort; the builder throws `ArgumentException` otherwise. Deterministic. 5M forms take about 2 s and a few hundred MB.
- **From 042:** the character-model stage calls `CharModelBuilder.Build(words)`: `(word, weight)` pairs in any order, weights positive and finite, a word may repeat (merged with its weights added in its lower-cased form); not empty, no U+0000, U+FFFF or character outside the BMP, else `ArgumentException`. Identical bytes for the same input on the same runtime and OS (`Math.Log` may differ in its last bit between platforms): build the packs on one OS.

**Out:** affix expansion (044); concrete adapters (045).

## References
ARCHITECTURE §7.2, §7.3; ADR-0012, ADR-0018.

## Projects and interfaces
`tools/LangPackBuilder`, `tests/LangPackBuilder.Tests`, `data/sources/`.

## Acceptance criteria
- [ ] Unit tests with local fixture sources (no network): checksum mismatch → fail; NC licence → fail with a clear message; missing licence → fail.
- [ ] Two builds from the same inputs are byte-identical.
- [ ] The manifest of a fixture pack lists every source with version, licence and attribution.
- [ ] CI policy check runs on every push and fails on a deliberately bad source entry (demonstrated, reverted).

## Test plan
Unit tests with fixtures; determinism test; CI policy job. No golden pairs.

## Definition of Done (CLAUDE.md)
- [ ] Acceptance criteria restated, tests listed, task list created
- [ ] Tests written first and observed failing for the right reason
- [ ] Smallest change that makes them pass
- [ ] `dotnet build -warnaserror` and `dotnet test` fully green (no skipped tests)
- [ ] EvalHarness gates: n/a
- [ ] Self-review against this ticket, ARCHITECTURE and CLAUDE.md; no dead code or untracked TODOs
- [ ] Docs updated (ticket status, ROADMAP board); commit message references `#043`
- [ ] Report: what was done, test counts, deferred items, open questions
