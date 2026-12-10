# 071 — UIA text verifier [win]

| Field | Value |
|---|---|
| Milestone | M6 — Full Platform.Windows |
| Environment | `windows-local` |
| Size | M |
| Status | Todo |
| Blocked by | 016, 070 |
| Blocks | 090 |

## Goal
`ITextVerifier.TextBeforeCaretEndsWithAsync` confirms, within 30 ms, that the text before the caret ends with the as-typed token (ADR-0008).

## Scope
**In**
- `TextPattern2.GetCaretRange` (fallback per spike 016), read `len(expected) + 1` characters before the caret, compare.
- Runs on the platform worker; 30 ms budget; `Unavailable` on timeout or missing pattern; never throws to the engine.
- **From 016** ([report](../../spikes/016-uia-verification.md#for-071-text-verifier)):
  - **Budget: go.** A full read took 2.6–5.6 ms at p95 (Word 19), and 0.4–1.5 ms with the snapshot's element.
  - **Caret range:** `GetCaretRange` where `TextPattern2` exists (Notepad, Word, Firefox, Telegram, KeePassXC, Win32 Edit and RichEdit). Elsewhere the first range of `GetSelection` (Chromium and Electron, Windows Terminal, conhost).
  - **Deadline:** the 30 ms is the verifier's own deadline, since UIA's timeouts start at 50 ms (ADR-0032). A verification requested while the worker is busy is `Unavailable` at once.
  - **Results:** `S_OK` with no range (Firefox's page document) is `Unavailable`. VS Code's editor always mismatches.
  - **The last key** can be missing from the read for up to 79 ms (Discord). Open question: re-read within the deadline?
- **From 026:** the engine asks `ITextVerifier.VerifyAsync(expectedText, 30 ms)` only where the focus snapshot says `CanReadText`; the expected text is the as-typed token (`ReplacementPlan.ExpectedText`), which must end the text before the caret. `Mismatch` aborts every conversion; `Unavailable` (including no answer within 30 ms) aborts one a verified set decided. An answer that comes after the gate's watchdog has replayed the boundary should mismatch.

- **From 070:** the provider keeps the text pattern of the element its latest classified snapshot came from (`WindowsFocusContextProvider.CurrentTextPattern`, an `IUIAutomationTextPattern` of the provider's MTA UIA thread, released when another classification replaces it). Use it only while `Current` is that snapshot, and read on the provider's UIA thread (one client, one thread; a verification while that thread is inside a call is `Unavailable` at once, ADR-0032): give the provider a way to run the read there. An ordinary Windows Terminal is `Unknown` with no capabilities (its `TermControl` reports read-only), so the engine never asks there.

**Out:** focus (070); selection (072).

## References
ARCHITECTURE §5.5 step 2, §11.2; ADR-0002, ADR-0008; spike 016.

## Projects and interfaces
`Platform.Windows` (`ITextVerifier`), `Platform.Windows.Tests`.

## Acceptance criteria
- [ ] `RequiresDesktop`: Edit and RichEdit test windows → `Ok` when the text matches, `Mismatch` when it does not (e.g. the app changed it).
- [ ] A slow test provider → `Unavailable` within 30 ms (+ 5 ms tolerance).
- [ ] Manual results for the spike-016 app list recorded (Ok / Mismatch / Unavailable and timing).

## Test plan
`RequiresDesktop` integration tests; timing assertions; manual checklist.

## Definition of Done (CLAUDE.md)
- [ ] Acceptance criteria restated, tests listed, task list created
- [ ] Tests written first and observed failing for the right reason
- [ ] Smallest change that makes them pass
- [ ] `dotnet build -warnaserror` and `dotnet test` fully green on Windows incl. `RequiresDesktop`
- [ ] EvalHarness gates: n/a
- [ ] Self-review against this ticket, ARCHITECTURE and CLAUDE.md; no dead code or untracked TODOs
- [ ] Docs updated (RISKS R5, ticket status, ROADMAP board); commit message references `#071`
- [ ] Report: what was done, test counts, timings, deferred items, open questions
