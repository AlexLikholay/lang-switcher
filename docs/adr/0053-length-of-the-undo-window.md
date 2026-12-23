# ADR-0053: The user sets the length of the undo window

Status: Accepted · 2026-12-22 (ticket 106; decision of the user) · Amends ADR-0025, ADR-0050

## Context
The undo window lasts 3 s from the correction (ADR-0025, ADR-0050), for both Backspaces together. The user finds that short and
wants to choose the length, for example 5 s. A longer window makes an unwanted undo more likely: two separate Backspaces that
fix the ending of a converted word undo it while the window is open.

## Decision
1. **The user sets the length: 1 to 10 s, in whole seconds.** 3 s stays the default. It is the range of the deletion window
   (ADR-0051), whose length stays separate.
2. **It still counts from the correction,** for both Backspaces together, and is one length for every kind of correction.
3. **A changed length applies to the next correction.** A window already open keeps the length it opened with.
4. **A length out of range is refused** by the engine, as its other settings are; the store takes the default for it and the
   settings window offers the range only.

## Consequences
- The upper limit bounds the time in which two Backspaces can undo a correction the user meant to keep.
- `EngineSettings.UndoWindow` holds the length; `settings.json` keeps it with the other settings of undo in the group `undo`.
