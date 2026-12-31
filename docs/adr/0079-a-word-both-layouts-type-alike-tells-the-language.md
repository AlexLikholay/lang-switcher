# ADR-0079: A word both layouts type alike tells the language of a message

Status: Accepted · 2026-12-30 (ticket 138; decision of the user, variant A of the measurement below) · Amends ADR-0026, ADR-0036, ADR-0070; ARCHITECTURE §5.4 steps 4, 8, §6, §11.1

## Context
`она біла␣` on the Ukrainian layout stays, though `она` is a Russian word and no Ukrainian one. The engine sees that: it keeps `она` as a word of another enabled language (ADR-0036), and forgets it.
ADR-0036 recorded no label for two reasons: a word may be of several other languages, and the label would raise that language's prior against every later text of the field. Since ADR-0062 the history ends with the message.

**How often clean text has such a word** (both splits, 3 letters or more): 1,024 of 550,883 words in Russian text, 454 of 489,964 in Ukrainian, about 1 in 500 and 1 in 1,000: terms, surzhyk, forms a lexicon lacks. Proper names of the other
language are apart: 4,303 more in Russian text (a name both languages have, but only one lexicon), 34 in Ukrainian. A Russian text has 250,088 words that only its own lexicon has and both layouts type alike, a Ukrainian one 131,562.

## Measurement before acceptance
Prototypes, set `pair`, the committed thresholds and packs, both splits.
- *Left:* the corpora's documents typed whole on the other Cyrillic layout, the engine's switches honoured; words that stay as typed, of 70,404 ru on uk and 154,674 uk on ru.
- *Clean:* words changed in clean ru / uk text, switches honoured.
- *Quoted:* ADR-0070's quotations after 2, 6 and 12 words; Ukrainian words changed of 108,000 (Russian ones: 2 in every row).
- *Mixed:* new, made to break the rule: up to 12 words of clean text on its own layout, with one or two random words of the other language among the first ones. Words changed in 24,000 Ukrainian phrases / 24,000 Russian ones.
- *Slips:* ADR-0070's, words left, ru on uk / uk on ru.

| Variant | Left ru on uk | Left uk on ru | Clean ru / uk | Quoted | Mixed uk / ru | Slips left |
|---|---|---|---|---|---|---|
| As it is | 5,664 | 4,042 | 5 / 15 | 6 | 6 / 2 | 1,966 / 2,115 |
| L: the label only | 4,382 | 3,641 | 6 / 14 | 6 | 14 / 2 | 1,818 / 2,085 |
| Two: the decision, after two such words | 3,984 | 3,611 | 6 / 14 | 6 | 16 / 2 | 1,770 / 2,082 |
| **A: the decision below** | **3,564** | **3,537** | **6 / 14** | **6** | **17 / 2** | **1,662 / 2,061** |
| C: A by an act of 10 | 3,003 | 3,526 | 6 / 14 | 6 | 27 / 7 | 1,566 / 2,049 |
| D: A after any label, the user's own switch ignored | 3,564 | 3,537 | 6 / 14 | 9 | 17 / 2 | 1,485 / 1,998 |

- Wrong conversions are the same in every row (ru on uk 2, uk on ru 1).
- **An act of 8** (calibration split): 102 changes in the mixed Ukrainian phrases with one Russian word, where an act of 10 has 6 and today 2. The act cannot go much lower.
- **A lower limit of the word's frequency class** (14, calibration split): 82 and 51 fewer words right, and the same changes in mixed text. Not worth it.
- **Names** cost nothing to leave out (4 words of each direction, calibration split), and with them `Пушкин біла береза` becomes `Пушкин была береза`.
- **Two-letter words** as signs (`он`, `ее`): 6 and 8 more words right (calibration split). Not worth it.

