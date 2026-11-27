# ADR-0009: Layout switching after correction

Status: Accepted · 2026-11-26

## Decision
- After every automatic correction, switch the foreground window to the target layout — otherwise the next word is mistyped again.
- Mechanism: `PostMessage(WM_INPUTLANGCHANGEREQUEST)`; fallback: emulate the user's configured system switch hotkey for windows that ignore the message.
- Respect the system setting "Let me use a different input method for each app window".
- Wait ≤ 50 ms for confirmation (`GetKeyboardLayout` of the foreground thread) before replaying held keys.
- Distinguish user-initiated layout changes (feed *last manual Cyrillic layout*, reset buffer) from our own.
- Undo restores the previous layout.

## Consequences
- Layout-switch failures degrade gracefully: text is still corrected; held keys are replayed after the timeout.
