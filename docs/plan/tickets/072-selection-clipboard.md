# 072 — Selection reader + clipboard bridge [win]

| Field | Value |
|---|---|
| Milestone | M6 — Full Platform.Windows |
| Environment | `windows-local` |
| Size | M |
| Status | Done |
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
- [x] `RequiresDesktop`: selection read from Edit and RichEdit test windows. `WindowsSelectionReaderTests` (4: Edit and RichEdit, Cyrillic, none once nothing is selected, line breaks kept, a window without UIA support).
- [x] Clipboard holding text + HTML + bitmap is restored byte-identically after a bridge operation. `WindowsClipboardBridgeTests.TheSelection_IsCopied_AndTheClipboardWithTextHtmlAndABitmap_IsRestoredByteForByte` (Edit, RichEdit): every format in global memory the same bytes, the same formats (Windows may list the synthesized ones in another order).
- [x] Clipboard locked by another test process → no-op, no exception, diagnostic counted. `WindowsClipboardBridgeTests.AClipboardAnotherProcessKeepsOpen_CopiesNothing_WithoutAnException` (a Windows PowerShell process holds it open; no copy sent, `Locked` counted, the clipboard unchanged, at the 100 ms deadline).
- [x] Clipboard content never reaches logs (review + test on the diagnostics sink). `ClipboardBridgeTests.TheClipboardsContent_NeverReachesTheDiagnostics`; the sink takes enums and durations only, and `SelectionText`, `CaretText`, `SavedFormat` and `ClipboardSnapshot` print lengths only (reviewed).
- [x] Manual: convert a selection in Notepad, Chrome and Word; clipboard intact afterwards. Done with a probe (below): selection read and copied in all three, the user's clipboard intact each time, `привет мир` typed over the selection in Chrome and Word; in Notepad its autocorrect changed the text typed after the space (098).

## Test plan
`RequiresDesktop` integration tests; manual checklist.

## Definition of Done (CLAUDE.md)
- [x] Acceptance criteria restated, tests listed, task list created
- [x] Tests written first and observed failing for the right reason (`SelectionReadingTests` 22 of 23 and `ClipboardBridgeTests`/`ClipboardFormatsTests` 46 of 46 against stubs that threw `NotImplementedException`; the OLE bookkeeping test before its rule; the multi-line typing test first showed the corrupted text, then the refusal was written)
- [x] Smallest change that makes them pass
- [x] `dotnet build -warnaserror` and `dotnet test` fully green on Windows incl. `RequiresDesktop`: 3410 of 3410 in 11 projects
- [x] EvalHarness gates: n/a (no decision change)
- [x] Self-review against this ticket, ARCHITECTURE and CLAUDE.md; no dead code or untracked TODOs
- [x] Docs updated (ARCHITECTURE §4.1, §5.5, §5.6; CONTEXT: clipboard bridge; RISKS R18; tickets 074, 090, 098; ROADMAP board); commit message references `#072`
- [x] Report: what was done, test counts, manual results, deferred items, open questions

## Implementation notes (2026-12-10)
- **Before the ticket:** the baseline was red (the verifier's deadline tests beside other test projects); fixed on its own branch, `Platform.Windows.Tests` now run alone (pull request #54, ticket 071's notes).
- **Decisions of the user (2026-12-10):**
  - *Consoles:* the bridge does nothing where a classic console or Windows Terminal has the focus (Ctrl+C would interrupt its program; typed text goes to the input line, not over the buffer's selection).
  - *A late copy:* watched for 500 ms after the deadline and undone, so the clipboard is never left holding the selection.
  - *A format that cannot be saved:* nothing is copied. After the manual round: OLE's bookkeeping (`DataObject`, `Ole Private Data`, `EnterpriseDataProtectionId`), found in nearly every copy, is skipped; any other format without data still stops the copy.
  - *Line breaks:* typed as Unicode, an Edit control makes `\r\n` two line breaks and a RichEdit control drops `\r` (measured), and Enter would send a chat's message: the injector refuses a plan whose text has a line break (`NotInserted`, `KeyboardHookDiagnostic.InjectionRefusedLineBreak`), so a selection over lines is not converted. Later presses' `\r\n` Backspace count is moot.
  - *Ctrl+Insert, not Ctrl+C:* in the manual round the bridge's Ctrl+C reached the Claude app's terminal panel and interrupted the probe itself; terminals inside applications cannot be told apart, and Ctrl+Insert copies everywhere measured and interrupts nothing.
  - *Notepad's autocorrect* (below): recorded for 098, which decides a fix with an ADR (it would change ADR-0021's single `SendInput`).
