# ADR-0073: The selected word joins the user lexicon; the user is asked its language where several fit

Status: Accepted · 2026-12-25 (ticket 115, decisions of the user) · Amends ADR-0014, ADR-0040 (a hotkey more); applies ADR-0010, 0011,
0024, 0027

## Context
"Add last word to dictionary" reaches only the last word typed. The user wants any word they select, from the right-click menu.
Windows has no way to add an entry to every application's text menu: an application makes its own menu when it gets
[`WM_CONTEXTMENU`](https://learn.microsoft.com/windows/win32/menurc/wm-contextmenu), and
[shortcut menu handlers](https://learn.microsoft.com/windows/win32/shell/context-menu-handlers) are registered for the Shell's objects
(files, folders, drives), not for selected text.

## Decision
- **Two ways in:** an entry in the tray's menu, and the hotkey *add selection*, a chord unassigned by default.
- **The word is added as it stands,** from its first letter to its last. `ghbdtn` is added as `ghbdtn`; no conversion is guessed.
  Several words, no letter, a digit in the word, or a character no enabled language has in a word add nothing.
- **Its language** is the enabled one whose alphabet has every letter. Where several have, the user is asked each time; no answer adds
  nothing. The current layout decides nothing.
- **The addition window,** the app's own, lies by the tray and never takes the focus. It shows the word and what became of it for 4 s,
  or a button for each language for 15 s. No Windows notification is used: Windows keeps those on disk (ADR-0011).
- **Reading.** By the hotkey: through UI Automation where the focus can read its selection, else through the clipboard bridge. A copy
  with a line break is no selection: editors copy the caret's whole line when nothing is selected.
  From the tray: the menu takes the foreground, so the selection is read only once the focus is back in the last field whose selection
  could be read, within 1 s, and never through the clipboard, as another window may have the focus by then.
- **Where:** as manual conversion (ADR-0024): never in a password field, an excluded application or an elevated window. An unknown
  password status is allowed, since the user selected text they see; "add last word" stays stricter, as it takes keys nobody looks at.

## Consequences
- In an application whose selection UI Automation cannot read, the tray's entry says so, and the hotkey remains.
- The word is on disk only as the user-lexicon entry (ADR-0027); the window's text is in memory only, and the log counts outcomes.
- Ticket 099's popup can take the window's style and place.
