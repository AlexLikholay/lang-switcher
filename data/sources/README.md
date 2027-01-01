# Source manifests

`data/sources/<bcp47>.json` is the **source manifest** of one language's pack (CONTEXT; ticket 043): the pack's
version and language facts, and every upstream source pinned by HTTPS URL, version and SHA-256 with its licence ledger
entry. Raw data are never committed (ADR-0012); the builder downloads them into the source cache `data/downloads/`
(git-ignored), keyed by checksum.

```json
{
  "language": "uk",
  "packVersion": "0.1.0",
  "script": "Cyrillic",
  "alphabet": "абвгґдеєжзиіїйклмнопрстуфхцчшщьюяАБВГҐДЕЄЖЗИІЇЙКЛМНОПРСТУФХЦЧШЩЬЮЯ",
  "inWordChars": "'ʼ-",
  "minVetoFreq": 1,
  "spellingVariants": { "ґ": "г" },
  "oneLetterWords": ["а", "б", "в", "є", "ж", "з", "і", "й", "о", "у", "я"],
  "shortWords": { "на": ["en"] },
  "sentenceStartWords": { "ми": ["en"] },
  "preferredTwins": {},
  "dominantTwins": {},
  "notWords": [],
  "sources": [
    {
      "name": "Hunspell uk_UA",
      "adapter": "hunspell",
      "version": "6.5.4",
      "url": "https://example.org/uk_UA.zip",
      "sha256": "<64 lower-case hex digits>",
      "license": "MPL-1.1",
      "attribution": "<what the licence requires>",
      "nonCommercial": false,
      "noDerivatives": false
    }
  ]
}
```

- Every field is required (`inWordChars` may be empty); an unknown field fails, so a typo is never ignored.
- `script`, `alphabet`, `inWordChars`, `minVetoFreq`, `spellingVariants` go into the pack's manifest as they are
  (ARCHITECTURE §7.1).
- `spellingVariants` (ticket 058, ADR-0035; may be `{}`): the language's *spelling variants* (CONTEXT), each a variant
  letter and the base letter it folds into, both one lower-case letter of `alphabet`, a letter never its own variant,
  no base letter also a variant; capital letters follow their lower case. Anything else fails `check`. The merge
  normalisation adds the folded spelling of every form with a variant letter, and the frequency join's key folds them.
  Committed: ru `ё→е`, uk `ґ→г`, en none.
