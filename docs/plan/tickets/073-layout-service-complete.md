# 073 — Layout service complete + mouse reset [win]

| Field | Value |
|---|---|
| Milestone | M6 — Full Platform.Windows |
| Environment | `windows-local` |
| Size | M |
| Status | Todo |
| Blocked by | 010, 011, 013, 017 |
| Blocks | 090 (077 is not needed: ADR-0034) |

## Goal
Complete `ILayoutService` (list changes, user-initiated switch detection, per-app setting) and add the mouse button-down reset trigger.

## Scope
**In**
- Layout-list change detection → rebuild maps → publish. A layout whose map 010 left empty because a dead key was pending at build time (ARCHITECTURE §5.2) is rebuilt later too, not only on the next list change.
- `LayoutChanged` with `IsUserInitiated` (feeds the last manual layout per script; our own `SwitchToAsync` reports `false`).
- Honour "Let me use a different input method for each app window" as measured in spike 017.
- Undo/manual paths: restore a previous layout via `SwitchToAsync`.
- `WH_MOUSE_LL` on the hook thread: button-down only → `MouseDown` input event; minimal callback.

- **From 012:** a mouse button down and the user's layout switch reset the hook's printable-key count as well (CONTEXT; spec table `tests/Shared/PrintableKeyCountSpec.cs`): reset the `InputGate`'s counter for them on the hook thread, where `WH_MOUSE_LL` runs too.
- **From 013:** a mouse button down while the gate holds keys may move the caret before the correction lands: refuse corrections then as after foreign input (`InputGate` marks input that passed ahead of held keys until the gate holds nothing). `WindowsLayoutService.InputMethodPerAppWindow` reads the per-app setting; how both values behave is measured (ARCHITECTURE §5.5 step 4): with it on, a foreground change can bring another layout. `Current` already names a layout installed after the snapshot by the §5.2 rule; `SwitchToAsync` switches only to layouts in `Installed`.
- **From 015:** `Current` and `SwitchToAsync` act on the thread with the keyboard focus (ADR-0031): in Notepad on Windows 11 the user's Alt+Shift changed only the text control's thread, not the top-level window's, so detect user-initiated switches on the focus thread. The tracer has no mouse reset: a click mid-word leaves the token as typed, and the next boundary could correct over the wrong characters (the manual check typed whole words).
- **From 017** ([report](../../spikes/017-layout-switching.md#for-073-layout-service-complete)):
  - **Console windows (user decision, 2026-12-01):** read the layout of a classic console window, and confirm a switch in it, on conhost's thread.
    - **Why:** `GetWindowThreadProcessId` on a `ConsoleWindowClass` window names a thread of the console's client (cmd.exe), whose `GetKeyboardLayout` is 0, while the window and its layout belong to conhost.
    - **Today:** `Current` has no layout in a console, so the engine stays silent. `SwitchToAsync` returns `false` after its timeout, although its request switches the console (60 of 60; confirmed on conhost's thread at p50 1.5–1.6 ms).
    - **How the spike found the thread:** `EnumThreadWindows` over the threads of conhost.exe, cached per window. See the report's open question.
  - **User-initiated switches:** Windows' switch hotkey (Alt+Shift, Win+Space; physical or injected) sends no `WM_INPUTLANGCHANGEREQUEST`. It changes only the focus thread's layout; Notepad's top-level thread and ApplicationFrameHost's thread for UWP applications keep theirs. The window then gets `WM_INPUTLANGCHANGE`, which another process cannot see. Detect the user's switch on the focus thread's layout.
  - **Our own switch** moves every thread of the focus thread's process that has a layout in 14 of 15 applications; in Word only the focus thread. Confirm on the focus thread, as now.
  - **Per-app setting:** either value switches the same way: 900 requests measured with each. The 50 ms budget holds; the slowest confirmed switch took 28.7 ms (Windows Terminal, setting off).
  - **No fallback:** ADR-0034; 077 is not needed.
- **From 025:** the engine follows `LayoutChanged` input events with `IsUserInitiated: true` into the last manual layout of the script of the layout's language (`ILexiconProvider.LanguageInfoFor(language).Script`); a layout not in `Installed` changes nothing. So report `true` only for the user's own switches, never for `SwitchToAsync`'s or a layout-list change. Until then the Windows platform reports no layout change, and only the context history breaks a same-script tie there.
- **From 057:** the fake platform now holds the user's switch during a hold in its place, as the gate holds the switch hotkey's keys on Windows. On Windows the engine reads `Current` when it decides: make sure a token typed after a held switch hotkey is not decided before the replayed hotkey has changed the focus thread's layout (the switch happens in the target, after the replay); and the switch's `LayoutChanged` (a buffer reset trigger) is reported after the keys typed after it, which the hook reported when they were typed.

**Out:** a layout-switch fallback: none, ADR-0034.

## References
ARCHITECTURE §5.2, §5.5 step 4; ADR-0003, ADR-0009, ADR-0026, ADR-0031, ADR-0034; spike 017 ([report](../../spikes/017-layout-switching.md)).

## Projects and interfaces
`Platform.Windows` (`ILayoutService`, mouse hook), `Platform.Windows.Tests`.

## Acceptance criteria
- [ ] Loading and unloading a layout in the test (`LoadKeyboardLayout`/`UnloadKeyboardLayout`) → list-changed event and correct maps.
- [ ] A user-style switch (simulated hotkey with the test marker) → `IsUserInitiated = true`; our own switch → `false`.
- [ ] `RequiresDesktop`: click in the test window → `MouseDown`; mouse move → nothing.
- [ ] Mouse callback p99 < 0.5 ms.
- [ ] `RequiresDesktop`: in a classic console window (`conhost.exe`), `Current` names the console's layout and `SwitchToAsync` to another layout is confirmed (From 017).

## Test plan
`RequiresDesktop` integration tests; timing measurement.

## Definition of Done (CLAUDE.md)
- [ ] Acceptance criteria restated, tests listed, task list created
- [ ] Tests written first and observed failing for the right reason
- [ ] Smallest change that makes them pass
- [ ] `dotnet build -warnaserror` and `dotnet test` fully green on Windows incl. `RequiresDesktop`
- [ ] EvalHarness gates: n/a
- [ ] Self-review against this ticket, ARCHITECTURE and CLAUDE.md; no dead code or untracked TODOs
- [ ] Docs updated (RISKS R8, ticket status, ROADMAP board); commit message references `#073`
- [ ] Report: what was done, test counts, deferred items, open questions
