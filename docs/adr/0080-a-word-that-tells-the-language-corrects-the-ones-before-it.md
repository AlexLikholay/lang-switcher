# ADR-0080: A word that tells the language corrects the ones before it

Status: Accepted · 2026-12-31 (ticket 139; decision of the user, variant A of the measurement below) · Amends ADR-0006, ADR-0057, ADR-0078, ADR-0079; ARCHITECTURE §5.4 step 9, §5.5, §5.6

## Context
`ті хорошо␣` typed on the Ukrainian layout stays, though `хорошо` is a *telling word* (ADR-0079): Russian alone, typed alike on both layouts. It helps the words after it only. `ті` is too common a Ukrainian word to give way before anything tells the language.

The words before a conversion can go with it already: up to four short words (ADR-0057), two letters that are a word of the current language included (ADR-0078, `ті забіл` → `ты забыл`). Two things are missing: a word typed right converts nothing, so nothing goes with it,
and a longer twin (`біла`) never goes with another word.

## Measurement before acceptance
Prototypes, set `pair`, the committed thresholds and packs, both splits, the engine's switches honoured.
- *Left:* `eval run --same-script`: words that stay as typed, of 70,404 ru on uk and 154,674 uk on ru.
- *Mixed:* made to break the rule: up to 12 words of clean text on its own layout, one or two random telling words of the other language put among the first ones or anywhere. Words changed in 48,000 Ukrainian / 48,000 Russian phrases.
- *Right after:* the same with one telling word put right after the first word that has a twin, the worst place. Phrases changed, of 6,000 Ukrainian / 6,000 Russian ones.
- *Slips:* ADR-0070's, words left, ru on uk / uk on ru.

| Variant | Left ru on uk | Left uk on ru | Mixed uk / ru | Right after uk / ru | Slips left |
|---|---|---|---|---|---|
| As it is | 3,564 | 3,537 | 33 / 17 | 1 / 3 | 501 / 713 |
| Only scope 2: a longer twin goes with a conversion, by the margin | 3,465 | 3,460 | 33 / 17 | | 490 / 686 |
| D: A, but the run ends at a shared word | 2,540 | 3,157 | 40 / 21 | 41 / 7 | 496 / 558 |
| E: A, but only a telling word takes a longer twin | 2,188 | 2,931 | 44 / 22 | | 494 / 476 |
| **A: the decision below** | **2,146** | **2,879** | **44 / 22** | **41 / 7** | **492 / 476** |
| S: A, two letters by the act too | 3,250 | 2,879 | 41 / 22 | 25 / 7 | 499 / 476 |
| M: A, longer twins by the margin too | 1,608 | 2,738 | 398 / 60 | | 385 / 418 |

