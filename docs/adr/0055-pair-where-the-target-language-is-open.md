# ADR-0055: The pair where the long word's language is open; the short word may tell it

Status: Accepted · 2026-12-23 (ticket 108; decision of the user, option B, on the measurement below) · Amends ADR-0006, ADR-0026;
ARCHITECTURE §5.4 steps 8, 9

## Context
With US, Russian and Ukrainian installed and the retroactive pair on, `z ljvf␣` at session start gives `z дома␣` and `d gfhrt␣`
gives `d парке␣` (ticket 108, reproduced on the real packs of `docs/packs/README.md`).

**Cause:** `дома` and `парке` are typed alike by both Cyrillic layouts and are words of both lexicons, so they are one text
candidate with two layouts (ADR-0026). At session start nothing tells the layouts apart: the text converts, US is kept and the
conversion names no target language. ADR-0006 asks for "the same direction", which ticket 030 read as: no named language, no
pair. After a Russian or Ukrainian label, or the user's switch to either layout, the language is named and the pair converts
(`я дома␣`), so only the open case is concerned.

## Decision
Where the conversion names no target language, the pair judges the short word's best text (the highest score, §5.4 step 6):

1. **A text that every layout the conversion left types, a word of each of their languages, converts with the token.** `z` is
   `я` in Russian and in Ukrainian alike. The language stays open: the layout is kept and no label is recorded.
2. **A text of a single one of those languages converts too, and tells the language.** `b` is `и`, no Ukrainian word, so
   `b vfvf␣` gives `и мама␣`; `s vfvf␣` gives `і мама␣`. The conversion then names that language, as if the tie-break had told
   it: the layout is switched where the language has one layout left, and the context history records its label.
3. **Any other text converts nothing**, and the token converts as before: a text of a language the token's text is not of, or
   one that some but not all of the languages left share.
4. **Every other condition of the pair holds:** ADR-0006 (a), (b), (d), ADR-0036, ADR-0045, the token filter, exceptions and the
   `pair` threshold set. Where the short word has two texts (`ds`: `вы`, `ві`), the better one must lead by the `pair` set's
   Margin, or nothing is told. A short word that misses a threshold tells nothing.
5. **An undo** restores both words and the layout, removes the label, and records the short word's exceptions for each
   language of its text where the rule of undos is on (ADR-0043).

The short word tells the language only where the context history and the last manual layout do not (ADR-0026's order stands).
Where the conversion names its language, nothing changes.

## Measurement before acceptance
Prototypes on the gate split, set `pair`, the committed thresholds:

| | Before | Decision 1 alone (A) | Decisions 1 and 2 (B, adopted) |
|---|---|---|---|
| Short words right / wrong, en→ru | 37,666 / 1 | 38,524 / 1 | 38,733 / 1 |
| Short words right / wrong, en→uk | 32,867 / 0 | 34,597 / 0 | 35,119 / 0 |
| Raw recall en→ru / en→uk, % | 88.92 / 88.97 | 89.27 / 89.72 | 89.40 / 89.97 |
| Wrong conversions en→ru / en→uk | 15 / 16 | 15 / 16 | 15 / 16 |
| Pairs in clean text en / ru / uk | 1 / 0 / 0 | 1 / 0 / 0 | 1 / 0 / 0 |

The other directions do not change. On the authored sets neither variant adds a wrong conversion or a false positive.

## Consequences
- `z ljvf␣` → `я дома␣`, `d gfhrt␣` → `в парке␣`, `yt nfr␣` → `не так␣` at session start, with US kept; `b vfvf␣` → `и мама␣`
  with Russian, `s vfvf␣` → `і мама␣` with Ukrainian.
- One or two letters now choose a layout and a label for the words after them. The risk is a user who types a word of the
  other language's lexicon only (surzhyk, a gap of a pack); an undo takes the label and the switch back. The gate split has
  no such error, but its corpora are mostly clean prose.
- The golden case `pair/no-target-language` and the unit test beside it held the old reading (`yt так␣`) and change with this
  decision. The `pair` thresholds do not change; the next calibration records the new pairs.

## Alternatives rejected
- **A: decision 1 alone.** It cannot name a wrong language, but loses 731 right short words on the gate split, none of B's
  wrong, and leaves the layout open for the words after.
- **Keep the rule.** Loses 3,319 right short words on the gate split and saves no wrong one.
