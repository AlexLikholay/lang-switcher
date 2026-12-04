# 043 — LangPackBuilder pipeline + licence ledger [cloud]

| Field | Value |
|---|---|
| Milestone | M3 — Language packs |
| Environment | `cloud` |
| Size | M |
| Status | Done |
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
- [x] Unit tests with local fixture sources (no network): checksum mismatch → fail; NC licence → fail with a clear message; missing licence → fail.
- [x] Two builds from the same inputs are byte-identical.
- [x] The manifest of a fixture pack lists every source with version, licence and attribution.
- [x] CI policy check runs on every push and fails on a deliberately bad source entry (demonstrated, reverted).

## Test plan
Unit tests with fixtures; determinism test; CI policy job. No golden pairs.

## Definition of Done (CLAUDE.md)
- [x] Acceptance criteria restated, tests listed, task list created
- [x] Tests written first and observed failing for the right reason (the API in place with every member throwing `NotImplementedException`: 78 of the 81 new tests failed on it; the 3 that passed check the empty committed `data/sources/`)
- [x] Smallest change that makes them pass
- [x] `dotnet build -warnaserror` and `dotnet test` fully green (no skipped tests)
- [x] EvalHarness gates: n/a (no engine behaviour changes)
- [x] Self-review against this ticket, ARCHITECTURE and CLAUDE.md; no dead code or untracked TODOs
- [x] Docs updated (ARCHITECTURE §7.3, CONTEXT: source manifest, licence policy, licence ledger, source adapter; `data/sources/README.md`; tickets 044, 045, 046; ticket status, ROADMAP board); commit message references `#043`
- [x] Report: what was done, test counts, deferred items, open questions

## Implementation notes (2026-12-04)
- **Source manifest** (`data/sources/<bcp47>.json`, format in `data/sources/README.md`): besides the sources it holds the pack's version and language facts (`script`, `alphabet`, `inWordChars`, `minVetoFreq`), which go into the pack's manifest as they are — decided here, since the pipeline needs them and they belong to one language like its sources; 045 fills the real values. Every field is required and an unknown field fails (`JsonUnmappedMemberHandling.Disallow`), so a typo such as `nonComercial` is never silently ignored. `SourceManifest.Parse` reports every problem of every source at once, each naming the file and the source; a `SourceManifest` exists only once all pass, so the pipeline never sees an unchecked one.
- **Licence policy** (`LicensePolicy`, toward safety): the licence must be in the builder's own table of SPDX ids (exact spelling; no SPDX expressions such as `GPL-2.0 OR MPL-1.1`: the ledger records the licence chosen). An id not in the table fails even if SPDX knows it, so accepting a new licence is a reviewed change. NC and ND are both declared flags (each required, each must be `false`) and properties of the id in the table (`CC-BY-NC-SA-4.0` fails even with both flags `false`). Also checked: name, version, adapter, attribution present, names unique, an absolute `https://` URL, a SHA-256 of 64 lower-case hex digits. The check runs before anything is downloaded, so NC data are never fetched.
- **Downloader** (`SourceCache`): files kept as `data/downloads/<sha256>/<file name>`; a cached file is re-hashed on every use; online, a missing or mismatched file is downloaded (HTTPS only, a redirect away from HTTPS fails) into `.part`, hashed while written, and moved into place only if it matches; offline (`--offline`), only the cache is read. A mismatch never leaves a file behind.
- **Pipeline** (`PackPipeline`): adapters known → fetch every source → expand (word-form adapters) → merge (`LexiconForms.Canonicalize`, a set, so forms that become equal are one form and get one class from the join) → frequency join (counts of canonical forms summed across lines and sources; forms only in a frequency list are not added) → sort ordinally → `LexiconBuilder.Build`, `CharModelBuilder.Build` → `PackWriter.Write` into `<lang>.lspack.part`, moved over the output only once whole. An `ArgumentException` of a builder or the writer becomes a `BuildException` naming the stage. Ledger: `sources[]` in the file's order, `licenses[]` the distinct ids in ordinal order.
- **Adapters:** `IWordFormAdapter` and `IFrequencyAdapter`, registered by name in `SourceAdapters` (a name is one kind only). Generic ones here: `word-list` (a form per line) and `frequency-list` (a form and a count per line, the OpenSubtitles lists' layout; a malformed line fails with its number). **Frequency join** (`IFrequencyJoin`): `LogFrequencyJoin` is provisional — class `1 + ⌊log₂ count⌋` (1000 → 10, matching the "frequent ≈ 10" assumption of the committed thresholds, from 024), class 0 without a count, weight = count with a floor of 1; exact canonical-form match only.
- **CLI:** `build --lang --sources --out [--cache data/downloads] [--offline]` writes `<out>/<lang>.lspack` and fails if `--lang` is not the manifest's language; `check --sources <dir>` runs the policy and the adapter check on every `*.json` there without downloading. Exit codes 0 / 1 (problems on standard error) / 2 (usage).
- **Networking:** the downloader uses `HttpClient` in `tools/`; ARCHITECTURE §3's rule that only `Updates` uses `System.Net` covers `src/` (Rule 7 checks the src assemblies), so the tool is outside it. Tests never touch the network (a fake `HttpMessageHandler`).
- **CI:** a step after Build, on both OSes, runs `check --sources data/sources` before the tests. No source manifest is committed yet (045 pins them), so it passes on none; `RepositorySourcesTests` also checks every committed manifest and that `data/sources/README.md` lists each of its hosts.
- **Test counts:** LangPackBuilder.Tests 82 (81 new + the smoke test); whole run on Linux 2068 (1987 before).
- **CI:** [run 47419448643](https://github.com/AlexLikholay/lang-switcher/actions/runs/47419448643) (push) on `e6a8143`: both jobs green (Linux 1.7 min, Windows 2.1 min); on `ubuntu-latest` 2068 tests in 8 projects, on `windows-latest` 2543 in 11, none failed or skipped; the policy step reported 0 source manifests.
- **Policy step demonstrated:** `344435b` added `data/sources/uk.json` with a `CC-BY-NC-SA-4.0` source; [run 47419965712](https://github.com/AlexLikholay/lang-switcher/actions/runs/47419965712) failed at "Licence policy of the pack sources" on both OSes (tests not run). `b0fcfc5` reverted it; [run 47420343256](https://github.com/AlexLikholay/lang-switcher/actions/runs/47420343256) green on both.

## Open for later tickets
- **044:** the Hunspell expander is an `IWordFormAdapter` (forms in any order, repeats allowed; the pipeline canonicalises and merges); register it in `SourceAdapters` under the name the source manifests use. Streaming: the pipeline holds the merged forms as one set (5M forms fit), so the adapter only has to stream its own expansion.
- **045:** replace `LogFrequencyJoin` (or keep it after measuring with 050) and decide the lower-case fallback of the join (frequency lists are lower case, proper names are stored capitalised); add the source-specific adapters; commit `data/sources/{en,ru,uk}.json` with the real language facts, and confirm the hosts in `data/sources/README.md` (the list there is expected, not checked, until the files exist; `RepositorySourcesTests` then checks it). A source whose licence is not in `LicensePolicy`'s table (SCOWL's own licence, Lebedev's wording — H5) needs a decision and a reviewed table entry, possibly a `LicenseRef-` id.
- **046:** build with `build --lang <l> --sources data/sources/<l>.json --out artifacts/packs/`, cache `data/downloads/` keyed by the source checksums; the policy step of CI already runs on every push.
