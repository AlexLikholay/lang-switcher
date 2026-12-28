# ADR-0077: A typo hint may show in a window of the app's own by the tray

Status: Accepted · 2026-12-28 (ticket 099; accepted by the user before the code) · Amends ADR-0035 (a hint outside the icon and its tooltip); applies ADR-0011, 0027, 0046, 0073

## Context
A pending typo hint shows on the tray icon, and its words only in the tooltip, for which the user must hover over the icon (ADR-0035).
The user wants to read them without that (2026-12-21). A Windows toast notification is no way: Windows keeps notifications in the
notification centre, on disk, where typed text may not be (ADR-0011, 0027). The addition window (ADR-0073) is a window of the app's own
by the tray already: it takes no focus and closes by itself.

## Decision
- **The hint popup,** a window of the app's own by the tray, shows a typo hint as it begins. It is an option of the settings' Correction
  page, off by default, applied live. The icon and the tooltip stay as they are. No Windows notification is used.
- **It says what the tooltip says:** `as-typed → suggestion`, or only that the last word may have a typo where *hide hint text* is set.
  The words show on every Windows: ADR-0046 is about tooltips, which Windows may keep on disk; it does not keep a window's text.
- **It never takes the focus,** neither when it opens nor by a click, and it has no buttons: a hint is accepted by the hotkeys. A click on it
  is a click like any other and ends the hint.
- **It closes with the hint** (ARCHITECTURE §5.7 step 6) or after 5 s, whichever comes first. A hint is shown once: after the 5 s it stays
  pending on the icon, and nothing but another hint opens the popup again.
- **The addition window comes first:** while it is open a hint shows on the icon only, and when it opens the popup closes. Its question
  needs an answer; the hint is still on the icon and in the tooltip.

## Consequences
- With the option on, typed words are on screen for up to 5 s without the user asking for them each time: in screen sharing too. Hence off by
  default, and *hide hint text* holds here.
- The popup lies over the corner of the correction journal where that is open, for the same seconds.
- Whoever types on sees the popup for a moment only: the next word's first key ends the hint.
