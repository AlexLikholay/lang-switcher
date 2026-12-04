# 044 — Hunspell affix expansion [cloud]

| Field | Value |
|---|---|
| Milestone | M3 — Language packs |
| Environment | `cloud` |
| Size | M |
| Status | Done |
| Blocked by | 043 |
| Blocks | 045 |

## Goal
Expand Hunspell `.aff`/`.dic` dictionaries (uk_UA, Lebedev ru) into full word-form lists at build time (no runtime morphology, ADR-0012).

## Scope
**In**
- PFX/SFX with conditions and strip strings; cross-product; flag types (char, long, num, UTF-8); continuation classes (two-level suffixes) as used by uk_UA and the Lebedev dictionary; `NEEDAFFIX`, `FORBIDDENWORD`, `ONLYINCOMPOUND` respected (such forms excluded).
- Streaming output (no full in-memory explosion).
- Reference comparison against Hunspell's `unmunch` (installed in CI from the Linux package) on a sample.

- **From 043:** the expander is an `IWordFormAdapter` (`ReadForms(path)`: forms in any order, repeats allowed), registered by name in `SourceAdapters`; the pipeline canonicalises apostrophes and merges forms itself.

**Out:** source-specific merging and frequencies (045).

## References
ARCHITECTURE §7.2, §7.3; ADR-0012.

## Projects and interfaces
`tools/LangPackBuilder` (expander adapter), `tests/LangPackBuilder.Tests`.

## Acceptance criteria
- [x] Fixture `.aff`/`.dic` tests for every supported feature, with hand-written expected forms.
- [x] On the real uk_UA and Lebedev dictionaries (CI, downloaded): form counts reported; a 1,000-entry sample matches `unmunch` output exactly, or each difference is explained in the ticket.
- [x] Unsupported directives found in the real files are listed with their impact.

## Test plan
Fixture unit tests; CI reference comparison. Spot-check forms: `привіт`, `дякую`, `п'ять`, `люблю`, `хорошо`.

## Definition of Done (CLAUDE.md)
- [x] Acceptance criteria restated, tests listed, task list created
- [x] Tests written first and observed failing for the right reason (the API in place with every member throwing `NotImplementedException`: 56 of the 57 new tests failed on it, the CLI ones with the usage exit code 2; the one that passed is a usage case of `expand`)
- [x] Smallest change that makes them pass
- [x] `dotnet build -warnaserror` and `dotnet test` fully green (no skipped tests)
- [x] EvalHarness gates: n/a
- [x] Self-review against this ticket, ARCHITECTURE and CLAUDE.md; no dead code or untracked TODOs
- [x] Docs updated (RISKS R11, ticket status, ROADMAP board; ARCHITECTURE §7.3, CONTEXT: affix expansion, source adapter; `data/sources/README.md`; ticket 045); commit message references `#044`
- [x] Report: counts, differences, test counts, deferred items, open questions