**`eval run`, gate split, A** (switches refused): uk→ru raw recall 76.79 → 83.96 %, ru→uk 88.33 → 88.92 %. False positives (en 12, ru 9, uk 13) and wrong conversions (3, 0, 16, 0, 17, 2) unchanged. Typed on ru and uk, English loses 1 and 3 words of 257,000.
Typos after a conversion uk→ru: 3,033 → 3,576 fixed. `--messages`: recall up by 12 to 48 words in each of the six runs between ru and uk, no wrong conversion more. **Calibration split:** 76.84 → 83.88 % and 87.99 → 88.60 %; one more changed word, `скрины` → `скрині`,
in Russian text; wrong conversions unchanged. The authored sets have no change of clean text, the regression set (451) no failure, the golden suite its 20 known differences.
- **As implemented:** the same words left on both splits (1,780 and 1,784 ru on uk, 1,754 and 1,783 uk on ru), the same `eval run`, and `eval gate` passes with both sets.
- `eval calibrate-short` now finds 20.25 for `short.verified`'s act: a tie again, the listed short words right and wrong are the same in every direction at 17.5 (ADR-0078). The committed 17.5 stays: at 20.25 about 1,440 fewer English words, blocked words
  (ADR-0066), come right on the calibration split.

**Phrases:**

| Typed | Today | A | C | D |
|---|---|---|---|---|
| `она біла`, `Она біла дома` | stays | `она была` | the same | the same |
| `почему букві`, `може усы` | stays | `почему буквы`, `може усі` | the same | the same |
| `почему ті`, `хочешь ті пойти`, `как ті` | stays | stays | `почему ты` … | stays |
| `короче ті люди пішли`, `пока ті люди` | stays | stays | **`короче ты люди пішли`** | stays |
| `вообще біла кава`, `вообще Милій мамі` | stays | **`вообще была кава`**, **`вообще Милый мамы`** | the same | the same |
| `сейчас`, the user's switch to Ukrainian, `біла кава` | stays | stays | stays | **`была кава`** |
| `Сергей біла сорочка`, `вообще надворі біла зима`, `конечно ті люди`, `вообще ціни нові`, `біла кішка`, `годі`, `Милій мамі` | stay | stay | stay | stay |

## Decision (variant A)
1. **The label.** A word kept as one of another enabled language (ADR-0036) labels the context history with that language, a label as any other, where it is a word of exactly one such language, of the current layout's script and with an installed layout, has 3 letters or more, is not
   in ALL CAPS and is no *name* (its lexicon has it in lower case, or the user lexicon has it).
2. **What it is for:** the context prior of every later decision of the message, the twins of ADR-0070 and ADR-0078 included. It counts against conversions from US as any label.
3. **A twin word gives way after one such word.** Besides ADR-0070's strong history, it is enough that every label of the history is of the twin's language and one of them is from a word of decision 1, typed since the user's own last switch.
   The act stays `normal.verified`'s, the context prior included, and so do ADR-0070's other conditions.
4. **EvalHarness** gains the measurement *Left* as a mode of `eval run`, reported, not gated.

No weight, threshold or limit of a gate changes.

## Consequences
- **Known cost:** Ukrainian with a Russian word in it (surzhyk) right before a word with a frequent Russian twin: `вообще біла кава` → `вообще была кава`, and the layout goes to Russian. One undo restores it. One word of Ukrainian alone before it keeps it.
  The user judged the cost small: people who write surzhyk hardly install a Russian layout, and without one there is no `была` to convert to; who has both layouts usually knows both languages well and does not mix them.
- `ты` stays without a converted word after it: 4.3 of lead and 6 of the prior are 10.3, under the act of 10.75. It is what is left most.
- 139 can build on the label.

## Alternatives
- **C, an act of 10:** reaches `ты` (561 more words right), at a threshold of its own just under `ты`'s lead, and changes `ті` in Ukrainian after a Russian word (`короче ті люди`), which is an everyday phrase.
- **L, the label only:** no new rule for twins, and `она біла` itself stays.
- **D, any label:** simpler, no notion of the user's switch, but a word right after the user's own switch to Ukrainian changes. ADR-0070's accepted `сейчас почему`, a switch, `букві` would change too.
- **Two words** instead of one: 420 fewer words right for one changed word fewer.
