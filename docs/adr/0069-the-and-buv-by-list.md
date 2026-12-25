# ADR-0069: `The` first in a message, and `був` wherever English does not come before it

Status: Accepted · 2026-12-25 (ticket 125; decision of the user on the measurement below) · Amends ADR-0056, ADR-0063, ADR-0066, ADR-0067; ARCHITECTURE §5.4 steps 2, 4, 5, §7.1, §7.3

## Context
Two wishes of the user from the manual round of 118, 119 and 123: first in a message `Еру␣` and `еру␣` stay as typed, and so does `,ed␣`.

- **`the`** leads the Ukrainian word `еру` by 17.3, and ADR-0066 asks for 17.5. After an English word it converts.
- **`був`** leads `ed` by 7.9, and ADR-0067 asks for 10.75. After a Ukrainian word it converts.

**Found while measuring: `був` is hardly ever the first word.** In 36,561 Ukrainian documents it is first in none and first after a sentence end in 9. It is the second word in 273, and in 123 of those the first
has one or two letters (`я був`, `це був`, `ти був`). So short a word stays until the next one converts and labels nothing, so the message has no Ukrainian yet: today `Z ,ed dljvf␣` gives `Z ,ed вдома␣`.

## Measurement before acceptance
Prototypes, set `pair`, the committed thresholds and packs, the clean and broken modes of both splits. Words corrected beyond today's:

| Variant | ru→en gate / calibration | uk→en gate / calibration | en→uk gate / calibration |
|---|---|---|---|
| `the`: act 17.25 for every blocked word at a sentence start | 552 / 610 | 552 / 609 | 0 / 0 |
| `the` from a list, by the margin | 550 / 610 | 550 / 609 | – |
| **`the` from a list, no label of a language that has `еру` (1)** | **550 / 610** | **550 / 609** | – |
| `був` from a list, at a sentence start only | – | – | 2 / 5 |
| **`був` from a list, anywhere (2)** | – | – | **211 / 259** |

- **Nothing gets worse in any row, on either split:** false positives en, ru, uk 5, 5, 9 (gate) and 17, 4, 8 (calibration); wrong conversions ru→en, uk→en, en→ru, uk→ru, en→uk, ru→uk 3, 0, 16, 0, 17, 2 and
  2, 3, 17, 1, 15, 0. All as today.
- **The regression set** (335 cases) changes in `blocked-words/stays-eru-first` and `leading-letter-key/stays-buv-first` only, the two that hold today's rule.
- **The corpora cannot tell the rows of `the` apart; typed phrases do.** By the margin alone `Це кінець. Еру технологій␣` becomes `Це кінець. The технологій␣`. With (1) it stays.
- `,ed` and `<ed` stand nowhere in the English corpora nor in the authored sets.
- Typo correction was left out of the prototypes; the full gate, with both gated sets, runs with the implementation.

## Decision
1. **`the` gives way at a sentence start.** `еру` typed on the Russian or the Ukrainian layout becomes `the` where the word is at a sentence start (ADR-0056, ADR-0064), no label of the context history is of a language
   that has the as-typed word, and it leads by `normal.verified`'s margin. en lists `the` in `sentenceStartWords`, which takes words of 3 letters or more for this. Everywhere else ADR-0066 holds as it is.
2. **`був` wins over the text after its comma key by the margin,** anywhere in a message, the context counted: Evidence of 5.5 instead of 10.75. So it converts with no word before it that tells the language
   (7.9), after Ukrainian and after Russian, and stays after English (1.9). uk lists `був` from en in `preferredTwins`, whose words then win over the text after a leading letter key too.
3. **`<ed` → `Був` alike,** though ADR-0067 asks 17.5 of a short text after `<`: `ed` is no HTML tag, and a message starts with a capital.
4. **The other conditions of ADR-0066 and ADR-0067 hold:** normal profile, readable text, not ALL CAPS, no word of a user lexicon, exceptions, unseen twins, one undo.

No weight, threshold or limit of a gate changes, and no other word is listed.

## Consequences
- `Еру ьууештп␣` → `The meeting␣`; `,ed␣` → `був␣`; `Z ,ed dljvf␣` → `Я був вдома␣`; `wt ,ed␣` → `це був␣`.
- **Stay:** `в еру технологій`, `привіт. Еру`, `word ,ed`, `table <ed`, `,the`, `<tr`, `<br`.
- **Known cost of 1:** `Еру технологій␣` first in a Ukrainian or Russian message becomes `The технологій␣`. So does `Я в. Еру`: words of one or two letters label nothing. The corpora have `еру` 4 times, never first. The way out is one undo.
- **Known cost of 2:** a stray comma before `ed` after a word that tells no language: `I ,ed␣` → `I був␣`, `api ,ed␣` → `api був␣`.
- New bytes and SHA-256 of the en and uk packs.

## Alternatives
- **`був` at a sentence start only,** the ticket's wording: 7 words of the corpora instead of 470, and `я був` stays `z ,ed`.
- **Act 17.25 at a sentence start** instead of the list for `the`. No list, but 0.05 below the lead of one word: a small change of the frequencies breaks it. It also adds `ctn` → `сет`.
- **A lower act for every leading letter key:** `<tr` → `Бек` (ticket 125).