## Implementation notes (2026-12-04)
- **Expander** (`HunspellAffixFile`): `Parse(bytes, origin)` reads the `.aff`; `Expand(openDictionary, origin)` streams the forms of the `.dic` one entry at a time (repeats allowed; the pipeline merges). Per entry: the word (unless `NEEDAFFIX`), each prefix, each suffix, a second suffix from a suffix's continuation classes, and a prefix with the suffixed forms where every affix is a cross product, the prefix's condition tested on the suffixed form. A rule applies where the word is longer than its strip string (as long with `FULLSTRIP`), starts or ends with it, and matches the condition (`.`, `[…]`, `[^…]`, characters; a word shorter than the condition does not match). Flag types: char (one byte of the `SET` encoding each, as Hunspell: a class named by a non-ASCII character is its first byte), `long` (byte pairs), `num`, `UTF-8`. Encodings: `UTF-8`, `ISO8859-n`, `KOI8-R/U`, `microsoft-cp1251`; ISO 8859-1 without `SET`; invalid bytes fail. Dictionary lines: the count first, then `word/flags` with `\/` escaped and morphological fields dropped; flags that name no class are ignored, as Hunspell does.
- **Hunspell is the reference.** Where the fixtures test a feature the real dictionaries do not use, their expected forms were checked against Hunspell 1.7.2 itself (`hunspell -G` on the fixture): `NEEDAFFIX` on a root (and a homonym without it), on an affix (a form only with another affix), prefix + two suffixes, the prefix's condition on the suffixed form, `FULLSTRIP`, char flags, `ONLYINCOMPOUND` on a root and an affix. Two semantics come from that check, not from the manual: an entry marked `FORBIDDENWORD` gives no form and its word is no form whichever entry gives it, but its other forms remain where another entry gives them; and Hunspell ignores `FORBIDDENWORD` among an affix's continuation classes. (Hunspell's answer for a forbidden word with a plain homonym depends on their order in the file; the expander always forbids it.)
- **Unsupported, fails the build** (none is in the real files): `AF`, `AM`, `COMPLEXPREFIXES`, `CIRCUMFIX`, the compounding directives (`COMPOUNDFLAG`, `COMPOUNDRULE`, …), `FORBIDWARN`, `SUBSTANDARD`, `LEMMA_PRESENT`, a prefix's continuation classes, a prefix in a suffix's continuation classes, and any directive not known. Compounds are never generated (out of scope; `unmunch` does not either).
- **Directives in the real files and their impact:** ru_RU: `SET` (supported), `TRY` (suggestions only: no impact). uk_UA: `SET`, `IGNORE ́` (supported: the acute accent is removed from words and affixes; no entry has one), `TRY`, `MAP` (suggestions), `BREAK`, `WORDCHARS` (the checker's tokenisation), `ICONV` (the checker's input: `ʼ`/`’` → `'`, Latin letters → `0`): no impact on the forms. `expand` lists them ("directives without effect on word forms").
- **Adapter** (`hunspell`, registered in `SourceAdapters.Default`, the renamed `Generic`): one archive (`.zip`, `.oxt`) with exactly one `.aff` and the `.dic` of the same name; other files are ignored, none or two dictionaries fail. Problems name `<archive>!<file>, line n`. The 043 test that used `hunspell` as an unknown adapter's name uses `opencorpora` now.
- **CLI:** `expand --aff --dic --out` writes the forms, one per line, and reports their count and the form-neutral directives.
- **Real dictionaries** (LibreOffice/dictionaries at `79195b0`, uk_UA 6.7.5 from dict_uk, MPL-1.1; ru_RU 2012.12.03.2, Lebedev's, BSD-style; pinned by SHA-256 in `tools/LangPackBuilder/HunspellReference/compare.sh`):

  | Dictionary | Entries | Forms (repeats) | Distinct forms | Rejected by Hunspell | Expand time |
  |---|---|---|---|---|---|
  | ru_RU | 146,269 | 1,491,586 | 1,437,107 | 0 | 2.3 s |
  | uk_UA | 350,658 | 3,759,331 | 3,525,195 | 19 (explained) | 6.6 s |

  `unmunch` makes 1,255,462 (ru) and 3,035,264 (uk) distinct forms. Spot forms present: `привіт`, `дякую`, `п'ять`, `люблю` (uk), `хорошо` (ru).
- **The 19 forms Hunspell rejects** (`HunspellReference/expected-rejects.txt`): 14 forms of `+cs=субтельніший/l`, an entry with upstream markup that Hunspell keeps as a word; its tokenizer splits `+cs=` off the input and reports the rest (the expander's forms are `+cs=субтельніший` …; 28 such forms with the `+cs=найсправжнісінький` ones, which Hunspell accepts after the split because a plain entry exists); `соц` and `-дем`: the tokenizer splits the entry `соц.-дем.`; `Зазу`, `Зазі`, `Зіку`: forms of `Заза/&j` and `Зіка/&` that are also the capitalised spellings of the abbreviations `ЗАЗ/2` and `ЗІК/2:`, which Hunspell rejects through a hidden capitalised homonym of an all-caps word (shown by bisecting the dictionary: with `ЗАЗ/2` removed, `Зазу` is accepted). The forms are right; the rejections are Hunspell's.
- **1,000-entry sample vs `unmunch`** (every n-th entry): ru_RU 9,704 distinct forms, 1,273 only from the expander, 0 only from `unmunch`; uk_UA 10,145 forms, 1,157 only from the expander, 15 only from `unmunch`. Every difference has one explanation: `unmunch` (MySpell's tool, kept in hunspell-tools) matches a condition byte by byte, so on a UTF-8 dictionary a Cyrillic letter (two bytes) meets `.` and `[…]` at the wrong offsets. It misses forms (ru `адаптирует`, uk `Бистровиці`: Hunspell accepts all 1,273 and 1,157) and invents others (uk `Бистровицє`, `кривдницї` from `SFX & я ї ['ьйіІеиаоу]я`, whose set holds the lead byte of `ц`; ru `прочела` from `[^ч].сть` on the whole dictionary: Hunspell rejects all of them). On the whole dictionaries: 181,666 / 499,058 forms only from the expander, all accepted by Hunspell; 21 / 9,127 only from `unmunch`, all rejected.
- **CI:** the step "Hunspell expansion against Hunspell and unmunch" (Linux, after the tests) installs `hunspell` and `hunspell-tools` and runs `compare.sh`: downloads and verifies the pinned files, expands both dictionaries (counts in the job summary), checks the spot forms, requires Hunspell's rejections of all forms to equal `expected-rejects.txt`, and requires every sample difference to be judged as above. About a minute; demonstrated failing locally by deleting a line of `expected-rejects.txt`.
- **Test counts:** LangPackBuilder.Tests 140 (82 + 58: 49 expansion, 6 adapter, 3 CLI: `expand` twice and a usage case; the registry test gained the `hunspell` line); whole run on Linux 2166 (2108 before).
- **CI:** [run 47429236063](https://github.com/AlexLikholay/lang-switcher/actions/runs/47429236063) (push) on `dc53416`: both jobs green (Linux 2.4 min with the reference step, Windows 3.2 min); on `ubuntu-latest` 2166 tests in 8 projects, on `windows-latest` 2601 in 11, none failed or skipped; the reference step reported the same counts as the table above (sample: ru_RU 1,273 / 0, uk_UA 1,157 / 15 differences, all judged by Hunspell; 0 and 19 rejections as expected).
- **Flaky timing tests seen in this container** (not touched): `PackLoadTimeTests` (median 51.9 ms against 50 ms) and `CharModelBenchmarkTests` (p99 33.7 µs against 20 µs) failed in 4 of about 12 whole `dotnet test` runs here, with the other test projects running alongside, before and after this change; they pass when their project runs alone (RISKS R22).

## Open for later tickets
- **045:** a Hunspell source is an archive (`.zip`/`.oxt`) with one dictionary, adapter `hunspell`. The LibreOffice dictionaries repository serves the files one by one (`raw.githubusercontent.com`), dict_uk and the Lebedev upstream ship archives: pick the source and, if it is not an archive, decide how it is pinned. The expansion is Hunspell's word list, not a cleaned lexicon: uk_UA gives 29 forms with characters outside its alphabet (`+cs=…`, `соц.-дем.`); decide the normalisation in the merge (forms with characters outside `alphabet` + `inWordChars`). Both dictionaries store proper names capitalised and abbreviations in capitals (`ЗАЗ`, `ЗАЗУ`), as the lookup forms expect (041). Licence: uk_UA is MPL-1.1 (in the table); the Lebedev licence (BSD-style, "modified versions must be clearly marked") needs H5 and a table entry.
- **046:** expanding both dictionaries takes about 9 s and peaks with the pipeline's set of merged forms (about 5M), as 043 measured.
