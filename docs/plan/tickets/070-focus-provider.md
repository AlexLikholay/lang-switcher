# 070 — Focus context provider [win]

| Field | Value |
|---|---|
| Milestone | M6 — Full Platform.Windows |
| Environment | `windows-local` |
| Size | M |
| Status | Todo |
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
- [ ] `RequiresDesktop` with test windows: Edit with `ES_PASSWORD` → `Password`; plain Edit → `NotPassword`; a custom window without UIA support → `Unknown`.
- [ ] A test UIA provider that hangs for 5 s → a snapshot (`Unknown`, no capabilities) is published within 50 ms; no thread involved in input or the engine is blocked.
- [ ] Focus change between two test windows → two snapshots with different ids.
- [ ] Manual checks recorded: password fields in Chrome, Edge and Firefox → `Password`; an elevated window (e.g. an admin console) → `IsElevated`.

## Test plan
`RequiresDesktop` integration tests with test windows and a deliberately slow provider; manual checklist. Golden forbidden cases (password, `Unknown`) are re-checked end-to-end in 098.

## Definition of Done (CLAUDE.md)
- [ ] Acceptance criteria restated, tests listed, task list created
- [ ] Tests written first and observed failing for the right reason
- [ ] Smallest change that makes them pass
- [ ] `dotnet build -warnaserror` and `dotnet test` fully green on Windows incl. `RequiresDesktop`
- [ ] EvalHarness gates: n/a (no decision change)
- [ ] Self-review against this ticket, ARCHITECTURE and CLAUDE.md; no dead code or untracked TODOs
- [ ] Docs updated (RISKS R6/R7, ticket status, ROADMAP board); commit message references `#070`
- [ ] Report: what was done, test counts, manual results, deferred items, open questions
