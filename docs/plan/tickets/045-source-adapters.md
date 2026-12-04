# 045 — Source adapters + frequency join [cloud]

| Field | Value |
|---|---|
| Milestone | M3 — Language packs |
| Environment | `cloud` |
| Size | M |
| Status | Todo |
| Blocked by | 043, 044 |
| Blocks | 046 |

## Goal
Turn the pinned sources of ARCHITECTURE §7.2 into merged word-form lists with quantized frequency classes for en, ru and uk.

## Scope
**In**
- en: SCOWL word lists (size is a builder parameter; the default is documented and may be revisited by 052).
- ru: OpenCorpora dictionary (XML forms) + Lebedev Hunspell (via 044), merged.
- uk: Hunspell uk_UA (via 044).
- Frequencies: OpenSubtitles frequency lists per language; join on normalised forms; quantize to u8 classes (log scale); forms missing from the frequency list get the lowest class (interplay with `minVetoFreq` documented).
- Normalisation: lower-casing rules, `ё`/`е` (both forms present in the ru lexicon), apostrophe variants for uk.
- Manifest data per language: script, alphabet, inWordChars, `minVetoFreq` default.
- **From 024:** the score's frequency term is the class itself (`w1·class`, already a log scale; 0 for a form the lexicon lacks). The committed thresholds assume that a frequent word's class is about 10 or more (Evidence 8 to 12 at weight 1, `data/thresholds/README.md`) until 052 calibrates them on this ticket's scale.
- **From 041:** lookups try the exact form, then the lower-cased form (CONTEXT: lookup form), so store common words in lower case and only proper names capitalised (a capitalised common word would not be found in lower case, and a lower-cased proper name would let `москва` count as a word). An ALL CAPS proper name (`МОСКВА`) is found only if stored so; decide whether to store that form. Apostrophes are stored as `'` (U+0027) whatever the source writes.
- **From 042:** the character model is trained from `(form, weight)`: decide each form's weight in the frequency join (its corpus count with a floor for forms the frequency list lacks, or a log scale) and measure the choice with 050 on the real packs; weights are scaled to average 1 per word, so only their ratios matter.
- **From 044:** the `hunspell` adapter expands one archive (`.zip`/`.oxt`) holding one dictionary (`.aff` + `.dic`); see 044's "Open for later tickets" for the source format, the 29 uk_UA forms with characters outside the alphabet (`+cs=…`, `соц.-дем.`) the merge should decide on, and the Lebedev licence (H5). Real counts: uk_UA 3.53M distinct forms, ru_RU (Lebedev) 1.44M.
- **From 043:** adapters implement `IWordFormAdapter` / `IFrequencyAdapter` and are registered in `SourceAdapters`; the frequency join is `IFrequencyJoin`, now the provisional `LogFrequencyJoin` (class `1 + ⌊log₂ count⌋`, 0 without a count, weight = count ≥ 1, exact canonical match): keep or replace it. The language facts (script, alphabet, inWordChars, minVetoFreq) live in the source manifest (`data/sources/README.md`). Licences must be in `LicensePolicy`'s table; confirm the expected hosts in `data/sources/README.md`.

**Out:** CI pack production (046).

## References
ARCHITECTURE §7.1, §7.2; ADR-0012, ADR-0018.

## Projects and interfaces
`tools/LangPackBuilder` (adapters), `data/sources/{en,ru,uk}.json`, `tests/LangPackBuilder.Tests`.

## Acceptance criteria
- [ ] Fixture tests per adapter (tiny sample files in each source format).
- [ ] Per-language stats report: forms, frequency coverage of the top-50k frequency entries by the lexicon.
- [ ] Spot list present with sensible classes: `привет`, `привіт`, `дякую`, `люблю`, `п'ять`/`пʼять`, `ещё`/`еще`, `hello`, `don't`.
- [ ] Licence ledger complete for each language (policy from 043 passes).

## Test plan
Fixture unit tests; CI run on real sources with the stats report. No golden pairs (real-pack golden pairs run in 050).

## Definition of Done (CLAUDE.md)
- [ ] Acceptance criteria restated, tests listed, task list created
- [ ] Tests written first and observed failing for the right reason
- [ ] Smallest change that makes them pass
- [ ] `dotnet build -warnaserror` and `dotnet test` fully green (no skipped tests)
- [ ] EvalHarness gates: n/a
- [ ] Self-review against this ticket, ARCHITECTURE and CLAUDE.md; no dead code or untracked TODOs
- [ ] Docs updated (RISKS R10, ticket status, ROADMAP board); commit message references `#045`
- [ ] Report: stats, test counts, deferred items, open questions
