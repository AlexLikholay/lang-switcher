# ADR-0002: Low-level hook + SendInput for input, UI Automation for context

Status: Accepted · 2026-11-26

## Context
We must observe typing in any app and rewrite the last word. Options: `WH_KEYBOARD_LL` + `SendInput` (Punto-style), a TSF Text Input Processor, or a hybrid.

## Decision
- Capture with `WH_KEYBOARD_LL` (+ `WH_MOUSE_LL` for button-down only, as a buffer reset trigger).
- Replace with `SendInput`: Backspaces + target text via `KEYEVENTF_UNICODE`.
- Use **UI Automation** where available to *see*: password flag, text before caret (verification), selection, later caret position.
- Replacement is behind `ITextInjector` so other strategies can be added.

## Consequences
- Works in nearly every app, independent of TSF support.
- We only see keystrokes, not the real text; hence buffer resets on mouse/navigation/focus (ADR-0003) and verification before replace (ADR-0008).
- Looks like a keylogger to AV heuristics: code signing is mandatory for releases (ADR-0017).

## Alternatives rejected
- TSF TIP: bound to input profiles (would effectively replace standard layouts), only in TSF-aware apps, far higher COM complexity.
