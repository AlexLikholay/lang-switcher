# ADR-0044: The deletion rule ignores the case of the word's first letter

Status: Accepted · 2026-12-20 (ticket 034; chosen by the user) · Amends ADR-0043, decision 4 · Extended by ADR-0071

## Context
ADR-0043's deletion rule records an exception when the selection is *exactly* the corrected word. Word capitalises the first
letter of a sentence by itself. In ticket 034's manual round, `rjytxyj` and `vfibyf` typed in new Word documents were
corrected and shown as `Конечно` and `Машина`; deleting them recorded nothing, while the same rule worked in the middle of a
sentence. At a sentence start in Word the rule never worked.

## Decision
- The selection is the corrected word also where only the case of its first letter differs from the correction's text.
- Every other letter, its case included, and the optional Space stay as ADR-0043 says.

## Consequences
- The rule works at a sentence start in Word and in other applications that capitalise.
- No exception is recorded that an exact match would not have recorded for the same keys: exceptions ignore Shift and Caps
  Lock (ADR-0025), typo exceptions the case.
- Verification stays exact (until ADR-0071): a word whose *as-typed* text the application changed before the boundary (`cgfcb,j`, where Word
  reacts to the comma) is still left as typed.
