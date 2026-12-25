# ADR-0028: Undo from the correction journal only when verified

Status: Accepted · 2026-11-27 · Amends ARCHITECTURE §10, ADR-0014 · Amended by ADR-0071

## Context
ARCHITECTURE §10 offers **Undo** in the correction journal. By the time the user opens the journal the caret has usually moved, so blindly sending backspaces and re-typing could damage unrelated text — an unwanted change, which the governing principle forbids.

## Decision
- Journal **Undo** is enabled only when UIA verification confirms that the corrected text is still immediately before the caret in the same focus context. It then restores the as-typed text and records an exception (source `undo`).
- Otherwise Undo is disabled and only **Never like this** (exception, source `manual`) is offered.

## Consequences
- In apps without UIA text access, journal Undo is never available; "Never like this" always is.
