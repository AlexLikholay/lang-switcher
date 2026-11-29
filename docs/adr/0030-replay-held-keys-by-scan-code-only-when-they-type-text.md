# ADR-0030: Replay held keys by scan code only when they type text

Status: Accepted · 2026-11-29 (ticket 012, user decision) · Amends ADR-0008 and ARCHITECTURE §5.5 step 5

## Context
ADR-0008 replays the keys the input gate held "as scan codes under the (possibly new) layout", so that keys typed while a correction is applied come out in the target language. Ticket 012 measured what Windows makes of keys injected with `KEYEVENTF_SCANCODE` (Windows 11 26H2, build 10.0.26300.9974): the alphanumeric block comes out as from a keyboard, but Pause (reported to the hook as scan code `45`) comes back as Num Lock and toggles it, Num Lock (`E0 45`) comes back as virtual key `FF` and does nothing, and numpad 0 with Num Lock on comes back as Insert. Windows translates an injected scan code without Num Lock and without the `E1` prefix of Pause. Shortcuts are defined by virtual keys, which a scan code reproduces only where the layout maps it the same way. Injected with the virtual key and the scan code Windows reported, without `KEYEVENTF_SCANCODE`, each of these keys arrived unchanged, and a Right Alt replayed that way still made Windows send AltGr's Left Ctrl on a layout with AltGr.

## Decision
- A held key of the alphanumeric block that is no shortcut (no Ctrl, Alt or Win held) is replayed by its scan code (`KEYEVENTF_SCANCODE`), so the target interprets it under the layout then active.
- Every other held key (word boundaries, Backspace, modifiers, navigation, function keys, the other keys outside the block, and shortcuts) is replayed with the virtual key and scan code Windows reported, without `KEYEVENTF_SCANCODE`, so it keeps its meaning.
- Every replayed key carries the replay marker (ARCHITECTURE §5.1).

## Consequences
- Text typed during a hold is still re-rendered under the new layout (ADR-0008 unchanged in intent).
- Pause, Num Lock, the numpad and every shortcut typed during a hold behave as typed; a shortcut keeps the virtual key of the layout that was active when it was typed.
