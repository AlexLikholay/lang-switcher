# ADR-0076: A Space typed one key early or late

Status: Proposed · 2026-12-26 (ticket 131; no code before the user accepts it) · Would amend ADR-0035, ADR-0072; ARCHITECTURE §5.7, §11.1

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

## Proposed decision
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

## Consequences
- Synthetic recall in the wrong layout 67 to 81 %, wrong fixes at most 0.45 per 1,000 (0.88 on the calibration split).
- Clean words changed by any typo correction would go from 20 to 25 in 780,000; 3 of the 5 new ones are real slips, for the corpus typo list.
- A correction may replace a word the user has already left behind, as ADR-0072 does. It is one undo away.
- **Not measured yet:** the engine itself. The numbers come from scoring outside it, so `eval run` has to confirm them; if a limit breaks, the set goes up or the fix stays a hint.

## Alternatives
- **Do nothing:** the gain is small, about 1 correction in 4,400 words of a fast typist.
- **A hint for a missed Space:** at act 20 it would show for 0.15 / 0.30 / 0.22 of 1,000 clean words and catch 114 of 260 real Russian cases (`вобщем`, `тоесть`), 10 of 452 Ukrainian and 6 of 27 English ones. It
  shares the limit of 1 hint per 1,000 with the hints of today, which was not measured. A ticket of its own, if wanted. `вобщемто` needs two changes and stays out of reach either way.
- **Join an added Space as well:** it also turns some moved Spaces into one word (`п оэтому`, meant `по этому`) and breaks the limit on wrong fixes after a conversion.
