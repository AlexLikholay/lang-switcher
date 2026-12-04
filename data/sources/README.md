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
- `script`, `alphabet`, `inWordChars`, `minVetoFreq` go into the pack's manifest as they are (ARCHITECTURE §7.1).
- `sources[]`, in this order, become the pack manifest's licence ledger: `sources[]` (name, version, licence,
  attribution) and `licenses[]` (the distinct SPDX ids). Source names are unique within a file.
- `adapter` names the source adapter that reads the downloaded file: `word-list` (one form per line),
  `frequency-list` (a form and its count per line), `hunspell` (ticket 044: an archive, `.zip` or `.oxt`, holding one
  Hunspell dictionary, a `.aff` and the `.dic` of the same name, expanded into its word forms); the other
  source-specific adapters come with ticket 045.

## Licence policy (ADR-0018)

A source passes only with a `license` that is a known SPDX id (the table in `tools/LangPackBuilder/LicensePolicy.cs`;
a licence not listed there fails, so adding one is a reviewed change), carries no NC or ND terms, and with both
`nonCommercial` and `noDerivatives` declared `false`. Also required: an absolute `https://` URL, a lower-case SHA-256, a
name, version, adapter and attribution. The policy is checked before anything is downloaded, and in CI on every push:

```
dotnet run --project tools/LangPackBuilder -- check --sources data/sources
dotnet run --project tools/LangPackBuilder -- build --lang uk --sources data/sources/uk.json --out artifacts/packs/ [--cache data/downloads] [--offline]
```

`--offline` reads the source cache only. A downloaded or cached file whose SHA-256 differs from the pin fails the build.

## Hosts (input for human task H3)

Hosts the committed source manifests download from (a test keeps this list complete):

- none yet: ticket 045 pins the first sources.

Hosts expected for the sources of ARCHITECTURE §7.2, to be confirmed when 045 pins the URLs (downloads follow
redirects, so a release asset's redirect host must be reachable too):

- `github.com`, `objects.githubusercontent.com`, `release-assets.githubusercontent.com`: SCOWL (en-wl/wordlist) and
  Hunspell uk_UA (brown-uk/dict_uk) releases
- `raw.githubusercontent.com`: OpenSubtitles frequency lists (hermitdave/FrequencyWords)
- `opencorpora.org`: the OpenCorpora dictionary
- the Lebedev Hunspell dictionary's host: to be chosen by 045 (it must serve HTTPS; human task H5 checks the licence)

Not a pack source: the CI reference check of ticket 044 (`tools/LangPackBuilder/HunspellReference/compare.sh`)
downloads the LibreOffice uk_UA and ru_RU dictionaries, pinned by commit and SHA-256, from `raw.githubusercontent.com`.
