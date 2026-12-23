# ADR-0057: The retroactive pair takes up to four short words

Status: Accepted · 2026-12-23 (ticket 113; decisions of the user, on the measurement below) · Amends ADR-0006, ADR-0055, ADR-0056; ARCHITECTURE §5.1, §5.4 step 9, §5.6

## Context
With the retroactive pair on, `z d vfufpbyt␣` gives `z в магазине␣` and `z yt pyf.␣` gives `z не знаю␣` (ticket 113, reproduced on the
real packs of `docs/packs/README.md`). ADR-0006 lets a corrected word take "the immediately preceding short word" with it, and the
token buffer keeps one previous token, so the words before that one are out of reach.

**How long such runs are.** Runs of words of 1–2 letters right before a longer word, all corpora, both splits:

| Short words in the run | 1 | 2 | 3 | 4 | 5 or more |
|---|---|---|---|---|---|
| ru | 86,813 | 6,944 | 648 | 107 | 38 |
| uk | 77,741 | 8,696 | 942 | 127 | 26 |
| en | 81,212 | 9,291 | 872 | 96 | 16 |

Most frequent, of two: ru `я не`, `и в`, `и не`, `а в`; uk `я не`, `що ти`, `ти не`, `те, що`; en `to be`, `is a`, `in a`. Of three: ru
`в то же`, `я бы не`; uk `що я не`, `на те, що`, `я ще не`; en `to go to`, `to be a`.

## Decision
1. **A corrected word takes up to four short words before it,** the nearest first (a *short-word run*).
2. **Each meets every condition of the pair by itself:** ADR-0006 (a) to (e), ADR-0036, ADR-0045, the token filter, exceptions, and the
   `pair` threshold set. One Space, and nothing else, is between each two words; another boundary, a Backspace across a Space or a buffer
   reset trigger ends the run there.
3. **All go in the corrected word's direction.** Where that word names no language (ADR-0055), the nearest short word that tells one tells it,
   and the words before it follow.
4. **The run stops at the first word that does not convert.** The words nearer to the corrected one still do: `I z yt pyf.␣` gives
   `I я не знаю␣`.
5. **A sentence start (ADR-0056) counts for every word of the run.** Where only reading the text tells it, the word is the first of its
   field, so the run's first; what holds otherwise is the conversion with the words nearer, without that one.
6. **It is one correction:** one plan, verified as a whole, one context-history label, one journal entry. Its undo restores every word and
   the layout; the third Backspace (ADR-0051) deletes them all. Where the rule of undos is on (ADR-0043), the undo counts the exceptions of
   every short word taken.
7. **The history still goes before the short word (ADR-0055 stands).** After a Russian word `s vfvf␣` stays `s мама␣`.

The setting stays one switch, off by default. The `pair` thresholds do not change.

## Measurement before acceptance
Prototypes on the gate split, set `pair`, the committed thresholds. Short words changed, right / wrong:

| Variant | en→ru | en→uk | uk→en | ru→en | Wrong conversions en→ru / en→uk | Raw recall en→ru / en→uk, % |
|---|---|---|---|---|---|---|
| One word (today) | 39,880 / 1 | 39,503 / 0 | 38,113 / 0 | 41,163 / 1 | 15 / 16 | 89.86 / 91.89 |
| Up to two | 42,396 / 1 | 43,243 / 0 | 38,822 / 0 | 41,280 / 1 | 15 / 16 | 90.99 / 93.73 |
| Up to three | 42,637 / 1 | 43,640 / 0 | 38,862 / 0 | 41,280 / 1 | 15 / 16 | 91.10 / 93.94 |
| **Up to four** | **42,654 / 1** | **43,688 / 0** | **38,862 / 0** | **41,280 / 1** | **15 / 16** | **91.11 / 93.96** |
| No limit (20) | 42,656 / 1 | 43,695 / 0 | 38,862 / 0 | 41,280 / 1 | 15 / 16 | 91.11 / 93.96 |
| Three, all or none | 42,025 / 0 | 42,861 / 0 | 37,903 / 0 | 40,740 / 1 | 14 / 16 | 90.79 / 93.57 |
| Three, going on past a word that stays | 43,137 / 1 | 44,572 / 0 | 39,018 / 0 | 41,359 / 1 | 15 / 16 | 91.32 / 94.37 |
| Three, the short word before the history (against 7) | 42,683 / 7 | 43,646 / 0 | 38,862 / 0 | 41,280 / 1 | 22 / 16 | 91.16 / 93.94 |

ru→uk gains 2 (2,911 → 2,913) and uk→ru none. Short words changed in clean text are the same with one word and with any limit: en 1, ru 0,
uk 0. The last three rows vary the other rules at three words. On the authored sets three words, and four alike, add 50 right ones over both splits, no wrong one and no false positive.

## Consequences
- The seven phrases of ticket 113 convert as meant. `знаю` is a word of both languages, so at session start `z yt pyf.␣` gives
  `я не знаю␣` with US kept (ADR-0055).
- The buffer keeps the keys of three tokens more, in memory only, under the same reset triggers.
- A wrong conversion of the long word now takes more words with it. It is still one undo.
- Plans hold more Spaces inside their text, which an application's own autocorrection may react to: ticket 098 checks it.
- As a pair today, a run whose first word joins other text (typed right after a click behind a word) converts nothing at all: the text read
  does not match the plan (ADR-0045). A longer run meets this more often; the text stays as typed.
- The corpora are text of one language per document. Mixed text typed in one layout (English short words among Russian ones) is hardly in them,
  so the measurement shows the gain better than the risk.

## Alternatives
- **Two words, or three** (three was proposed). Two lose 743 right short words of the gate split against four, three lose 65; neither saves a
  wrong one. Three would reach less far back into text the user may have left as it is.
- **No limit.** 9 more on the gate split.
- **All or none** (at three words). Loses 2,963 right short words for one wrong fewer, and gives less than today where an English word stands before the run.
- **Going on past a word that stays** (at three words). 1,876 more right ones, but it changes words the corrected one does not touch: a word that stays may be
  English, and then the words before it are probably English too. The corpora cannot show that error.
- **The short word before the history (against 7).** `s vfvf␣` after Russian would give `і мама␣`. On the gate split it wins 52 short words and
  makes 7 mistakes more, 6 of them short words (`э.` → `є.`), and the word names a language against what the user has
  just been writing.
