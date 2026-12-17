# 091 — Tray icon, states, menu, localisation [win]

| Field | Value |
|---|---|
| Milestone | M7 — App, UI, onboarding |
| Environment | `windows-local` |
| Size | M |
| Status | Todo |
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
- [ ] View-model tests: every engine state maps to its icon and tooltip; language changes update the icon.
- [ ] Resource completeness test: every key exists in en, ru and uk; no hard-coded UI strings (analyzer or test).
- [ ] Memory, tray only: private working set < 80 MB after 30 s idle and a full GC with 3 packs loaded (ADR-0023 definition; value recorded).
- [ ] Manual: icons legible on light and dark taskbars; menu items work.

## Test plan
`App.Tests` (view models, resources); memory measurement; manual checklist.

## Definition of Done (CLAUDE.md)
- [ ] Acceptance criteria restated, tests listed, task list created
- [ ] Tests written first and observed failing for the right reason
- [ ] Smallest change that makes them pass
- [ ] `dotnet build -warnaserror` and `dotnet test` fully green on Windows incl. `RequiresDesktop`
- [ ] EvalHarness gates: n/a
- [ ] Self-review against this ticket, ARCHITECTURE and CLAUDE.md; no dead code or untracked TODOs
- [ ] Docs updated (RISKS R17, ticket status, ROADMAP board); commit message references `#091`
- [ ] Report: what was done, test counts, memory, deferred items, open questions
