# ADR-0007: Candidate set, RU/UK tie-break, focus context

Status: Accepted · 2026-11-26

## Context
Keys typed in EN may form a valid Russian *and* Ukrainian word; many words are shared («так», «мама»), and the layouts differ by only a few keys.

## Decision
- **Candidate set** = installed Windows layouts ∩ languages enabled in settings ∩ available packs.
- **RU/UK tie-break order:**
  1. *Context history* of the current focus context (languages of the last 5–10 tokens).
  2. *Last manual Cyrillic layout* (global, in memory; survives focus changes, not app restarts).
  3. Neither available (*session start*) → **no correction**.
- **Focus context** key: window + UIA element runtime id; window only if no element is available.
- Context history stores **language labels and timestamps only**, never words. Expires after 10 minutes of inactivity.

## Consequences
- Ukrainian/Russian bilingual users get the language they are actually using in that field.
- The very first ambiguous word in a session is never auto-corrected.
