# 090 — Composition root and lifecycle [win]

| Field | Value |
|---|---|
| Milestone | M7 — App, UI, onboarding |
| Environment | `windows-local` |
| Size | M |
| Status | Done |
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
- [x] A second instance exits immediately; the first keeps running. `AppProcessTests.ASecondInstance_ExitsAtOnce_AndTheFirstKeepsRunning` (exit code 2, the first stops with 0); `SingleInstanceTests` (taken, refused, abandoned).
- [x] Cold start < 1.5 s on the dev machine (value recorded): with the real packs (en, ru, uk), process start to hooks installed, Debug 362–378 ms, Release 312–318 ms, the first start with the files cold 803 / 890 ms (5 starts each); with the fixture packs in the E2E test 306–332 ms. `AppProcessTests.TheColdStart_IsMeasured_…` (asserted on the dev machine, reported on CI).
- [x] Empty packs folder → app runs `Degraded`, typing unaffected (E2E). `AppHostTests.AnEmptyPacksFolder_RunsDegraded_AndTypingIsUnaffected`.
- [x] Invalid `thresholds.json` → `Degraded`, typing unaffected. `AppHostTests.AnInvalidThresholdsFile_RunsDegraded_…` (manual conversion still works), `AppDataTests`, `EngineStatesTests.UnavailableThresholds_*`.
- [x] Process killed → no hook remains (OS cleanup), restart works. `AppProcessTests.AKilledApp_LeavesNoHook_AndARestartWorks`.
- [x] Privacy sentinel test green. `PrivacySentinelTests` (corrected, undone, converted manually; the data directory and the temp files written meanwhile hold the sentinel only as the undo's exception, a key sequence in `user.db`).
- [x] WER exclusion is registered for the executable; a forced crash (test-only switch) after typing the sentinel leaves no dump in the WER folders or `%LOCALAPPDATA%\CrashDumps`, and the crash log entry has type and stack trace but no message and no sentinel. `AppProcessTests.AForcedCrash_…` (also: the Application event log holds neither).
- [x] No tracer-only code remains (search documented in the report): `git grep -n -i "tracer"` in `src/`, `tests/` and `tools/` finds no tracer code: only ticket 014's name for its engine slice (`Engine`'s remarks, `EngineOnTheFakePlatformTests`, `ReplacementPlanTests.Constructor_KeepsTheTracerPlan`) and history in comments (two Core tests that arm the gate "as the tracer host of ticket 015 did", the LanguagePacks.Tests project file's CI run of 2026-12-04); in `docs/` only the history (tickets 014–075, RISKS, spikes, ARCHITECTURE's note that 090 replaced it) and CONTEXT's "it replaced the tracer host".

## Test plan
`App.Tests` (composition, failure injection), `E2E.Tests` `RequiresDesktop` (startup, privacy sentinel, degraded paths); measurements.

## Definition of Done (CLAUDE.md)
- [x] Acceptance criteria restated, tests listed, task list created
- [x] Tests written first and observed failing for the right reason (Core: `Active` instead of `Degraded`; App: classes written with their tests, each guarded behaviour checked by a mutation that its test caught, below)
- [x] Smallest change that makes them pass
- [x] `dotnet build -warnaserror` and `dotnet test` fully green on Windows incl. `RequiresDesktop`
- [x] EvalHarness gates: run and green (no engine change expected): the engine's decisions are unchanged except with `Thresholds.Unavailable`, which no gate uses; CI's quality and perf gates (below)
- [x] Self-review against this ticket, ARCHITECTURE and CLAUDE.md; no dead code or untracked TODOs
- [x] Docs updated (RISKS R18, ticket status, ROADMAP board); commit message references `#090`
- [x] Report: what was done, test counts, cold start, deferred items, open questions

## Implementation notes (2026-12-17)
- **Decisions of the user (2026-12-17)**, asked before the tests were written:
  - *Missing or invalid thresholds:* Core gains `Thresholds.Unavailable` (every weight 1, every threshold `double.MaxValue`, which no score reaches); an engine given it is `Degraded` through its own state machine, so the tray reads `Engine.State` alone. Nothing is corrected or hinted automatically; manual conversion works.
  - *Test-only switches:* a hidden `--test` in every build (with `--data-dir`, `--packs-dir`): test input taken as typed, stdin commands `stop` and `crash <text>`, a mutex of the data directory's own, autostart left alone.
  - *Warm-ups:* the decision path now, on a throwaway engine; the read path and the UIA client measured (below) and left to 100.
  - *An engine run that ends with a fault:* the app stops cleanly (exit code 1), as the tracer did.
