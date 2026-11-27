# ADR-0006: Short-word policy

Status: Accepted · 2026-11-26

## Context
Short tokens are the main source of Punto Switcher errors: `b`→«и», `yf`→«на», «ты»↔`ns`.

## Decision
- Tokens with a rendered length of 1–2 are **never** auto-corrected on their own.
- **Retroactive pair correction** (setting, off by default): when a long word is corrected, the immediately preceding short word may be corrected in the same direction if (a) it was unconverted, (b) only a single boundary separates them with no edits/resets in between, (c) its target rendering is a lexicon word, (d) its as-typed form is not a valid word in the source language, (e) a dedicated stricter threshold is met.

## Consequences
- Some short wrong-layout words remain until the user presses the manual hotkey.
- The token buffer keeps the previous token's key sequence (in memory only).
