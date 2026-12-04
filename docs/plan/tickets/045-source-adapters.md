# 045 — Source adapters + frequency join [cloud]

| Field | Value |
|---|---|
| Milestone | M3 — Language packs |
| Environment | `cloud` |
| Size | M |
| Status | Done |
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
- [x] Fixture tests per adapter (tiny sample files in each source format).
- [x] Per-language stats report: forms, frequency coverage of the top-50k frequency entries by the lexicon.
- [x] Spot list present with sensible classes: `привет`, `привіт`, `дякую`, `люблю`, `п'ять`/`пʼять`, `ещё`/`еще`, `hello`, `don't` (all present; `п'ять` and `don't` in class 0, see the notes: decision of 2026-12-04).
- [x] Licence ledger complete for each language (policy from 043 passes).

## Test plan
Fixture unit tests; CI run on real sources with the stats report. No golden pairs (real-pack golden pairs run in 050).

## Definition of Done (CLAUDE.md)
- [x] Acceptance criteria restated, tests listed, task list created
- [x] Tests written first and observed failing for the right reason (the new classes in place with every member throwing `NotImplementedException`: 55 tests failed on it; the multi-file source, the `.aff`/`.dic` pair and `COMPOUNDRULE` were written together with their tests, which then passed)
- [x] Smallest change that makes them pass
- [x] `dotnet build -warnaserror` and `dotnet test` fully green (no skipped tests)
- [x] EvalHarness gates: n/a (no engine change; the classes' scale is measured by 050/052)
- [x] Self-review against this ticket, ARCHITECTURE and CLAUDE.md; no dead code or untracked TODOs
- [x] Docs updated (ARCHITECTURE §7.2, §7.3; CONTEXT: source manifest, source adapter, merge normalisation, join key, frequency class; RISKS R10; `data/sources/README.md`; tickets 046, 050, 052; ticket status, ROADMAP board); commit message references `#045`
- [x] Report: stats, test counts, deferred items, open questions

## Implementation notes (2026-12-04)
- **Decisions of 2026-12-04 (with the user):** (1) OpenCorpora: `opencorpora.org` served only a default web-server page and every dictionary URL answered 404, so the adapter is written and fixture-tested, and `ru.json` pins the Lebedev dictionary alone until OpenCorpora can be pinned (no ADR change: ARCHITECTURE §7.2 notes it). (2) The release archives on `github.com` (SCOWL, dict_uk) cannot be downloaded from the cloud container (proxy 403), so the Hunspell dictionaries are pinned from the LibreOffice dictionaries repository on `raw.githubusercontent.com` at the commit 044 verified (`79195b0`), two files each. (3) The OpenSubtitles lists split words at apostrophes (`don't` → `don` + `'t`, `п'ять` → `п` + `ять`): such forms get no count and the lowest class, like any unseen form.
- **Sources** (`data/sources/{en,ru,uk}.json`): en — Hunspell en_US (SCOWL size 60, version 2025.04.01 of the dictionary), `LicenseRef-SCOWL`; ru — Hunspell ru_RU (Lebedev, 2012.12.03.2), `LicenseRef-Lebedev` (H5 checks the wording before the ru pack ships; the attribution marks the pack as a modified version); uk — Hunspell uk_UA 6.7.5, `MPL-1.1`; each with the OpenSubtitles 2018 `*_full.txt` list of hermitdave/FrequencyWords, `CC-BY-SA-4.0`. The lists are pinned by SHA-256 on the `master` branch (its commit id cannot be read from the container): an upstream change fails the build. The two `LicenseRef-` ids are new entries of `LicensePolicy`'s table, their terms read from the licence texts. "SCOWL size" is the choice of dictionary (en_US = 60, en_US-large = 70), not a builder option.
- **Multi-file sources:** a source gives `url` + `sha256` or `files` (each `url` + `sha256`), not both; `SourceEntry.Files`; the cache fetches and verifies each file; adapters read `IReadOnlyList<string>` paths (`word-list`, `frequency-list`, `opencorpora` require one). `hunspell` takes one archive or a `.aff` and a `.dic`.
- **Expander:** en_US.aff has `COMPOUNDRULE` and `COMPOUNDMIN` (ordinals such as `21st` made of digit stems). They only define compounds, which are never made, so they are accepted and listed with the form-neutral directives; `COMPOUNDFLAG` and the other compounding directives still fail (044).
- **`opencorpora` adapter:** streams `dict.opcorpora.xml` (plain or the one `.xml` of a `.zip`), every `f/@t` of every lemma. OpenCorpora writes forms in lower case; a lemma whose `l` has `Name`, `Surn`, `Patr`, `Geox`, `Orgn` or `Trad` gives capitalised forms, one with `Abbr` forms in capitals (as Hunspell writes `ЗАЗ`), so that the lookup forms work (041: `москва` must not find `Москва`). Multi-part names get only their first letter capitalised (`Нью-йорк`): revisit when the source is pinned.
- **Merge normalisation** (`LexiconNormalization`): canonical apostrophes; a form is kept only if each character is in `alphabet` or `inWordChars` and its first and last are letters (drops the 29 uk_UA forms of 044 such as `+cs=…`, `соц.-дем.`, and `-дем`; en `café`, `21st`); where the alphabet has `ё`, each form with `ё` also gives its `е` spelling. ALL CAPS forms of proper names are not added (`МОСКВА` is not found; the token filter and the unverified thresholds treat ALL CAPS apart): a missed veto there costs nothing, since its other-layout rendering is no word.
- **Frequency join** (`RelativeFrequencyJoin`, replaces 043's provisional `LogFrequencyJoin` and its two tests): join key = canonical form lower-cased with `ё` as `е` (so the lower-case lists give `Москва` the count of `москва`, and `ещё`/`еще`, `все`/`всё` share theirs); class `1 + ⌊log₂(count · 2³⁰ / tokens)⌋`, at least 1, 0 without a count; weight = the key's count, at least 1 (050 measures it). A raw log₂ of the count (043) would make the classes depend on each corpus's size (en 735M tokens, ru 155M, uk 5.2M); per 2³⁰ tokens they compare, and en keeps about the classes of 043's scale. `minVetoFreq` is 0 in all three manifests: every lexicon form vetoes, the class-0 ones included (the governing principle); 052 may raise it on evidence.
- **Stats report:** `build` returns `PackStats` and prints it in Markdown, with `--spot` words looked up in the written pack as the engine does (lookup forms). CI step "Language packs from the real sources (stats)" (Linux) builds en, ru, uk and appends the reports to the job summary; the packs are not kept (046).
- **Real builds** (cloud container, Release, sources downloaded once): en 6 s, ru 15 s, uk 22 s; en built twice gives identical bytes.

  | | en | ru | uk |
  |---|---|---|---|
  | Word forms | 123,679 | 1,437,349 | 3,525,088 |
  | Dropped by the merge normalisation | 20 | 0 | 107 |
  | `е` spellings added | 0 | 242 | 0 |
  | Forms with a corpus count | 83,546 (67.6 %) | 459,369 (32.0 %) | 139,523 (4.0 %) |
  | Corpus tokens / distinct entries | 734.8M / 1,656,996 | 154.7M / 1,406,248 | 5.17M / 288,825 |
  | Top 50,000 corpus entries in the lexicon | 72.9 % | 85.9 % | 59.8 % |
  | Corpus tokens in the lexicon | 91.9 % | 94.0 % | 70.7 % |
  | Pack size | 2.75 MB | 7.86 MB | 10.34 MB |

  Spot classes: en `hello` 20, `don't` 0, `the` 25; ru `привет` 21, `люблю` 19, `ещё` 22, `еще` 22, `Москва` 12; uk `привіт` 20, `дякую` 20, `люблю` 19, `п'ять`/`пʼять` 0, `Київ` 0. The uk corpus is small and largely Russian (`что`, `ты`, `это` among its 10 most frequent entries), which explains its low coverage; `Київ` does not occur in it at all (`києва` 4 times).
- **Test counts:** LangPackBuilder.Tests 198 (140, less the 2 of `LogFrequencyJoin`, plus 60 new: merge normalisation, frequency join, `opencorpora` adapter, multi-file sources and cache, the `.aff`/`.dic` pair, `COMPOUNDRULE`, the stats report in the pipeline and the CLI, the committed manifests); whole run on Linux 2224 (2166 before). `CharModelBenchmarkTests` (p99 timing, R22) failed once in a whole run here and passed alone and in the next whole run; untouched.
- **CI:** [run 47434618788](https://github.com/AlexLikholay/lang-switcher/actions/runs/47434618788) (push) on `9bcbffb`: both jobs green (Linux 4.4 min with the new stats step, Windows 3.2 min); on `ubuntu-latest` 2224 tests in 8 projects, on `windows-latest` 2659 in 11, none failed or skipped; the stats step reported the same forms, coverage and spot classes as the table above.

## Open for later tickets
- **046:** see its "From 045" note: the manifests are pinned; turn the CI stats step into the producing job; add OpenCorpora to `ru.json` once it can be pinned.
- **050, 052:** see their "From 045" notes: the class scale (frequent words 19–22, above the "≈ 10" the committed thresholds assumed), class-0 forms (apostrophes, the small uk corpus), `minVetoFreq` 0, the character-model weights.
- **OpenCorpora:** pin `dict.opcorpora.xml(.zip)` when `opencorpora.org` serves it again or a mirror with stable bytes is found (host listed as expected in `data/sources/README.md`); then compare the merged ru stats with these.
