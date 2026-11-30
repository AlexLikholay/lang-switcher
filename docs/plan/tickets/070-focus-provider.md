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
