# 073 — Layout service complete + mouse reset [win]

| Field | Value |
|---|---|
| Milestone | M6 — Full Platform.Windows |
| Environment | `windows-local` |
| Size | M |
| Status | Todo |
| Blocked by | 010, 011, 013, 017 |
| Blocks | 077, 090 |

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

**Out:** hotkey-emulation fallback (077, conditional).

## References
ARCHITECTURE §5.2, §5.5 step 4; ADR-0003, ADR-0009, ADR-0026; spike 017.

## Projects and interfaces
`Platform.Windows` (`ILayoutService`, mouse hook), `Platform.Windows.Tests`.

## Acceptance criteria
- [ ] Loading and unloading a layout in the test (`LoadKeyboardLayout`/`UnloadKeyboardLayout`) → list-changed event and correct maps.
- [ ] A user-style switch (simulated hotkey with the test marker) → `IsUserInitiated = true`; our own switch → `false`.
- [ ] `RequiresDesktop`: click in the test window → `MouseDown`; mouse move → nothing.
- [ ] Mouse callback p99 < 0.5 ms.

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
