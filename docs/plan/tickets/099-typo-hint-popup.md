# 099 — The typo hint shown by the tray without hovering [win]

| Field | Value |
|---|---|
| Milestone | M7 — App, UI, onboarding |
| Environment | `windows-local` |
| Size | M |
| Status | In progress |
| Blocked by | 036, 087, 093 |
| Blocks | 104 |

## Goal
An optional setting, off by default (the user's wish, 2026-12-21): when a typo hint is pending, a small window of the
app's own by the tray shows it, so the user need not hover over the icon. It hides by itself.

## Scope
**In**
- A new ADR first, accepted by the user: Windows toast notifications are not used, since Windows keeps them in the
  notification centre on disk (ADR-0011, 0046). The popup is the app's own window.
- The popup:
  - shows the hint as the tooltip does (the words, or only that there may be a typo where *hide hint text* is set);
  - never takes the focus or activates (the token buffer and the hint must survive it);
  - hides when the hint ends (ARCHITECTURE §5.7: next token, reset trigger, acceptance, Backspace into the word) or
    after a few seconds, whichever comes first;
  - sits by the tray, as the journal does (092).
- A checkbox on the settings' Correction page, applied live; texts in en/ru/uk.

- **From 115 (2026-12-25, ADR-0073):** the addition window is such a popup already: `AdditionWindow` (no focus, no taskbar, closes by
  itself) and `ByTheTray` (its place and style). Decide what happens where both are to be shown.

**Out:** accepting the hint by clicking the popup (a later decision); a hint shown elsewhere than by the tray.

## References
ADR-0011, 0035, 0046; ARCHITECTURE §5.7, §10; CONTEXT: typo hint; tickets 087, 092, 093.

## Projects and interfaces
`App` (a popup window, `Settings/CorrectionPage`, `UserSettings`), `UserData` (the setting), resx; `App.Tests`, an E2E
test.

## Acceptance criteria
- [ ] The ADR, accepted by the user.
- [ ] With the setting on, a pending hint shows the popup; it hides when the hint ends and after its timeout. Off: no
      popup.
- [ ] The popup never takes the focus: after it shows, the next keys reach the field and the hint can still be accepted
      (E2E).
- [ ] *Hide hint text* hides the words in the popup too.
- [ ] Typed text is never logged (privacy sentinel).

## Test plan
`App.Tests` on the headless platform; `RequiresDesktop` E2E for focus; repeated runs per `docs/TEST-STABILITY.md` §2;
a manual round with the user.

## Definition of Done (CLAUDE.md)
- [ ] Acceptance criteria restated, tests listed, task list created
- [ ] Tests written first and observed failing for the right reason
- [ ] Smallest change that makes them pass
- [ ] `dotnet build -warnaserror` and `dotnet test` fully green on Windows incl. `RequiresDesktop`
- [ ] Self-review against this ticket, ARCHITECTURE and CLAUDE.md; no dead code or untracked TODOs
- [ ] Docs updated; commit message references `#099`
- [ ] Report: what was done, test counts, deferred items, open questions
