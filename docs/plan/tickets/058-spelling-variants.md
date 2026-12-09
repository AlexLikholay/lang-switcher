# 058 — Spelling variants in the packs (`ё→е`, `ґ→г`) [cloud]

| Field | Value |
|---|---|
| Milestone | M4 — EvalHarness, calibration, CI gates |
| Environment | `cloud` |
| Size | S |
| Status | Todo |
| Blocked by | 052 |
| Blocks | 054, 081 |

## Goal
Words written without `ґ` are words: `гудзик` as well as `ґудзик`, as `еще` is already a word beside `ещё`. Make the
rule pack data, so that typo correction (ADR-0035) and future languages read it instead of code.

## Scope
**In**
- `spellingVariants` in the source manifest (`data/sources/README.md`) and the pack manifest (ARCHITECTURE §7.1): pairs
  `variant → base`, letters of the pack's alphabet (ru `ё→е`; uk `ґ→г`; en none). Capital letters follow their lower
  case. The builder's built-in `ё` rule (`LexiconNormalization`) becomes this field; the ru pack must come out
  byte-identical where only the rule's source changed.
- Merge normalisation: a form with a variant letter also gives its folded spelling. The frequency join key folds the
  variants. `PackStats` and `build`'s report count the added spellings per language.
- `ILanguageInfo` exposes the pairs to Core (read by 081); an older pack without the field has none.
- Spot list: `гудзик`, `ґудзик`, `ганок`, `ґанок` in uk. A golden case: `uelpbr` on US with Ukrainian → `гудзик`.
- Rebuild the packs (`docs/packs/README.md`), re-run `eval calibrate` and the gate split, and commit the thresholds if
  they change.
- Check folds that make another word: uk `ґрати` (bars) gives `грати` (to play), which is a word already. Report how
  many folded spellings were already forms, and list a sample.
- **From 056 (2026-12-08):** ru and uk take their frequencies from wordfreq's large lists (ADR-0037, the `wordfreq`
  adapter). Those lists keep `ё` and `ґ` spellings as entries of their own (`ещё` 329 and `еще` 271 centibels, `ґанок`
  and `ганок`), and the join key sums what it folds: folding `ґ→г` in the key adds `ґ` entries' counts to the `г` forms
  (measure the class changes). The current thresholds are those of 056 (`docs/eval/CALIBRATION.md`).

**Out:** typo correction itself (081).

## References
ARCHITECTURE §7.1, §7.3; ADR-0012, ADR-0035; CONTEXT *Spelling variant*, *Merge normalisation*, *Join key*; tickets 045, 046.

## Projects and interfaces
`tools/LangPackBuilder` (`LexiconNormalization`, `RelativeFrequencyJoin`, manifest), `src/LangSwitcher.LanguagePacks`
(manifest reader), `src/LangSwitcher.Core` (`ILanguageInfo`), `data/sources/*.json`, `data/packs/spot-words.json`,
`tests/golden`.

## Acceptance criteria
- [ ] The source and pack manifests carry `spellingVariants`; the builder has no built-in `ё` rule; an unknown letter
      in a pair fails the source check.
- [ ] The ru lexicon is unchanged (forms and classes) against the pack built before; uk gains the `г` spellings
      (counts reported).
- [ ] `uelpbr` on US becomes `гудзик` (golden case, real packs in EvalHarness).
- [ ] Calibration re-run; gate-split metrics per set and direction reported against ADR-0023's targets.

## Test plan
Builder unit tests (normalisation, join key, manifest), pack reader tests, the golden case, the pack report, EvalHarness calibration and gate runs.

## Definition of Done (CLAUDE.md)
- [ ] Acceptance criteria restated, tests listed, task list created
- [ ] Tests written first and observed failing for the right reason
- [ ] Smallest change that makes them pass
- [ ] `dotnet build -warnaserror` and `dotnet test` fully green (no skipped tests)
- [ ] EvalHarness gates: run on the gate split
- [ ] Self-review against this ticket, ARCHITECTURE and CLAUDE.md; no dead code or untracked TODOs
- [ ] Docs updated (ARCHITECTURE §7, CONTEXT, `data/sources/README.md`, `docs/packs/README.md`, RISKS R10, ticket status, ROADMAP board); commit message references `#058`
- [ ] Report: counts, metrics per set and direction, test counts, deferred items, open questions
