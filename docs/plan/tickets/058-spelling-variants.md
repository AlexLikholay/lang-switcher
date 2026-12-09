# 058 — Spelling variants in the packs (`ё→е`, `ґ→г`) [cloud]

| Field | Value |
|---|---|
| Milestone | M4 — EvalHarness, calibration, CI gates |
| Environment | `cloud` |
| Size | S |
| Status | Done |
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
- [x] The source and pack manifests carry `spellingVariants`; the builder has no built-in `ё` rule; an unknown letter
      in a pair fails the source check.
- [x] The ru lexicon is unchanged (forms and classes) against the pack built before; uk gains the `г` spellings
      (counts reported).
- [x] `uelpbr` on US becomes `гудзик` (golden case, real packs in EvalHarness).
- [x] Calibration re-run; gate-split metrics per set and direction reported against ADR-0023's targets.

## Test plan
Builder unit tests (normalisation, join key, manifest), pack reader tests, the golden case, the pack report, EvalHarness calibration and gate runs.

## Definition of Done (CLAUDE.md)
- [x] Acceptance criteria restated, tests listed, task list created
- [x] Tests written first and observed failing for the right reason
- [x] Smallest change that makes them pass
- [x] `dotnet build -warnaserror` and `dotnet test` fully green (no skipped tests)
- [x] EvalHarness gates: run on the gate split
- [x] Self-review against this ticket, ARCHITECTURE and CLAUDE.md; no dead code or untracked TODOs
- [x] Docs updated (ARCHITECTURE §7, CONTEXT, `data/sources/README.md`, `docs/packs/README.md`, RISKS R10, ticket status, ROADMAP board); commit message references `#058`
- [x] Report: counts, metrics per set and direction, test counts, deferred items, open questions

## Implementation notes (2026-12-09)
- **Format.** `spellingVariants` is a JSON object of variant letter → base letter (`{ "ґ": "г" }`), required in the
  source manifest (may be `{}`; committed: ru `ё→е`, uk `ґ→г`, en none), optional in the pack manifest (a pack built
  before has none). Each letter one lower-case letter of the alphabet, never its own variant, no base letter a variant;
  anything else fails `check` (`SourceManifest`) and rejects a pack (`ManifestInvalid`). Capital letters follow their
  lower case. `ILanguageInfo.SpellingVariants` gives the pairs in both cases (`ґ→г`, `Ґ→Г`).
- **Builder.** `LexiconNormalization.FoldedSpelling` replaces `YoFreeSpelling`; `RelativeFrequencyJoin` takes the
  manifest's variants (the pipeline makes it per manifest). The join key no longer folds `ё` in uk and en. `PackStats`
  and `build`'s report count the added spellings and, new, the folded spellings that were forms already.
- **ru and en:** the lexicon and character-model sections are byte-identical to the packs built before (only the
  manifest section differs, by the new field); ru adds the same 242 `е` spellings.
- **uk:** 3,525,088 → 3,530,521 forms: 5,433 `г` spellings added (301 with a corpus count: `грунт`, `ганку`, `гратами`
  14; `гудзик` 9, `ганок` 10); 9,094 forms have `ґ`, and 3,630 of their folded spellings were forms already. Classes:
  1,130 source forms rose, all `ґ` forms taking the count of their `г` twin (`ґрати` "bars" 12 → 17 from `грати` "to
  play"; `ґо` 8 → 19; `Іґоря` 0 → 16; `Вашинґтон` 7 → 14); 3 fell (`днем` 17 → 16, `Берн` 11 → 10: the uk key no longer
  adds the Russian `днём`, `Бёрн` of the uk corpus). Sample of folds onto existing forms: `ґрати`/`грати`,
  `Люксембурґа`/`Люксембурга`, `Маґдалени`/`Магдалени`, `Фінберґ`/`Фінберг`, `якнайнезґрабнішими`/`якнайнезграбнішими`.
  Distinct join keys of the uk corpus 443,436 → 442,742; top-50k coverage 91.7 % (45,836 → 45,838).
- **Golden case** `spelling-variants/uelpbr` in the regression set (`data/eval/regression/spelling-variants.tsv`):
  on the packs built before `NoAction(NotEligible)`; now `гудзик`. `гудзик` is in class 9, so at the calibrated
  thresholds the engine decides `NoAction(InsufficientEvidence)`; the case decides with `thresholds=lowest` and tests
  the pack data (the user's choice on 2026-12-09). The regression set now holds two topics:
  `RepositoryCorporaTests` checks the authored cases in `authored.tsv` and that every case is named after its file.
- **Calibration** (`eval calibrate`, 11.3 minutes on 4 vCPUs): the same thresholds and weights; only the provenance's
  pack hashes change. On the calibration split recall uk→ru 74.96 → 74.99 %, ru→uk 86.40 → 86.43 %, en→uk 96.79 % (the
  correctable counts move by a few tokens); FP and wrong-language unchanged.
- **Gate split** (`eval run --set …`; every set measures the same, as their thresholds are equal; per 10k words), against
  ADR-0023's targets: FP en 0.141 (4), ru 0, uk 0.2465 (6; stricter sets' target ≤ 0.33 met); recall ru→en 97.32 %,
  uk→en 97.28 %, en→ru 99.00 %, uk→ru 75.97 %, en→uk 96.76 %, ru→uk 86.06 % (target ≥ 90 %: uk→ru and ru→uk still
  open, 059); wrong-language ru→en 0.07, uk→en 0, en→ru 0.31, uk→ru 0, en→uk 1.29 (target ≤ 1: open, 059), ru→uk 0.
  Unchanged from 057 within a few tokens. `Pair.Converted` in clean text 0; the authored sets no FP; the regression set
  37 cases, 0 failures; the golden suite on the real packs 1 of 106 differs (`pair/ds-with-ukrainian-vi`, as before).
- **CI:** [run 48286122816](https://github.com/AlexLikholay/lang-switcher/actions/runs/48286122816) (push) on `8221f52`:
  both jobs green (Linux 6.8 min, Windows 3.1 min); on `ubuntu-latest` 2562 tests, on `windows-latest` 2997, none failed
  or skipped; the second pack build gave the same SHA-256s.
- **Open for later tickets:** 081 (`ILanguageInfo.SpellingVariants` in both cases; a `ґ` form now has its `г` twin's
  class), 054 (the thresholds and pack hashes above), 059 (rare `г` spellings such as `гудзик`, class 9, stay below
  the calibrated `act`).
- **Open questions:** none.