- `oneLetterWords` (ticket 037, ADR-0047; may be `[]`): the language's one-letter words, each one lower-case letter of
  `alphabet`, none listed twice; anything else fails `check`. The merge normalisation keeps a one-letter form only where
  this list has it, in either case, and drops the others (letters' names, abbreviations). It does not go into the pack's
  manifest. Committed: en `a`, `i`; ru `а в и к о с у я`; uk `а б в є ж з і й о у я`.
- `shortWords` (ticket 039, ADR-0049; may be `{}`): the *listed short words* (CONTEXT), each one (ADR-0081) or two lower-case letters of
  `alphabet`, to the other languages from whose layouts it may be typed (at least one, none blank, none twice, never the
  pack's own); anything else fails `check`. Each must be a form of the merged lexicon in some case, or the build fails;
  one the sources hold only in another case is added in lower case with that form's class (en `OK` → `ok`). It goes into
  the pack's manifest as `shortWords`. Committed: ADR-0049's lists, uk `де` from en (ADR-0063) and uk `і`, `є` from ru (ADR-0081).
- `sentenceStartWords` (ticket 112, ADR-0056; may be `{}`): the *sentence-start words* (CONTEXT), in the form and under the rules of
  `shortWords`, but each of two letters or more (ADR-0069), no word in both. It goes into the pack's manifest too. Committed: ru `мы`, from en and uk (ADR-0078), and uk `ми`, from en; en `the`, from ru and uk.
- `preferredTwins` (ticket 120, ADR-0063; may be `{}`): the *preferred twins* (CONTEXT), in the form and under the rules of `shortWords`, but each of three
  letters or more. It goes into the pack's manifest too. Committed: ru `добрый`, from en and uk, and `быстро`, from uk (ADR-0078); uk `був`, from en (ADR-0069).
- `dominantTwins` (ticket 137, ADR-0078; may be `{}`): the *dominant twins* (CONTEXT), in the form and under the rules of `preferredTwins`, no word in both. It goes into the pack's
  manifest too. Committed: ru `было`, `были`, `сын`, `забыл`, `забыли`, `взрыв`, `мужчины`, from uk; uk `мені`, `рік`, `повинні`, `провів`, `стіл`, `створені`, `листопаді`, from ru.
- `notWords` (ticket 112, ADR-0056, ADR-0060; may be `[]`): forms the sources hold that are no words, each two or three lower-case letters of
  `alphabet`, none twice, none in the four lists above. The merge normalisation drops them in every case. It does not go into the pack's
  manifest. Committed: en `kb nb pf ult wt yb zr`.
- `sources[]`, in this order, become the pack manifest's licence ledger: `sources[]` (name, version, licence,
  attribution) and `licenses[]` (the distinct SPDX ids). Source names are unique within a file.
- A source is one file (`url`, `sha256`) or several (`files`: a list of objects with `url` and `sha256`, ticket 045), not
  both; each file is downloaded and verified on its own.
- `adapter` names the source adapter that reads the downloaded files: `word-list` (one file, a form per line),
  `frequency-list` (one file, a form and its count per line), `hunspell` (ticket 044: an archive, `.zip` or `.oxt`,
  holding one Hunspell dictionary, a `.aff` and the `.dic` of the same name, or, ticket 045, the `.aff` and `.dic`
  themselves as two files; expanded into its word forms), `opencorpora` (ticket 045: the OpenCorpora dictionary's XML,
  plain or in a `.zip`), `wordfreq` (ticket 056, ADR-0037: one wordfreq data file, `large_<language>.msgpack.gz`, gzip
  of MessagePack format `cB` version 1; a word of bin `i`, frequency `10^(−i/100)`, counts `10^(9 − i/100)` rounded, its
  frequency per 10⁹ tokens), `wordfreq-apostrophes` (ticket 118, ADR-0068: the same file, only its words with an
  apostrophe inside; for en, whose OpenSubtitles list splits `don't`).
- Language facts of the committed manifests (ticket 045): `alphabet` holds the letters a form may consist of, and
  `inWordChars` the characters it may have inside, never at its edges; any other form of a source is dropped by the
  merge normalisation (CONTEXT). `minVetoFreq` is 0 for every language: every form of the lexicon vetoes, those in no
  frequency list (class 0) included; ticket 052 may raise it on evidence.

## Licence policy (ADR-0018)

A source passes only with a `license` that is a known SPDX id (the table in `tools/LangPackBuilder/LicensePolicy.cs`;
a licence not listed there fails, so adding one is a reviewed change; a licence the SPDX list has no id for is listed
there as a `LicenseRef-` id with its terms read and noted: `LicenseRef-SCOWL`, and `LicenseRef-Lebedev`, whose wording
human task H5 checks before the ru pack ships), carries no NC or ND terms, and with both
`nonCommercial` and `noDerivatives` declared `false`. Also required: an absolute `https://` URL, a lower-case SHA-256, a
name, version, adapter and attribution. The policy is checked before anything is downloaded, and in CI on every push:

```
dotnet run --project tools/LangPackBuilder -- check --sources data/sources
dotnet run --project tools/LangPackBuilder -- build --lang uk --sources data/sources/uk.json --out artifacts/packs/ [--cache data/downloads] [--offline] [--spot привіт,дякую]
```

`--offline` reads the source cache only. `build` also writes `<lang>.attribution.txt` next to the pack (ticket 046):
the attribution text of its licence ledger, for About.

Ticket 046: `report --packs <directory> --spot data/packs/spot-words.json --out <file.md>` loads every pack of a
directory through the app's provider, fails if one is rejected or lacks a word of its spot list, and writes the
validation report; CI runs it on the packs it builds, and `docs/packs/README.md` is a committed copy. `build` prints the stats report in Markdown (ticket 045), with the frequency
class of each `--spot` word as the engine would look it up. A downloaded or cached file whose SHA-256 differs from the pin fails the build.

## Hosts (input for human task H3)

Hosts the committed source manifests download from (a test keeps this list complete):

- `raw.githubusercontent.com`: the Hunspell dictionaries en_US (SCOWL), ru_RU (Lebedev) and uk_UA (dict_uk) from the
  LibreOffice dictionaries repository, pinned by commit, the OpenSubtitles 2018 frequency list of en
  (hermitdave/FrequencyWords) and the wordfreq large lists of ru, uk and en (rspeer/wordfreq, pinned by commit; ADR-0037, ADR-0068)
- `downloads.sourceforge.net`: SCOWL's en_GB-ise Hunspell dictionary (speller release 2026.02.25, ticket 089), the British
  spellings beside en_US; the host redirects to a mirror, the SHA-256 pins the bytes

Expected for a source not pinned yet (ticket 045):

- `opencorpora.org`: the OpenCorpora dictionary for ru (ARCHITECTURE §7.2). In December 2026 the site served only a
  default web-server page and its dictionary URLs answered 404; the `opencorpora` adapter exists and is pinned once
  the dictionary can be had again (or from a mirror with stable bytes).

Not a pack source: the CI reference check of ticket 044 (`tools/LangPackBuilder/HunspellReference/compare.sh`)
downloads the LibreOffice uk_UA and ru_RU dictionaries, pinned by commit and SHA-256, from `raw.githubusercontent.com`.
