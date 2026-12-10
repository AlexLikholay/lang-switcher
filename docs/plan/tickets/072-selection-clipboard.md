# 072 — Selection reader + clipboard bridge [win]

| Field | Value |
|---|---|
| Milestone | M6 — Full Platform.Windows |
| Environment | `windows-local` |
| Size | M |
| Status | Todo |
| Blocked by | 029, 070 |
| Blocks | 090 |

## Goal
Platform support for selection conversion: read the selection via UIA, or via the clipboard for the explicit "convert selection" hotkey, restoring the user's clipboard completely.

## Scope
**In**
- `ISelectionReader` via UIA `TextPattern.GetSelection` (timeout).
- `IClipboardBridge`: snapshot all clipboard formats; send Ctrl+C (correction marker); wait for the clipboard sequence number to change (timeout); read text; restore the original formats; handle delayed rendering and a locked clipboard (fail-safe no-op).
- Wiring to Core's selection conversion (029).
- **From 016** ([report](../../spikes/016-uia-verification.md#for-072-selection-reader)):
  - **Read:** `TextPattern.GetSelection` gives the selection in every application with a text pattern, p95 ≤ 4.6 ms.
  - **Read twice:** in 3 of 31 runs some reads differed from the selection (Edge contenteditable, Discord, Slack), so convert only when two reads agree.
  - **Consoles** expose the buffer's selection, not the input line's: selection conversion there goes through the clipboard only.

- **From 029:** the engine has a constructor that takes `ISelectionReader` and `IClipboardBridge` (the other two read no selection): 090 composes it. Double Right Ctrl asks `GetSelectionAsync(30 ms)` only where the focus snapshot has `CanReadSelection`, so the provider (070) must set it only where the reader can answer; the "convert selection" command calls `CopySelectionAsync(100 ms)` (`Engine._clipboardTimeout`: measure the copy and propose a value if 100 ms is too short). A non-empty selection that does not convert is left alone, never handed to the last word's conversion. The first plan types over the selection with `Backspaces = 0` and `ExpectedText = ""`: the injector must type `KEYEVENTF_UNICODE` text over a selection, the selection's line breaks included (`\r\n`, `\n`, `\r` as the reader returned them); later plans count a `\r\n` as one Backspace (as `FakeTextSurface` does): confirm in Edit, RichEdit, Chrome and Word, else report. Selections with a character outside the BMP are not converted.
- **From 071:** the focus provider keeps no text pattern: UIA's proxy of a Win32 Edit control answers a kept element or pattern with stale text. Read on the provider's UIA thread (as `WindowsFocusContextProvider.VerifyTextBeforeCaretAsync` does), from the focused element found anew and checked against the classified one's runtime id, within the caller's deadline on a high-resolution timer; a request while that thread is at work is answered at once.

**Out:** hotkey assignment (074, 094).

## References
ARCHITECTURE §5.6; ADR-0014, ADR-0025.

## Projects and interfaces
`Platform.Windows` (`ISelectionReader`, `IClipboardBridge`), `Platform.Windows.Tests`.

## Acceptance criteria
- [ ] `RequiresDesktop`: selection read from Edit and RichEdit test windows.
- [ ] Clipboard holding text + HTML + bitmap is restored byte-identically after a bridge operation.
- [ ] Clipboard locked by another test process → no-op, no exception, diagnostic counted.
- [ ] Clipboard content never reaches logs (review + test on the diagnostics sink).
- [ ] Manual: convert a selection in Notepad, Chrome and Word; clipboard intact afterwards.

## Test plan
`RequiresDesktop` integration tests; manual checklist.

## Definition of Done (CLAUDE.md)
- [ ] Acceptance criteria restated, tests listed, task list created
- [ ] Tests written first and observed failing for the right reason
- [ ] Smallest change that makes them pass
- [ ] `dotnet build -warnaserror` and `dotnet test` fully green on Windows incl. `RequiresDesktop`
- [ ] EvalHarness gates: n/a
- [ ] Self-review against this ticket, ARCHITECTURE and CLAUDE.md; no dead code or untracked TODOs
- [ ] Docs updated (ticket status, ROADMAP board); commit message references `#072`
- [ ] Report: what was done, test counts, manual results, deferred items, open questions
