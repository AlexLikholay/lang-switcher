# ADR-0004: Decide only at word boundaries

Status: Accepted · 2026-11-26

## Context
Deciding mid-word (after N chars) lets the user continue in the right layout sooner, but sharply raises false positives, especially for Russian/Ukrainian where prefixes of many words are valid strings in other layouts.

## Decision
- Automatic decisions happen **only** on Space, Enter, Tab — keys that mean the same in every layout.
- The boundary key is **held** by the input gate until the decision (and any correction) completes, then re-emitted. This also prevents app-side on-space logic (e.g. Word AutoCorrect) from running before us.
- Mid-word early detection may return later as an experimental, opt-in option via a new ADR.

## Consequences
- One wrong-layout word is always typed fully before correction.
- Boundary latency is bounded by the decision budget (< 5 ms p99) plus verification (≤ 30 ms) when correcting.