- **Read from the docs, not decided anew:** single instance per Windows session (`Local\`); autostart follows the setting (on: the quoted executable in `Run` as `LangSwitcher`; off: that value removed, others left); packs in `packs\` next to the app (040); the log's format and rotation (1 MiB, five files, a summary every 10 minutes); a platform part that cannot start ends the start (pass-through: no hook stays).
- **Design** (App unless said; ARCHITECTURE §4.1, §9):
  - `AppOptions` (paths, test mode), `AppData` (settings, user store, thresholds, packs; fail-open), `EngineConfiguration` and `HotkeyBindings` (settings → `EngineSettings`, chords → `KeyChord` by scan code, Pause → binding), `AppHost` (start order, engine thread, shutdown, `DeleteAllMyData`, live hotkeys and autostart on `SettingsStore.Changed`), `AppProcess` (mutex, log, WER, crash handler, signals, test commands, exit codes), `Autostart`, `SingleInstance`, `DecisionWarmUp`, `Diagnostics/DiagnosticsLog` (allocation-free counters and histograms per enum type, events, rotation, close/open), `Diagnostics/CrashReport`.
  - Core: `Thresholds.Unavailable`, `Thresholds.IsUnavailable`; the engine degrades on it when it starts.
  - Platform.Windows: `WindowsErrorReporting.Exclude` (`WerAddExcludedApplication`, per user), `InternalsVisibleTo` App (the classifier for test input), `WindowsKeyboardSource.Arming` (internal: the arming published last, for the E2E sessions); `ForegroundProcessWatcher` removed.
  - Tracer removed: `App/Tracer` (host, lexicon, allowlist, injector check, latency log, focus, keyboard, thresholds, user data, verifier), `App.Tests/Tracer`, `ForegroundProcessWatcher` and its tests, the E2E `TracerHostTests`/`TracerSession` (moved onto the composed app: `AppHostTests`, `AppSession`).
- **Found while testing:**
  - *The runtime's report of an unhandled exception quotes its message in Windows' Application event log* (checked by a mutation: without the app's own `Environment.FailFast` the crash test found the message there). The crash handler writes its content-free record, then ends the process with `FailFast` and a fixed message: the event log holds that message only.
  - *Verification right after a burst of keys waits for the Edit control:* in the test process an idle read takes 2–4 ms (Edit, Edit on its own thread, RichEdit; 20 reads each), but at a Space sent in the same batch as the word's letters 16–32 ms, past the 30 ms deadline in 1 of 5 runs (`VerifyUnavailable`, the word left as typed: safe). The E2E sessions now send a word's Space once the window shows its letters (`AppSession.Type`); the test of keys typed during a hold types those keys in a burst (`TypeBurst`).
  - *The first decision after a start against another process* is still 30–39 ms with the warm-up (warm-up 35–38 ms with the fixture packs, 64–78 ms with the real ones; every later decision 0.2–0.9 ms); reading the current layout once more at the start changed nothing and was removed. The first verification after a start was 7.5–9 ms, inside its 30 ms. Both are 100's to measure again in the publish mode.
- **Checked by mutations** (each reverted): the crash record with the message (3 failures), autostart off not removing the value (1), an abandoned mutex refused (1), rotation not deleting the oldest file (1), no `FailFast` in the crash handler (the crash test, on the event log).
- **Tests:** Core.Tests 1539 (+4: `EngineStatesTests.UnavailableThresholds_*`, `ThresholdsUnavailable_*`); App.Tests 90 (was 67, tracer tests removed: `AppOptionsTests` 9, `HotkeyBindingsTests` 30, `EngineConfigurationTests` 9, `AppDataTests` 14, `DiagnosticsLogTests` 12 + allocation 1, `CrashReportTests` 3, `AutostartTests` 5, `SingleInstanceTests` 2, `DecisionWarmUpTests` 4, smoke 1); E2E.Tests 25 (was 16: `AppHostTests` 19, `PrivacySentinelTests` 1, `AppProcessTests` 4, smoke 1; all `RequiresDesktop` but the smoke test); Platform.Windows.Tests 657 (−3, `ForegroundProcessWatcherTests`). Shared test support in `tests/Shared/App` (fixture packs built by the packs' builders, a recording sink, temporary directories).
- **Stability self-check** (`docs/TEST-STABILITY.md` §1), new and changed tests:
  - *Start before subscribe / published is not idle:* the sessions wait for the classification to settle (`CanReadText`) and for the arming the engine publishes, then for the verifier's warm-up read to end (`IsUiaThreadAtWork`).
  - *Timing bounds run alone:* E2E.Tests run `Alone`; the cold-start bound is asserted on the dev machine only (RISKS R22); the allocation test is in a non-parallel collection.
  - *Cold first paths:* the sessions warm the first text read, unmeasured; the product's first decision and read after a start are measured in `AppProcessTests` (above).
  - *Leave the session as found:* layouts as `TracerSession` did; child processes killed when disposed; autostart tests on a key of their own under `HKCU\Software\LangSwitcher.Tests`; the test mode never touches `Run`.
  - *Failures name their cause:* the sessions print their content-free state (foreground, arming, engine run and state, focus, layouts, collections, machine activity, every count and duration); child-process waits print the app's output.
  - *Fakes keep their own time, no build residue, spread repeats, record before publish:* not applicable (no fake clock waits, no medians, no new publications).
- **Full runs on the dev machine** (4 of `dotnet test`, 5 more of E2E.Tests alone): 4052 tests in 11 projects. The last full run before the commit failed one test this ticket does not touch, `WindowsClipboardBridgeTests.TheSelection_IsCopied_…(richEdit: True)` ("0 copies within the deadline", the bridge counted `NothingCopied`; no collection, no gap over 17.3 ms): ticket 008's cold first RichEdit copy (110–314 ms after Ctrl+Insert against the 100 ms deadline), warmed by the test since 008 and seen 0 of 100 times there; the other three full runs passed it. E2E.Tests passed its last three runs in a row after the change of `AppSession.Type` (above).
- **Found by the first CI run** ([run 50172414061](https://github.com/AlexLikholay/lang-switcher/actions/runs/50172414061) on `206c467`, green, every job): `DecisionWarmUpTests` (4) were skipped on `windows-latest`, which has no Russian layout installed; they now read US and Russian from the committed layout-map snapshots (App.Tests references Platform.Fake, which only App itself may not).
- **Repeated runs** (`docs/TEST-STABILITY.md` §2): [flake-rate run 50172413971](https://github.com/AlexLikholay/lang-switcher/actions/runs/50172413971) (100 `windows-latest`, 40 `ubuntu-latest` runs of the solution at `206c467`) found, besides the four skipped warm-up tests: `PrivacySentinelTests` 8 of 100 (the Backspace came before the engine opened the undo window: the text shows the correction before the layout switch, which comes first; the test now waits for undo pending), `AppProcessTests.AForcedCrash_…` 4 of 100 (`Assert.Empty` on the files written since the start under the WER folders and `CrashDumps`, which did not name them: **cause not named**; the assertion now lists each file and its size), and `WindowsTextVerifierTests.CyrillicText_IsReadExactly(richEdit: True)` 1 of 100 (not touched by this ticket; ticket 007's cold RichEdit read). After the fixes [flake-rate run 50177889336](https://github.com/AlexLikholay/lang-switcher/actions/runs/50177889336) (50 `windows-latest`, 20 `ubuntu-latest` runs of the solution at `2ed790b`): 0 failures. The crash test's 4 of 100 are open until a failure names its files (RISKS R18).
- **CI:** [run 50177839781](https://github.com/AlexLikholay/lang-switcher/actions/runs/50177839781) (push) on `2ed790b`: every job green (both test jobs, packs, five quality gates, perf gate); on `windows-latest` 4052 tests in 11 projects (App.Tests 90, E2E.Tests 25, `Platform.Windows.Tests` 657), on `ubuntu-latest` 3280 in 8, none failed or skipped.
- **Known limitations** (each owned by the ticket named): the engine's settings (trigger, interval, typo mode, languages, profiles) apply at the next start, the chords and autostart live (093); a machine whose administrator turned on WER's `LocalDumps` may still collect a dump (Windows documents them apart from WER; 104's release notes); the console host (091 makes App a Windows application).
- **Open for later tickets** (also noted there): 091 (WinExe; `AppHost` and `AppProcess` are its host), 093 (live engine settings), 096 ("Delete all my data" is `AppHost.DeleteAllMyData`), 098 (the composed app with real packs: copy the `language-packs` artifact to `packs\`), 100 (packs next to the app; first decision and read after a start in the publish mode), 104 (sentinel on the installed build; `LocalDumps`).
