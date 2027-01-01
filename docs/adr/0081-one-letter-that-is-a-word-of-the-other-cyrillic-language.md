# ADR-0081: One letter that is a word of the other Cyrillic language: `ы` → `і`, `э` → `є`

Status: Accepted · 2027-01-01 (ticket 140; decision of the user, variant R of the measurement below) · Amends ADR-0006, ADR-0021, ADR-0049; ARCHITECTURE §4.2, §5.4 step 2, §7.1, §7.3

## Context
`ы␣` typed on the Russian layout stays, though `і` was meant, and `э␣` stays for `є`. Neither is a word of the ru pack (ADR-0047). A token of one key is never decided: the gate holds a boundary from 2 printable keys on (ADR-0049), and the length rule keeps one letter
(ADR-0006). Since ADR-0080 such a letter is corrected by a word after it that tells the language or converts (`ы дуже␣` → `і дуже␣`).

## Measurement before acceptance
Prototypes, set `pair`, the committed thresholds, the packs of ticket 137, both splits, the engine's switches honoured.
- *Left:* Ukrainian documents typed whole on the Russian layout (`eval run --same-script`): words that stay, of 154,674 that differ; `і` of 6,776, `є` of 1,508.
- *Clean:* words changed in the Russian documents (542,744 words).
- *Phrases:* 21 Russian phrases written to break the rule, with the letter named or `э` as an interjection, each first in a field.

| Variant | Left | `і` left | `є` left | Clean | Phrases changed |
|---|---|---|---|---|---|
| **N:** as it is, the letter goes with the word after it (ADR-0080) | 2,879 | 84 | 97 | 6 | 0 |
| **U:** at once, in a message with a label of Ukrainian and none of Russian | 2,815 | 52 | 79 | 6 | 0 |
| **R: at once, where no label is of Russian (the decision below)** | **2,669** | **1** | **23** | **6** | **14** |
| Always | 2,663 | 0 | 21 | 6 | 19 |

- **ADR-0080 had won most of it:** 686 of these letters were left when the ticket was written, 181 are now. They stand between words both languages have (`У вас э словник?`, `Том ы Меры`).
- **The scores tell nothing:** the Evidence of `і` over `ы` is 37, 31 after Russian words, and of `є` over `э` 34 and 28. Every act in use lets both pass, in Russian text too. Only the message tells.
- **The corpora tell nothing about the cost:** the Russian documents have no `ы` or `э` standing alone. With one put into each of 27,657 Russian documents, R changes every one that is first, 60 % of those after one word and 8 % of those further on.
- **The delay:** a boundary held without a correction waits 0.3 to 0.5 ms at p50 (RISKS, 015 and 090), and is typed again by injection. Words of one letter are 10.3 % of the Russian corpus, 8.3 % of the Ukrainian and 3.3 % of the English one.

## Decision (variant R)
1. **Two listed short words of one letter** (ADR-0049): uk `і` and `є`, each from ru. A pack's `shortWords` may hold words of one letter or two.
2. **The rule.** A token of exactly one key that types a listed word of one letter converts as a listed short word does, by `short.verified`, in the normal profile and where the text can be read, and takes the words before it along as one. Two things differ:
   - **any label of another language than the word's own** in the context history keeps it, Russian or English, however far it leads, and a boost of the user lexicon does not help;
   - **a capital** is no ALL CAPS here: `Ы␣` becomes `І␣`.
   With punctuation (`э,`, `э...`, `ы)`) the letter stays: that is how the interjection is mostly written.
3. **The gate holds a boundary after one printable key only where that key types a listed word of one letter.** The engine publishes these keys for the current layout with the gate arming (`GateArming.OneKeyWords`), anew once the layout is another one: two keys on the Russian layout, none on the others. Every other word of
   one key passes as before, undecided, with no delay and no injected Space.
4. **Nothing else decides a token of one key:** no typo stage and no moved Space (ADR-0076).

**Found while implementing:** the prototype asked for a label of Russian only, and its measurement had no English text typed on the Russian layout. There `eval run` showed 11 wrong conversions more on the gate split (`s` and `"` in an English message to `і` and `Є`, 3 → 14), within the gate's limit but
against the governing principle. So decision 2 asks for any other language, which is stricter than the variant accepted.

No weight, threshold or limit of a gate changes. `є` → `э` is left out: `є` is a common Ukrainian word.

## Consequences
- **Known cost, accepted by the user:** in Russian text the letter changes, and the layout goes to Ukrainian, until a word that Russian alone has stands before it in the message. That is the start of a message (`э нет` → `є нет`, `ы и э`), but also after words both languages have:
  `буква ы` → `буква і`, `пункт э`, `ну э как бы`. `после ц пишется ы`, `операция ы`, `что такое ы`, `привет э как дела` stay.
- One undo restores the letter and the layout, as for any correction. That keeps the letter from then on only where the user has turned on the rule that records an exception after undos, which is off by default; else the next one changes again.
- Without a Ukrainian layout nothing changes.
- The publication may come after the first letter typed right after a layout switch: its boundary then passes, and ADR-0080 still corrects the letter.
- New bytes and SHA-256 of the uk pack.

## Alternatives
- **N, nothing:** no cost at all, and 210 more words left. It was recommended by the measurement; the user prefers the letter corrected at once.
- **U, a Ukrainian message only:** no cost in the phrases, but the first word of a message never converts, and 64 words are won instead of 210.
- **The gate holding after every single letter:** one constant instead of a publication, and every `в`, `и`, `я`, `a`, `I` has its Space delayed and injected, for nothing.
