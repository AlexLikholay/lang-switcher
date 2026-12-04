# 046 — Build en/ru/uk packs in CI [cloud]

| Field | Value |
|---|---|
| Milestone | M3 — Language packs |
| Environment | `cloud` |
| Size | M |
| Status | Done |
| Blocked by | 003, 041, 042, 045 (human task H3: data-source hosts reachable) |
| Blocks | 050, 054, 090, 096 |

## Goal
Reproducible en, ru and uk packs produced in CI from pinned sources, validated, and published as build artifacts.

## Scope
**In**
- Pinned `data/sources/{en,ru,uk}.json` (the Lebedev entry flagged "pending legal check" — human task H5).
- CI job: build the three packs (cache keyed by source checksums), validate, upload as artifacts.
- Validation report (`docs/packs/README.md`, regenerated): size, form count, load time, mapped memory after load, licences.
- Generated licence/attribution text per pack, for About (096).
- **From 041:** RISKS R12: the synthetic 5M-form lexicon is 8.4 MB (`LexiconBenchmarkTests`); report the real sections' sizes and flag R12 if a lexicon section is over 20 MB.
- **From 042:** report the real character-model sections' sizes too: 557,923 synthetic forms with random stems give 9.74 MB (`CharModelBenchmarkTests`), more contexts than real words; flag R12 over 20 MB (pruning rare contexts would shrink it without a format change). Build on one OS (bytes are identical per runtime and OS).
- **From 043:** `LangPackBuilder build --lang <l> --sources data/sources/<l>.json --out artifacts/packs/` (`--cache`, default `data/downloads/`, files under their SHA-256; `--offline` reads only the cache); the CI licence-policy step (`check --sources data/sources`) already runs on every push.

