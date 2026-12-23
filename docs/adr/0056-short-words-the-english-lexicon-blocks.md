# ADR-0056: Short words the English lexicon blocks: symbols leave the pack, real words give way at a sentence start

Status: Accepted · 2026-12-23 (ticket 112; decisions of the user, on the measurement below) · Amends ADR-0006, ADR-0012, ADR-0049;
ARCHITECTURE §5.4 steps 2, 4, 9, §7.3

## Context
With the retroactive pair on, `Zr cghfdb␣` gives `Zr справи␣`, `vs gjikb␣` gives `vs пошли␣`, `vb gsikb␣` gives `vb пішли␣` (ticket
112, reproduced on the real packs of `docs/packs/README.md`). Three causes, not one:

1. **Symbols and units held as words.** The en lexicon (Hunspell en_US) holds `Zr`, `Nb`, `Yb`, `Kb`, `pf`, `wt`. ADR-0006 (d) keeps
   them as "a valid word in the source language". The capitalised ones block only the capitalised word, so `zr` converts and `Zr`
   does not.
2. **Abbreviations people do write,** `vs`, `vb`, `db`: blocked in every case, by the same rule.
3. **`ns` (`ты`) is not blocked by the lexicon** (it holds only `NS`). With US and Russian it converts today. With Ukrainian installed too,
   `ты` must lead `ті` by the `pair` set's Margin, although the long word has named Russian already.

### Measured by position and case
`eval short-words` (`docs/eval/SHORT-WORDS.md`, *Blocked by position and case*), both splits, lower case and capitalised:

- `wt`, `pf`, `Zr`, `Kb`, `Yb`, `vb`, `db` have **no** clean token in any corpus or authored set, in any position; `Nb` has one, in the
  middle of a sentence.
- `vs` has 23 clean tokens, **none** at the start of a document or after `.`, `!`, `?`, `…`.
- `мы` stands at the start of a document 434 times, after such an end 26 times, elsewhere 372 times; `ми` 860, 179, 1,140.
  The corpora are mostly documents of one sentence, so the first word of a field weighs more here than in long texts. It is what a chat
  message looks like.

## Decision
1. **Data.** `data/sources/<lang>.json` gains `notWords`: 2-letter forms the merge drops in every case, as ADR-0047 drops letters. For en:
   `wt`, `nb`, `pf`, `zr`, `kb`, `yb`. `vs`, `vb` and `db` stay words.
2. **Context, in the pair.** At a *sentence start* the as-typed form of the pair's short word may be a word of the current language:
   ADR-0006 (d) does not hold there, for a text of the same keys (`it.` never becomes `шею`). Every other condition holds, the `pair` thresholds included. In the middle of a sentence nothing
   changes.
3. **Context, on its own.** At a sentence start `vs␣` → `мы␣` (Russian) and `vb␣` → `ми␣` (Ukrainian) convert without a word after them,
   under ADR-0049's conditions (normal profile, readable field, not ALL CAPS), with the `normal.verified` thresholds: `short.verified`
   (act 17.5) is out of reach of an as-typed text that is a word. The two words are listed in the packs as `sentenceStartWords`, like
   `shortWords`.
4. **A sentence start** is ADR-0035's (the token before ends in `.`, `!`, `?`, `…`, or Enter ended it), read from the text on screen, so
   that a converted `так.` counts, **and the first word of a field**: the text was read and nothing is before the word, not
   even white space.
   The verifier gains that question (`TextBeforeCaretIsAsync`). Where the text cannot be read, the first word of a field is no sentence start.
5. **The pair's Margin** counts only the short word's texts in the language the conversion names. Where it names none, ADR-0055 stands.

## Measurement before acceptance
Prototypes on the gate split, the committed thresholds. Wrong conversions (en→ru 15, en→uk 16) and pairs in clean text (en 1, ru 0,
uk 0) are the same in every row.

Set `pair`, short words right / wrong:

| Variant | en→ru | en→uk | Raw recall en→ru / en→uk, % |
|---|---|---|---|
| Before | 38,733 / 1 | 35,119 / 0 | 89.40 / 89.97 |
| Margin (5) | 39,012 / 1 | 35,153 / 0 | 89.51 / 89.99 |
| Data (1) | 39,359 / 1 | 38,592 / 0 | 89.65 / 91.48 |
| Data, `vb` and `db` dropped too | 39,359 / 1 | 40,106 / 0 | 89.65 / 92.14 |
| Context (2), after an end or Enter only | 38,773 / 1 | 35,461 / 0 | 89.42 / 90.13 |
| Context (2), the first word of a field too | 38,991 / 1 | 37,174 / 0 | 89.52 / 90.87 |
| **1, 2, 4 and 5 together** | **39,836 / 1** | **39,373 / 0** | **89.86 / 91.83** |

On their own (3), set `normal.verified`: after an end or Enter only `мы` 15 and `ми` 85 right; with the first word of a field `мы` 239 and
`ми` 501. None wrong, none in clean text.

**Which English words give way (2):** each of the 174 two-letter en forms whose keys type a ru or uk word was typed first in a field, lower
case and capitalised, before `привет`, `привіт` and `пошли`. Only `Db`, `Kb`, `Nb`, `Pf`, `Sp`, `Vb`, `Vs`, `Wt`, `Yb`, `Zr` changed. `In`
and every other common English word stayed: the `pair` threshold keeps them.

## Consequences
- With 3, a first `vs` converts before the next word is typed, so `vs gjikb` first in a field is `мы` and then Russian typing.
- Two tests of the `pair` Margin (`ds` with `вы` and `ві` before a Russian word) held the old reading and change with decision 5.
- `Zr cghfdb␣` → `Як справи␣`, `Nb ghbdsn␣` → `Ти привіт␣`, `Wt lj,ht␣` → `Це добре␣`, `vs gjikb␣` → `мы пошли␣` first in a field;
  `ns ghbdtn␣` → `ты привет␣` with the three layouts.
- `hello vs ghbdtn␣` keeps `vs`. So does `hello. vs gjikb␣` in the prototype, right after English text (the
  cause is not checked; probably the English label in the context history).
- An English message that starts with `vs` or `vb` changes at once (3). The corpora have none, but they hold little chat and technical text;
  the cost is one undo.
- `ye` (`ну`) still stays: its Evidence is below the `pair` threshold.
- New en pack bytes and SHA-256; one more verifier question, answered from the text already read.

## Alternatives
- **`vs` and `vb` only with the word after them** (2 without 3). Safer, as the long word confirms the language; `vs␣` alone stays.
- **Drop `vb` and `db` from the pack too.** Wins back 785 more in the middle of a sentence than the context rule does (`ми` 453, `ви` 332), but `db` before a
  Ukrainian word typed in the wrong layout becomes `ви` in technical text the corpora lack.
- **After an end or Enter only.** Needs no new verifier question, but leaves out the first word after a click into a field.
