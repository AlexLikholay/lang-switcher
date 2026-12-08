# ADR-0037: wordfreq frequencies for Russian and Ukrainian

Status: Accepted · 2026-12-08 (ticket 056; chosen by the user on the measurements below) · Amends ADR-0012, ADR-0023; ARCHITECTURE §7.2, §7.3

## Context
ADR-0012 takes every pack's frequencies from the OpenSubtitles lists. For Ukrainian that list (hermitdave/FrequencyWords
2018, `uk_full`) is 5.2M tokens, much of it Russian: 4.0 % of the uk lexicon's forms have a count, 59.8 % of its 50,000
most frequent entries are uk lexicon forms, 70.7 % of its tokens. A Ukrainian form without a count is in class 0, while
its Russian twin of the same keys (from a 155M-token list) is often in class 15–20, so a Ukrainian word typed in the wrong
layout converts to the Russian word (`новій` → `новый`, `сестрі` → `сестры`): ticket 052 found such twins most of the
wrong-language conversions en→uk, the constraint that binds the calibration after ADR-0036.

A larger Ukrainian source without NC/ND terms was looked for (ticket 056): the Leipzig corpora are excluded by ADR-0018;
VESUM and the UberText 2.0 derivatives carry non-commercial layers; the Brown-UK corpus is about 1M tokens. The
**wordfreq** word lists (Robyn Speer, data files CC BY-SA 4.0, frozen with data through 2021) have a "large" list for
both languages, words down to one occurrence per 10⁸ tokens, each a mix of sources: uk — Wikipedia, OpenSubtitles 2018,
OSCAR web text, Twitter, Reddit; ru — Wikipedia, OpenSubtitles 2018, news, Google Books Ngrams, Twitter.

wordfreq includes the whole of Wikipedia, and the evaluation corpora include Wikipedia featured articles (90 in uk; and
ru UD GSD is Wikipedia text). ADR-0023 rules out an evaluation corpus as a frequency source. The overlap is a few hundred
articles among about a million per language, in lists quantized to 0.01 Zipf, so its effect on a class is nil in
practice; it is an overlap nonetheless.

## Decision
- **ru and uk take their frequencies from wordfreq's large lists** (`large_ru.msgpack.gz`, `large_uk.msgpack.gz`),
  pinned by commit (tag v3.2) and SHA-256, replacing the OpenSubtitles lists; en keeps its OpenSubtitles list. Both
  Cyrillic languages take one kind of source, so the classes of a ru/uk twin come from comparable mixes of text.
- **The builder reads the files with a `wordfreq` frequency adapter** of its own (no MessagePack dependency): a word in
  bin `i` (frequency `10^(−i/100)`) counts `10^(9 − i/100)`, its frequency per 10⁹ tokens (its Zipf value as a count),
  rounded; the frequency join is unchanged (classes relative to the summed counts).
- **A mixed frequency source that includes Wikipedia is allowed** although the evaluation corpora have Wikipedia
  articles (amends ADR-0023): the overlap is recorded, not removed. A frequency source is still never an evaluation
  corpus, and no evaluation corpus is pinned as a frequency source on its own.
- The pack's licence ledger and About carry wordfreq's attribution (wordfreq, its CC BY-SA 4.0 licence, OpenSubtitles,
  Wikipedia), as the source manifest gives it; the pack holds frequency classes derived from the lists, never the lists.

## Consequences
- uk forms with a count: 4.0 % → 10.1 %; top 50,000 entries in the lexicon 59.8 % → 91.7 %; corpus tokens in the lexicon
  70.7 % → 93.3 % (`Київ`, class 0 before, is 19). ru: 32.0 % → 30.7 % of its forms, top 50,000 85.9 % → 92.0 %.
- The packs and the thresholds change; calibration and the gate split are re-run (ticket 056's report).
- wordfreq is frozen, so its data will not improve; a newer source replaces it by another decision.
- `raw.githubusercontent.com` stays the only host of the pack sources.
- Lexicon gaps are not frequency gaps: `гонці`, an example of ticket 052, is no form of the uk Hunspell dictionary at all.
