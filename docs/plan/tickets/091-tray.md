# 091 — Tray icon, states, menu, localisation [win]

| Field | Value |
|---|---|
| Milestone | M7 — App, UI, onboarding |
| Environment | `windows-local` |
| Size | M |
| Status | Done |
| Blocked by | 090 |
| Blocks | 087, 092, 093, 097, 100 |

## Goal
The Avalonia tray shell: current language and engine state at a glance, correction feedback, the main menu, and the localisation infrastructure (EN/RU/UK).

## Scope
**In**
- Avalonia added to `App` (MVVM, compiled bindings; AOT/trim-friendly); `TrayIcon`.
- Icons per state (`Active`, `Paused`, `Excluded`, `PasswordField`, `Unsupported`, `Degraded`) and current language; brief flash on correction; optional sound (setting).
- Menu: Pause/Resume, Add last word to dictionary, Journal, Settings, Exit.
- Resource files en/ru/uk; UI language from settings.
- Windows are unloaded when closed (memory target).

- **From 015:** `App` is a console application (`OutputType Exe`) for the tracer host; the tray makes it a Windows application (`WinExe`) again.
- **From 090:** the composed app is `AppProcess.Run` (mutex, diagnostics log, WER, crash handler, stop signals) around `AppHost` (data, platform, engine; `Engine.State`, `Engine.StateChanged` on the engine thread). The UI thread is the main thread, which `AppProcess` now parks on a wait for a stop or the engine's end: the tray takes its place and stops the host on Exit. The test mode's stdin commands need stdin, which a `WinExe` started by a test still has (redirected). The app's state includes `Degraded` for unavailable thresholds (`Thresholds.Unavailable`) and for packs that did not load (`AppHost.PackFailures`).
- **From 073:** the current language to show follows `ILayoutService.Changed` (every change of the current layout: the
  user's, the engine's, and a foreground change that brings another layout; raised off the hook thread, marshal it to the
  UI thread) and `WindowsLayoutService.InstalledChanged` (the layout list changed).
- **From 028:** the tray menu's "Add last word to dictionary" calls `Engine.AddLastWordToDictionary()` (any thread; an engine input). The engine keeps the last word apart from the token buffer, so the menu's own click and focus change do not lose it.

**Out:** journal and settings windows (092–096); onboarding (097).

## References
ARCHITECTURE §4.2, §10, §11.2; ADR-0001, ADR-0015, ADR-0023.

## Projects and interfaces
`App` (tray, view models, resources), `App.Tests`.

## Acceptance criteria
- [x] View-model tests: every engine state maps to its icon and tooltip; language changes update the icon. `TrayViewModelTests`; the pictures `TrayIconImagesTests`, the XAML's bindings `TrayMenuTests`, the running app `AppTrayTests`.
- [x] Resource completeness test: every key exists in en, ru and uk; no hard-coded UI strings (analyzer or test). `UiTextsTests`, `NoHardCodedTextTests`.
- [x] Memory, tray only: private working set < 80 MB after 30 s idle and a full GC with 3 packs loaded (ADR-0023 definition; value recorded): 13.3 MB (Release, real packs; RISKS measurements). `AppTrayTests.TheTrayAlone_StaysWithinItsMemoryBudget` holds every run to it with the fixture packs (12–14 MB).
- [x] Manual: icons legible on light and dark taskbars; menu items work. With the user, 2026-12-19 (below).

## Test plan
`App.Tests` (view models, resources); memory measurement; manual checklist.

## Definition of Done (CLAUDE.md)
- [x] Acceptance criteria restated, tests listed, task list created
- [x] Tests written first and observed failing for the right reason
- [x] Smallest change that makes them pass
- [x] `dotnet build -warnaserror` and `dotnet test` fully green on Windows incl. `RequiresDesktop`
- [x] EvalHarness gates: n/a
- [x] Self-review against this ticket, ARCHITECTURE and CLAUDE.md; no dead code or untracked TODOs
- [x] Docs updated (RISKS R17, ticket status, ROADMAP board); commit message references `#091`
- [x] Report: what was done, test counts, memory, deferred items, open questions