- **Design** (Platform.Windows; public `WindowsSelectionReader`, `WindowsClipboardBridge`, `SelectionDiagnostic`, `ClipboardDiagnostic`, `ClipboardMetric`; the rest internal):
  - *Selection reader:* a request to the focus provider's UIA thread, like the verifier's: the provider's verification became one kind of `UiaRequest` (one at a time, `Busy` at once otherwise, one deadline timer of the event thread). Accepted while `Current` is classified with `CanReadSelection` and its element has the text pattern. `UiaFocusReader.ReadSelection` finds the focused element anew, checks its runtime id, and reads `TextPattern.GetSelection`: no range, nothing selected (an empty range), more than one range, or more than `MaxLength` (1,024) units give no selection. Two reads; only equal texts are the selection.
  - *Clipboard bridge:* its own STA thread with a message-only window (`Win32Clipboard`), which reads its messages while it waits (Windows sends the clipboard's owner messages). `ClipboardFormats.KindOf` tells bytes, a copied enhanced metafile, synthesized, OLE bookkeeping or not restorable. The copy command (`SendInputCopyCommand`) checks consoles (`ConsoleWindowClass`, `CASCADIA_HOSTING_WINDOW_CLASS`) and modifiers, and sends Ctrl+Insert with the correction marker. Seams `IClipboard` and `ICopyCommand` for the tests on a clipboard in memory.
- **Measured:** the copy reached the clipboard 1.4–3 ms after the command in the test windows, 1.8–2.2 ms in Notepad, 5.3 ms in Chrome, 14.8 ms in Word: the engine's 100 ms (`Engine._clipboardTimeout`) stays. UIA's selection read: within the 30 ms deadline in every application tried.
- **Manual round** (2026-12-10; a throwaway probe that every 10 s read the selection, copied it through the bridge, compared the clipboard's formats and bytes before and after, and typed `привет мир` over `ghbdtn vbh`; content-free output): Notepad, Chrome and Word read and copied the selection, the two reads agreed, and the user's paste was their own content each time. Chrome: the text verified. Word: typed, its autocorrect capitalising the sentence start. Notepad: `привет ррр`. An experiment in a new Notepad window found its autocorrect behind it: with spelling and autocorrect on, `ab cd` became `ab dd`, `мама мыла` `мама аааа`; with both off, 8 of 8 exact; one character per `SendInput` 30 ms apart, exact.
- **Found while testing:** the desktop test read every clipboard format as global memory, `CF_BITMAP`'s GDI handle included, and `GlobalLock` on it corrupted the test process's heap (`0xC0000374`, the test host ended mid-run and kept its run-lock permits); it now reads formats in global memory only, as the bridge does.
- **Tests:** `Platform.Windows.Tests` 565 (+89): `SelectionReadingTests` 23, `ClipboardBridgeTests` 24, `ClipboardFormatsTests` 30, `WindowsSelectionReaderTests` 4, `WindowsClipboardBridgeTests` 4, `SelectionTypingTests` 4 (`RequiresDesktop`: typed over a selection and back in Edit and RichEdit; a selection over lines refused). `TestWindow` gained a multi-line RichEdit and `SelectEditText`.
- **CI:** run [48661994315](https://github.com/AlexLikholay/lang-switcher/actions/runs/48661994315) (push) on `736b390`: every job green, quality and perf gates included; on `windows-latest` 3410 tests in 11 projects (`Platform.Windows.Tests` 565, its `RequiresDesktop` reader, bridge and typing tests included), on `ubuntu-latest` 2765 in 8, none failed or skipped.
- **Open for later tickets** (also noted in those tickets): **074** (send `ConvertSelection` once the chord's keys are up), **090** (compose the reader and the bridge; log their counts), **098** (Notepad's autocorrect and plans with an inner space; Ctrl+Insert in the matrix's applications; `NotRestorable` in use; terminals inside applications).
