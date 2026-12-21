# 036 — The journal window freezes the tray icon's layout [win]

| Field | Value |
|---|---|
| Milestone | M7 — App, UI, onboarding |
| Environment | `windows-local` |
| Size | S |
| Status | Todo |
| Blocked by | 092, 093 |
| Blocks | 099, 104 |

## Goal
While the correction journal is in front, the tray icon shows that window's layout, as it already does for the settings
window. Today the journal window is taken for the tray's own menu, so the icon keeps the language it showed before
(found in 093's manual round, 2026-12-21).

## Scope
**In**
- Every window of the app the user works in (the journal and the settings window, and any later one) counts as the
  user's window, not as the tray, for the icon's layout.
- One test that fails today on the journal window.

**Out:** what the engine decides while the app's own window has the focus (unchanged: an app window is no text field
the engine corrects).

## References
ARCHITECTURE §10; ticket 093's implementation notes (`AppTrayHost`, `IsTray`, `TrayUi.UserWindows`); ticket 092.

## Projects and interfaces
`App` (`TrayUi.UserWindows`, which today lists `SettingsWindow` only), `App.Tests`; an E2E test if the change reaches
`AppTrayHost`. No port changes.

## Acceptance criteria
- [ ] With the journal window in front, a layout switch changes the icon's language. Test named in the notes.
- [ ] The settings window keeps working as in 093; the tray menu itself still freezes the icon, as before.
- [ ] A window the app adds later counts as the user's without a change here (the list is not per window type), or the
      ticket notes why it cannot.

## Test plan
`App.Tests` on the headless platform; `RequiresDesktop` where a real foreground window is needed; repeated runs per
`docs/TEST-STABILITY.md` §2.

## Definition of Done (CLAUDE.md)
- [ ] Acceptance criteria restated, tests listed, task list created
- [ ] Tests written first and observed failing for the right reason
- [ ] Smallest change that makes them pass
- [ ] `dotnet build -warnaserror` and `dotnet test` fully green on Windows incl. `RequiresDesktop`
- [ ] Self-review against this ticket, ARCHITECTURE and CLAUDE.md; no dead code or untracked TODOs
- [ ] Docs updated; commit message references `#036`
- [ ] Report: what was done, test counts, deferred items, open questions
