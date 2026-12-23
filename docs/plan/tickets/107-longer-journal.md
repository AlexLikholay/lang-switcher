# 107 — A longer correction journal, its size and Clear [win]

| Field | Value |
|---|---|
| Milestone | M7 — App, UI, onboarding |
| Environment | `windows-local` |
| Size | M |
| Status | Done |
| Blocked by | 092, 093 |
| Blocks | 104 |

## Goal
The journal keeps up to 500 corrections since the app started instead of the last 20, the user can clear it, and can
choose its size in the settings (the user's decision, 2026-12-21). It stays in memory only.

## Scope
**In**
- A new ADR amending ADR-0011 (and the "20 entries" of ADR-0029, ARCHITECTURE §5.5 and §9), written first and accepted by
  the user. It weighs what a longer journal exposes: typed text held in memory longer, and shown to anyone who opens the
  journal; ADR-0029 already keeps crash dumps out of WER.
- Core: the journal's capacity is an engine setting, applied live; a smaller size drops the oldest entries; a *clear*
  command (engine input) empties it.
- Settings: the size on a settings page (the choices asked of the user before code; proposed 20, 100, 500, default
  500); texts in en/ru/uk.
- Journal window: a Clear button; the list stays usable with 500 rows.

**Out:** keeping the journal across restarts (never: ADR-0011, 0027).

## References
ADR-0011, 0027, 0028, 0029; ARCHITECTURE §5.5, §9, §10; tickets 026, 092, 093.

## Projects and interfaces
`Core` (`CorrectionJournal`, `EngineSettings`, an engine input), `UserData`, `App` (journal window, a settings page,
`EngineConfiguration`), resx. `CorrectionJournalTests.TheJournal_HasNoPersistenceApi` keeps holding.

## Acceptance criteria
- [x] The ADR, accepted by the user. ADR-0054.
- [x] The journal keeps the last N corrections for each allowed N; changing N applies at once and keeps the newest.
      `CorrectionJournalTests.TheJournal_KeepsTheLastEntriesOfItsSize_…`, `EngineSettingsLiveTests.TheJournalsSize_…`.
- [x] Clear empties the journal and the window; the engine's undo window is unaffected.
      `JournalWindowCommandsTests.Clear_…`, `APressOnUndo_OfAnEntryClearedMeanwhile_…`, `JournalTests.AClickOnClear_…` (E2E). The mouse press
      on the button closes the undo window, as any press does (ADR-0025); the command does not.
- [x] No persistence API (the existing test unchanged); typed text never logged (privacy sentinel).
      `TheJournal_HasNoPersistenceApi` unchanged; `PrivacySentinelTests` green with the default of 500.
- [x] The window with 500 rows opens and scrolls without a visible delay (a measured budget in the notes).
      `JournalWindowTests.With500Rows_OnlyThoseInViewAreMade_…`.

## Test plan
Core tests; `App.Tests` headless; an E2E test for Clear; repeated runs per `docs/TEST-STABILITY.md` §2.

## Definition of Done (CLAUDE.md)
- [x] Acceptance criteria restated, tests listed, task list created
- [x] Tests written first and observed failing for the right reason
- [x] Smallest change that makes them pass
- [x] `dotnet build -warnaserror` and `dotnet test` fully green on Windows incl. `RequiresDesktop`
- [x] Self-review against this ticket, ARCHITECTURE and CLAUDE.md; no dead code or untracked TODOs
- [x] Docs updated; commit message references `#107`
- [x] Report: what was done, test counts, deferred items, open questions

## Implementation notes (2026-12-23)
- **Decisions of the user (2026-12-23),** ADR-0054: sizes 20, 100 and 500, 500 by default also for settings saved before; Clear asks
  nothing. The control is on the General page.
- **Design:** `EngineSettings.JournalSize`, `UserSettings.JournalSize` (`journalSize`), `Engine.ClearJournal` (`ClearJournalCommand`).
  `CorrectionJournal` gets its size when it is made and has no way to empty it: another size or Clear makes a new one, so the
  test of its members holds unchanged.
- **Measured** (dev machine, Release; the window on the headless platform with Skia; a one-off test, not kept). Budget: 100 ms to open
  once warm, 33 ms for a scroll step.
  - 500 rows: open 9–29 ms warm (684 ms for the first window of the process, Avalonia's own start included), against 486–516 ms with
    every row made; a scroll step p50 6–14 ms, max 31 ms; a new entry 7–22 ms; Clear 3–8 ms.
  - The engine publishes the whole journal at each correction, before the gate opens: p50 0.18 ms, p99 0.24 ms for 500 entries with 300
    exceptions, against 0.007 ms for 20. The layout switch before it takes 1.4–3.2 ms (017), so it was left as it is.
  - The test in the suite counts the rows made (at most 40) and holds no time.
- **Tests:** Core.Tests 1961 → 1972, UserData.Tests 189 → 197, App.Tests 302 → 310, E2E.Tests 54 → 55. Written first against members
  without effect: 11 failed in Core, 8 in App, the store's too; one new Core test was itself wrong and was fixed (it cleared before the
  correction). Whole suite 4901 in 11 projects, none failed or skipped, on the dev machine.
- **Changed tests:** the three that fixed the size at 20 now set it (`CorrectionJournalTests`, `CorrectionFlowTests`,
  `JournalWindowCommandsTests`).
- **Looked at:** the journal and the General page rendered on the headless platform in Russian; no manual round in the real windows.
- **Stability self-check** (`docs/TEST-STABILITY.md` §1):
  - *Published is not idle:* the E2E test waits for the empty journal, the button's state and the next entry.
  - *Cold first paths:* its setup has the first, cold reading (`Correct`, `TypeUntilCorrected`).
  - *Leave the session as found:* each window is closed, each session stops its app.
  - *Failures name their cause:* the waits print the journal's and the session's state.
  - The others do not apply: the Core tests run on fake time, and no test holds a time budget.
- **Repeated runs** (§2): the changed classes of Core.Tests, UserData.Tests and App.Tests 10 of 10 each locally, beside each other;
  at `cbb380f`, 50 `windows-latest` runs each, 0 failures: `JournalTests` ([51264071684](https://github.com/AlexLikholay/lang-switcher/actions/runs/51264071684)); App.Tests' journal,
  settings, configuration and text classes ([51264077262](https://github.com/AlexLikholay/lang-switcher/actions/runs/51264077262)).
- **EvalHarness gates:** in CI, all five quality gates and the perf gate pass; thresholds unchanged.
- **CI:** [run 51264054827](https://github.com/AlexLikholay/lang-switcher/actions/runs/51264054827) (push) on `cbb380f`: all 9 jobs green; on `windows-latest` 4901 tests in 11
  projects, on `ubuntu-latest` 3850 in 8, none failed or skipped.
- **Open for later tickets:** none.
- **Dates (decision of the user, 2026-12-23):** a row of another day shows its date before the time (`20 December, …` in the UI's
  language), as 500 corrections can span days. It is read anew whenever the journal is published, so a window left open past midnight
  shows it from the journal's next change on. `JournalViewModelTests.ARowOfAnotherDay_…` (3 cases, failed first); App.Tests 313.
