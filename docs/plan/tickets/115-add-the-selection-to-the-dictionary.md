# 115 — Add the selected word to the dictionary [win]

| Field | Value |
|---|---|
| Milestone | M7 — App, UI, onboarding |
| Environment | `windows-local` |
| Size | S |
| Status | Todo |
| Blocked by | 033, 072, 093 |
| Blocks | 104 |

## Goal
The user selects a word in any application and adds it to the user lexicon, not only the last word typed (the user's wish, 2026-12-23).

## The context menu
The user asked for an entry in the right-click menu. Each application draws its own text menu, and Windows has no way known to us to add
an entry to all of them (Explorer's menus are for files); confirm it against Microsoft's documentation first. Proposed instead, both from the selection
reader that manual conversion of a selection uses already:
- a tray menu entry "Add selected word to dictionary" beside "Add last word to dictionary";
- a hotkey, unassigned by default, set on the hotkeys page (094).

## Scope
**In**
- An engine command that reads the selection (UIA, else the Ctrl+Insert bridge of 072) and adds one word as a `manual` entry.
- The word's language: the script and the current layout, and where Russian and Ukrainian both fit, the rule asked below.
- Feedback that the word was added, or why not (nothing selected, several words, no letters, already there), content-free in the log.
- Texts in en/ru/uk; a stored hotkey; a note for 094.

**Out:** the lexicon's editor and removal (096).

## To ask the user before code
- Is the tray entry plus a hotkey right, as the application's own menu is out of reach?
- A selected word typed in the wrong layout (`ghbdtn`): add it as it stands (proposed), or its conversion?
- The language of a word both Cyrillic layouts can type: the current layout's (proposed), or ask.
- Several words selected: refuse (proposed), or add each.

## Notes
- The tray menu takes the foreground, so the selection must be read in the window the user came from. If that cannot be done safely, the
  hotkey alone remains.
- Password fields and excluded applications: nothing is read (ADR-0010, 0024). The word is stored as ADR-0027 allows and never logged.

## References
ADR-0010, 0011, 0013, 0024, 0027, 0040, 0043; ARCHITECTURE §5.6, §8, §10; tickets 029, 033, 072, 074, 091, 094, 096.

## Projects and interfaces
`Core` (an engine input), `Platform.Abstractions` (`Hotkey`), `UserData` (hotkey setting), `App` (tray menu, resx); Core, App and E2E tests.

## Acceptance criteria
- [ ] A word selected in Notepad and in a browser is added by the hotkey, and by the tray entry if it is kept; it then vetoes and converts
      as a user-lexicon word.
- [ ] No selection, several words, a password field and an excluded application add nothing, and the user sees why where it is safe to say.
- [ ] The selection and the clipboard are left as they were.
- [ ] The word is in no log (privacy sentinel).

## Test plan
Core tests on the fake platform; `App.Tests` headless; `RequiresDesktop` E2E; repeated runs per `docs/TEST-STABILITY.md` §2.

## Definition of Done (CLAUDE.md)
- [ ] Acceptance criteria restated, tests listed, task list created
- [ ] Tests written first and observed failing for the right reason
- [ ] Smallest change that makes them pass
- [ ] `dotnet build -warnaserror` and `dotnet test` fully green on Windows incl. `RequiresDesktop`
- [ ] EvalHarness gates
- [ ] Self-review against this ticket, ARCHITECTURE and CLAUDE.md; no dead code or untracked TODOs
- [ ] Docs updated; commit message references `#115`
- [ ] Report: what was done, test counts, deferred items, open questions
