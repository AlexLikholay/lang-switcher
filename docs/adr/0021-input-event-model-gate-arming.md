# ADR-0021: Input event model, gate arming and atomic injection

Status: Accepted · 2026-11-27 (planning session) · Amends ADR-0003, ADR-0008

## Context
CONTEXT described a keystroke with a virtual key, while ARCHITECTURE forbids VKs in OS-neutral types; Right Ctrl and Left Ctrl share a scan code and differ only by the extended flag. Holding and re-injecting *every* boundary key would turn every Space into injected input, even after tokens that can never be corrected. The gate watchdog may fire while a correction is being injected.

## Decision
- **Keystroke** = scan code including the extended (E0) flag, an OS-neutral `KeyKind` (Printable, Boundary{Space, Enter, Tab}, Backspace, Navigation, Delete, Escape, Modifier{which}, Function, Other), `ModifierState` (Shift, Ctrl, Alt, AltGr, Win, CapsLock), direction (down/up), timestamp. No virtual key. The platform adapter classifies; AltGr's synthetic Left Ctrl is folded into `AltGr`.
- A **modifier-only** press/release is not a buffer reset trigger and does not close the undo window. A chord of Ctrl/Alt/Win with another key is a reset trigger.
- **Gate arming:** the hook holds a boundary key only when the engine has published "armed" (state `Active`, focus classified, not a password field) **and** the hook-side count of printable keys since the last reset is ≥ 3. Otherwise the boundary passes through untouched. The engine publishes arming, and "undo pending" (the hook then swallows the next Backspace), through `IKeyboardSource`.
- **Atomic injection:** backspaces, target text and the re-emitted boundary key go in **one** `SendInput` call; the layout switch follows. The gate carries an epoch: if the watchdog force-opened the gate before injection, the engine aborts with `NoAction(GateTimeout)`.

## Consequences
- Short tokens and non-active states never delay or re-inject a boundary key.
- `IKeyboardSource` gains arming/undo members (the §15 sketch is extended, not changed in spirit).
- The hook keeps a tiny counter that mirrors the reset rules; it is tested against the engine's buffer on the same streams.
