# 013 — SendInput injector + basic layout switch [win]

| Field | Value |
|---|---|
| Milestone | M1 — Tracer bullet & technical spikes |
| Environment | `windows-local` |
| Size | M |
| Status | Done |
| Blocked by | 004 |
| Blocks | 015, 017, 073 |

## Goal
Apply a `ReplacementPlan` atomically with `SendInput`, and switch the foreground window's layout with confirmation.

## Scope
**In**
- `ITextInjector.ApplyAsync`: one `SendInput` call with N × Backspace, the target text via `KEYEVENTF_UNICODE` (surrogate pairs handled), then the boundary re-emitted as a real key (Space/Enter/Tab); every event carries the correction marker; result reports inserted vs requested events. With a `heldGate` epoch the batch is sent only while that closing is still held, checked atomically against the gate watchdog; a stale epoch sends nothing and returns `GateTimeout` (contract of 004, ADR-0021).
- `ILayoutService.SwitchToAsync`: `PostMessage(WM_INPUTLANGCHANGEREQUEST)` to the foreground window; poll `GetKeyboardLayout` of the foreground thread until confirmed or timeout (≤ 50 ms); returns `false` on timeout, never throws; reads the "different input method for each app window" setting and documents behaviour for both values.
- `ILayoutService.Current` (010 left it `NotSupportedException`): the layout of the foreground thread, as the `LayoutId` of its `Installed` entry (ARCHITECTURE §5.2); the default value when it cannot be determined.

