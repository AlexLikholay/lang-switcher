# ADR-0078: A common word over its rare twin

Status: Accepted · 2026-12-30 (ticket 137; decision of the user, variant A of the measurement below) · Amends ADR-0006, ADR-0056, ADR-0063, ADR-0070; ARCHITECTURE §5.4 steps 2, 4, 9, §7.1, §7.3

## Context
`мі␣` typed on the Ukrainian layout stays, though `мы` was meant: `мі` is a word of the uk pack, and the veto keeps it. So do `біло` (`было`), `біли` (`были`) and, on the Russian layout, `мены` (`мені`).

**How much is left on screen.** The corpora's documents typed whole on the other Cyrillic layout, the engine's own switches honoured as in use (both splits):

| | Words that differ | Left as typed | Of these |
|---|---|---|---|
| ru on uk | 70,404 | 7,017 | `ті` 1,326, `мі` 639, `біло` 364, `біла` 338, `біли` 213 |
| uk on ru | 154,674 | 5,475 | `мены` 1,234, `меры` 950, `ы` 368, `э` 329, `повинны` 59 |

A few words make most of it, so a list reaches them, and no rule from frequency is needed.

**Where they stand matters more than which they are.** Before `біло` there are mostly words both languages share (`там`, `как`), which convert nothing and label nothing. A preferred twin (ADR-0063) gives way at a sentence start only,
so listing the words there leaves most of them.

## Measurement before acceptance
Prototypes on both splits, set `pair`, the committed thresholds and packs. "Left" is the table above. "Clean" is words changed in clean ru and uk text (about 500,000 words each); quoted words are ADR-0070's quotations after 2, 6 and 12 words.

| Variant | Left, ru on uk | Left, uk on ru | Clean ru / uk | Quoted words changed |
|---|---|---|---|---|
| As it is | 7,017 | 5,475 | 3 / 12 | 13 |
| B: the lists at a sentence start only | 6,374 | 4,800 | 3 / 12 | 13 |
| A without `мені` | 5,664 | 5,321 | 3 / 12 | 13 |
| **A: the decision below** | **5,664** | **4,042** | **4 / 12** | **13** |
| C: A, and `мы` anywhere too | 5,480 | 4,042 | 4 / 12 | 13 |

- Wrong conversions are the same in every row (ru on uk 2, uk on ru 1). The one more change in clean text is `Договором мены (обмена)` → `мені`.
- With the layout switches refused, as `eval run` types: ru on uk 52,230 → 54,084 words right, uk on ru 134,547 → 136,357. Slips of ADR-0070: 403 more right.
- The authored sets, the regression set and the golden suite on the real packs do not change; the chat phrases uk on ru corrected whole go from 45 to 49 of 57.
- **As implemented:** the same numbers on both splits, and `eval gate` passes with both sets. `мі` right after the user's switch in a Russian message, which the prototype left, gives way too: in a message of their language 11.3 % ru on uk stay
  (81 words) instead of the 15.2 % below.

**The 5,000 most frequent words,** as in ticket 137; share of all uses of the words that differ that stay as a real word:

| | ru on uk, before → A | uk on ru, before → A |
|---|---|---|
| First in a field | 27.8 % → 17.5 % (146 → 137 words) | 4.7 % → 3.2 % (104 → 97) |
| After one shared word (`там`) | 27.9 % → 21.8 % | 4.7 % → 3.2 % |
| In a message of their language | 15.2 % → 15.2 % (83 → 82) | 1.6 % → 1.6 % |

**Correct text that changes with A,** from phrases written to break it, each first in a field:

| Typed, and correct | Becomes |
|---|---|
| `біло на дворі` | `было на дворы` (the layout went to Russian with the first word) |
| `мі бемоль`, `мужчині подарунок`, `Бістро поруч` | `мы бемоль`, `мужчины подарунок`, `Быстро поруч` |
| `рык льва`, `мотор стыл`, `ворота створены`, `повинны все` | `рік льва`, `мотор стіл`, `ворота створені`, `повинні все` |

These stay: `надворі біло`, `у бістро на розі`, `нота мі`, `соната мі мінор`, `на добрій ноті`, `Милій мамі`, `біла кішка`, `годі`, `ті люди пішли`, `договор мены`, `они повинны в этом`.

## Decision
1. **Dominant twins,** a new list of the packs (`dominantTwins`), each with the layouts it holds from:
   - ru from uk: `было`, `были`, `сын`, `забыл`, `забыли`, `взрыв`, `мужчины`;
   - uk from ru: `мені`, `рік`, `повинні`, `провів`, `стіл`, `створені`, `листопаді`.

   The word the same keys type in the current layout gives way to it anywhere in a message, not only at a sentence start, by `normal.verified`'s `T_margin`, where **no label of the context history is of the current language**. One
   word of Ukrainian alone before it keeps `біло`. The other conditions are ADR-0063's; the short words before it join as for any conversion.
2. **`быстро` becomes a preferred twin** from uk (a sentence start only): `у бістро` is everyday Ukrainian. A preferred twin, too, now needs a history without a label of the current language.
3. **`мы` is a sentence-start word from uk** as from en (ADR-0056).
4. **Two letters give way in a message of the other language** as longer words do (ADR-0070), by the same act: `мі` after a Russian message becomes `мы`.
5. **A twin of two letters joins the pair:** where the word after it converts to the other Cyrillic language, a short word of the current language alone goes with it (`ті забіл␣` → `ты забыл␣`, `там мі біли␣` → `там мы были␣`), by `T_margin`,
   the language of that conversion counted as a label, and with no label of the current language in the history. So `ты` is told by the message, never by frequency.

No weight, threshold or limit of a gate changes. `eval calibrate-short` now finds 19.5 for `short.verified`'s act instead of 17.5, with the same counts in every row: a tie, which goes to the higher act. The committed 17.5 stays,
as blocked words (ADR-0066) take it too.

## Left out on review
- **`была` (`біла`), `годы` (`годі`), `выйти` (`війти`), `повысить` (`повісить`), `сына` (`сіна`):** the typed form is an everyday Ukrainian word. `забыла`: `Забіла` is a surname, twice in the corpora.
- **Plurals such as `факты`, `депутаты`, `студенты`:** `факті` is a locative and follows a preposition (`у факті`), so anywhere is wrong; at a sentence start 20 such words win back 19 words on the gate split.
- **`усі` (`усы`), `друзі` (`друзы`), `хлопці` (`хлопцы`), `пані` (`паны`), `вітер` (`вытер`), `мері` (`меры`):** the typed form is an everyday Russian word or a people.
- **`ы`, `э` alone:** a token of one key is never decided (ADR-0049).

## Consequences
- What stays most often after A: `ті` with no converted word after it, `біла`, `меры`. They are pairs of two real words.
- The changed phrases above: the way out is an undo, which records an exception, or the user dictionary.
- New bytes and SHA-256 of all three packs.

## Alternatives
- **B, a sentence start only:** none of `там біло`, and half of the gain; the corpora show one changed word less.
- **C, `мы` anywhere:** 184 more words right, but `нота мі` → `нота мы` and `в мі мажорі` → `в мы мажоры`.
- **Without `мені`:** no change in clean text, and nine tenths of the Ukrainian gain are lost.
- **A rule from frequency:** no threshold separates them (ADR-0063).
