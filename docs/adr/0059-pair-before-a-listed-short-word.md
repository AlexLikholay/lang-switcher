# ADR-0059: A listed short word takes the short words before it

Status: Accepted · 2026-12-23 (ticket 114; decision of the user, on the measurement below) · Amends ADR-0049, ADR-0057; ARCHITECTURE §5.4 steps 2, 9

## Context
A listed short word converts on its own (ADR-0049), and no retroactive pair was judged after it. So with the pair on `z yf hf,jnt␣` gave
`z на работе␣`: `на` converts at its own boundary, is then a converted token, and ends the run of every later word (ADR-0057). The word
before a listed one was out of reach for good. In the chat phrases of ticket 114 this was the largest single cause of phrases left
half converted: `я на работе`, `я на роботі`, `I am home`, `it is me`, `in an hour`.

## Decision
1. With the pair on, a conversion decided with `short.verified` takes the short-word run before it as a long word's conversion does: at most
   four words, each under every condition of the pair by itself, the `pair` thresholds included (ADR-0057). One plan, one journal entry, one
   undo.
2. A sentence-start word (ADR-0056) takes none: it is the first of its sentence.
3. A listed word that was converted is still never taken again by a later word.

No setting and no threshold changes. With the pair off, its default, nothing changes.

## Measurement before acceptance
Gate split, set `pair`, the committed thresholds; short words changed, right / wrong:

| Direction | Before | After | Raw recall before → after, % |
|---|---|---|---|
| ru→en | 41,280 / 1 | 42,024 / 1 | 82.21 → 82.47 |
| uk→en | 38,862 / 0 | 39,439 / 0 | 81.20 → 81.40 |
| en→ru | 42,654 / 1 | 42,925 / 1 | 91.11 → 91.23 |
| en→uk | 43,688 / 0 | 43,982 / 0 | 93.96 → 94.12 |
| ru→uk | 2,913 / 0 | 2,940 / 0 | 86.45 → 86.49 |
| uk→ru | 884 / 0 | 884 / 0 | 71.37 |

1,913 more right, none wrong. Wrong conversions (3, 0, 15, 16, 2, 0) and changes of clean text (short words en 1, ru 0, uk 0; false
positives 5, 5, 9) are the same. On the authored sets no false positive.

## Consequences
- A listed word is weaker evidence of the language than a long one. Each word before it still needs the `pair` set's Evidence of its own, which
  keeps every common English word (ADR-0056).
- Where the listed word is one of both ru and uk (`на`), the conversion names no language and ADR-0055 holds: `z yf␣` → `я на␣` with US kept,
  while `ns yf␣` keeps `ns`, as `ты` and `ті` stand too close.
- `eval calibrate-short` searches with the pair off, so `short.verified` is found as before. Its replay decides every token of the
  calibration split as the engine does.
- Two tests held ADR-0049's rule and change with it: `ListedShortWordTests` (the pair before a listed word) and `ShortWordRunTests` (`z yf d ljvf`).

## Alternatives
- **Wait for the next long word** and let its run go across converted listed words. The plan would replace text already corrected, and
  after the layout switch the words are typed in different layouts.
- **Leave it.** The user would convert `я` by hand in every `я на …`.
