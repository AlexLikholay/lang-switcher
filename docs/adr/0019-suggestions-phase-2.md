# ADR-0019: Suggestions deferred to phase 2

Status: Accepted · 2026-11-26

## Context
Ghost-text next-word suggestions need the caret position in arbitrary apps (not always available) and an overlay window on top of foreign windows; they are the riskiest feature technically.

## Decision
- Not in v1. Phase 2 after the switcher is stable.
- Model: **word n-gram** (trigram, stupid backoff, compressed) from the pack's reserved WordModel section + personal n-grams (aggregated, DPAPI-encrypted, opt-in).
- Seams reserved now: `ICaretLocator`, `IOverlayPresenter`, `ISuggestionProvider`, gate support for swallowing the accept hotkey only while a suggestion is visible.
- Accept hotkey and display rules will be decided in a phase 2 ADR.
