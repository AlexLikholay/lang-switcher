# ADR-0022: Token filter applies per candidate after segmentation

Status: Accepted · 2026-11-27 (planning session) · Amends ADR-0005

## Context
ADR-0005 applies the token filter to the as-typed text. In the EN layout the Russian/Ukrainian letters б ю ж х ъ э є ё ї are typed with punctuation keys: «люблю» appears as `k.,k.`, «привет.» as `ghbdtn/`. A literal filter rejects them (inner `.`, `/`) and loses a large part of recall.

## Decision
- Order: **segmentation first** (ambiguous edge keys, ADR-0003), then the length rule, then the filter on the **core** of each interpretation.
- Character rules (digits, `@`, `://`, `\`, `/`, `_`, inner `.`) are evaluated **per candidate layout**: a code-like character produced by key *k* in the current layout blocks candidate *Li* only if key *k* also yields a non-letter in *Li* (letters = the pack's alphabet plus its `inWordChars`). Digits are digits in every supported layout and therefore always block.
- Shape rules (camelCase/PascalCase, ALL CAPS of length 2–4, mixed scripts not explainable by one layout) still apply to the as-typed text.

## Consequences
- The filter becomes a function of (key sequence, current layout, candidate layout).
- Code-like tokens whose punctuation maps to letters reach the eligibility step; the dictionary-only target rule and the thresholds remain the safety net. Golden tests cover both directions.