- **From 012:** the input gate lives on the hook thread (`InputGate`, the `HookThread`'s handler). Inject there too, as posted work (`HookThread.Post`), so that the injection is atomic with the watchdog and comes after the replays the engine asked for earlier; inject only under the *first* closing's epoch (a later closing's keys have not reached the target yet). After injecting the boundary, mark the closing key consumed, so that a forced opening does not replay it a second time. Foreign input passes while the gate is closed, ahead of the held keys: decide whether it must refuse the injection. `NativeMethods` already has `SendInput` and the `INPUT` structures (`SendInputReplayer`).

**Out:** fallback hotkey emulation (017/077); user-switch detection and list changes (073).

## References
ARCHITECTURE §5.5; ADR-0002, ADR-0009, ADR-0021.

## Projects and interfaces
`Platform.Windows` (`ITextInjector`, `ILayoutService.SwitchToAsync`), `Platform.Windows.Tests`.

## Acceptance criteria
- [x] `RequiresDesktop`: a test Edit containing `ghbdtn` + plan (6 backspaces, `привет`, Space) ends as `привет ` (read back via `WM_GETTEXT`). `WindowsTextInjectorTests.ApplyAsync_TurnsGhbdtnIntoPrivetAndASpace_InAnEdit`: `ghbdtn` typed as test input on US into an Edit control, the armed gate holds the Space, the plan is applied under its closing (26 of 26 events) and the gate opened without the closing key; the Edit reads `привет `.
- [x] Text containing `ʼ` (U+02BC), `ї`, `ґ` and a non-BMP character is injected exactly. `ApplyAsync_TypesTheApostropheYiGheAndACharacterOutsideTheBmp_Exactly`: `пʼять ґудзиків їжака 🦔` (U+1F994, a surrogate pair) reads back exactly. Unit: `CorrectionEventsTests.Of_SendsEachUtf16UnitOfACharacterOutsideTheBmp_AsAKeyOfItsOwn`.
- [x] Enter boundary in a multiline Edit produces a newline (real key semantics). `ApplyAsync_WithAnEnterBoundary_StartsANewLineInAMultilineEdit`: `привет\r\n` and the key typed after it on the new line. Unit: `Of_ReEmitsTheBoundaryAsARealKey` (Space, Enter, Tab by virtual key and scan code).
- [x] A second LL hook in the test sees every injected event with the correction marker. `ApplyAsync_EveryEventCarriesTheCorrectionMarker_AndTheSourceDoesNotReportThem`: a second hook, installed before the source and so called after it, sees the 26 events in order (6 × Backspace, `привет` as `VK_PACKET`, Space), each flagged injected with the correction marker; the source reports only the keys typed afterwards.
- [x] Switching the test window to the Russian layout is confirmed within 50 ms; an unreachable target returns `false` within the timeout. `WindowsLayoutServiceTests.SwitchToAsync_SwitchesTheForegroundWindowToRussian_ConfirmedWithin50Ms` (confirmed after 1.3–4.2 ms, `Current` then the Russian layout) and `SwitchToAsync_OfAWindowThatRefusesTheRequest_ReturnsFalseWhenTheTimeoutEnds` (`false` after 50.2–51.4 ms with a 50 ms timeout; since 2026-11-30 its 75 ms bound is asserted on the dev machine and reported on the CI runner, see the notes of that date); also `SwitchToAsync_ToTheActiveLayout_ReturnsTrueWithoutARequest`, `SwitchToAsync_ToALayoutThatIsNotInstalled_ReturnsFalseAtOnce`, `SwitchToAsync_WithANegativeTimeout_Throws`, `Current_IsTheLayoutOfTheForegroundWindowsThread`, `Current_OfALayoutLoadedAfterTheServiceWasBuilt_IsItsLayoutId`.

## Test plan
`RequiresDesktop` integration tests with a test window; unit tests for plan → `INPUT[]` translation (Windows-only project). No golden pairs.

## Definition of Done (CLAUDE.md)
- [x] Acceptance criteria restated, tests listed, task list created
- [x] Tests written first and observed failing for the right reason (44 new tests against skeletons: the 27 translation and gate tests and the 8 injector desktop tests with `NotImplementedException`, the 7 layout tests with 010's `NotSupportedException`, the 2 hook-thread tests on the old behaviour: posted work dropped when the quit overtook it, work taken after `Dispose`. The injector tests first failed for a wrong reason, the Edit control had not taken the focus; the test window was fixed before the implementation.)
- [x] Smallest change that makes them pass
- [x] `dotnet build -warnaserror` and `dotnet test` fully green on Windows incl. `RequiresDesktop`: 556 tests in 11 projects, none skipped (`Platform.Windows.Tests` 351, 33 of them `RequiresDesktop`); the desktop tests passed 6 more runs in Debug and Release; CI green on Linux and Windows ([run 46274816252](https://github.com/AlexLikholay/lang-switcher/actions/runs/46274816252): 351 of 351 `Platform.Windows.Tests` on `windows-latest`, `RequiresDesktop` included, none skipped)
- [x] EvalHarness gates: n/a
- [x] Self-review against this ticket, ARCHITECTURE and CLAUDE.md; no dead code or untracked TODOs
- [x] Docs updated (ARCHITECTURE §4.1, §5.5, §15, CONTEXT, the port docs of Platform.Abstractions, RISKS R4, R8, R9, R26 and measurements, tickets 015, 017, 020, 026, 027, 028, 073, 074, ticket status, ROADMAP board); commit message references `#013`
- [x] Report: what was done, test counts, switch latency, deferred items, open questions

## Implementation notes (2026-11-29)
- **Decisions (user, 2026-11-29)**, asked before the tests were written:
  - *Foreign input during a hold refuses the corrections until the gate holds nothing* (`NotInserted`; the engine then replays the boundary). It reached the target ahead of the held keys, so the text before the caret is not the plan's; a key held before it can also land next to a later closing's word, so the refusal lasts until the gate is empty, not only for the closings held at that moment. A key whose callback failed passes the same way and counts as foreign input.
  - *Also refused:* when the foreground window is not the one the closing key was typed in (a click into another application during the hold), and while Windows has Ctrl, Alt or Win down (a boundary typed with AltGr held: the Backspaces would be Ctrl+Alt+Backspace). The modifier check applies without a held gate too (manual conversion, 028/074): the same Backspaces would delete words.
  - The per-app setting was turned off for a few seconds to measure it (session only, restored).
- **Decided here** (refinements of the contract of 004, written into the port docs; no ADR changes): a plan sent under a closing takes the place of its closing key once any of its events reached the target, so no opening replays the key or its key-up, whatever `ReplayClosingKey` says, the watchdog's included (the boundary is never typed twice; the undo Backspace is consumed); with nothing inserted the key stays the gate's to replay. A closing held behind another gives `NotInserted` and stays held; a stale one (force-opened, opened, never issued) `GateTimeout`; after `Dispose`, `GateTimeout` under a closing (every closing was force-opened) and `NotInserted` without one. `SwitchToAsync` confirms at once for the active layout (no request), returns `false` at once for a layout not in `Installed`, and throws only for a negative timeout (added to the port's docs). `Current` names a layout installed after the snapshot by the §5.2 rule (the variant KLIDs are now read at construction even when no variant is installed), and is the default without a foreground window.
- **Measured before writing code** (a spike on the dev machine, Windows 11 26H2 build 10.0.26300.9974; numbers in the RISKS log):
  - `KEYEVENTF_UNICODE` into an Edit control: `ʼ`, `ї`, `ґ`, `Ї` and U+1F600 arrive exactly with one press and release per UTF-16 unit, as with paired surrogates; Enter by virtual key types `\r\n` in a multiline Edit; Tab is typed by a multiline Edit and ignored by a single-line one.
  - `WM_INPUTLANGCHANGEREQUEST` to a test window: confirmed on `GetKeyboardLayout` of the foreground thread after 1–3 ms (30 switches); posting it to the focused child Edit switches too; a window that does not pass it to `DefWindowProc` keeps its layout.
  - The per-app setting (`SPI_GETTHREADLOCALINPUTSETTINGS`, on on the dev machine): either value switches every thread of the target's process at once, so confirmation works the same. On: another process keeps its layout, also once it becomes active; a new thread starts with the default input method. Off: another process keeps its layout in the background (≥ 50 ms) and takes the new one when it becomes active; a new thread starts with it.
- **Design** (Platform.Windows):
  - `WindowsTextInjector` (public, `ITextInjector`) is built on a `WindowsKeyboardSource`: it translates the plan on the caller's thread (`CorrectionEvents`, pure: Backspace VK `08`/scan `0E`, the text per UTF-16 unit, the boundary as Space `20`/`39`, Enter `0D`/`1C` or Tab `09`/`0F` by virtual key and scan code as ADR-0030 replays keys that type no text, every event with the correction marker) and posts the injection to the hook thread (`WindowsKeyboardSource.InjectAsync`); its task completes off the hook thread.
  - `InputGate.Inject` makes the checks and the one `SendInput` call (through `ICorrectionSender`, `SendInputCorrectionSender`: the foreground window, `GetAsyncKeyState` of Ctrl/Alt/Win, `SendInput`), atomically with the watchdog. A closing records the foreground window when its key comes (one `GetForegroundWindow` call per closing, in the callback); input that passed ahead of held keys is remembered until the gate holds nothing; a replaced closing key is opened without the key. Diagnostics (content-free): `InjectionIncomplete`, `InjectionRefusedLaterClosing`, `InjectionRefusedForeignInput`, `InjectionRefusedForegroundChanged`, `InjectionRefusedShortcutModifier`.
  - `HookThread.Post` returns whether it took the work: work taken before the thread stops runs before the handler's `OnStopping` (the quit could overtake it before, and the work was dropped), later work is refused, so an injection never waits forever.
  - `WindowsLayoutService`: HKL ↔ id maps of the snapshot; `SwitchToAsync` posts the request to the foreground window and polls the foreground thread's layout about every millisecond on a `HighResolutionTimer` (012's `WatchdogTimer`, renamed, with `Wait`; a sleep would follow the 15.6 ms tick), on a thread-pool thread, the timeout counted from the call; `InputMethodPerAppWindow` reads the setting, and the remarks of `SwitchToAsync` record both values.
- **Tests:** `Platform.Windows.Tests` gains 44 (351 in the project): `CorrectionEventsTests` 8, `InputGateTests` 19 (injection), `HookThreadTests` 2, `WindowsTextInjectorTests` 8, `WindowsLayoutServiceTests` 7 (2 unit); 15 of them `RequiresDesktop`. Test infrastructure: `TestWindow` can hold a focused Edit control (single-line or multiline) read back with `WM_GETTEXT`, refuse layout requests and count them, and report its thread's layout; `FakeCorrectionSender` in `GateHarness`; `InstalledLayouts` (moved from `TemporaryKeyboardLayoutTests`). The switching tests restore the layout with a request, which every thread of the test process follows, and check that the session's layout list is as before.
- **CI:** [run 46274816252](https://github.com/AlexLikholay/lang-switcher/actions/runs/46274816252) (push) on `2b5093a`: both jobs green (Linux 50 s, Windows 100 s); on `windows-latest` all 351 `Platform.Windows.Tests` passed, the 33 `RequiresDesktop` ones included, so the injector and the switch work on the hosted runner too. There the per-app setting is off (Windows' default), on on the dev machine, so the switching tests passed under both values; measured there: the switch confirmed after 4.2 ms, the correction in 0.5 ms, a refusing window `false` after 50.6 ms.
- **Known limitations (documented, not tracked as risks):** focus moving inside the foreground window during the hold without a click (an application moving it itself) is not detected by the injector; between the foreground check and `SendInput` there are microseconds in which the foreground can still change; a `Partial` insertion (never observed) leaves the text unknown; console, UWP and elevated windows were not measured (017).
- **Open for later tickets** (also noted in those tickets):
  - 015: compose `WindowsTextInjector` with the source; inject, switch, then open without the closing key; open with it after `NotInserted`; restore layouts in E2E tests by a request.
  - 017: real applications, console windows, both values of the setting through `SwitchToAsync`.
  - 020: the fake injector and layout service follow the same rules.
  - 026: inject only for the first closing; `NotInserted` → open with the closing key; the closing key is never replayed after a correction.
  - 027: inject the undo under the `UndoRequested` epoch.
  - 028, 074: corrections are refused while Ctrl, Alt or Win is down: inject manual conversions once the hotkey is released.
  - 073: a mouse button down during a hold refuses corrections like foreign input; the setting reader and its measured behaviour.

## Notes (2026-11-30): the refusing-window test on the CI runner (RISKS R22)
- **Seen:** `SwitchToAsync_OfAWindowThatRefusesTheRequest_ReturnsFalseWhenTheTimeoutEnds` failed on `windows-latest` in 2 of the 22 Windows attempts since this ticket: `false` after 76.2 ms (015's pull request run) and 79.7 ms (016's), outside its 50–75 ms range; both re-runs passed. The other 20 took 50.2–51.5 ms.
- **Cause, measured** (numbers in the RISKS log): the runner is a Windows Server 2025 VM with 2 logical processors, shared with the other test projects that `dotnet test` runs alongside. The poll's high-resolution timer fires on time, but when both processors run threads of equal priority, the woken thread waits about one scheduler quantum (~31 ms) for each of them; during `dotnet test` such waits come in bursts, up to 1.1 s. Next to one CPU-bound thread the test itself came back after up to 85 ms on the runner. Contention at lower priority delays nothing. Not timer resolution, coalescing, the runner image or the await's continuation. The dev machine does not show it, even pinned to 2 CPUs next to 8 busy threads.
- **Decision (user, 2026-11-30):** the test asserts `false`, a return not before the timeout, one request and the layout unchanged everywhere; how soon after the timeout it returns (at most 75 ms) is asserted on the dev machine and reported on the CI runner (`GITHUB_ACTIONS`), like the E2E latency test of ticket 015. The `RequiresDesktop` tests run on the dev machine in every `[win]` ticket, so the bound still guards changes to the switch. The confirmation tests (`< 50 ms`, at most 20 ms on CI so far) are unchanged.
- **Checked:** with the bound forced to 0 ms for one run (not committed), the CI mode reported "missed" and passed, the local mode failed at the range; `dotnet build -warnaserror` and `dotnet test` green, 695 tests in 11 projects, none skipped.
- **CI:** [run 46516675070](https://github.com/AlexLikholay/lang-switcher/actions/runs/46516675070) (push) on `4f22933`: both jobs green (Linux 79 s, Windows 98 s); on `windows-latest` 695 tests in 11 projects, none skipped, and 280 on `ubuntu-latest`. On the runner the test printed `false` after 50.15 ms and "At most 75 ms: met; reported, not asserted, on the CI runner (RISKS R22)."
