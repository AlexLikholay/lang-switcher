# EvalHarness

Replays clean and synthetically broken text through the real engine on the fake platform with the real packs, and
reports the metrics of ADR-0023 (ticket 050; ARCHITECTURE §11.1). Calibration (052), the performance measurements (053,
below) and the CI gate (054) build on it.

```
dotnet run --project tools/EvalHarness -c Release -- run \
  --corpus eval/corpora --packs artifacts/packs --thresholds data/thresholds/thresholds.json \
  --split gate --out artifacts/eval [--set normal.verified] \
  --golden tests/golden/golden-pairs.tsv --regression data/eval/regression [--corpus-typos data/eval/corpus-typos] \
  [--real-typos eval/real-typos] [--phrases data/eval/phrases] [--messages] [--typo-phrases] [--key-times] [--space-slips] [--same-script]
```

- `--corpus`: `<dir>/<language>/*.txt`, UTF-8. Each non-empty line is a *document*: a paragraph typed into a field of
  its own from session start (with the `unverified` sets its first word is therefore never converted: ADR-0045). A document is in the calibration split when the first byte of the SHA-256 of its UTF-8
  text is below 128, else in the gate split.
- `--packs`: the `<language>.lspack` files (`LangPackBuilder build`, or CI's `language-packs` artifact), loaded through
  `PackLexiconProvider` as the app loads them. The installed layouts are US, Russian and Ukrainian, of the languages with
  a pack; all are enabled.
- `--thresholds`: a `thresholds.json` (format in `data/thresholds/README.md`).
- `--golden`, `--regression` (optional): golden cases (`tests/golden/README.md`) run on the real packs; the report lists
  every case that ends otherwise than it expects.
- `--set` (ticket 052; `normal.verified` by default): the threshold set measured, by the field the documents are typed in:
  `normal.verified` and `strict.verified` a field whose text can be read, `normal.unverified` and `strict.unverified` one
  whose text cannot, of an application with the normal or the strict profile (an as-typed core in ALL CAPS decides with the
  profile's unverified set wherever it is typed). The retroactive pair correction is on, as by default, in every set but
  `normal.verified`; `pair` is `normal.verified` with it on (ADR-0061), and
  the counter `Pair.Converted` counts the words before a token it converted (in clean text, each a false positive).
  ADR-0048 (ticket 037): every report also lists the *short words changed*, tokens of 1–2 keys, which the pair and the
  listed short words change: per clean language and direction their count, how many became their own text (right) and how
  many another, then each run's ten most frequent changes (`word → became`); `report.json` has all of them
  (`shortWordChanges`). ADR-0049 (ticket 039): every token of 2 keys or more, and the one-key words of ADR-0081, is decided (the gate holds it); `report.json`
  gives per clean language `shortWordConversions` (listed short words converted, decided with `short.verified`, each a false
  positive too) and its rate per 100,000 words, per direction `listedShortWords` (wrong-layout tokens whose own text the
  target pack lists for the layout typed in), `listedShortWordsCorrected` and `listedShortWordRecallPercent`.
- `--corpus-typos` (ticket 084, optional; also for `misses` and `calibrate`): the corpus typo list
  (`data/eval/corpus-typos/README.md`, ADR-0041): a typo correction of a listed misspelling of clean text into its word is
  a corpus typo fix, not a false positive. CI passes it.
- `--real-typos` (ticket 088, optional): a real-typo corpus (`eval fetch --manifests data/eval/real-typos --out
  eval/real-typos`, `docs/eval/CORPORA.md`), whose documents of the split are typed in real-typo mode (below). CI does not
  pass it: the mode is reported, not gated.
- `--phrases` (ticket 114, optional): the chat phrases (`data/eval/phrases/README.md`), all of them whatever the split, as no
  calibration reads them. Each is typed in a field of its own, in its own layout and with its keys in each other one, under the run's
  set. `report.json` (`phrases`) and the section *Chat phrases* give per direction the phrases
  corrected whole and, for first and later words apart, the raw recall (every word whose keys type other text, short words included)
  and the recall over correctable tokens; then every word that did not end as its own text: `Converted`, the rule that keeps it from
  being correctable, or the engine's reason. Reported, not gated; CI passes it for every set.
- `--messages` (ADR-0062, ticket 121): also types the documents of the split with 2 to 30 words, at most 3,000 of each language, as messages: ten in
  one field, each ended by Enter, of one language or of two in turn, in each layout, and on US also after the user switched to each Cyrillic
  layout before the first message. `report.json` (`messages`) and the section *Messages in one field* give per direction, language beside it
  and last manual layout the wrong conversions and the recall over correctable tokens. Reported, not gated; CI passes it for `pair`.
- `--typo-phrases` (ADR-0072, ticket 116): also types runs of 4 words of the split's documents, at most 3,000 of each language, one word of each with
  a synthetic typo, with their layout's keys in each other layout, each in a field of its own, in the typo mode `auto`. `report.json`
  (`typoPhrases`) and the section *Phrases with one typo* give per direction the phrases right as a whole, the typo recall, the wrong fixes and
  the short words before the typo word that were corrected. Reported, not gated; CI passes it for `pair`.
- `--key-times` (ADR-0075, ticket 129): also types the documents with a synthetic extra neighbouring letter twice in each layout, in the typo mode `auto`: as typo
  and combined mode do, and with times: that letter's key and its neighbour at one moment, every other key of the word 50 ms apart. `report.json` (`keyTimes`) and the section
  *Keys pressed together* give per direction those tokens corrected without and with the times, the wrong fixes, and the *gain*: the points of typo recall the times
  add, where 42 % of such slips have the sign (measured on KeyRecs, ticket 129). Reported, not gated; CI does not pass it.
- `--space-slips` (ADR-0076, ticket 131): also types at most 3,000 documents of each language with every eighth pair of neighbouring words, both of 2 letters or more and one of 5 or more, with the Space between them one key early or late in turn, in each layout, in
  the typo mode `auto`. `report.json` (`spaceSlips`) and the section *A Space one key early or late* give per direction those put right and the wrong fixes, which the gate holds. CI passes it for `pair`. Spaces moved in clean text
  (`spaceCorrections`) are counted in every run.
- `--same-script` (ADR-0079, ticket 138): also types every document whole, in a field of its own, with its layout's keys on each other layout of its script, the engine's switches honoured (every other mode refuses them): the user landed on the wrong
  Cyrillic layout. `report.json` (`sameScript`) and the section *Typed on the other layout of the script* give per direction the words that layout types otherwise, those that ended right, converted or typed after a switch, those left as typed and the
  wrong ones. Reported, not gated; CI passes it for `pair`.
- `--out`: `report.json` and `report.md`, identical for identical inputs; `timing.json` and `timing.md`, measured
  (throughput, the decision-latency histogram).

`misses` (ticket 059) takes `run`'s corpus options without the golden cases and lists the tokens behind each miss:

```
dotnet run --project tools/EvalHarness -c Release -- misses \
  --corpus eval/corpora --packs artifacts/packs --thresholds data/thresholds/thresholds.json \
  --split gate --out artifacts/misses [--set normal.verified]
```

- `misses.tsv`: one line per false positive of clean text, wrong conversion and correctable token left as typed of broken
  text: kind, direction, the engine's reason (`Converted` where it converted), the as-typed text, the token's own text,
  the surface, the as-typed text's score, the best text's Evidence and Margin, the context history's languages, and each
  text candidate as `text:languages:class:logP:prior:score`.
- `misses.md`: their counts by kind, direction and reason.
- It holds the corpus's text, so it is written only into the output directory (ADR-0011).

`short-words` (ticket 038) measures each short-word rendering (CONTEXT) of the packs, without the engine:

```
dotnet run --project tools/EvalHarness -c Release -- short-words \
  --corpus eval/corpora --authored data/eval/authored --packs artifacts/packs \
  --split calibration --out artifacts/short-words
```

- A word is a string of 1–2 lower-case letters of its pack's alphabet that the lexicon holds in lower case, capitalised or
  in upper case; it is rendered in each other installed layout. A rendering that is the word itself is left out.
- *Word of*: the installed languages whose lexicon holds the rendering in any of those cases, at its pack's minimum veto
  frequency or more. *Clean text*: the rendering's tokens in each corpus and authored set (clean text only, as calibration
  reads them); a token is the rendering when it is the rendering with edges that are no letters or digits around it, in any
  case (`(vs)` and `VS` are `vs`; `,s` is `,s` and `s` is not). *Wins back*: the word's tokens in its own corpus that its
  layout types, each typed in the wrong layout in broken mode. A *candidate* is no word of any language and in no clean text.
- `short-words.md`: totals per direction, then the candidates and the others whose word wins something back, by what they
  win back; `short-words.tsv`: every rendering; `blocked-short-words.md` (ticket 112): the blocked short words (CONTEXT) by position
  and case, in clean text and in what they win back. They hold corpus words, so they are written only into the output directory
  (ADR-0011); `docs/eval/SHORT-WORDS.md` is the reviewed copy.

`blocked-words` (ticket 123) lists the blocked words (CONTEXT) of every length, without the engine, on both splits:

```
dotnet run --project tools/EvalHarness -c Release -- blocked-words \
  --corpus eval/corpora --authored data/eval/authored --packs artifacts/packs \
  --thresholds data/thresholds/thresholds.json --out artifacts/blocked-words
```

- It walks every form of each pack's lexicon, as the pack holds it and with a capital first letter, not only the words of the corpora, and types it in
  each installed layout of another script. ALL CAPS is left out. A word typed with punctuation keys at its edges is found too (`будь` is `,elm`).
- `blocked-words.md`: per direction, the words that win back 5 tokens or more, then the others of class 13 or higher; `blocked-words.tsv`: every one.
  They hold corpus counts and pack words, and are written only into the output directory.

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

## Calibration (ticket 052)

```
dotnet run --project tools/EvalHarness -c Release -- calibrate \
  --corpus eval/corpora --authored data/eval/authored --packs artifacts/packs \
  --corpus-typos data/eval/corpus-typos --out artifacts/calibration
```

Writes `thresholds.json` (format 4 with its provenance, `data/thresholds/README.md`) and `calibration.md`, identical for
identical inputs; exit 0 whether or not the targets were met (the report says), 1 when the inputs cannot be used or a replay
decides a token otherwise than the engine did. About 5 minutes a recording on 4 vCPUs.

- **Recording.** The calibration split of the corpus (clean and broken) and of the authored sets (clean only, pooled with
  the clean text of their language) is typed as `run` types it (`normal.verified`'s field, the retroactive pair on), and an
  observer of the decision policy (`EngineSettings.Observer`) keeps every decision, content-free: a veto's label, or the
  token as the scores see it (`ScoredToken`: the frequency class, log-probability per symbol and user-lexicon membership of
  the as-typed readings and of each text candidate's layouts) and the retroactive pair's short words as its thresholds see them
  (`ScoredPair`), with which texts are the token's own and whether it is correctable.
- **Replay.** What the scores, thresholds and tie-break decide of a recorded token is `ScoredToken.Choose`, the code the
  engine runs, given the weights, a set and the context history, which the replay rebuilds as the engine does (a veto's
  label, a conversion's target language, the last 8). Replayed under the thresholds of its recording, every decision must
  be the engine's, or the command fails. The engine's own conversions could change what it sees after them, so the corpus
  is recorded again with the thresholds calibrated on it until they repeat (at most 4 recordings); the first recording
  uses every weight 1 and the lowest thresholds. Ticket 052 found such a change in mixed text (after a token typed after
  the user's switch was converted, the next tokens were decided in another layout); its cause was the fake platform's,
  fixed by ticket 057, and the recordings now repeat at the second.
- **Search.** Every target below is searched under 80 % of its value (*calibration headroom*, ADR-0038), so that a cap filled
  on the calibration split is not crossed on the gate split by a token of noise; the report's caps are those 80 %. The
  lexicon-frequency weight is 1 (the scale); the user-lexicon weight stays 10, as no corpus has user data;
  the character-model and context-prior weights are searched on a grid. At each point: the stricter set
  (`normal.unverified`, `strict.*`, every token decided with it; FP ≤ 1/30,000 clean words of each language), then
  `normal.verified`, at most the stricter set (ALL CAPS with the stricter set; FP ≤ 1/10,000); each with wrong-language
  conversions ≤ 1/10,000 words of each direction and the highest lowest recall over the directions' correctable tokens
  (then the most corrected, then the highest `act`, then the highest `margin`). `act` and `margin` are searched on a grid
  of 0.25 steps (to 60 and 30): a replay under one set reads, for every token, which cells of the grid convert it in the
  context history that replay builds (`ScoredToken.Analyse`); the best cell is replayed in turn until it repeats, and the
  best exactly replayed set wins. The point whose sets both meet their targets with the highest lowest recall wins. Then
  `pair`, at least the stricter set: its false positives ≤ 1/100,000, wrong-language conversions (the token's and the
  pair's) ≤ 1/10,000, the most short words corrected. Then `short.verified` (ADR-0049), at least `normal.verified`: the
  listed short words (tokens recorded with `short.verified`, which convert nothing in the searches before it) changed in
  clean text ≤ 1/100,000 words per language, wrong-language conversions ≤ 1/10,000, the most listed short words corrected,
  ties to the higher `act`, then `margin` (a corpus with no listed word gets the grid's bound, 60 / 30).
- **`calibrate-short` (ticket 039).** `eval calibrate-short --corpus … --authored … --packs … --thresholds <file> --out <dir>`
  records the calibration split with the thresholds given, checks the replay, searches `short.verified` alone as above and
  writes those thresholds with it, every other value and the provenance kept, and `short-calibration.md`.
- **`calibrate-typo` (ticket 117).** `eval calibrate-typo --corpus … --authored … --packs … --thresholds <file> --out <dir> [--corpus-typos <dir>]` does the typo
  calibration below alone, on the layout weights and sets given, and writes the thresholds with the new typo values and `typo-calibration.md` (about 3.5 minutes on 4 vCPUs).
- **Since ticket 117 (ADR-0074)** the grid is over `w5` (0.5 to 1.5), the length weight (0 to 1.5) and the capital weight (0 to 8). Clean typo corrections stay under 60 % of their target, wrong fixes of
  typo mode under 80 % with those of layout conversions and 40 % without them, those of a combined direction under 60 %, or the whole target where layout conversions alone fill that; a hint set's margin is at least
  1. A fix is right where its text is the original's, whatever layout types it.
- **Typo calibration (ticket 084; ADR-0035, ADR-0041).** With the layout sets found, the calibration split is recorded once
  more (`TypoRecording`) in clean, typo and combined mode as `run` types it (the authored sets in clean mode), with the typo
  mode `Hint`, so that no typo decision changes what the engine sees, and the lowest typo sets: every token the typo stage
  scored is kept (`ScoredToken.Typos`, the context history it was decided in) with what a correction to each typo text
  would be: a false positive or a *corpus typo fix* (a listed misspelling into its word, `--corpus-typos`) in clean text,
  its original (`ScoredTypo.Candidate` names the stage's candidate, its layout the token's own and its word the original's
  core) or a wrong fix in the typo modes. Replayed under the recording's sets, every token must be hinted or not as the
  engine did. The replay (`TypoReplay`) decides each token with `ScoredToken.AnalyseTypos` as `ChooseTypo` does in `Auto`;
  it keeps the recording's context history, so a typo correction's label is not replayed (`eval run` measures the engine).
  For each point of the weight grid, under the shares above (80 % before ticket 117): `typo.auto.unverified` (every typo text
  deciding with it), then `typo.auto.verified` at most it (ALL CAPS with the unverified set): typo corrections of clean text
  ≤ 1/30,000 words per language, the corpus's and the authored sets' each by their own words (as the gate checks them; at a
  few thousand authored words per language that is none, decision of the user of 2026-12-15), wrong fixes ≤ 1/1,000 typo tokens per language and combined direction (a layout
  conversion's included), the highest lowest typo recall; combined texts correct nothing meanwhile. Then the combined auto
  sets alike, each at least the typo set of its use, the typo sets deciding the typo texts: combined corrections ≤
  1/100,000 (corpus and authored sets apart), the same wrong-fix targets, the highest lowest combined recall; where no cell meets them both are set at the
  grid's bound (60 / 30), so that combined corrections stay hints (ADR-0035). Then `typo.hint` and `combined.hint`, at most
  their verified auto set (the combined one at least `typo.hint`): hints of clean text ≤ 1/1,000 words (corpus and authored
  sets together), the most correctable
  typo tokens hinted or corrected. Ties go to the higher `act`, then `margin`; the `w5` whose `typo.auto.verified` scores
  best wins, then `combined.auto.verified`'s. `calibration.md` gains *Typo correction*: the sets, their metrics against the
  caps and the `w5` grid.

## Performance (ticket 053)

```
dotnet run --project tools/EvalHarness -c Release -- perf --corpus eval/corpora --packs artifacts/packs \
  --thresholds data/thresholds/thresholds.json --runner-class github-ubuntu-latest --out artifacts/perf [--runs 5] [--words 20000]
dotnet run --project tools/EvalHarness -c Release -- perf-check --baseline <perf.json>[,<perf.json>...] \
  --current <perf.json>[,<perf.json>...] [--out artifacts/perf/perf-check.md]
```

- **The slice.** Of each language of the gate split, every k-th document in the corpus's order, k its words divided by
  `--words` (at least 1): about that many words, from every source. Typed as `run` types it (`normal.verified`).
- **The metrics** (`perf.json`, format in `data/perf/README.md`; lower is better):
  - `decision.p50`, `decision.p99` (µs): the engine's decision latency (`EngineMetric.Decision`) over the slice.
  - `lexiconLookup.mean`, `charModelQuery.mean` (ns): every word of the slice (its letter core) looked up in each pack's
    lexicon and scored by each pack's character model, timed as whole passes (the median of 5): a call takes about as
    long as reading the clock, and single calls' p99 varied by 30–45 % between rounds.
  - `packOpen.<language>` (ms): the median of 5 opens of the pack through `PackLexiconProvider` (map, body checksum,
    section checks), the file in the OS cache.
  - `memory.threePacks` (MB): the three packs loaded together: the resident pages of their mappings (`/proc/self/smaps`;
    on another OS the packs' file sizes, as the body checksum reads every page) and the managed heap's growth. ADR-0023's
    app memory is ticket 090's.
  - `typoCandidates.<language>.p99` and `.max` (us, ticket 081): the typo stage's generation and lookups
    (`TypoCandidates`) for each core of 5 letters or more of the language's documents in the slice, timed one by one, no
    user data. ADR-0035 budgets the stage at 1 ms p99 (RISKS R29). `perf-check` compares the baseline's metrics, so these
    are reported, not compared, until the perf reference has them. Each language is timed right after a full blocking
    collection (ticket 111): the measurements before it left a background collection running or due, whose pause of
    0.2–0.9 ms was measured as one word's time. `perf.md` says in how many of the timings a background collection ran.
- **Rounds.** One warm-up round, then `--runs` rounds (5 by default; CI 7), each measuring everything; each metric is the
  median of the rounds, with the lowest and highest (`perf.md`: their spread).
- **perf-check** fails (exit 3) when a metric's median is more than 20 % above the baseline's, or the decision's p99 is
  at or above 5 ms (ARCHITECTURE §11.2); it refuses (exit 1) a run of another runner class than the baseline's, or one
  without a metric of the baseline. Other packs, thresholds, slice or rounds are noted, not refused.
- **Pairs** (ADR-0039, ticket 054): `--baseline` and `--current` may each list files measured in pairs, in turn on one
  machine (the i-th of each list is a pair); a metric's change is then the median over the pairs of the current median
  divided by the baseline's, so that the machine's drift cancels, and the budget is checked on the median of the current
  medians. CI's `Perf gate` job measures the *perf reference* (`data/perf/reference.json`, `data/perf/README.md`) and the
  head in nine pairs of 1 round each (ticket 018; `tools/perf-gate.sh`, the build servers shut down first) and fails on
  exit 3. `.github/workflows/perf-rate.yml` repeats that measurement on one commit, one runner per repetition, for
  schemes of pairs and rounds, and reports the failed repetitions and each metric's spread (ticket 018: 3 pairs of 3
  rounds failed 3 of 40 on an unchanged commit, 9 pairs of 1 round 0 of 40). On a shared runner a memory-bound metric
  (the lexicon lookup, the character-model query) moves by 20–35 % over seconds to minutes with the machine, and a
  maximum (`typoCandidates.<language>.max`) is one sample: short processes taken in turn and the median of nine pairs
  keep the first under the bound. The median was not enough for a maximum (ticket 110): its change is that between the
  lowest process of each side (ADR-0052), as a disturbance only makes a sample slower.

Exit codes: 0 done, 1 the inputs cannot be used (a missing directory, a rejected pack, an invalid thresholds file),
2 a usage error, 3 `perf-check` or `gate` failed (tickets 053, 054). `run` exits 0 whatever its metrics; `gate` reads them.

## The quality gate (ticket 054)

```
dotnet run --project tools/EvalHarness -c Release -- gate --report artifacts/eval/corpora/report.json \
  --authored artifacts/eval/authored/report.json [--out artifacts/eval/gate.md]
```

- `--report`: `run`'s `report.json` of the fetched corpora with `--set normal.verified` or `--set pair` (ADR-0061; CI gates both),
  `--split gate --regression …`;
  `--authored`: the same set's of the authored sets (`--corpus data/eval/authored`). Another set or split, two different sets, a missing regression
  set, or a language or direction of the packs missing from a report is refused (exit 1).
- Fails (exit 3; ADR-0023, ADR-0039): an FP rate above 1 per 10,000 clean words in a language (corpora and authored sets),
  a wrong-language rate above 1 per 10,000 broken words or a correctable recall below 90 % in a direction (corpora), a
  failed regression case. Ticket 084 (ADR-0035, ADR-0041): typo corrections of clean text above 1 per 30,000 words or
  combined corrections above 1 per 100,000 in a language (corpora and authored sets), wrong fixes above 1 per 1,000 typo
  tokens in a language's typo mode or a combined direction (corpora). ADR-0049 (ticket 039): listed short words changed in
  clean text above 1 per 100,000 words in a language (corpora and authored sets). Ticket 130 (ADR-0035,
  ADR-0041): typo recall below 60 % in a language (corpora). Ticket 131 (ADR-0076): Spaces moved in clean text above 1 per 100,000 words in a language (corpora and authored sets), and, where the report has
  `spaceSlips`, wrong fixes above 1 per 1,000 of them in a direction. Combined recall, the typo hints of clean text and the listed short words' recall per direction are reported rows (verdict `reported`). Each limit is checked on the counts, not the rounded rates; a rate
  with nothing counted fails.
  The golden suite's differences on the real packs are a review list (ticket 050), not a failure.
- Writes the checks as a Markdown table (to `--out` and the output), for the job summary.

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
  harness refuses every switch; `TypoReason.*`, ticket 081: why the typo stage found no typo candidate, beside the
  decision's own counter).
- Deterministic: one engine per document and mode, run on the harness's thread (`Engine.Run`) on fake time; only the
  decision latency is taken on the system's clock.

## Typo and combined modes (ticket 080)

Typo correction (ADR-0035) is measured before it exists: `run` types every document that has a synthetic typo twice more,
beside clean and broken, and reports the metrics in the sections `typo` and `combined` of `report.json` (Markdown: *Typo
correction*). The modes are separate passes, so the clean and broken metrics are those of a run without them. **Typo modes
of the engine** (ticket 082, decision of 2026-12-15): clean, typo and combined passes run with `TypoMode.Auto`, so that
typo corrections and the false positives they make are measured (a clean token's change is a false positive whatever made
it); broken passes with `TypoMode.Hint`, which leaves the text as typed; calibration's recording with `Hint`.

- **Synthetic typos** (`TypoGenerator`). Of a document's tokens that its own layout types, each whose core is 5 letters or
  more (letters only, one key each, no dead key) gets a typo with a chance of one in 4 (decision of 2026-12-13): one edit
  of its core, never of its first letter: a *substitution* by a key that neighbours the letter's own (`IsoKeyboard`: the
  `LangSwitcher.Core`'s since ticket 082: the scan-code positions of the ISO alphanumeric block, staggered as on a keyboard; side by side in a row, or less than one
  key apart in the rows above and below), typed with the same modifiers so that case is kept; a *deletion*; an
  *insertion* of a key neighbouring the letter before or after it; a *doubled letter*; a *swap* of two neighbouring
  letters (not the first two). The kinds are tried in a random order, the edits of a kind in a random order, and the first
  edit whose result is no word of an enabled language (any installed layout's language with a lexicon, at any frequency,
  in its lookup forms) and does not only exchange spelling variants (ticket 058's pairs, folded) is taken. The random
  choices come from SplitMix64 seeded by bytes 8–15 of the SHA-256 of the document's text (the split uses byte 0), so the
  same document always gets the same typos. Each typo records its original, its kind and its position in the core.
- **Typo mode**: the document typed in its own layout, its typo tokens edited, tokens of other layouts after the user's
  own switch as in clean mode. **Combined mode**: the same with its own layout's keys in each other installed layout
  (direction `<that layout's language>→<the document's>`), tokens of other layouts left out as in broken mode; a typo
  token whose keys type the same text there is not counted (`NotBroken`). Only documents with a typo are typed in them.
- **Correctable typo token** (`TypoClassifier`): every hard rule of ARCHITECTURE §5.7 lets it through and its original's
  core is a word of its lexicon (any frequency); else the first rule that rules it out, in this order: dead key, not
  rendered, short word (as-typed core or own core under 5 letters), filtered (the token filter blocks its own layout),
  veto or a word of another enabled language (its as-typed core, or its own core's keys rendered as typed, is a word of
  the language typed in or of another installed layout's language, any frequency), exact conversion (another layout makes
  it a correctable token of ADR-0023), not at a sentence start (a Title-case core whose token played before it does not
  end in `.`, `!`, `?` or `…`, as its document has it; the first token played follows none; ALL CAPS is no Title case,
  decision of 2026-12-13; ticket 083: combined mode leaves out the tokens of other layouts, and the engine reads the
  token before in the combined candidate's layout, which types its document text), not eligible.
- **Metrics**: per language (typo) and direction (combined): typo tokens and their edit kinds, correctable ones and those
  corrected (*typo recall*, %), every typo token turned into its original, *wrong fixes* (turned into a text that is
  neither its original nor as typed, a layout conversion included) per 1,000 typo tokens, hints per 1,000 typo tokens,
  the typo tokens that are not correctable by rule, and the engine's counters. On clean text (ticket 084, by the sets that
  decided each change, `Evaluation.Play`'s decisions): *typo corrections* (the typo sets) and *combined corrections* (the
  combined sets) per 10,000 words, typo hints per 1,000 words, and the *corpus typo fixes* and *corpus typo hints* of the
  corpus typo list (`--corpus-typos`, ADR-0041), which are left out of the false positives and the typo hints;
  `inputs.corpusTyposSha256` names the list (`null` without one). Rates are `null` (–) where nothing was counted.
- **Hints** of the typo modes are the engine's counter `Typo.Hint` (`Counters.TypoHint`): the engine counts
  `TypoDiagnostic.Hint` for each hint (ticket 082), and the harness's diagnostics sink counts it under that name; those of
  clean text are counted from the decisions (ticket 084), so that a corpus typo hint is told apart. In `Auto` a hint is a typo candidate that
  meets `typo.hint` and not its auto set.
- A run of the gate split takes about twice as long as before (every document with a typo is typed three more times).

## Real-typo mode (ticket 088)

Synthetic typos model real ones only roughly (ADR-0035, RISKS R28). With `--real-typos <dir>`, `run` also types the
documents of a real-typo corpus (`<dir>/<language>/*.tsv`, lines `typed<TAB>text`; how they are made: `docs/eval/CORPORA.md`,
*Real-typo corpora*) of the split given, the split read on the corrected text, and reports them in `realTypo` of
`report.json` (Markdown: *Real typos*), empty where no real-typo corpus was given. The other modes are not touched.

- **Real typos** (`RealTypoPairs`): the pairs of a correction one edit apart (Damerau–Levenshtein 1) in a core of 5
  letters or more, letters only, whose first letter is kept, case included, the token's edges the same; other corrections
  are applied in the corpus. The edit kinds are those of the synthetic typos (a letter added next to the same letter is a
  doubled letter); unlike them, a real substitution or insertion may be any letter, and a real typo may make a word (it is
  then classified `Veto` or `OtherLanguageWord`) or only exchange spelling variants.
- **The mode**: each document typed in its own layout with its real typos, as typo mode types a document with synthetic
  ones (`TypoMode.Auto`, tokens of other layouts after the user's own switch, the sentence start on the token played
  before), its typo tokens classified by `TypoClassifier`; no combined pass. A real typo whose typo or original its own
  layout cannot type (a character of another script) is *skipped* and counted; a document without a typo left is not
  typed.
- **Metrics**: per language, as typo mode's (typo tokens and edit kinds, correctable, typo recall, every typo turned into
  its original, wrong fixes and hints per 1,000 typo tokens, the tokens that are not correctable by rule, the engine's
  counters), and `skipped` and `neighbourKeys`: the real substitutions and insertions whose key neighbours the letters'
  own (`IsoKeyboard`; every synthetic one does). The Markdown report puts each edit kind's share of the real typos beside
  its share of typo mode's synthetic ones (*Edit kinds: synthetic and real*).