## Implementation notes (2026-12-19)
- **Decisions of the user (2026-12-19):** the label is the BCP-47 code for every language (`UK`, not `UA`); Journal and Settings stay in the menu, disabled until 092 and 093; the correction sound is a typewriter key of the app's own, after Windows' default sound was refused in the manual round (it says that something went wrong).
- **Design** (ARCHITECTURE §4.1, §10): Core gains `Engine.Corrected`; Platform.Windows `CorrectionSound`, `ForegroundWindow`, `WindowsLayoutService.AdoptCurrent`; App `Localization/` (`TextKey`, `UiTexts`), `Resources/Strings*.resx`, `Tray/` (`ITrayHost` and `AppTrayHost`, `TrayViewModel`, `TrayIconLook`, `TrayIconPalette`, `TrayIconDrawing`, `TrayIconImages`, `TrayApplication.axaml`, `TrayUi`) and `app.manifest` (per-monitor DPI awareness). `AppProcess` lost its console signals: a Windows application gets none.
- **Packages:** Avalonia 12.2.2 (`Avalonia`, `.Win32`, `.Skia`, `.HarfBuzz`, `.Themes.Fluent`; `.Headless` for tests), CommunityToolkit.Mvvm 8.4.2, all MIT. `Avalonia.BuildServices`, which comes with them, reports every build to avaloniaui.net; its README lets a build without an Avalonia licence opt out, and `Directory.Build.targets` replaces its target with an empty one for the whole repository.
- **"Windows are unloaded when closed":** the app has no window yet but the menu, which Avalonia closes; 092 and 093 carry the criterion for theirs.
- **Found in the manual round (fixed):**
  - The label touched the tile's edge: two units are now free on either side.
  - With the menu open the icon showed the system's default layout: the menu is a window of the app with a layout of its own. The icon now keeps the last app's language while the taskbar or the menu is in the foreground, and the UI thread takes the user's layout over, so that Windows' own indicator keeps it too while the menu is open.
  - Left to Windows: with "a different input method for each app window" on (the user's setting), Windows' indicator shows Explorer's layout while the taskbar has the focus, also for a moment on the way to the menu. Changing Explorer's layout would go against that setting.
- **Found in the manual round, about the engine (not this ticket's, for the user to decide):**
  - A word selected and deleted with one Backspace, then typed again, stays as typed: the buffer cannot tell that Backspace from one that joins the next keys to text it never saw, so the token is incomplete (ticket 021, decision of 2026-12-01).
  - One undo records an exception for good (ADR-0013, ADR-0014); the user would rather have it after a repeated undo. A new decision needs an ADR.
  - A word added to the user lexicon is eligible but still needs `T_act`: the boost of 10 alone is under 10.75, so a word of no plausible letters stays as typed (`InsufficientEvidence`).
- **Tests:** Core.Tests 1545 (+6, `CorrectedEventTests`); App.Tests 187 (+97); Platform.Windows.Tests 658 (+1); E2E.Tests 29 (+4, `AppTrayTests`); 4160 in 11 projects, none failed or skipped, on the dev machine.
- **Checked by mutations** (each reverted): a Russian key missing (6 failures), a literal header in the XAML (1), the paused icon without its mark (1), the tray's foreground ignored (2), `Engine.Corrected` never raised (4).
- **Stability self-check** (`docs/TEST-STABILITY.md` §1):
  - *Start before subscribe:* the view model subscribes, then reads the state (`TheStateBeforeTheTray_IsShown_WithoutAChange`).
  - *Published is not idle:* `AppTrayTests` waits for each change it asserts; the headless tests run the dispatcher's jobs before they look.
  - *Fakes keep their own time:* the flash and the re-reading run on `FakeTimeProvider`.
  - *Timing bounds run alone:* E2E.Tests run `Alone`; the memory budget is no time bound, and its 30 s are the idle time ADR-0023 names.
  - *Leave the session as found:* the app's process is stopped, its icon gone; the layout test uses a thread of its own.
  - *Failures name their cause:* the waits print the session's state or the app's windows.
  - The headless session completes its work on its own UI thread: the fixture leaves that thread before a test goes on, or the last test would wait for the session on the session's thread (a hang, seen once).
  - *Cold first paths, allocation counts, build residue, spread repeats, record before publish:* not applicable.
- **Repeated runs** (`docs/TEST-STABILITY.md` §2), at `dda5fa1`, 50 on `windows-latest` each, 0 failures: `App.Tests` whole ([50505678993](https://github.com/AlexLikholay/lang-switcher/actions/runs/50505678993)); `AppTrayTests` and `AppProcessTests` ([50505682043](https://github.com/AlexLikholay/lang-switcher/actions/runs/50505682043)). `CorrectedEventTests` 10 of 10 locally.
- **CI:** [run 50505678522](https://github.com/AlexLikholay/lang-switcher/actions/runs/50505678522) (push) on `dda5fa1`: every job green (both test jobs, packs, five quality gates, perf gate); on `windows-latest` 4160 tests in 11 projects, on `ubuntu-latest` 3286 in 8, none failed or skipped. Tray-only memory there 13.4 MB (fixture packs, Debug).
- **Open for later tickets** (also noted there): 087, 092, 093, 100.
