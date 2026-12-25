# ADR-0008: Safe injection — input gate, verification, app profiles

Status: Accepted · 2026-11-26 · Amended by ADR-0071

## Context
While we send Backspaces and new text, the user keeps typing (race). The app may have changed the text itself (autocomplete, autocorrect). UIA text access is unavailable in some apps (some Electron/Java/Win32/games).

## Decision
- **Input gate (hold-and-replay):** from the boundary key until the correction completes, physical keystrokes are swallowed and queued, then replayed as scan codes under the (possibly new) layout. Gate watchdog force-opens after 150 ms, replaying keys unchanged.
- Own events are marked via `dwExtraInfo` (distinct markers for "correction" and "replay") and ignored by the engine.
- **Verification:** before replacing, UIA must confirm the text before the caret ends with the as-typed token. Mismatch → abort. Timeout (30 ms) = unavailable.
- **App profiles (option C):** built-in list `data/profiles/app-profiles.json`, user-editable: `mode normal|strict|disabled`, `verification required|preferred`, quirks (e.g. Word AutoCorrect). Unknown apps: `normal` + `preferred`; when verification is unavailable the **stricter unverified threshold set** applies.

## Consequences
- No interleaving corruption from fast typing.
- Coverage in non-UIA apps with a controlled FP risk.
- Profiles must be maintained as part of the product data.