- **From 045:** the three source manifests are committed and pinned (Hunspell en_US/ru_RU/uk_UA from the LibreOffice dictionaries repository at `79195b0`, two files each; the OpenSubtitles 2018 lists of hermitdave/FrequencyWords, pinned by SHA-256 on its `master` branch: an upstream change fails the build rather than changing the pack). The `ru` manifest lacks OpenCorpora (site down, see 045); add it when it is pinned. `build` prints the stats report (Markdown; `--spot` words' classes); CI's step "Language packs from the real sources (stats)" (Linux) builds the three packs and appends it to the job summary without keeping them: turn it into the producing job. Measured in the cloud container (Release): en 6 s, 2.75 MB; ru 15 s, 7.86 MB; uk 22 s, 10.34 MB (lexicon and character model together); en built twice byte-identical.

**Out:** shipping packs inside the installer (100).

## References
ARCHITECTURE §7; ADR-0012, ADR-0018.

## Projects and interfaces
`.github/workflows/`, `data/sources/`, `tools/LangPackBuilder`, `docs/packs/`.

## Acceptance criteria
- [x] Three packs build in CI; two consecutive runs produce identical SHA-256 per pack.
- [x] Licence policy passes; About text generated for each pack.
- [x] A CI test loads each pack through the 040 providers and finds the 045 spot list.
- [x] Report committed with sizes, load times and memory; budget concerns raised in RISKS (R12).

## Test plan
CI build + load test; determinism check. Golden: spot list present in real packs.

## Definition of Done (CLAUDE.md)
- [x] Acceptance criteria restated, tests listed, task list created
- [x] Tests written first and observed failing for the right reason (the API in place with every member throwing `NotImplementedException`: 31 of the 33 new tests failed on it, one more on the missing attribution file; the usage-error test passed; `ResidentBytes` was added later the same way)
- [x] Smallest change that makes them pass
- [x] `dotnet build -warnaserror` and `dotnet test` fully green (no skipped tests)
- [x] EvalHarness gates: n/a (EvalHarness arrives in 050)
- [x] Self-review against this ticket, ARCHITECTURE and CLAUDE.md; no dead code or untracked TODOs
- [x] Docs updated (`docs/packs/README.md`, ARCHITECTURE §7.3, CONTEXT: spot list, pack attribution; RISKS R12, R14 and the measurements log; `data/sources/README.md`; tickets 050, 054, 090, 096; ticket status, ROADMAP board); commit message references `#046`
- [x] Report: sizes, timings, run links, deferred items, open questions

## Implementation notes (2026-12-04)
- **CI** (Linux job of `ci.yml`, replacing 045's stats step): "Cache the pack sources" (`data/downloads/`, key = hash of `data/sources/*.json`, which hold every source's SHA-256; the builder re-verifies each cached file); "Build the language packs" (the builder in Release; each build's stats report into the job summary); "Rebuild the language packs and compare" (a second build of each pack `--offline` from the cache, `sha256sum --check` against the first); "Validate the language packs" (`report`); "Upload the language packs" (artifact `language-packs`: the three `.lspack`, their `.attribution.txt` and `README.md`). Release, because the report times loads; the bytes are the same in Debug and Release (checked in the cloud container).
- **Determinism:** within a run, a second build must give the same SHA-256 (the step fails otherwise); across runs, the report's SHA-256 table lets two runs be compared, and `docs/packs/README.md` holds the cloud container's, which CI's runs must match (recorded below).
- **`report --packs --spot --out`** (`PackReport`): loads each `*.lspack` through `PackLexiconProvider` with `new PackSectionReaders()` (the 040 provider, as the app will), language = file name; fails, writing no report, on no packs, a rejected pack (its `PackRejection`), a spot word not found, a pack without spot words or spot words without a pack. Measures: file and section sizes, forms (`LexiconSection.CountForms`, new: the paths of the DAFSA), the median of 5 loads after a warm-up of every pack, the resident bytes of the pack's mapping after a load (`Rss` of its mappings in `/proc/self/smaps`; the working-set growth first tried was off by 3.6 MB for the first pack measured), the managed-heap growth; a lexicon or character-model section over 20 MB (10⁶ bytes) is flagged "RISKS R12"; a licence awaiting its legal check is marked (`LicensePolicy.PendingCheck`: `LicenseRef-Lebedev`, H5).
- **Spot list:** `data/packs/spot-words.json`, 045's list per language (en `hello`, `don't`; ru `привет`, `люблю`, `ещё`, `еще`; uk `привіт`, `дякую`, `люблю`, `п'ять`, `пʼять`); a test keeps it in step with the committed source manifests.
- **About text:** `build` writes `<language>.attribution.txt` from the written pack's manifest (`PackAttribution`): per source "name, version (licence)" and its attribution, no labels (096 owns the localised headings).
- **Measured** (cloud container, Ubuntu 24.04, .NET 10.0.15, 4 vCPUs, Release): en 2.75 MB (lexicon 1.26 MB, 123,679 forms; character model 1.50 MB), load 3.8 ms; ru 7.86 MB (5.18 MB, 1,437,349; 2.67 MB), 10.9 ms; uk 10.34 MB (5.75 MB, 3,525,088; 4.59 MB), 15.9 ms; the whole file resident after a load, about 10 KB of managed heap. No section near the 20 MB flag (R12 updated, not raised). Builds: en 6.2 s, ru 16.8 s, uk 29.2 s.
- **Test counts:** 33 new (LangPackBuilder.Tests 228, +30: report 15, attribution 3, spot file 12; LanguagePacks.Tests 149, +3: `CountForms`); whole run on Linux 2257 (2224 before).
- **CI:** [run 47439609783](https://github.com/AlexLikholay/lang-switcher/actions/runs/47439609783) (push) on `2114965`: both jobs green (Linux 4.9 min, Windows 3.0 min); on `ubuntu-latest` 2257 tests in 8 projects, on `windows-latest` 2692 in 11, none failed or skipped. Pack steps: sources cache missed (first run; saved afterwards), build 59 s, rebuild and compare 40 s (all three `OK`), report 1 s, upload 3 s (artifact `language-packs`, 10.4 MB). The packs' SHA-256 equal those of `docs/packs/README.md`, built in the cloud container (Ubuntu 24.04) — the runner had Ubuntu 26.04 and the same .NET 10.0.15; loads there: en 3.3 ms, ru 8.9 ms, uk 12.0 ms (2 vCPUs).
- **Two consecutive runs:** [run 47440473237](https://github.com/AlexLikholay/lang-switcher/actions/runs/47440473237) (push) on `b9443ac`, the next run: both jobs green, 2257 tests on Linux; the sources cache hit (`pack-sources-baaff2b4…`), build 57 s, rebuild and compare 40 s; its three packs are byte-identical to run 47439609783's (both artifacts downloaded and compared): en `c121901d…e04d`, ru `5f3973b6…1a70`, uk `b4fe54d3…aa81`.
- **Flaky timing test seen:** `CharModelBenchmarkTests.AQuery_TakesAtMost20MicrosecondsAtP99` (p99 ≤ 20 µs, R22) failed in 2 of 7 whole runs on this branch in the cloud container and passed alone; 4 whole runs on the base commit passed (045 saw it fail once there too). The diff does not touch it; untouched, reported to 053.

## Open for later tickets
- **053:** the p99 character-model benchmark is sensitive to the other test projects running beside it on a 4-vCPU host (see the notes).
- **OpenCorpora** (from 045): still not pinned; adding it to `ru.json` changes the ru pack, its SHA-256 and `docs/packs/README.md`.
- **H5:** the ru pack's `LicenseRef-Lebedev` is marked pending in the report until the legal check.
