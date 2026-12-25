# ADR-0025: Undo window and manual conversion details

Status: Accepted · 2026-11-27 (planning session) · Amends ADR-0014 · Amended by ADR-0071

## Context
Enter sends messages in chat apps and Tab moves focus: undoing or re-typing after them can send a second message or type into another field. An undo window without a time limit turns the common "Backspace to delete the space and add a comma" into an undo plus an exception. Manual conversion's layout behaviour and selection handling were unspecified.

## Decision
- The **undo window** opens only after an automatic correction whose boundary was **Space**. It closes on any non-modifier key other than Backspace, on any buffer reset trigger, or after **3 s**. Backspace inside the window is swallowed, restores the as-typed text + Space and the previous layout, and records an exception (source `undo`).
- After an Enter or Tab boundary there is no undo window, and manual conversion of the just-finished token is unavailable (current token or selection only).
- **Manual conversion switches the layout** to the target; cycling back to the original restores the layout that was active before the first press.
- Manual conversion candidates: every candidate layout, OOV targets allowed (veto, thresholds and eligibility bypassed), ordered by score, then the original; identical renderings are deduplicated.
- **Selection:** the source layout is detected per word by script (Cyrillic words: by letters unique to ru or uk, else the current or last manual layout of that script). Each press converts the whole selection to the next target language; words already in the target's script stay unchanged; non-letters are preserved.
- Exceptions and manual-conversion learning match the token core's key sequence **ignoring Shift and Caps Lock**.

## Consequences
- Undo is predictable and never acts after message-sending or focus-moving keys.
