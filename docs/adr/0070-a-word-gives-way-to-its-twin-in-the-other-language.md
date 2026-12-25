# ADR-0070: A word gives way to its twin in a message of the other language

Status: Accepted · 2026-12-25 (ticket 127; decision of the user, variant A of the measurement below) · Amends ADR-0005, ADR-0026, ADR-0038, ADR-0066; ARCHITECTURE §5.4 step 4

## Context
Wish of the user: in a message that is clearly Russian, `букві␣` typed on the Ukrainian layout becomes `буквы␣`, and the same from Russian to Ukrainian. `букві` is a word of the uk lexicon, so the
veto keeps it whatever the message says, and ADR-0066 covers texts of another script only.

Ticket 120 found the danger: a rule that did not ask for the language of the message changed correct Ukrainian (`Милій мамі`, `Красивій`, `біло`).

**What the corpora do not show.** Clean text of one language never has a strong history of the other, so the false positives of the gate cannot see this rule. Two sets were made for it, from the corpora:
- *Quotation:* 6 or 12 words of one language, the user's own layout switch, then 6 words of the other language on its own layout. Every change of those 6 is a false positive.
- *Slip:* the same switch, but the first language goes on: the user landed on the wrong Cyrillic layout.

The engine's own switches are honoured in both, as in use.

## Measurement before acceptance
Prototypes, set `pair`, the committed thresholds and packs, typo correction in its default mode (hints). A word gives way where the history is strongly the other language (ADR-0038: at least 4 labels, three quarters
of them) and the twin's Evidence, the context included, reaches the act given.

**Gate split.** Quotations and slips: 3,000 each per direction, after 12 words.

| Variant | uk→ru corrected of 33,565 | ru→uk corrected of 77,244 | Quoted uk words changed, of 18,000 | Quoted ru words changed, of 18,000 | Slips ru on uk, corrected of 2,348 | Slips uk on ru, corrected of 4,475 |
|---|---|---|---|---|---|---|
| As it is | 23,973 | 66,808 | 4 | 0 | 1,821 | 4,080 |
| Act 5.5 | 25,867 | 68,090 | **150** | 4 | 2,057 | 4,219 |
| Act 8 | 25,443 | 67,743 | **83** | 0 | 2,022 | 4,207 |
| Act 10.75 (`normal.verified`) | 24,972 | 67,398 | 8 | 0 | 1,992 | 4,199 |
| Act 14.25 | 24,601 | 67,103 | 5 | 0 | 1,940 | 4,188 |
| Act 17.5 | 24,243 | 66,977 | 4 | 0 | 1,867 | 4,183 |
| **A: act 10.75, and the newest label is the other language's** | **24,850** | **67,391** | **8** | **0** | **1,989** | **4,196** |
| B: A, and the user's own switch in this message keeps the word | as A | as A | 4 | 0 | 1,821 | 4,080 |

- Wrong conversions (uk→ru 0, ru→uk 2) and changes of clean text (ru 1, uk 8) are as today in every row but act 5.5 (uk 9).
- **Calibration split, A:** uk→ru 26,357 → 27,380, ru→uk 66,547 → 67,156; wrong conversions 1 and 0, changes of clean text 2 and 5, as today; quoted words changed uk 1 → 1, ru 1 → 4; slips 1,802 → 1,957 and 4,015 → 4,170.
- **Both splits, A:** 594 more slipped words right, 7 more quoted words changed, of 72,000.
- The authored sets, the regression set and the golden suite on the real packs do not change with A.

**Phrases written to break it,** after eight Russian words and the user's switch to Ukrainian:

| Typed | Today | Act 10.75 | A | B |
|---|---|---|---|---|
| `букві` | stays | `буквы` | `буквы` | stays |
| `у цій букві` | stays | `у цій буквы` | stays | stays |
| `Милій мамі`, `біло`, `красивій`, `цифрі` | stay | change | change | stay |
| `біла кішка сиділа на вікні` | stays | `была кышка сиділа …` | the same | stays |
| 27 other common words (`ціни`, `нові`, `рік`, `кіт`, `країни` …) | stay | stay | stay | stay |

At act 14.25 `букві` itself stays, so a higher act does not meet the wish.

## Decision
1. A word longer than a short word that the veto keeps as a word of the current language alone gives way to the text the same keys type in another language of its script, where the context history is strongly that language, its newest
   label is that language's, and the text has `normal.verified`'s `T_act` of Evidence over the word, the context prior included.
2. The conditions of ADR-0066 hold: normal profile, readable text, not in ALL CAPS, no word of the user lexicon, no boost for the text, exceptions, one undo. The short words before it join as for any conversion.
3. A preferred twin's word (`добрій`, ADR-0063) that is only the first word after the user's switch, and no sentence start, gives way by 1 too.
4. A shared word stays (ADR-0038). Where the word stays, its reason and label are as before.

No weight, threshold or limit of a gate changes.

## Consequences
- **Known cost:** a Ukrainian quotation in a Russian message whose first words have a frequent Russian twin changes (`Милій мамі` → `Милый мамы`), and the layout goes back to Russian with it. One undo restores the word. After a word that
  is Ukrainian alone the quotation is safe.
- First in a message, and in Ukrainian text, nothing changes: `букві`, `Милій мамі` stay.

## Alternatives
- **B: the user's own switch in this message keeps the word.** Every quotation is safe, and every slip stays as today. What is left are applications that refuse the engine's switch: elsewhere the first corrected words of a message have
  moved the layout already, long before 4 labels.
- **Nothing:** the wish is not met; the numbers above are the reason on record.
- **All labels of the other language** instead of the newest: 536 and 93 fewer words right (gate split) for the same quotations.
