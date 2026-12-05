# EvalHarness

Replays clean and synthetically broken text through the real engine on the fake platform with the real packs, and
reports the metrics of ADR-0023 (ticket 050; ARCHITECTURE §11.1). Calibration (052), performance baselines (053) and the
CI gate (054) build on it.

```
dotnet run --project tools/EvalHarness -c Release -- run \
  --corpus eval/corpora --packs artifacts/packs --thresholds data/thresholds/thresholds.json \
  --split gate --out artifacts/eval \
  --golden tests/golden/golden-pairs.tsv --regression data/eval/regression
```

- `--corpus`: `<dir>/<language>/*.txt`, UTF-8. Each non-empty line is a *document*: a paragraph typed into a field of
  its own from session start. A document is in the calibration split when the first byte of the SHA-256 of its UTF-8
  text is below 128, else in the gate split.
- `--packs`: the `<language>.lspack` files (`LangPackBuilder build`, or CI's `language-packs` artifact), loaded through
  `PackLexiconProvider` as the app loads them. The installed layouts are US, Russian and Ukrainian, of the languages with
  a pack; all are enabled.
- `--thresholds`: a `thresholds.json` (format in `data/thresholds/README.md`).
- `--golden`, `--regression` (optional): golden cases (`tests/golden/README.md`) run on the real packs; the report lists
  every case that ends otherwise than it expects.
- `--out`: `report.json` and `report.md`, identical for identical inputs; `timing.json` and `timing.md`, measured
  (throughput, the decision-latency histogram).

The evaluation corpora (ticket 051; sources, licences, normalisation and stats in `docs/eval/CORPORA.md`):

```
dotnet run --project tools/EvalHarness -c Release -- check --manifests data/eval/corpora
dotnet run --project tools/EvalHarness -c Release -- fetch --manifests data/eval/corpora --out eval/corpora [--cache data/downloads] [--offline]
dotnet run --project tools/EvalHarness -c Release -- stats --corpus eval/corpora --out artifacts/eval/corpus-stats.md
```

- `check`: every corpus manifest of the directory passes the packs' licence policy and names a known adapter (a CI step).
- `fetch`: downloads every source through the source cache (pinned SHA-256, HTTPS only; `--offline` reads the cache
  only) and writes `<out>/<language>/<source>.txt`, normalised, deduplicated and sampled; nothing is written unless every
  source could be had.
- `stats`: documents, words and clean words per language, file and split, and whether each language has 300,000 clean
  words with both splits non-empty (ADR-0023).
- The authored sets are a corpus of their own: `run --corpus data/eval/authored …`.

Exit codes: 0 done, 1 the inputs cannot be used (a missing directory, a rejected pack, an invalid thresholds file),
2 a usage error. No metric fails a run yet (ticket 054).

## What a run does

- Each token (a run of characters that are no white space) is typed with its language's layout's keys
  (`KeystrokeScript.Type`), each followed by a Space. In clean mode a token that layout cannot type is typed with the keys
  of the first other installed layout that types it, after the user's own switch (`KeystrokeScript.SwitchLayout`;
  ticket 051: mixed-language text), and counted as *switched*; the broken modes leave it out. A token no installed layout
  types is skipped and counted. The focus is a text field with no password field, whose text can be read (the verified path), of an
  application with the default profile (`normal`): the decisions use `normal.verified`, the set the CI gate gates.
- Every document is typed once per installed layout: in its own (clean) and in each other (broken, direction
  `<that layout's language>→<the document's>`). The fake layout service refuses the engine's switches, so every token of
  the document is typed in the mode's layout (but for the user's own switches in clean mode), while the context history
  builds as in use.
- Clean: every token the engine changed is a false positive. Broken: a token whose keys type other text in the layout
  typed in is *broken*; it is *corrected* when the surface shows its own text again, *wrong* when it shows a third text.
  Each broken token is classified (`CorrectableClassifier`): correctable, or the first hard rule of the policy that rules
  its true layout out (dead key, not rendered, short word, filtered, veto, not eligible), judged with the engine's own
  segmentation, rendering and token filter.
- Reported: per language FP and FP per 10k words (capitalised tokens separately); per direction raw recall, recall over
  correctable tokens, wrong-language conversions per 10k words, recall of capitalised and of class-0 words, the length
  rule's cost (words of 3 letters or more only the length rule rules out), the broken tokens that are not correctable by
  rule, and the engine's counters (`NoAction.*`, `Filter.*`, `Outcome.*`; `SwitchUnconfirmed` is left out, as the
  harness refuses every switch).
- Deterministic: one engine per document and mode, run on the harness's thread (`Engine.Run`) on fake time; only the
  decision latency is taken on the system's clock.
