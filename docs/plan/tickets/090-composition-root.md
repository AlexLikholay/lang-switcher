# 090 — Composition root and lifecycle [win]

| Field | Value |
|---|---|
| Milestone | M7 — App, UI, onboarding |
| Environment | `windows-local` |
| Size | M |
| Status | Todo |
| Blocked by | 015, 026, 031, 046, 060, 061, 070, 071, 072, 073, 074, 075 (077 not needed: ADR-0034) |
| Blocks | 091, 098, 100 |

## Goal
`App` becomes the single composition root of the real product: threads, wiring, data loading, fail-open startup and shutdown, diagnostics, autostart — replacing the tracer host.

## Scope
**In**
- Single instance per user (named mutex).
- Threads (ADR-0016): hook, engine, platform worker; UI thread placeholder (Avalonia arrives in 091).
- Load packs (missing/invalid → `Degraded` for that language), `thresholds.json`, `app-profiles.json`, `settings.json`, user store; wire every port.
- Fail-open initialisation: any failure → `Degraded` or pass-through; input is never blocked.
- Clean shutdown (unhook, flush user-store writes).
- Autostart toggle via `HKCU\Software\Microsoft\Windows\CurrentVersion\Run`.
- Content-free diagnostics log in `%LOCALAPPDATA%\LangSwitcher\logs` with rotation.
- Remove the tracer-only rules of 015 (allowlist, hard-coded lexicon).
- Crash handling per ADR-0029: exclude the process from Windows Error Reporting at startup; no .NET runtime dumps; unhandled exceptions logged content-free (type, stack trace, versions, engine state — never the message).
- **Privacy sentinel test** (E2E): type a unique sentinel word through the full app (auto-correction, undo, manual conversion), then scan every file under the data directory and the app's temp files: the sentinel must not appear, except in user-data records the test explicitly created (ADR-0027).
- Cold-start measurement (process start → hook installed).
- **From 015:** the tracer-only code to remove is marked "Tracer-only (ticket 015": `App/Program.cs` (the console host), `App/Tracer/` (`TracerHost`, `TracerLexicon`, `TracerAllowlist`, `AllowlistedInjector`, `LatencyLog`), `ForegroundProcessWatcher` in Platform.Windows (070's provider replaces it) and their tests (`App.Tests/Tracer`, `ForegroundProcessWatcherTests`); the E2E tests (`TracerHostTests`, `TracerSession`, `ThrowingLexicons`) move onto the composed app, which they run in the test process with a source that takes test input. App is a console application until 091. The host's rules to keep: the engine on a thread of the host's, and pass-through (the gate disarmed) once the engine stops.
- **From 021:** the engine's constructors take an `IFocusContextProvider` (070's); the tracer host passes `TracerFocus` (`App/Tracer`, tracer-only, with its tests in `App.Tests/Tracer`), which goes with the tracer.
- **From 023:** the engine's constructors take an `IUserStore` and the enabled languages; the tracer host passes `TracerUserData` (`App/Tracer`, tracer-only: no data, keeps nothing, with its tests in `App.Tests/Tracer`) and the languages of `TracerLexicon` (en, ru), which go with the tracer. Wire 060's store and 061's enabled languages.
- **From 024:** the engine's constructors take a `Thresholds` after the enabled languages, null refused: read `thresholds.json` with `Thresholds.Parse` (an `InvalidDataException` names the member at fault; a missing or invalid file → `Degraded`). The tracer host reads it with `TracerThresholds` (`App/Tracer`, tracer-only, with its test in `App.Tests/Tracer`) from `thresholds/` next to the app, where App.csproj copies `data/thresholds/thresholds.json`; it goes with the tracer, and so do `TracerLexicon`'s character model and frequency class.
- **From 029:** compose the engine with the constructor that takes `ISelectionReader` and `IClipboardBridge` (072's); the tracer host keeps the one that reads no selection.
- **From 030:** the 13-argument `Engine` constructor takes an optional `EngineSettings` last (null: `EngineSettings.Default`, every optional rule off); pass the settings the store holds (061, 093). The engine reads them once, when it is created.
- **From 026:** both `Engine` constructors take an `ITextVerifier` after the injector (null refused). The tracer host passes `TracerVerifier` (always `Unavailable`) and wraps the keyboard source in `TracerKeyboard`, which records the arming the engine publishes for `TracerHost.IsArmed`; the composition root replaces both with the platform verifier (071) and the plain source. The engine now arms and disarms the gate itself.
- **From 070:** compose `WindowsFocusContextProvider(diagnostics)` (it starts two threads and its WinEvent hooks in its constructor; dispose it after the engine stops). The engine subscribes to `Changed` and then reads `Current`, which the provider requires: its first classification may come before the subscription. Remove `ForegroundProcessWatcher` with the tracer. Log the `FocusDiagnostic` counts (`UiaUnavailable`, `ReadFailed`, `DeadlinePassed`, `HandlerFault`, `ChangeFoundByPolling`) and `FocusMetric.Classification`.
- **From 071:** compose `new WindowsTextVerifier(focusProvider)` in place of `TracerVerifier` (it reads through the same provider, so create it after the provider and stop using it once the provider is disposed: it then answers `Unavailable`). Log the `VerificationDiagnostic` counts (`Busy`, `NotReadable`, `FocusMovedOn`, `ReadFailed`, `NoCaretRange`, `SelectionNotEmpty`, `ReadAgain`, `DeadlinePassed`).
- **From 072:** compose the engine with `new WindowsSelectionReader(focusProvider)` and `new WindowsClipboardBridge(diagnostics)` (its own STA thread; dispose it when the engine stops, after a late copy's watch of up to 500 ms), and give `WindowsTextInjector` the keyboard source as before. Log the `SelectionDiagnostic`, `ClipboardDiagnostic` and `ClipboardMetric.Copy` counts; `KeyboardHookDiagnostic.InjectionRefusedLineBreak` is internal, as the hook's other diagnostics.
- **From 031:** pass the app profiles in `EngineSettings.Profiles` (`AppProfiles.WithUserOverrides(overrides from 061, sink)`; the built-ins are embedded in Core, nothing to copy next to the app). The tray follows `Engine.State` and `Engine.StateChanged` (raised on the engine thread: marshal it to the UI thread) and calls `Engine.Pause()` / `Engine.Resume()`. `Degraded` comes from an enabled language without a pack, found when the engine starts; an invalid thresholds file is still 090's to treat as `Degraded`, as the engine cannot be created without thresholds.
- **From 040:** load the packs with `PackLexiconProvider.Load(pathsByLanguage, sectionReaders, diagnostics)`, keep it for the process's lifetime (disposing it unmaps the packs) and surface `LoadFailures` (a rejected pack leaves its language `Degraded`).
- **From 042:** the production section readers are `new PackSectionReaders()` (lexicon and character model over the mapped sections): pass them to `PackLexiconProvider.Load`.
- **From 060:** create the store with `SqliteUserStore.Open(dataDirectory, diagnostics, TimeProvider.System)`, the
  data directory `%LOCALAPPDATA%\LangSwitcher\` (`Environment.SpecialFolder.LocalApplicationData`); it creates the
  directory and never throws for the database (a corrupt or newer database is set aside, an unavailable one leaves it in
  memory: `UserStoreDiagnostic`, content-free). Pass it to the engine for `TracerUserData`, keep it for the process's
  lifetime and `Dispose` it at shutdown, after the engine stopped, so that queued writes are persisted. Opening reads
  the whole database on the calling thread, and may wait up to 1 s for a database another process holds locked.
- **From 046:** the real packs (`<language>.lspack`) come from CI's `language-packs` artifact or `LangPackBuilder build`; loaded through the provider each takes 4–17 ms (Release, file in the OS cache) and maps its whole file (2.8, 7.9 and 10.3 MB for en, ru, uk: the body checksum reads every page), with about 10 KB of managed heap (`docs/packs/README.md`). Packs ship in the installer with 100.
- **From 061:** open the settings with `SettingsStore.Open(dataDirectory, diagnostics, TimeProvider.System)` (same data directory as the user store; never throws for the file: `SettingsDiagnostic`, content-free). Hand the engine `new HashSet<string>(Current.EnabledLanguages)` and `EngineSettings { RetroactivePairCorrection, Profiles = AppProfiles.WithUserOverrides(Current.ProfileOverrides, sink) }`; the autostart toggle reads `Current.Autostart`.

- **From 062:** the diagnostics log goes in `Path.Combine(dataDirectory, UserDataEraser.LogsDirectoryName)` (`logs`).
  "Delete all my data" (`UserDataEraser.DeleteAll(dataDirectory, userStore, settingsStore)`) deletes that folder: close
  the log file before the call and open a new one after it (Windows refuses to delete an open file; such a file is
  counted in `DeleteAllResult.EntriesLeft`). The stores need no reopening: they go on, empty and at the defaults.
- **From 073:** create `new WindowsLayoutService()` first (it reads the layout list every 250 ms: dispose it after the
  engine stops) and make the keyboard source with it, `new WindowsKeyboardSource(diagnostics, layouts)`, which reports its
  layout changes among the keys and raises them through `layouts.Changed` (one source per service); pass the same service
  to the engine. The source also installs the mouse hook. `WindowsLayoutService.InstalledChanged` tells when `Installed`
  was replaced (the engine needs nothing: it reads `Installed` at each decision). Log
  `KeyboardHookDiagnostic.InjectionRefusedMouseDown` with the hook's other diagnostics.
- **From 074 (ADR-0040):** hotkeys reach the engine through the keyboard source, not as engine commands: assign the chords
  with `keyboard.SetHotkeys(bindings)` from `UserSettings.Hotkeys` (each assigned chord as a `KeyChord`: Ctrl, Alt, Shift,
  Win and the key's scan code, its physical place, e.g. `K` → `0x25`; `Pause` → `0x45`), again on `SettingsStore.Changed`.
  `ManualConversionTrigger.Pause` is the binding `(Hotkey.ManualConversion, KeyChord(None, 0x45))` with
  `EngineSettings.ManualConversionKey = null`; `DoubleRightCtrl` and `DoubleRightShift` are `ManualConversionKey`
  `RightCtrl` / `RightShift` with no binding; pass `DoubleTapInterval` as `EngineSettings.DoubleTapInterval`. The engine
  reads its settings once, when it is created, so a changed trigger or interval needs a new engine (or a later ticket's
  live update); the bindings change live. The tray keeps calling `Engine.Pause()` / `Resume()` / `AddLastWordToDictionary()`.
- **From 075 (decision of 2026-12-13):** the keyboard source warms its own callbacks before the hooks are installed; the
  other cold first paths are this ticket's start order (or 100's publish mode): warm the decision path before the engine
  arms the gate (006: first decision 45–105 ms on `windows-latest`), the text read path (007: first read 30–58 ms, past the
  verifier's 30 ms) and the UIA client (008: 201 ms to create) before the first focus is classified; measure each after a
  start against another process. Log the `KeyboardHookDiagnostic` counts `HooksReinstalled` and `HookReinstallFailed` and
  the `KeyboardHookMetric` timings the hook thread reports every minute (`KeyboardCallbackP99`, `KeyboardCallbackMax`,
  `MouseCallbackP99`, `MouseCallbackMax`). Keep the runtime's GC defaults (workstation, background GC, latency mode
  `Interactive`): no GC setting in `App`.

**Out:** tray and windows (091+).

## References
ARCHITECTURE §3, §4, §8, §9, §11.2; ADR-0011, ADR-0016, ADR-0017, ADR-0023, ADR-0027, ADR-0029.

## Projects and interfaces
`App`, `App.Tests`, `E2E.Tests`.

## Acceptance criteria
- [ ] A second instance exits immediately; the first keeps running.
- [ ] Cold start < 1.5 s on the dev machine (value recorded).
- [ ] Empty packs folder → app runs `Degraded`, typing unaffected (E2E).
- [ ] Invalid `thresholds.json` → `Degraded`, typing unaffected.
- [ ] Process killed → no hook remains (OS cleanup), restart works.
- [ ] Privacy sentinel test green.
- [ ] WER exclusion is registered for the executable; a forced crash (test-only switch) after typing the sentinel leaves no dump in the WER folders or `%LOCALAPPDATA%\CrashDumps`, and the crash log entry has type and stack trace but no message and no sentinel.
- [ ] No tracer-only code remains (search documented in the report).

## Test plan
`App.Tests` (composition, failure injection), `E2E.Tests` `RequiresDesktop` (startup, privacy sentinel, degraded paths); measurements.

## Definition of Done (CLAUDE.md)
- [ ] Acceptance criteria restated, tests listed, task list created
- [ ] Tests written first and observed failing for the right reason
- [ ] Smallest change that makes them pass
- [ ] `dotnet build -warnaserror` and `dotnet test` fully green on Windows incl. `RequiresDesktop`
- [ ] EvalHarness gates: run and green (no engine change expected)
- [ ] Self-review against this ticket, ARCHITECTURE and CLAUDE.md; no dead code or untracked TODOs
- [ ] Docs updated (RISKS R18, ticket status, ROADMAP board); commit message references `#090`
- [ ] Report: what was done, test counts, cold start, deferred items, open questions
