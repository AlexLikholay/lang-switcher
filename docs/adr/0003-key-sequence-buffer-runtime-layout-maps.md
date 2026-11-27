# ADR-0003: Buffer key sequences, build layout maps at runtime

Status: Accepted · 2026-11-26

## Context
In RU/UK layouts the keys `, . ; ' [ ] \`` produce letters (б ю ж э/є х ъ/ї ё/ʼ). "привет," typed in EN appears as `ghbdtn?`. A character buffer cannot express "what would these keys have produced in another layout". Layout variants (Ukrainian Enhanced, Russian Typewriter) differ.

## Decision
- The token buffer stores **physical keystrokes**: scan code + Shift/AltGr/Caps Lock state.
- Strings are obtained by **rendering** the key sequence through a layout map.
- Layout maps are **built at runtime** from installed HKLs via `ToUnicodeEx` (flag `0x4`, no kernel state change), never hard-coded.
- Ambiguous edge keys are evaluated in both interpretations (letter vs punctuation).
- Apostrophe and hyphen are in-word characters where the language pack's manifest says so (essential for Ukrainian: м'ята, п'ять; English: don't).
- Buffer reset triggers: mouse down, focus change, navigation keys, Delete, Escape, Ctrl/Alt/Win shortcuts, user layout switch, foreign injected input. Backspace pops.
- Tokens containing dead keys are not auto-converted in v1.

## Consequences
- Any installed layout variant works without code changes.
- Conversion is exact: we retype exactly what the keys would have produced.
- Replayed held keys after a switch are sent as scan codes so they land in the new layout.
