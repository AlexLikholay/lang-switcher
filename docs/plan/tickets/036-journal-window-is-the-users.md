# 036 — The journal window freezes the tray icon's layout [win]

| Field | Value |
|---|---|
| Milestone | M7 — App, UI, onboarding |
| Environment | `windows-local` |
| Size | S |
| Status | Done |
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
- [x] With the journal window in front, a layout switch changes the icon's language. `TrayLanguageTests.WithTheJournalInFront_…`, `TrayUiTests.TheJournal_…`.
- [x] The settings window keeps working as in 093; the tray menu itself still freezes the icon, as before. `TrayUiTests.TheSettings_…`, `AWindowTheAppDoesNotDeclare_…`, `TrayLanguageTests.TheTraysMenuInFront_…`.
- [x] A window the app adds later counts as the user's without a change here (the list is not per window type), or the
      ticket notes why it cannot. The rule asks whether the app's assembly declares the window.

## Test plan
`App.Tests` on the headless platform; `RequiresDesktop` where a real foreground window is needed; repeated runs per
`docs/TEST-STABILITY.md` §2.

## Definition of Done (CLAUDE.md)
- [x] Acceptance criteria restated, tests listed, task list created
- [x] Tests written first and observed failing for the right reason
- [x] Smallest change that makes them pass
- [x] `dotnet build -warnaserror` and `dotnet test` fully green on Windows incl. `RequiresDesktop`
- [x] Self-review against this ticket, ARCHITECTURE and CLAUDE.md; no dead code or untracked TODOs
- [x] Docs updated; commit message references `#036`
- [x] Report: what was done, test counts, deferred items, open questions

## Implementation notes (2026-12-22)
- **Cause:** `TrayUi.UserWindows` listed `SettingsWindow` only, so `AppTrayHost.IsTray` took the journal for the tray's menu.
- **Fix:** `UserWindows` takes every window whose type the app's assembly declares. "Every window of the process" would not
  do: the tray's menu (Avalonia's `TrayPopupRoot`) is a `Window` too, and the lifetime lists it with the app's. A bare
  `Window` the app would open without a type of its own would count as the menu; the app has none.
- **When the journal is in front:** it takes no focus from a click (092), so only by Alt+Tab, the taskbar or its own code.
- **Tests:** App.Tests 289 → 292 (`TrayUiTests`), E2E.Tests 46 → 48 (`TrayLanguageTests`, with the real journal window and
  Avalonia's real tray menu). On the old code the two journal tests failed for the right reason (the icon showed `EN`, the
  tray counted as in front); the settings and menu tests guard what already held. Mutation "every window is the user's": both
  menu tests fail. Whole suite 4711 in 11 projects, none failed or skipped, on the dev machine.
- **Stability self-check** (`docs/TEST-STABILITY.md` §1):
  - *Published is not idle:* the E2E tests wait for the window in front and for the icon's label, never for a time.
  - *Timing bounds run alone:* E2E.Tests run `Alone`; no test here holds a time budget.
  - *Leave the session as found:* the layout is switched back to US, the journal closed, the tray icon removed, and the menu
    closes as the test window takes the foreground back.
  - *Failures name their cause:* the waits print the icon's label, whether the tray counts as in front, the foreground window
    and the session's state.
  - *Start before subscribe, allocation counts, build residue, spread repeats, cold first paths, fakes' time, record before
    publish:* not applicable.
- **Repeated runs** (`docs/TEST-STABILITY.md` §2), at `a99ac92`, 50 on `windows-latest` each, 0 failures: `TrayLanguageTests`
  ([51067553149](https://github.com/AlexLikholay/lang-switcher/actions/runs/51067553149)); `TrayUiTests`
  ([51067559464](https://github.com/AlexLikholay/lang-switcher/actions/runs/51067559464)).
- **CI:** [run 51067540273](https://github.com/AlexLikholay/lang-switcher/actions/runs/51067540273) (push) on `a99ac92`: every job
  green; on `windows-latest` 4711 tests in 11 projects, on `ubuntu-latest` 3693 in 8, none failed or skipped.
- **Open for later tickets:** none. 099's popup, declared by the app, needs no change here.
