# Evaluation corpora

The clean text EvalHarness measures the engine on (ticket 051; ADR-0023; ARCHITECTURE §11.1): about 500,000 words per
language from sources without NC or ND terms, downloaded from pinned versions and never committed or redistributed, and
authored adversarial sets committed under `data/eval/authored/`. The frequency sources of the packs (OpenSubtitles for en, wordfreq for ru
and uk) are never an evaluation corpus; wordfreq includes the whole of Wikipedia, so it overlaps the Wikipedia articles
here, an overlap ADR-0037 records and accepts.

## Licence ledger

Every source of the corpus manifests `data/eval/corpora/<language>.json`. Each passes the packs' licence policy (ADR-0018,
`LicensePolicy` in `tools/LangPackBuilder`): a known SPDX id (or a `LicenseRef-` id whose terms were read), no NC or ND
terms, both flags declared `false`, an attribution, every file pinned by HTTPS URL and SHA-256. CI checks the manifests on
every push (`eval check`); `RepositoryCorporaTests` keeps this table complete.

| Language | Source | Version | Licence | Files | Words taken | Attribution |
|---|---|---|---|---|---|---|
| en | Wikipedia (en) | 60 featured articles, revisions current on 2026-12-05 | `CC-BY-SA-4.0` | 60 | 250,000 | Text of en.wikipedia.org articles by Wikipedia contributors (each revision at its URL), CC BY-SA 4.0; prose paragraphs extracted and normalised, a sample. |
| en | UD English-EWT | UD r2.19 | `CC-BY-SA-4.0` | 3 | all | Universal Dependencies English Web Treebank (UD_English-EWT, https://github.com/UniversalDependencies/UD_English-EWT), CC BY-SA 4.0; sentence text joined by paragraph. |
| en | Tatoeba (en) | OPUS Tatoeba v2023-04-12, monolingual | `LicenseRef-CC-BY-2.0-FR` | 1 | 100,000 | Sentences from Tatoeba (https://tatoeba.org), CC BY 2.0 FR, as distributed by OPUS (Tiedemann 2012, https://opus.nlpl.eu/Tatoeba); a sample, normalised. |
| ru | Wikipedia (ru) | 70 featured articles, revisions current on 2026-12-05 | `CC-BY-SA-4.0` | 70 | 250,000 | Text of ru.wikipedia.org articles by Wikipedia contributors (each revision at its URL), CC BY-SA 4.0; prose paragraphs extracted and normalised, a sample. |
| ru | UD Russian-GSD | UD r2.19 | `CC-BY-SA-4.0` | 3 | all | Universal Dependencies Russian GSD treebank (UD_Russian-GSD, https://github.com/UniversalDependencies/UD_Russian-GSD), CC BY-SA 4.0; sentence text. |
| ru | UD Russian-Taiga | UD r2.19 | `CC-BY-SA-4.0` | 3 | 120,000 | Universal Dependencies Russian Taiga treebank (UD_Russian-Taiga, https://github.com/UniversalDependencies/UD_Russian-Taiga), CC BY-SA 4.0; sentence text joined by paragraph, a sample. |
| ru | Tatoeba (ru) | OPUS Tatoeba v2023-04-12, monolingual | `LicenseRef-CC-BY-2.0-FR` | 1 | 100,000 | Sentences from Tatoeba (https://tatoeba.org), CC BY 2.0 FR, as distributed by OPUS (Tiedemann 2012, https://opus.nlpl.eu/Tatoeba); a sample, normalised. |
| uk | Wikipedia (uk) | 90 featured articles, revisions current on 2026-12-05 | `CC-BY-SA-4.0` | 90 | 250,000 | Text of uk.wikipedia.org articles by Wikipedia contributors (each revision at its URL), CC BY-SA 4.0; prose paragraphs extracted and normalised, a sample. |
| uk | UD Ukrainian-ParlaMint | UD r2.19 | `CC-BY-SA-4.0` | 3 | all | Universal Dependencies Ukrainian ParlaMint treebank (UD_Ukrainian-ParlaMint, https://github.com/UniversalDependencies/UD_Ukrainian-ParlaMint), CC BY-SA 4.0; sentence text joined by paragraph. |
| uk | Tatoeba (uk) | OPUS Tatoeba v2023-04-12, monolingual | `LicenseRef-CC-BY-2.0-FR` | 1 | 150,000 | Sentences from Tatoeba (https://tatoeba.org), CC BY 2.0 FR, as distributed by OPUS (Tiedemann 2012, https://opus.nlpl.eu/Tatoeba); a sample, normalised. |

Left out for their licences: UD_Ukrainian-IU and UD_Russian-SynTagRus (CC BY-NC-SA 4.0), UD_English-GUM (CC BY-NC-SA 4.0
in part). Tatoeba's own exports (`downloads.tatoeba.org`) are rebuilt every day and cannot be pinned; the OPUS release
of 2023-04-12 is the same sentences under the same licence, with stable bytes. `LicenseRef-CC-BY-2.0-FR` is Creative
Commons Attribution 2.0 France, which the SPDX list has no id for: attribution only.

## Hosts (input for human task H3)

`fetch` downloads from:

- `en.wikipedia.org`, `ru.wikipedia.org`, `uk.wikipedia.org`: the wikitext of each article revision
  (`/w/index.php?oldid=<revision>&action=raw`), whose bytes never change.
- `raw.githubusercontent.com`: the UD treebanks' CoNLL-U files, pinned by the release tag `r2.19`.
- `object.pouta.csc.fi`: OPUS's Tatoeba release v2023-04-12, one gzipped file of sentences per language.
- `huggingface.co`: the real-typo corpus of ru (ticket 088), the spellcheck benchmark's files pinned by the dataset's
  revision (`/resolve/<revision>/…`, which redirects to `/api/resolve-cache/…` on the same host). The real-typo corpora of
  uk and en come from `raw.githubusercontent.com` (UA-GEC pinned by commit) and `en.wikipedia.org` (a revision).

The packs' sources add none (`data/sources/README.md`).

## Corpus manifests

`data/eval/corpora/<language>.json`, in the source manifests' format for sources (`data/sources/README.md`; every field
required, an unknown one fails):

```json
{
  "language": "uk",
  "sources": [
    {
      "name": "Tatoeba (uk)", "adapter": "lines", "version": "OPUS Tatoeba v2023-04-12, monolingual",
      "url": "https://object.pouta.csc.fi/OPUS-Tatoeba/v2023-04-12/mono/uk.txt.gz", "sha256": "<64 lower-case hex digits>",
      "license": "LicenseRef-CC-BY-2.0-FR", "attribution": "<what the licence requires>",
      "nonCommercial": false, "noDerivatives": false,
      "maxWords": 150000
    }
  ]
}
```

- A source is one file (`url`, `sha256`) or several (`files`).
- `adapter`: `lines` (each non-empty line of a plain or gzipped UTF-8 file is a document), `conllu` (the sentences'
  `# text =` of a CoNLL-U file, joined by paragraph where the file marks `# newdoc` or `# newpar`, else one per sentence),
  `wikitext` (each file one revision's wikitext; its prose paragraphs are documents: markup, templates, tables, files,
  references and lists go, a link becomes its text, and a paragraph that keeps markup or has fewer than 6 tokens is
  dropped).
- `maxWords` (optional): the source is sampled down to about that many words (below).

## Building the corpora

```
dotnet run --project tools/EvalHarness -c Release -- check --manifests data/eval/corpora
dotnet run --project tools/EvalHarness -c Release -- fetch --manifests data/eval/corpora --out eval/corpora [--cache data/downloads] [--offline]
dotnet run --project tools/EvalHarness -c Release -- stats --corpus eval/corpora --out artifacts/eval/corpus-stats.md
```

`fetch` downloads through the packs' source cache (`data/downloads/`, keyed by checksum; a file whose SHA-256 differs
fails, and nothing is written unless every source could be had), then writes `eval/corpora/<language>/<source>.txt`
(git-ignored), replacing the language's files. Per language, in the manifest's order:

1. **Documents:** the adapter's, one per line (a paragraph or a sentence, typed into a field of its own).
2. **Normalisation** (`CorpusText`): white space of any kind becomes one space; the text is composed (NFC); quotation
   marks the layouts lack become `"`, apostrophes and single quotes `'`, dashes, the minus and hyphens `-`, the ellipsis
   `...`; stress marks, soft hyphens and zero-width characters go. Anything else stays: a token with a character no
   installed layout types (an accented letter, `ʼ`-words on Ukrainian, which has no apostrophe key) is skipped by the
   harness and counted.
3. **Deduplication:** a document met before, in the same source or an earlier one, is dropped, so that identical text
   is in one split once.
4. **Sample:** a source with `maxWords` keeps the documents in the order of the SHA-256 of `sample\n` and their text, while
   fewer words than the limit are kept, in the source's order. The hash differs from the split's, so the sample leans to
   neither split.

The split (calibration or gate) is the first byte of the SHA-256 of a document's text (`Corpus.SplitOf`, ticket 050):
the same text is always in the same split, whatever its file or neighbours.

The Wikipedia articles are the featured articles of each Wikipedia, every n-th of the category's members in title order
(en 60 of 7,044 in `Category:Featured articles`; ru 70 of 2,265 in `Категория:Википедия:Избранные статьи по алфавиту`;
uk 90 of about 250 in `Категорія:Вікіпедія:Вибрані статті`), each pinned by the revision current on 2026-12-05.

## Stats (2026-12-05)

Words are tokens (runs of characters that are no white space); clean words are those a clean run types, in the language's layout or after the user's own switch to another installed one; the others are skipped.

| Language | File | Calibration documents | Calibration words | Calibration clean words | Gate documents | Gate words | Gate clean words | Clean words |
|---|---|---|---|---|---|---|---|---|
| en | tatoeba-en.txt | 6,696 | 50,209 | 50,195 | 6,701 | 49,797 | 49,793 | 99,988 |
| en | ud-english-ewt.txt | 1,930 | 107,853 | 107,839 | 1,905 | 110,757 | 110,753 | 218,592 |
| en | wikipedia-en.txt | 1,005 | 115,055 | 114,862 | 1,066 | 123,342 | 123,106 | 237,968 |
| en | **total** | 9,631 | 273,117 | 272,896 | 9,672 | 283,896 | 283,652 | **556,548** |
| ru | tatoeba-ru.txt | 8,957 | 50,167 | 50,162 | 8,894 | 49,836 | 49,831 | 99,993 |
| ru | ud-russian-gsd.txt | 2,511 | 40,890 | 40,071 | 2,511 | 39,913 | 39,126 | 79,197 |
| ru | ud-russian-taiga.txt | 1,280 | 66,130 | 65,980 | 1,201 | 53,882 | 53,584 | 119,564 |
| ru | wikipedia-ru.txt | 1,201 | 129,743 | 129,627 | 1,102 | 120,322 | 120,186 | 249,813 |
| ru | **total** | 13,949 | 286,930 | 285,840 | 13,708 | 263,953 | 262,727 | **548,567** |
| uk | tatoeba-uk.txt | 15,480 | 75,691 | 75,274 | 15,185 | 74,314 | 73,851 | 149,125 |
| uk | ud-ukrainian-parlamint.txt | 1,269 | 43,082 | 42,864 | 1,184 | 46,870 | 46,637 | 89,501 |
| uk | wikipedia-uk.txt | 1,714 | 126,117 | 125,141 | 1,729 | 123,890 | 122,916 | 248,057 |
| uk | **total** | 18,463 | 244,890 | 243,279 | 18,098 | 245,074 | 243,404 | **486,683** |

## Requirements (ADR-0023)

| Language | Clean words | ≥ 300,000 | Both splits non-empty |
|---|---|---|---|
| en | 556,548 | yes | yes |
| ru | 548,567 | yes | yes |
| uk | 486,683 | yes | yes |

## Authored sets

`data/eval/authored/<language>/<category>.txt`, written for this project (Apache-2.0 like the code): one document per
line, normalised, at least 200 distinct lines each (`RepositoryCorporaTests`). Categories where they are meaningful
(decision of 2026-12-05): code (`code`), logs (`logs`), URLs, e-mails and paths (`web`) once, in en, since they are typed
on US; names and abbreviations (`names`), mixed-language chat (`chat`), ALL CAPS (`caps`) in en, ru and uk; Russian and
Ukrainian sentences of words both languages share (`shared`) in ru and uk. The lines are combinations of hand-written
fragments. Run them as a corpus of their own: `eval run --corpus data/eval/authored …`. Their forbidden cases are the
regression set's `data/eval/regression/authored.tsv`.

`oov-words` (ticket 080; en, ru, uk): valid words the lexicons lack, which typo correction must leave alone (RISKS R28):
surnames written in lower case, slang, brand and product names, technical terms and neologisms (en 125 words, ru 119,
uk 94), each of 5 letters or more and found in no pack's lexicon in its lookup forms on 2026-12-13 (en, ru, uk packs of
`data/sources`). Each line puts one word into a hand-written frame of ordinary words (2 frames per word, 3 in uk; 250,
238 and 282 lines). Twelve words of each language are forbidden cases of `authored.tsv` (`authored/oov-<language>-<word>`).

## Chat phrases (ticket 114)

`data/eval/phrases/<language>/<kind>.txt`, written for this project (Apache-2.0 like the code): everyday phrases as people type them in a
chat, in lower case, one per line: `greetings`, `thanks`, `questions`, `replies` in en, ru and uk (170, 204 and 208 phrases). Chosen for
being common, before any run, and kept whatever the engine makes of them. The corpora above are encyclopaedia, treebank and Tatoeba text, where such words
hardly begin a document. `eval run --phrases` reports them (`tools/EvalHarness/README.md`); they are no part of the clean words, the
calibration or the gates. A word with an apostrophe is left out in uk: the Ukrainian layout has no key for it.

## Real-typo data (ticket 080, RISKS R28)

Synthetic typos model real ones only roughly (ADR-0035). Searched on 2026-12-13 for real misspellings with their
corrections under licences without NC or ND terms (the licence policy):

| Data | Language | Licence | What | Verdict |
|---|---|---|---|---|
| UA-GEC 2.0 (Grammarly, `github.com/grammarly/ua-gec`) | uk | CC BY 4.0 | 33,735 sentences, 500,618 tokens of essays corrected by proofreaders; inline annotations `{error=>edit:::error_type=Spelling}` | Usable; no release or tag, so pinned by commit |
| RUSpellRU (`huggingface.co/datasets/ai-forever/spellcheck_benchmark`, SAGE) | ru | MIT (dataset card) | 4,008 LiveJournal sentences with their corrections (`source`, `correction`); the benchmark also has MultidomainGold, MedSpellcheck and GitHubTypoCorpusRu | Usable with care: the card's MIT covers the benchmark, the texts come from LiveJournal |
| Wikipedia: Lists of common misspellings/For machines | en | CC BY-SA 4.0 | `misspelling->correction` pairs, a few thousand, some with several corrections | Usable for word pairs, not text in context |
| GitHub Typo Corpus 1.0.0 (Hagiwara & Mita) | multi | none of its own: each commit's text keeps its repository's terms | 350k edits from GitHub commits | Not usable: no single licence the policy can check |

Decision of 2026-12-13: none is pinned in ticket 080. Using them needs a corpus adapter per format and a mode that types
the recorded (original, misspelling) pairs instead of generated typos: ticket 088 pins them and adds that mode (below).

## Real-typo corpora (ticket 088)

The real-typo data above, pinned in the real-typo manifests `data/eval/real-typos/<language>.json` (the corpus manifests'
format and licence policy; `eval check` in CI; `RepositoryCorporaTests` keeps this table complete):

| Language | Source | Version | Licence | Files | Documents (typo tokens) | Attribution |
|---|---|---|---|---|---|---|
| uk | UA-GEC 2.0 | commit 4757f72 (no release), GEC-only annotations, train and test, first annotator | `CC-BY-4.0` | 1,872 | 1,355 (1,819) | UA-GEC: Grammatical Error Correction and Fluency Corpus for the Ukrainian Language, Grammarly (Syvokon, Nahorna, Kuchmiichuk, Gotsulia 2023, https://github.com/grammarly/ua-gec), CC BY 4.0; its spelling corrections, other corrections applied. |
| ru | RUSpellRU | spellcheck_benchmark revision 3395aa5, train and test | `MIT` | 2 | 1,523 (1,838) | RUSpellRU of ai-forever's spellcheck benchmark (SAGE, Martynov et al. 2024, https://huggingface.co/datasets/ai-forever/spellcheck_benchmark), MIT; sentences from LiveJournal with their corrections by annotators. |
| en | Wikipedia misspellings (en) | Wikipedia:Lists of common misspellings/For machines, revision 1199637275 (2024-01-27) | `CC-BY-SA-4.0` | 1 | 3,326 (3,326) | Wikipedia:Lists of common misspellings/For machines by Wikipedia contributors (the revision at its URL), CC BY-SA 4.0; pairs of one correction. |

- **UA-GEC:** the repository has no release or tag; the commit current on 2026-12-16 (`4757f72f192c4a41e4c8fb1d9690a948f87cf6d6`)
  pins each annotated file of the GEC-only layer (`data/gec-only/{train,test}/annotated/*.a1.ann`, the first annotator of
  each document; the second annotator's files of the double-annotated documents are left out), each by its
  `raw.githubusercontent.com` URL at that commit and SHA-256. The manifest lists the 1,872 files.
- **RUSpellRU (decision of the user of 2026-12-16):** pinned under the dataset card's MIT licence. The sentences are
  LiveJournal posts, whose authors keep their rights; the benchmark's authors publish them under MIT for research, and
  this project only downloads them for evaluation, never commits or redistributes them (as every corpus here). Should the
  terms change, the source is dropped.
- **Wikipedia:** the list's wikitext at revision 1199637275, the latest on 2026-12-16 (from 2024-01-27).

`eval fetch --manifests data/eval/real-typos --out eval/real-typos [--cache data/downloads]` writes
`eval/real-typos/<language>/<source>.tsv` (git-ignored), one document per line, `typed<TAB>text`: the text as typed with its
real typos and the text corrected, of as many tokens. Built per adapter (`RealTypoAdapters`, `RealTypoPairs`):

1. **Pairs:** `ua-gec` takes each line of an annotated file (a paragraph) with every annotation applied but the `Spelling`
   ones whose error and edit hold no white space, which keep the error; `spellcheck-benchmark` takes each JSON line's
   `source` and `correction`; `misspellings` takes each line `misspelling->correction` with one correction and no white
   space, a document of one word.
2. **Alignment:** both texts normalised as the corpora are (`CorpusText`) and aligned token by token (the longest common
   subsequence of tokens); where a run of tokens is replaced by as many, each pair is a *real typo* if its cores (the letters
   from the first to the last, letters only) are one edit apart (Damerau–Levenshtein 1), the original's core has 5 letters
   or more and the first letter is kept, case included; the typed token is then the original's edges around the typed
   core. Every other correction is applied, so that the rest of the text is clean. A document with no real typo is dropped.
3. **Deduplication:** a line met before, in this source or an earlier one, is dropped. No sampling.

A document's split is that of its corrected text (`Corpus.SplitOf`), so that a later calibration on real typos keeps the
gate split held out. Counted on 2026-12-16 (both splits): of UA-GEC's 7,685 spelling annotations of the first annotator,
1,820 are real typos by this rule (517 more differ only in the first letter's case as well); RUSpellRU's 4,008 sentences
give 1,523 documents; Wikipedia's 4,103 pairs of one correction give 3,326.
