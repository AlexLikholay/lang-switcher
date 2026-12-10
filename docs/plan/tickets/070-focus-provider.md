# 070 — Focus context provider [win]

| Field | Value |
|---|---|
| Milestone | M6 — Full Platform.Windows |
| Environment | `windows-local` |
| Size | M |
| Status | Done |
| Blocked by | 011, 016, 031 |
| Blocks | 071, 072, 090 |

## Goal
`IFocusContextProvider` publishes accurate `FocusSnapshot`s — focus identity, password status, elevation, capabilities — on a platform worker whose UIA calls can never block the engine.

## Scope
**In**
- Platform worker thread (MTA) with `SetWinEventHook` for foreground and focus changes.
- UIA focused element: runtime id → `FocusContextId` (window only if no element); `IsPassword`; `TextPattern` availability → `CanReadText`/`CanReadSelection`.
- `ES_PASSWORD` for standard edit controls; `PasswordStatus` with the positive-evidence rule (ADR-0024).
- Process name; `IsElevated` (foreground process integrity above ours).
- Time-boxed UIA (`ConnectionTimeout`/`TransactionTimeout` per spike 016) and abandonment of stuck calls; timeout → `Unknown`/capability unavailable.
- Implementation notes from `docs/spikes/016-uia-verification.md`.
- **From 015:** the tracer host learns the foreground process from `ForegroundProcessWatcher` (Platform.Windows, tracer-only: a WinEvent hook for `EVENT_SYSTEM_FOREGROUND` on a thread of its own, the image file name through `QueryFullProcessImageName`); this provider replaces it, and 090 removes it. The keyboard focus can be on another thread than the foreground window's (Notepad on Windows 11: its `RichEditD2DPT` control; ADR-0031): `GetGUIThreadInfo` of the foreground window's thread gives the focus window.
- **From 016** ([report](../../spikes/016-uia-verification.md#for-070-focus-provider)):
  - **UIA client:** one `CUIAutomation8`, both timeouts at 50 ms. UIA refuses less, and the values are process-wide (ADR-0032). The hung-provider criterion's 50 ms is the provider's own deadline: UIA's timeout returns after 51–116 ms.
  - **Password status** per ADR-0033: `IsPassword` false counts only on a resolved element (keyboard focus; an edit or document control, or a text pattern; not read-only). After Firefox's accessibility starts it answers with its read-only page document for a focused password field; a Swing window answers with its frame.
  - **When to query:** on the focus change, because the first query to a process takes 14–72 ms. Ask again when a Chromium or Electron window answers with a pane without the keyboard focus: the field came after 61–135 ms. Keep the element and its text pattern in the snapshot for 071.
  - **Interop:** AOT-compatible; the report lists the vtable slots and ids.
  - **Consoles:** the foreground process is the program in the console, while the UIA element's process is `conhost.exe`.
- **From 017** ([report](../../spikes/017-layout-switching.md#for-070-focus-provider)):
  - **Consoles:** for a classic console window (`ConsoleWindowClass`), `GetWindowThreadProcessId` names the client (cmd.exe here) and one of its threads, which has no keyboard layout. The window and its thread are conhost's (`EnumThreadWindows` over conhost's threads finds it); 073 reads the layout there. Choose the process a profile matches (016's point 10).
  - **UWP applications** (Calculator, Settings): the foreground window is ApplicationFrameHost's `ApplicationFrameWindow`, the focus window the app's `Windows.UI.Core.CoreWindow`, on a thread of the app's own process (CalculatorApp, SystemSettings). The foreground process is ApplicationFrameHost for every such application; the focus window's process names the application. Calculator runs at low integrity, which is not elevated.

- **From 021:** the engine resets its token buffer on a snapshot with another `FocusContextId`, buffers nothing while the snapshot is the default one or a password field, and leaves the rest of a token incomplete (never converted) when the focus changes while it is typed. So: publish the default snapshot at once on a focus or foreground change and the classified one when UIA answers, so that keys typed meanwhile make their token incomplete instead of being buffered under the previous focus; and keep the id stable while the same input has the focus, since every new id costs the word being typed.
- **From 031:** the engine resolves the app profile from `FocusSnapshot.ProcessName` (without regard to case; `data/profiles/app-profiles.json`): give the image file name only (`KeePassXC.exe`), no path. For a classic console the built-ins name both `conhost.exe` and the shells (`cmd.exe`, `powershell.exe`, `pwsh.exe`), all `verification: required`, so either choice is covered; report the one chosen in the profiles' README. `IsElevated` makes the engine `Unsupported` whatever else the snapshot says: set it from the foreground process's integrity level even where UIA cannot classify the focus.

**Out:** text verification (071); selection (072).

## References
ARCHITECTURE §4.1, §6; ADR-0002, ADR-0007, ADR-0010, ADR-0016, ADR-0024; spike 016.

## Projects and interfaces
`Platform.Windows` (`IFocusContextProvider`), `Platform.Windows.Tests`.

## Acceptance criteria
- [x] `RequiresDesktop` with test windows: Edit with `ES_PASSWORD` → `Password`; plain Edit → `NotPassword`; a custom window without UIA support → `Unknown` (`WindowsFocusContextProviderTests`).
- [x] A test UIA provider that hangs for 5 s → a snapshot (`Unknown`, no capabilities) is published within 50 ms; no thread involved in input or the engine is blocked. The default snapshot (`Unknown`, no capabilities) comes 2.0–2.4 ms after the focus change, the one from Win32 alone (`Unknown`, no capabilities, the window's id, its process and elevation) at the 50 ms deadline, 50.2–54.5 ms after it; while the window still hangs, `Current` answers in 0.2 ms, UIA's read fails by its own timeout after 68–69 ms, and the keyboard hook reports a key in 9 ms.
- [x] Focus change between two test windows → two snapshots with different ids.
- [x] Manual checks recorded (2026-12-10, below): password fields in Chrome, Edge and Firefox → `Password`; an elevated window (an admin Windows Terminal) → `IsElevated`.

## Test plan
`RequiresDesktop` integration tests with test windows and a deliberately slow provider; manual checklist. Golden forbidden cases (password, `Unknown`) are re-checked end-to-end in 098.

## Definition of Done (CLAUDE.md)
- [x] Acceptance criteria restated, tests listed, task list created
- [x] Tests written first and observed failing for the right reason (50 with `NotImplementedException` before the code; the identity tests of child windows before their fix)
- [x] Smallest change that makes them pass
- [x] `dotnet build -warnaserror` and `dotnet test` fully green on Windows incl. `RequiresDesktop`: 3282 of 3282 in 11 projects
- [x] EvalHarness gates: n/a (no decision change)
- [x] Self-review against this ticket, ARCHITECTURE and CLAUDE.md; no dead code or untracked TODOs
- [x] Docs updated (RISKS R6/R7, ticket status, ROADMAP board, ARCHITECTURE §4.1 and §6, CONTEXT, profiles README); commit message references `#070`
- [x] Report: what was done, test counts, manual results, deferred items, open questions

## Implementation notes (2026-12-10)
- **Design** (Platform.Windows; public `WindowsFocusContextProvider`, `FocusDiagnostic`, `FocusMetric`, the rest internal):
  - *Two threads.* The platform worker of ARCHITECTURE §4.1 is two threads, so that a focus change is published while a UIA call is stuck (ADR-0032 asks for that, and a thread inside a UIA call reads no message): the **event thread** sets the WinEvent hooks (`EVENT_SYSTEM_FOREGROUND`, `EVENT_OBJECT_FOCUS`, out of context), reads the focus from Win32 (`Win32FocusReader`: no call sends a message) and runs the 50 ms deadline on a high-resolution waitable timer (`HighResolutionTimer`); the **UIA thread** (MTA) owns the one `CUIAutomation8` (`UiaFocusReader`, vtable calls from spike 016's slots, AOT-safe; both timeouts set to 50 ms and read back, else `UiaUnavailable` and every focus is classified from Win32 alone).
  - *What is published.* On a focus change the default snapshot at once (ticket 021), then the classified one when UIA answers, late or not, unless the focus moved on (its answer is then dropped and released, and the latest focus classified once the thread is free); at the deadline, if UIA has not answered, the snapshot from Win32 alone. Snapshots go out in order under one lock; an unchanged one is not raised again; a handler's fault is counted (`HandlerFault`).
  - *Classification* (`FocusClassification`, ADR-0024, ADR-0033): `Password` for `IsPassword` or `ES_PASSWORD` on an edit or RichEdit control; `NotPassword` for `IsPassword` false on a resolved element or a standard `Edit` without `ES_PASSWORD`; `Unknown` otherwise. Resolved: keyboard focus, an edit or document control or the text pattern, and not read-only by the value pattern or, without one, by the MSAA state (neither readable: not resolved). `CanReadText`: the text pattern on a resolved element; `CanReadSelection`: a text pattern with `SupportedTextSelection` not none, except consoles (`ConsoleWindowClass`, Windows Terminal's `TermControl`).
  - *Identity.* `w<focus window>` from Win32 alone, `w<focus window>/<runtime id>` for an element (content-free). `FocusIdentity` decides what is a change: another foreground or focus window, or a focus event for another object (window, object id, child id) than the last; the foreground event and the focus event of one activation are one change, a repeated event none, so the id stays while the same input has the focus.
  - *Process and elevation.* The image name of the focus window's process (`QueryFullProcessImageName`; for UWP applications the application, not ApplicationFrameHost; for a classic console `cmd.exe` and the like, spike 017). `IsElevated`: the foreground window's or the focus window's process above our integrity level, or one whose level cannot be read (another user's, a system or protected process): when unsure, nothing is converted.
  - *Retries.* A failed read, or an element without the keyboard focus (Chromium's pane), is read again every 25 ms for up to 500 ms after the change (each failed read counted, `ReadFailed`); until then the deadline's snapshot stands. Failed reads were retried only after the pull request's CI run (below).
  - *Kept for 071:* the text pattern of the element the latest classified snapshot came from (`CurrentTextPattern`, released when another classification replaces it, on the UIA thread).
- **Found while testing:**
  - *No foreground event between threads that share their input* (`AttachThreadInput`, as the test window takes the foreground): Windows moves the foreground without `EVENT_SYSTEM_FOREGROUND`, so a provider that waits for events alone keeps a stale focus. The event thread therefore also reads the foreground and focus windows every 100 ms (two calls, no message) and treats a difference as a focus change (`ChangeFoundByPolling`, counted: how often it happens in use is for 098 to see).
  - *Chromium raises its focus events on its render widget* (`Chrome_RenderWidgetHostHWND`), a child of the top-level window Win32 names as the focus window (manual check, below). The first version counted only events of the focus window itself and missed every focus move inside a page, a move into a password field included (RISKS R7): it stayed with the previous field's status. A focus event now counts when its window is the focus window or inside the foreground window (`GetAncestor(GA_ROOT)`, no message).
  - *A hanging test window* blocks in `WM_SETFOCUS` (`TestWindow.TakeForegroundAndHang`), not in `WM_GETOBJECT`: Windows' activation itself sends `WM_GETOBJECT` (`OBJID_WINDOW`) into the window, which then hung inside its own activation.
  - The first classification may be published before a handler is added: subscribe, then read `Current`, as the engine does.
  - *Deadline or UIA's timeout:* both are 50 ms, so either may publish the snapshot from Win32 alone for a hanging window; the first CI run (48523369255, on `10c1a8d`) had UIA's failed read come first and the hang test's count of `DeadlinePassed` 0. The test now asserts that one of the two published it (decision of the user, 2026-12-10); the snapshot and its time bound are unchanged.
- **Manual checks (2026-12-10, dev machine; a throwaway probe printing each snapshot, content-free):**
  - Chrome 158, Edge 158 (`spikes/uia/fields.html`): after the fix above, each click in the text field gave `NotPassword` with text and selection readable, each in the password field `Password` (Chrome 2 + 2, Edge 2 + 3 clicks). The first click on a page gives its read-only document (`Unknown`) for a moment. Opera behaves alike.
  - Firefox 161: the password field `Password`; the text field `NotPassword`.
  - An admin Windows Terminal: `WindowsTerminal.exe`, `IsElevated` true (UIA cannot classify it from our level: `Unknown`, no capabilities).
  - An ordinary Windows Terminal: `Unknown`, no capabilities: its `TermControl` reports `ValuePattern.IsReadOnly` true, so by ADR-0033 it is no resolved element. Spike 016 had it `NotPassword`. With the terminals' `verification: required` and `passwordUnknown: block`, nothing is converted there automatically either way.
- **Tests:** `Platform.Windows.Tests` 437 (+79): `FocusClassificationTests` 28, `FocusIdentityTests` 11, `FocusSchedulingTests` 18 (fake readers: deadline, late and dropped answers, retries, polling, faults, `Dispose` while a read is stuck), `Win32FocusReaderTests` 17, `WindowsFocusContextProviderTests` 5 (`RequiresDesktop`). Time bounds are asserted on the dev machine and reported on the CI runner (RISKS R22). Checked with mutations, each reverted: `IsPassword` false counted without a resolved element (8 failures), no deadline (3), no default snapshot at once (8).
- **CI:** runs [48529732007](https://github.com/AlexLikholay/lang-switcher/actions/runs/48529732007) (push) and [48529742627](https://github.com/AlexLikholay/lang-switcher/actions/runs/48529742627) (pull request) on `a233ea1`: every job green in both; on `windows-latest` 3281 tests in 11 projects (`Platform.Windows.Tests` 436, its 5 `RequiresDesktop` focus tests included), on `ubuntu-latest` 2765 in 8, none failed or skipped; quality and perf gates green. Earlier: [48525560868](https://github.com/AlexLikholay/lang-switcher/actions/runs/48525560868) on `156d1f4` green, then the pull request's [48526633828](https://github.com/AlexLikholay/lang-switcher/actions/runs/48526633828) on `f884c6f` red (a failed read never read again, above). The first run, [48523369255](https://github.com/AlexLikholay/lang-switcher/actions/runs/48523369255) on `10c1a8d`, failed the hang test's `DeadlinePassed` count (above).
- **A failed read was never read again** (CI [run 48526633828](https://github.com/AlexLikholay/lang-switcher/actions/runs/48526633828), the pull request's, on `f884c6f`): two desktop tests found only the snapshot from Win32 alone for a test window for 5 s, while other tests of the same run classified through UIA. UIA's first query to an application takes 14–72 ms (spike 016) against its 50 ms timeouts, so on the shared runner it can fail, and the focus then stayed `Unknown` with no capabilities until the next focus change. A failed read is now read again within the same 500 ms as an element without the keyboard focus (`AFailedRead_IsReadAgain_AndCounted`, `AReaderThatAlwaysFails_…`, observed failing first), and the desktop tests print the provider's counters when they time out.
- **The deadline was counted after its snapshot reached the handlers** (main's CI [run 48532132958](https://github.com/AlexLikholay/lang-switcher/actions/runs/48532132958) on the merge `11a101f`): the hang test read the counters as its handler got the snapshot and found neither `DeadlinePassed` nor `ReadFailed`. The provider now counts the event a publication stands for once it is decided and before the handlers run (`TheDeadline_IsCountedBeforeItsSnapshotReachesTheHandlers`, observed failing first with the count 0). CI [run 48534350084](https://github.com/AlexLikholay/lang-switcher/actions/runs/48534350084) on `b03857c`: every job green; `Platform.Windows.Tests` 437 of 437 on `windows-latest`.
- **Open for later tickets** (also noted in those tickets):
  - **071:** use `CurrentTextPattern` (an `IUIAutomationTextPattern`, MTA) on the provider's UIA thread, and only while `Current` is the snapshot it came from; give the provider a way to run the verifier's read there.
  - **090:** compose `WindowsFocusContextProvider` (subscribe, then read `Current`; dispose it when the engine stops), remove `ForegroundProcessWatcher`, and log the `FocusDiagnostic` counts.
  - **098:** how often `ChangeFoundByPolling` and `DeadlinePassed` happen in real use; Windows Terminal read as read-only (`Unknown`); the classic console's process name (`cmd.exe` expected, not checked by hand).