- **In every row** clean text (6 words changed in Russian, 12 in Ukrainian), ADR-0070's quotations (2 and 6) and the wrong conversions (2 ru on uk, 1 uk on ru) are as today: real text hardly has a telling word of the other language after a twin.
- **What A wins:** ru on uk `ты` 1,120 words, `была` 48, `был` 28, `мы` 15; uk on ru `і` 263, `є` 224 (a letter that is no Russian word, by ADR-0057's rules), `усі` 59. No word is left more often than before.
- **How far back:** the word right before alone wins nearly all of what a run without shared words does (2,285 against 2,283 words left, by the margin). What matters is to get past a shared word: `ті так хорошо`, `ты в школе`.
- **Why the act for a longer twin (M against A):** nearly every changed phrase of M is `Мері` → `Меры`. The act of 10.75 keeps it.
- **Why the margin for two letters (S against A):** `ты` leads `ті` by 4.3 and the prior adds 6, 10.3 in all: under the act none of it is won.

**`eval run`, gate split, A** (switches refused): raw recall uk→ru 83.96 → 86.62 %, ru→uk 88.92 → 92.07 %; the other directions, false positives and wrong conversions are unchanged. Chat phrases corrected whole: uk→ru 17 → 26 of 36, ru→uk 49 → 51 of 57.
With one word between the twin and the telling word, *Right after* changes 6 Ukrainian phrases of 4,732 with A and 1 with D.

**As implemented:** the same `eval run` and the same words left (gate split 1,029 and 1,409, calibration split 1,117 and 1,470), and `eval gate` passes with both sets.
`eval calibrate-short` still finds 20.25 for `short.verified`'s act (ADR-0079); the committed 17.5 stays.

**Phrases,** each first in a field:

| Typed | Today | D | A |
|---|---|---|---|
| `Ті хорошо`, `біла она`, `букві почему`, `Сергей сказал ті хорошо` | stay | `Ты хорошо`, `была она`, `буквы почему`, `Сергей сказал ты хорошо` | the same |
| `ті так хорошо`, `ті в школе`, `ті не хочешь` | stay | stay | `ты так хорошо`, `ты в школе`, `ты не хочешь` |
| `ы дуже`, `э щось`, `усы дуже`, `новы дуже` | stay | `і дуже`, `є щось`, `усі дуже`, `нові дуже` | the same |
| `ті люди`, `біла кішка`, `ті люди пішли вообще`, `біла кава вообще`, `надворі біла вообще`, `Милій мамі вообще`, `ціни нові вообще`, `Мері хорошо`, `ті хлопці вообще` | stay | stay | stay |
| `біла вообще`, `годі вообще`, `Милій хорошо`, `ті вообще люди` | stay | **`была вообще`**, **`годы вообще`**, **`Милый хорошо`**, **`ты вообще люди`** | the same |
| `ті люди хорошо`, `короче ті люди вообще` | stay | stay | **`ты люди хорошо`**, **`короче ты люди вообще`** |

## Decision (variant A)
1. **A telling word takes the words before it along,** as a conversion to its language would (ADR-0057), where the retroactive pair is on and the text can be read. Its own text stays. If no word before it converts, it only records its label (ADR-0079).
2. **A longer twin joins the run too,** before a telling word and before a converted one: a word of the current language alone, longer than a short word, for the text its keys type in the telling or converted word's language, of the same script.
   It needs `normal.verified`'s act and margin, that language counted as one more label. A word of two letters keeps ADR-0078's margin. The conditions of ADR-0066 hold for both: normal profile, not in ALL CAPS, no word of the user lexicon and no boost for the text, no exception.
3. **No label of the current language** may be in the history, as in ADR-0078, except those of the word judged and of the words nearer, already taken: `біла` recorded one for Ukrainian as it was typed. Another word of
   Ukrainian alone before it keeps it, a longer twin too: `Милій мамі вообще` stays.
4. **A word that is right as it is does not end the run:** a word of the language told that both layouts type alike, mostly a shared word (`так`, `в`), but also one that tells nothing itself (`он`, a name). It stays and the word before it is judged. The run is still at most four words, those included.
5. **One correction:** one plan for the run and the word that tells the language, verified as a whole. With a telling word, the text read must show that the run stands alone, else nothing changes and the word only records its label. The layout goes to the language told. The labels of the words taken
   give way to one of that language. One undo restores the text, the layout and the labels; the exceptions are those of the words changed, and the telling word stays as typed after it.

The switch is the pair's (`EngineSettings.RetroactivePairCorrection`, on by default). No weight, threshold or limit of a gate changes.

## Consequences
- **Known cost,** that of ADR-0079, now also for the words before: Ukrainian with a Russian word right after a word with a frequent Russian twin (`біла вообще`), and the layout goes to Russian. One word of Ukrainian alone before it keeps it, and without a Russian layout nothing changes.
- The user sees text change that they have typed past, at most four words back, and the layout switch after a word that was right.
- The telling word is deleted and typed again with the run: Backspaces reach the word before it no other way.
- Left most often after A: ru on uk `ты` about 100, uk on ru `Мері` about 950, which stays by design (ticket 137).
- `біла вібрала␣` stays: `вібрала` itself does not convert after `біла` has labelled the message Ukrainian.

## Alternatives
- **D, the run ends at a shared word:** `ті люди хорошо` stays, for 394 and 278 fewer words right.
- **M, the margin for longer twins:** 538 and 141 more words right, and nine times as many wrong changes in mixed Ukrainian text.
- **S, the act for two letters:** no `ты`, which the ticket is for.
- **Nothing:** 1,418 and 658 more words left as typed.
