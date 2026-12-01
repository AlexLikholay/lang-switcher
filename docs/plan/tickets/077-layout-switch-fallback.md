# 077 — Layout-switch fallback (conditional) [win]

| Field | Value |
|---|---|
| Milestone | M6 — Full Platform.Windows |
| Environment | `windows-local` |
| Size | S |
| Status | **Not needed** — spike 017 dropped the fallback ([ADR-0034](../../adr/0034-no-hotkey-emulation-fallback.md), 2026-12-01) |
| Blocked by | 017, 073 |
| Blocks | — (was 090) |

## Goal
If spike 017 keeps the fallback: switch the layout in windows that ignore `WM_INPUTLANGCHANGEREQUEST` by emulating the user's configured switch hotkey. If 017 drops it: close this ticket as "Not needed" with a reference to the ADR written in 017.

## Scope
**In (only if kept)**
- Read the configured switch hotkey (registry); emulate it with the correction marker; confirm via `GetKeyboardLayout`; repeat up to the number of installed layouts; abort if the foreground window changes.
- Leave no stray modifier state.

**Out:** anything else in layout handling (073).

## References
ARCHITECTURE §5.5 step 4, §16; ADR-0009; spike 017.

## Projects and interfaces
`Platform.Windows` (`ILayoutService.SwitchToAsync` fallback), `Platform.Windows.Tests`.

## Acceptance criteria (if implemented)
- [ ] `RequiresDesktop`: in a test window that swallows `WM_INPUTLANGCHANGEREQUEST`, the switch reaches the target within the budget measured in 017.
- [ ] No modifier remains down afterwards (`GetAsyncKeyState`).
- [ ] All emulated events carry the correction marker and are not seen by the engine as user input.
- [ ] Foreground change mid-sequence → aborted, `false` returned.

## Acceptance criteria (if not needed)
- [x] Status set to "Not needed", ADR from 017 referenced, ROADMAP board updated. Done by ticket 017 on 2026-12-01.
  - **Status and ADR:** set above, referencing [ADR-0034](../../adr/0034-no-hotkey-emulation-fallback.md).
  - **Board:** the ROADMAP board shows "Not needed", and 090 no longer waits for this ticket.
  - **Why:** in 15 applications measured by spike 017 ([report](../../spikes/017-layout-switching.md)) no window refused `WM_INPUTLANGCHANGEREQUEST`. An emulated hotkey would not have helped where the switch was not confirmed: elevated windows drop it too (UIPI), and in a classic console the confirmation watches the wrong thread (073).

## Test plan
`RequiresDesktop` integration tests with a message-swallowing test window.

## Definition of Done (CLAUDE.md)
- [ ] Acceptance criteria restated, tests listed, task list created
- [ ] Tests written first and observed failing for the right reason
- [ ] Smallest change that makes them pass
- [ ] `dotnet build -warnaserror` and `dotnet test` fully green on Windows incl. `RequiresDesktop`
- [ ] EvalHarness gates: n/a
- [ ] Self-review against this ticket, ARCHITECTURE and CLAUDE.md; no dead code or untracked TODOs
- [ ] Docs updated (ticket status, ROADMAP board); commit message references `#077`
- [ ] Report: what was done, test counts, deferred items, open questions
