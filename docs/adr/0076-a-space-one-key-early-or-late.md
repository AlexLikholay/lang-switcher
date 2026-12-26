# ADR-0076: A Space typed one key early or late

Status: Accepted · 2026-12-26 (ticket 131; accepted by the user before the code) · Amends ADR-0035, ADR-0072; ARCHITECTURE §5.7, §11.1

## Context
Typo correction looks at one word at a time, so a Space in the wrong place is out of its reach: `приве ткак` stays, or becomes `привет ткак`. Ticket 131 measured each kind of
wrong Space alone. Every token and every pair of neighbours was scored outside the engine by a throwaway command, with the real packs: the clean corpora and authored sets, synthetic slips made from them, and
the corrections of the real-typo sources that differ in Spaces alone. Values were chosen on the calibration split; the numbers below are the gate split's, en / ru / uk.

| Kind | Example | Right, % (own layout) | Clean words changed | Wrong fixes per 1,000 | Verdict |
|---|---|---|---|---|---|
| **One key early** | `приве ткак` | 65 / 74 / 76 | **4 / 1 / 0** for both together | 0 / 0 / 0.17 | pays |
| **One key late** | `приветк ак` | 71 / 76 / 76 | (above) | 0.05 / 0.16 / 0.28 | pays |
| Added inside a word | `при вет` | 60 / 58 / 57 | 1 / 0 / 0 | 0 / 0.06 / 0.26, up to 1.12 in the wrong layout | over the limit of 1 |
| Missed | `приветкак` | 8 / 41 / 39 | 1 / 15 / 9 | 0 / 0 / 0.05 | changes too many clean words |
| Doubled | `привет  как` | not measured | – | – | the text does not tell it from a wish |

- **Why a moved Space is so safe:** two neighbours of which one or both are no words, and which both become words when one letter crosses the Space, hardly ever occur by chance. A missed Space has only one
  unknown word as its sign, and compounds, names and new words look the same (`voiceover`, `киношколы`, `внутриигрового`).
- **Of the 4 English changes 3 are slips the corpus holds** (`lik eneedle`, `defunctc ompany`, `iw ould`). The other two are wrong: `Sussexs have` → `Sussex shave`, `кривошеев от` → `кривошее вот`.
- **How often people make them:** in the final texts of KeyRecs (ticket 129; 88,294 English words, copied) stand 447 one-letter typos in words of 5 letters or more, 224 missed Spaces between words, 179 doubled
  ones (93 of them after a sentence's end, a habit rather than a slip), 69 moved by one key and 16 added. Of the 59 moved ones between plain words, 20 would be corrected: most of the others are between two words
  under 5 letters. That is about one more correction in 4,400 words.
- **Edited text does not show them:** the real-typo sources have 46 moved Spaces, nearly all around punctuation or between two real words. So for Russian and Ukrainian the benefit rests on synthetic slips.

## Decision
1. **The fix.** A token and the one before it, one Space apart, are corrected together where moving one letter across the Space makes both words of one language's lexicon.
2. **Hard rules.** At least one of the two as typed is no word of any enabled language; the longer of the new words has 5 letters or more; no punctuation at the Space; an exact conversion of the
   token comes first; no fix for a Title-case first word that is not at a known sentence start. The rules of ADR-0035 on password fields, the token filter, engine states and typo exceptions hold. Only where the text can be read, as in ADR-0072.
3. **In the layout typed in and after a conversion alike** (`ghbdt nrfr` → `привет как`).
4. **The score** weighs the two texts whole, in bits: a word by its frequency class, an unknown one by the character model less a fixed price, plus the context prior. Evidence is the fix over the text as typed, Margin
   the fix over every other one: another place for the Space, one word, a typo of the token.
5. **A set of its own,** `space.auto`: act 20, margin 5. In `auto` the fix is made; in `hint` the hint covers both words.
6. **A limit of its own:** at most 1 clean word in 100,000 changed, as for a combined correction, and 1 wrong fix per 1,000. It cannot share the limit of `typo.auto`: Russian already stands at 8 of 8 there.
7. **A word the engine has just corrected alone** (`приве` → `привет`, then `ткак`) is replaced from what is on the screen. Today that half fix happens to 3 to 24 % of such pairs in the layout typed in.
8. One plan, one undo, one journal entry of kind typo.

## Found while building it
The engine itself (`eval run`, set `pair`, gate split), en / ru / uk:

| | Before | After | Limit |
|---|---|---|---|
| Clean words: Spaces moved wrongly | – | 0 / 0 / 0 (3 slips of the English corpus put right) | 1 per 100,000 |
| Space one key early, right, % (own layout) | 0 to 1 | 63.7 / 78.4 / 78.8 | |
| One key late | 0 to 1 | 61.9 / 74.2 / 74.4 | |
| The same after a conversion, lowest and highest | | 50.5 and 81.0 | |
| Wrong fixes of those slips, every direction | | 0 | 1 per 1,000 |
| Wrong fixes of one-letter typos per 1,000 | 0.11 / 0.59 / 0.44 | 0.18 / 0.64 / 0.44 | 1 |
| Combined, the highest (ru→uk) | 0.92 | 0.92 | 1 |

These rules were added on the way, each only stopping fixes. The first two showed on the gate split, the third on the calibration split; each was then tried on the calibration split:
- **The Evidence is also over the same letters with the Space where it is, in the fix's own layout.** Compared with the text on the screen alone, any reading in another layout looked good: `last sa` (typed `дфые ыф`) became `lasts a`.
  Wrong fixes ru→en 1.8 → 0 per 1,000, for 3 to 6 points of recall there.
- **A typo in the first word is a rival too:** `раздалм им` is `раздали им` as well as `раздал мим`. Without it combined ru→uk broke the limit (1.35).
- **A message strongly of the other Cyrillic language keeps both words,** as decision 8 of ADR-0074 has it.

A fourth rule came from the authored sets, where `кривошеев от` became `кривошее вот`: both new words must have been seen in the frequency corpus (class 1 or more). It costs up to 2 points of recall; raising `space.auto` to 24 would have cost 2 to 6.

Two more keep the usual text cheap: beside a word of the layout typed in only layouts of its script are looked at, and one key before such a word is left alone (2 to 4 points of recall ru→en; decision p50 +9 % against +16 %).

ru→uk stands near its limit, as before (13 wrong of 14,124). Every metric of layout conversion is the same as before.

## Consequences
- The three English slips joined the corpus typo list, whose entries may now be two words.
- `thresholds.json` becomes format 8 (`space.auto`), chosen by hand: no calibration searches it.
- An undo after a half fix (decision 7) brings back what was on the screen, `привет ткак`.
- A correction may replace a word the user has already left behind, as ADR-0072 does. It is one undo away.
- `eval run --space-slips` types such slips; CI runs it for the set `pair`, and the quality gate holds both limits.
- **Not checked:** real slips in Russian and Ukrainian, of which no corpus was found.

## Alternatives
- **Do nothing:** the gain is small, about 1 correction in 4,400 words of a fast typist.
- **A hint for a missed Space:** at act 20 it would show for 0.15 / 0.30 / 0.22 of 1,000 clean words and catch 114 of 260 real Russian cases (`вобщем`, `тоесть`), 10 of 452 Ukrainian and 6 of 27 English ones. It
  shares the limit of 1 hint per 1,000 with the hints of today, which was not measured. A ticket of its own, if wanted. `вобщемто` needs two changes and stays out of reach either way.
- **Join an added Space as well:** it also turns some moved Spaces into one word (`п оэтому`, meant `по этому`) and breaks the limit on wrong fixes after a conversion.
