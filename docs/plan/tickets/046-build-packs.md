# 046 — Build en/ru/uk packs in CI [cloud]

| Field | Value |
|---|---|
| Milestone | M3 — Language packs |
| Environment | `cloud` |
| Size | M |
| Status | Todo |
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
- [ ] Three packs build in CI; two consecutive runs produce identical SHA-256 per pack.
- [ ] Licence policy passes; About text generated for each pack.
- [ ] A CI test loads each pack through the 040 providers and finds the 045 spot list.
- [ ] Report committed with sizes, load times and memory; budget concerns raised in RISKS (R12).

## Test plan
CI build + load test; determinism check. Golden: spot list present in real packs.

## Definition of Done (CLAUDE.md)
- [ ] Acceptance criteria restated, tests listed, task list created
- [ ] Tests written first and observed failing for the right reason
- [ ] Smallest change that makes them pass
- [ ] `dotnet build -warnaserror` and `dotnet test` fully green (no skipped tests)
- [ ] EvalHarness gates: n/a (EvalHarness arrives in 050)
- [ ] Self-review against this ticket, ARCHITECTURE and CLAUDE.md; no dead code or untracked TODOs
- [ ] Docs updated (packs report, RISKS, ticket status, ROADMAP board); commit message references `#046`
- [ ] Report: sizes, timings, run links, deferred items, open questions
