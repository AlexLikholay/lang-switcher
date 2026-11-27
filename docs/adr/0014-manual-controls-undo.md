# ADR-0014: Manual controls — double Right Ctrl, cycling, undo

Status: Accepted · 2026-11-26

## Context
Punto uses Pause/Break, which many laptops lack. Right Shift is also missing or tiny on many laptops, so the default is Right Ctrl.

## Decision
- **Default manual conversion hotkey: double Right Ctrl** — two Right Ctrl press/release cycles with no other key between, ≤ 300 ms apart (configurable). Ctrl is passed through (not swallowed). AltGr's synthetic Left Ctrl does not interfere.
- Behaviour: convert UIA-reported non-empty selection, otherwise the last word. **Repeated presses cycle**: best candidate → next candidates by score → original.
- Manual conversion bypasses veto/thresholds (explicit intent) but never works in password fields.
- **Explicit "convert selection" hotkey** — unassigned by default; works anywhere via clipboard with full clipboard restore.
- **Undo:** Backspace as the very next key after an automatic correction reverts text and layout and records an exception.
- **Pause app**, **add last word to dictionary** — tray menu and journal; hotkeys unassigned by default.
- All hotkeys are re-assignable with conflict detection.
- **Onboarding wizard** asks the user to press Right Ctrl to verify it exists (Copilot-key laptops often replace it) and offers alternatives (double Right Shift, Pause).
