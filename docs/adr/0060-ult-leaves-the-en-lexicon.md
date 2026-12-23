# ADR-0060: `ult` leaves the en lexicon; not-words of three letters

Status: Accepted · 2026-12-23 (ticket 114; decision of the user) · Amends ADR-0056; ARCHITECTURE §7.3

## Context
`где` on US is `ult`, which Hunspell en_US and en_GB list as a word (the abbreviation of *ultimo*). The veto keeps it, so `где ты?`, `ты где?`
stay as typed. Measured on the corpora of both splits:

- `где` is 720 of the about 1,300 Russian tokens whose keys type a word of the en lexicon in lower case: more than all the others together.
- `ult` has no clean token in any en corpus or authored set, and 12 in the whole OpenSubtitles list.
- Others of the kind: `dbl` (`вид`, 104 ru and 28 uk tokens), `uhf` (`гра`, `грає`, `граю`, 95 uk).

ADR-0056 lets a source manifest name forms that are no words, of 2 letters only.

## Decision
1. `notWords` takes forms of 2 or 3 letters.
2. en lists `ult` besides ADR-0056's six. `dbl` and `uhf` stay words: people write them, and they block far less.

## Measurement
Gate split: 363 more correctable tokens en→ru, all of them converted (raw recall `normal.verified` 75.66 → 75.80 %). False positives and
wrong conversions are the same in every language, direction and set.

## Consequences
- **Players write `ult` (*ultimate*) in chats, and it now converts, in English text too:** `use my ult␣` → `use my где␣`, reproduced on the real
  packs before the decision. The corpora have no such text, so no gate shows it. The user knew it and chose `где` everywhere. The way out is an undo,
  *Never like this*, or the word added to the dictionary.
- The en pack has one form fewer (129,372 → 129,371) and a new SHA-256.

## Alternatives
- **Give way at a sentence start only,** as `vs` does for `мы` (proposed). Would keep `ult` in the middle of English text, but also `ты где?`, and needs
  sentence-start words of three letters in the engine.
- **`dbl` and `uhf` too.** `the uhf radio␣` would become `the гра radio␣` for 95 tokens in 495,801.
- **Leave it.** `где` begins many questions of a chat.
