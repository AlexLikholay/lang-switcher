# 099 — The typo hint shown by the tray without hovering [win]

| Field | Value |
|---|---|
| Milestone | M7 — App, UI, onboarding |
| Environment | `windows-local` |
| Size | M |
| Status | Done |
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
- [x] The ADR, accepted by the user. ADR-0077.
- [x] With the setting on, a pending hint shows the popup; it hides when the hint ends and after its timeout. Off: no
      popup. `HintPopupTests`; E2E `PrivacySentinelTests.AHintInThePopup_…`, `AHintInTheTooltip_…` (off).
- [x] The popup never takes the focus: after it shows, the next keys reach the field and the hint can still be accepted
      (E2E). `PrivacySentinelTests.AHintInThePopup_…`.
- [x] *Hide hint text* hides the words in the popup too. `HintPopupTests.HideHintText_…`.
- [x] Typed text is never logged (privacy sentinel). `PrivacySentinelTests.AHintInThePopup_…`.

## Test plan
`App.Tests` on the headless platform; `RequiresDesktop` E2E for focus; repeated runs per `docs/TEST-STABILITY.md` §2;
a manual round with the user.

## Definition of Done (CLAUDE.md)
- [x] Acceptance criteria restated, tests listed, task list created
- [x] Tests written first and observed failing for the right reason
- [x] Smallest change that makes them pass
- [x] `dotnet build -warnaserror` and `dotnet test` fully green on Windows incl. `RequiresDesktop`
- [x] Self-review against this ticket, ARCHITECTURE and CLAUDE.md; no dead code or untracked TODOs
- [x] Docs updated; commit message references `#099`
- [x] Report: what was done, test counts, deferred items, open questions

## Implementation notes (2026-12-28)
- **Decisions of the user (2026-12-28):** ADR-0077, accepted before the code: 5 s; the addition window comes first (no popup while it is
  open, the popup closes for it); the words show on Windows 10 too, as ADR-0046 is about tooltips.
- **Design** (ARCHITECTURE §10, ticket 099's bullet): `Hints/`: `HintPopup` (when it shows, on `ITrayHost`), `HintWindow`, `HintTexts`
  (shared with the tooltip); `ByTheTray.ToolWindow` (shared with the addition window); `UserSettings.HintPopup` (`hintPopup`, format 1 still).
- **Tests:** App.Tests 402 → 419 (`HintPopupTests` 13; the settings' texts), UserData.Tests 201 → 202, E2E.Tests 62 → 63
  (`PrivacySentinelTests.AHintInThePopup_…`: the app in a process of its own; `AHintInTheTooltip_…` also checks that no popup opens by
  default). 15 tests failed first on stubs; the E2E test was written after the code. Whole suite 6022 in 11 projects (6003 before), none
  failed or skipped, on the dev machine.
- **Checked by mutations** (7 in `HintPopup`, each reverted): every one failed the test that names its rule. Not covered by a test: the lines of
  `TrayUi` that tell the popup of the addition window; seen in the manual round.
- **Stability self-check** (`docs/TEST-STABILITY.md` §1):
  - *Published is not idle, start before subscribe:* the E2E test cannot tell when the app follows the window, so it types until the popup is open.
  - *Fakes keep their own time:* the 5 s run on `FakeTimeProvider`.
  - *Timing bounds run alone:* the E2E test's 2.5 s for the popup to close with its hint tell that from the popup's own 5 s; E2E.Tests run `Alone`.
  - *Leave the session as found:* the app's process is stopped, the layout switched back, headless windows closed.
  - *Failures name their cause:* the waits print the app's windows and the session's state.
  - *Allocation counts, build residue, spread repeats, cold first paths, record before publish:* not applicable.
- **Repeated runs** (§2), at `d3463c9`, 50 on `windows-latest` each, 0 failures: App.Tests' popup, settings, tray and addition classes
  ([52263738325](https://github.com/AlexLikholay/lang-switcher/actions/runs/52263738325)); the two E2E tests
  ([52263742395](https://github.com/AlexLikholay/lang-switcher/actions/runs/52263742395)). `SettingsStoreTests` 10 of 10 locally, LangPackBuilder.Tests beside them at first.
- **CI:** [run 52263738356](https://github.com/AlexLikholay/lang-switcher/actions/runs/52263738356) (push) on `d3463c9`: all 9 jobs green; on `windows-latest`
  6022 tests in 11 projects, on `ubuntu-latest` 4791 in 8, none failed or skipped.
- **Manual round** (Notepad, real packs, Release, 2026-12-28): the user confirmed the popup and its acceptance, the 5 s, its end with the next word,
  *hide hint text*, the setting off. With the addition window open no popup came; that window said that the selection could not be read, so the
  language question itself was not tried.
- **Open for later tickets** (noted there): 096 (the selection not read from the tray in Notepad), 098 (the popup in real applications).
