# 071 — UIA text verifier [win]

| Field | Value |
|---|---|
| Milestone | M6 — Full Platform.Windows |
| Environment | `windows-local` |
| Size | M |
| Status | Done |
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
- [x] `RequiresDesktop`: Edit and RichEdit test windows → `Ok` when the text matches, `Mismatch` when it does not (e.g. the app changed it) (`WindowsTextVerifierTests`: Edit `Ok` in 4.4 ms, `Mismatch` in 3.9 ms; RichEdit 2.5 and 1.8 ms).
- [x] A slow test provider → `Unavailable` within 30 ms (+ 5 ms tolerance): a fake read that hangs, median of five rounds 30.5 ms (`TextVerificationTests`); a test window whose thread hangs, 30.5–32.0 ms, and the next verification `Unavailable` at once (0.005 ms) while UIA's call lasts.
- [x] Manual results for the spike-016 app list recorded (below, 2026-12-10).

## Test plan
`RequiresDesktop` integration tests; timing assertions; manual checklist.

## Definition of Done (CLAUDE.md)
- [x] Acceptance criteria restated, tests listed, task list created
- [x] Tests written first and observed failing for the right reason (31 with `NotImplementedException` before the code; the Edit control's `Mismatch` after the application's change, the busy race and Word's read-only default each before their fix, below)
- [x] Smallest change that makes them pass
- [x] `dotnet build -warnaserror` and `dotnet test` fully green on Windows incl. `RequiresDesktop`: 3321 of 3321 in 11 projects
- [x] EvalHarness gates: n/a (no decision change)
- [x] Self-review against this ticket, ARCHITECTURE and CLAUDE.md; no dead code or untracked TODOs
- [x] Docs updated (RISKS R5 and R7, ticket status, ROADMAP board, ARCHITECTURE §4.1, §5.5 and §6, CONTEXT; notes for 072, 090, 098); commit message references `#071`
- [x] Report: what was done, test counts, timings, deferred items, open questions

## Implementation notes (2026-12-10)
- **Design** (Platform.Windows; public `WindowsTextVerifier`, `VerificationDiagnostic`, the rest internal):
  - *Where it reads.* `WindowsTextVerifier` asks the focus provider (`WindowsFocusContextProvider.VerifyTextBeforeCaretAsync`), which reads on its UIA thread (one client, one thread) and runs the 30 ms deadline on a second high-resolution timer that its event thread waits on beside its own (ADR-0032). A verification is accepted only while `Current` is a classified snapshot with `CanReadText` and the element it came from has the text pattern (else `Unavailable`, `NotReadable`), and only while the UIA thread is not at work (else `Unavailable` at once, `Busy`).
  - *The read.* For each read the focused element is found anew and must be the classified one (same runtime id; else `Mismatch`, `FocusMovedOn`); then `TextPattern2.GetCaretRange` where the element has `TextPattern2`, else the first range of `TextPattern.GetSelection` (a selection that is not empty: `Mismatch`); the start is moved back `len(expected) + 1` characters and the text read and compared ordinally (`CaretTextComparison`). The text lives only in that comparison.
  - *Results.* `Ok` when the text ends with the expected text; `Mismatch` when it differs, when the focus moved on during the verification (the correction must not reach another field), or when a selection is not empty; `Unavailable` for a failed call (UIA's timeout included), a fault, `S_OK` with no range, or no read ended by the deadline. Nothing to check is `Ok`; no time is `Unavailable`. The engine's own results are counted by the engine; `VerificationDiagnostic` counts why.
  - *The last key* (decision of 2026-12-10): when the text ends with the token without its last keys (one or more, not all), it is read again every 2 ms until the deadline; `Ok` only once it ends with the token, `Mismatch` at the deadline (`ReadAgain`, `DeadlinePassed`).
  - *The focus provider keeps no text pattern any more* (decision of the user, 2026-12-10): 070 kept the classified element's text pattern for this ticket, but UIA's proxy of a Win32 Edit control answers a kept element, or a pattern taken anew from a kept element, with the text it had, not the text the application set since (`WM_SETTEXT`; keys typed refresh it). So the provider keeps the classified element's facts only (`FocusedElement`, now with `HasCaretRange`), the reader releases its pattern after the classification, `CurrentTextPattern` and `IFocusElementReader.Release` are gone, and with them the test of the kept pattern (`TheTextPattern_OfThePublishedElement_IsKept_UntilAnotherReplacesIt`) and the release counts of the fake reader. A full read takes 2.6–5.6 ms at p95 by spike 016, Word 19 ms: within the deadline.
- **Found while testing:**
  - *A kept Edit element answered stale text* (above): the desktop test's `Mismatch` after the application's change came back `Ok` with the kept pattern; a probe showed kept element and pattern both stale and a new element right.
  - *A verification asked as soon as the previous one answered was refused as busy* (manual round: KeePassXC, 1 of 30): the UIA thread answered before it marked itself free. It now frees itself first (`AVerificationRightAfterAnother_IsNotRefusedAsBusy`, 2000 rounds, failing 2 of 3 runs before).
  - *Word's document was never resolved* (a defect of 070's reader, fixed here with the user's agreement): `GetCurrentPropertyValue` gives a property an element does not support its default, and `ValueIsReadOnly` defaults to true, so every element without the value pattern (Word's `_WwG` document) read as read-only and its MSAA state was never asked: `Unknown`, no capabilities, no automatic correction in Word. The reader now uses `GetCurrentPropertyValueEx` with `ignoreDefaultValue` for the value pattern's `IsReadOnly` and the MSAA state, so an unsupported property is `null` as ADR-0033 intends. Word's document (MSAA state focusable and focused) is now `NotPassword` with text and selection readable; Chrome's password field is still `Password`.
  - *The deadline tests failed once in the first full `dotnet test`* (55 and 64 ms for the whole test), and passed in every later run, also beside other test projects' load: they now hold the median of five rounds to 30 + 5 ms, as the project's other budgets do (RISKS R22, decision of 2026-12-09), and print every round.
- **Manual results** (2026-12-10, dev machine; a throwaway probe that types `ghbdtn` as Unicode in one `SendInput`, verifies right after it, then 150 ms later the token and another text, ten rounds per application, content-free output; times include the probe's own continuation):

  | Application | Token, 150 ms later | Other text | Right after the last key | Notes |
  |---|---|---|---|---|
  | Notepad | Ok 10, p95 3.6 ms | Mismatch 10 | Ok 4, Mismatch 5, Unavailable 1; p95 36.7 ms | read again until the deadline |
  | Word (Microsoft 365 trial) | Ok 10, p95 19.3 ms | Mismatch 10 | Ok 7, Mismatch 2, Unavailable 1; p95 36.2 ms | after the fix above; before it `Unknown`, not asked |
  | Chrome | Ok 10, p95 3.4 ms | Mismatch 10 | Ok 10, p95 25.5 ms | the last keys came while it read again |
  | Edge | Ok 10, p95 3.9 ms | Mismatch 10 | Ok 10, p95 24.9 ms | as Chrome |
  | Firefox | Ok 10, p95 4.0 ms | Mismatch 10 | Mismatch 10 | no key of the token shown yet |
  | Telegram | Ok 10, p95 4.2 ms | Mismatch 10 | Ok 10, p95 20.4 ms | |
  | VS Code | **Mismatch 10** | Mismatch 10 | Mismatch 10 | its text area never holds the text (spike 016) |
  | Slack | Ok 10, p95 6.7 ms | Mismatch 10 | Mismatch 10 | no key shown yet |
  | Discord | Ok 10, p95 4.0 ms | Mismatch 10 | Mismatch 10 | no key shown yet |
  | KeePassXC | Ok 10, p95 4.0 ms | Mismatch 9, Unavailable 1 | Ok 10, p95 6.5 ms | the `Unavailable` was the busy race, fixed |
  | Windows Terminal, cmd | `Unknown`, not readable: `Unavailable` at once (not asked by the engine) | | | `verification: required` |
  | Java Swing | `Unknown`, not readable: `Unavailable` at once | | | the frame answers (spike 016) |

  The probe types the whole token in one batch, so right after it the applications that show keys late show none of them yet and verification mismatches at once; typed by hand, only the last key lags, which the reads again wait for (Chrome, Edge, Notepad, Word). No `Ok` was ever given for other text.
- **Tests:** `Platform.Windows.Tests` 476 (+39): `TextVerificationTests` 20 (fake readers: results, reads again, the deadline, busy, focus moves, faults, arguments), `CaretTextComparisonTests` 14, `WindowsTextVerifierTests` 6 (`RequiresDesktop`: Edit and RichEdit, Cyrillic, a hanging window, a window without UIA support); the focus provider's fakes moved to `FocusProviderHarness.cs`; `TestWindow` gained a RichEdit control, `SetEditText` and `Hang`. Time bounds are asserted on the dev machine and reported on the CI runner (RISKS R22).
- **CI:** run [48597646573](https://github.com/AlexLikholay/lang-switcher/actions/runs/48597646573) (push) on `faf5d9c`: every job green, quality and perf gates included; on `windows-latest` 3321 tests in 11 projects (`Platform.Windows.Tests` 476, the 6 `RequiresDesktop` verifier tests included), on `ubuntu-latest` 2765 in 8, none failed or skipped.
- **The deadline tests beside other test projects** (found at the start of ticket 072, 2026-12-10, on `master` at `d273321`): 2 of 3 full `dotnet test` runs on the dev machine failed `AReadThatHangs_IsUnavailable_AtTheDeadline` (rounds 41, 45, 30, 49, 34 ms: a median of 41 ms against 30 + 5 ms), and the first also `LastKeysThatNeverCome_AreAMismatch_AtTheDeadline`; the project alone passed (28–31 ms). They failed only where the test run lock let `Platform.Windows.Tests` start beside Core.Tests, EvalHarness.Tests and Architecture.Tests. Measured with timestamps in the provider (not committed): with every CPU busy the event thread woke 30.2–30.4 ms after the start and answered within 0.3 ms; the time was lost in the test's continuation on the thread pool (+1.6 to +3 ms, one round 57 ms). The verifier keeps its deadline; the test measures its own continuation too. Decision of the user (2026-12-10): `Platform.Windows.Tests` run with no other test project beside them (`TestRunLock` `Alone`, as E2E.Tests since ticket 006); the bound is unchanged. Then 3 of 3 full runs green (3321 tests, 63–66 s each, about 6 s more than before; medians 29.2–30.6 ms, at most 31.3 ms). CI run [48649324009](https://github.com/AlexLikholay/lang-switcher/actions/runs/48649324009) (push) on `b1b57e4`: every job green, quality and perf gates included; on `windows-latest` 3321 tests in 11 projects (`Platform.Windows.Tests` 476 in 18 s, alone), on `ubuntu-latest` 2765 in 8, none failed or skipped.
- **Open for later tickets** (also noted in those tickets):
  - **072:** read the selection the same way: on the provider's UIA thread, from the focused element found anew (a kept Edit element is stale).
  - **090:** compose `new WindowsTextVerifier(focusProvider)` for the engine in place of `TracerVerifier`; log the `VerificationDiagnostic` counts.
  - **098:** how often `ReadAgain`, `DeadlinePassed` and `FocusMovedOn` happen when typing by hand; VS Code (always `Mismatch`, spike 016's open question 1); the Microsoft 365 trial on the dev machine is to be cancelled once 098 has measured Word.
