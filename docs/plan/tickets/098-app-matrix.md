# 098 — Injection hardening + real-app matrix [win]

| Field | Value |
|---|---|
| Milestone | M7 — App, UI, onboarding |
| Environment | `windows-local` (manual checks in real applications) |
| Size | M |
| Status | Todo |
| Blocked by | 035, 052, 084, 087, 090 |
| Blocks | 104 |

## Goal
Prove the composed product (real packs, calibrated thresholds, every platform port) in real applications, fix injection issues found, and turn every observed false positive into a regression case.

## Scope
**In**
- The app as composed by 090 (no UI needed), with real packs and the calibrated `thresholds.json` from 052.
- Matrix: Notepad, Word, Chrome, Edge, Firefox, Telegram, VS Code, Windows Terminal, Slack or Discord, Microsoft Teams (120, wish of the user), KeePassXC (must be excluded), browser password fields (no action), an elevated window (`Unsupported`), an RDP client (excluded).
- Per app: correction, Enter/Tab semantics preserved, Word AutoCorrect quirk, fast typing during a correction, undo after Space only, manual conversion, selection conversion.
- A scripted 15-minute mixed-typing protocol per app (a fixed text script typed by hand).
- Results in `docs/testing/app-matrix.md`; fixes for injection issues, or follow-up tickets for larger ones.
- Every unwanted change becomes a case in `data/eval/regression/`.
- **From 016** (what the spike could not check):
  - typing in an activated Word;
  - a no-echo password prompt in a terminal (ssh, sudo), expected `VerifyMismatch`;
  - VS Code with `editor.accessibilitySupport: on`;
  - Chrome's first query after a cold start;
  - Firefox started with the focus already in a password field, expected `Unknown` (ADR-0033).

- **From ADR-0035 (2026-12-08):** per app also typo correction in modes `hint` and `auto`: a hint and its hotkey, an
  automatic typo and combined correction, their undo. Check applications with their own correction (Word's
  AutoCorrect, Telegram, browsers' spell check). A conflict found gets `typo: hint` or `typo: off` in the built-in
  profiles, with its evidence in `docs/testing/app-matrix.md`.

- **From 070:** check in real use how often the focus provider finds a change by polling (`ChangeFoundByPolling`: no WinEvent reported it) and passes its deadline (`DeadlinePassed`); whether a classic console's process name is the shell (`cmd.exe`, expected from spike 017, not checked by hand); an ordinary Windows Terminal reads as read-only to UIA, so it is `Unknown` (no automatic correction there, as `verification: required` decides anyway). Chromium browsers give their page's read-only document (`Unknown`) for a moment on the first click into a page.
- **From 071:** count in real use how often the verifier reads again for the last keys (`ReadAgain`), ends at its deadline (`DeadlinePassed`) and finds the focus moved on (`FocusMovedOn`) when typing by hand; spike 016's question on VS Code (verification always mismatches in its editor). Word was measured with a Microsoft 365 trial on the dev machine: cancel it once Word is checked here.
- **From 072** (manual round of 2026-12-10, a probe on the dev machine):
  - **Notepad's autocorrect corrupts text typed after a space:** with spelling and autocorrect on (Windows 11 Notepad's default), a burst of `KEYEVENTF_UNICODE` text that has a space inside is changed after the space (`ab cd` → `ab dd`, `мама мыла` → `мама аааа`, `привет мир` → `привет ррр` typed over a selection, not every time); with both off, 8 of 8 variants exact; typed one character per `SendInput` 30 ms apart, exact. It hits every plan with a space inside its text: a selection's conversion and the retroactive pair (030); a correction's Space is its last key. Typing a plan word by word with a pause would change ADR-0021's single `SendInput`: decide it here with a new ADR, after measuring other applications that autocorrect (Word, mail, chat).
  - **Ctrl+Insert** is the bridge's copy command (Ctrl+C interrupts the program in a terminal inside an application: the probe interrupted itself in the Claude app's terminal panel). Measured copies: Notepad 1.8–2.2 ms, Chrome 5.3 ms, Word 14.8 ms, test windows 1.4–3 ms: the engine's 100 ms keeps. Check that the applications of the matrix copy with Ctrl+Insert (where one does not, nothing is converted).
  - **Clipboard formats:** an OLE copy (most applications) holds `DataObject`, `Ole Private Data` and `EnterpriseDataProtectionId`, which the bridge skips; any other format it cannot save stops the copy (`NotRestorable`), e.g. Office's OLE objects. Count how often `NotRestorable` happens in use.
  - **Word** capitalises a word at a sentence start (`Ghbdtn`), so the probe's exact text did not match there; the reader and the bridge read it.
  - **Embedded terminals** (VS Code's, JetBrains', the Claude app's) are not detected as consoles: the selection reader and the bridge treat them as text fields; check what a selection's conversion does there.

- **From 115 (2026-12-25, ADR-0073):** in each application: whether the hotkey *add selection* and the tray's entry read the selected
  word, and whether a copy with nothing selected gives the caret's line (a line break in it is what tells).

- **From 099 (2026-12-28, ADR-0077):** with the hint popup on: in each application the popup takes no focus and the hint can still be accepted; also
  over an application in full screen.

- **From 096 (2026-12-28):** a field whose first reading through UI Automation fails stays unread (nothing is verified, no selection) until the focus
  moves (seen once in 50 runs on a busy CI runner): count in real use how often `FocusDiagnostic.ReadFailed` leaves a field so, and whether to read it again.

**Out:** UI polish (091–097).

- **From 090:** run the composed app with the real packs: copy CI's `language-packs` artifact to `packs\` next to `LangSwitcher.App.exe` (or `--packs-dir <folder>`), its diagnostics log is `%LOCALAPPDATA%\LangSwitcher\logs\langswitcher.log` (counts and durations every 10 minutes and at the stop: `FocusDiagnostic`, `VerificationDiagnostic`, `SelectionDiagnostic`, `ClipboardDiagnostic`, `KeyboardHookDiagnostic`, `KeyboardHookMetric`, `EngineMetric`, …), which answers 070's, 071's and 072's questions on real use.
- **From 034 (2026-12-20):** at a sentence start in Word `cgfcb,j` (спасибо) stays as typed, while in the middle of a sentence it is corrected: most likely Word capitalises the word at its comma, so verification finds other text than was typed (`VerifyMismatch`, safe). Confirm it, and decide whether it is worth a profile quirk. 2026-12-25: Word's capital is confirmed as the cause of a failing undo there; ticket 126 looks at both.
  Verification ignores the first letter's case and the kind of apostrophe since ADR-0071 (126): check `cgfcb,j` and `gj'njve` in Word, and in any application that capitalises while typing, whether the capital comes back after the correction.
- **From 113 (2026-12-23):** a retroactive pair now types up to four short words with the long one (ADR-0057), so its plan has up to four
  Spaces inside its text: 072's finding on Notepad's autocorrect meets it more often. Try `nj z yt gjqle␣` with the pair on.
- **From 116 (ADR-0072, 2026-12-25):** plans of the kind typo have Spaces inside their text now too: try `zr cghhfdb␣` and `lj,bhq ltym␣` in the typo mode `auto`; in
  `hint`, `lj,bhq ltym␣` and double Right Ctrl.
- **From 117 (ADR-0074, 2026-12-26):** in the typo mode `auto`: `пирвет␣` and `gbhdtn␣`, and `Пирвет␣` as the first word of an empty field, of a new line and after a click into a text (it stays there); a name first in a
  field (`Туччи␣`) stays. Slack and Teams as well, where the page's text is before the field (ADR-0065).
- **From 131 (ADR-0076, 2026-12-26):** in the typo mode `auto`: `приве ткак`, `приветк ак` and, on US, `ghbdt nrfr`, each with Space, become `привет как`; two Backspaces bring the text back. Also where the application replaces words itself (Word's autocorrect).
- **From 129 (ADR-0075, 2026-12-26):** in the typo mode `auto`: press two neighbouring keys with one finger inside a word (`привпет`, `п` with `е`) and Space, in fast ordinary typing: corrected more often than
  before. Over a remote desktop and in a virtual machine: no new wrong corrections.
- **From 122 (ADR-0061, 2026-12-24):** the pair is on by default, so 072's finding concerns every new user, not only those who turned it on:
  settle it here before the release.
- **From 035 (2026-12-20):** every automatic conversion now needs white space or the start of the text right before the word (ADR-0045). Per app, check that the first word of an empty field, after a line break, after an emoji or a mention and in a list item is still corrected; a `VerifyMismatch` there means the application shows a character of its own before the word.
- **From 092 (2026-12-20):** per application, open the correction journal from the tray after a correction: the caret stays in the text, **Undo** gets enabled where the text can be read and restores the word, and a click on the window takes no focus.

- **From 121 (ADR-0062):** per messenger, the same Ukrainian sentence of six words or more, Shift+Enter, then `ult ns&␣` on US: it stays, as the message goes on
  (Slack does; Telegram gave `где ты?` once, with a sentence not recorded). Where it converts, the application may give only the caret's line as the text before the caret.
- **From 112 (ADR-0056):** type `vs␣` first in an empty field of each application: `мы␣` is expected. Where it stays, the application reports
  text before the caret (a placeholder, a hidden character). Slack shows a line break there, which counts as a start since ADR-0064 (120).
- **From 124 (ADR-0065):** in a browser's chat, not checked yet: a Ukrainian sentence sent with the mouse, then `ult ns&␣` on US gives `где ты?␣`. A field
  right after its label (`Name:` and an input) may show the label's last character before the first word, which then stays as typed: check one.
- **From 096 (its manual round, 2026-12-29):** in VS Code the hotkey *add selection* finds nothing though a word is selected: its editor says that its selection can be read and then gives an empty one, so the clipboard is not tried (ADR-0073
  reads through it only where the selection cannot be read). The app's text now points to the settings instead. Measure which applications do so, and whether the clipboard may be tried there after an empty
  reading: a copy with nothing selected takes the caret's line in editors, and Ctrl+C may interrupt a program in an embedded terminal (the bridge sends Ctrl+Insert). It would change ADR-0073. Manual conversion of a selection has the same limit.
- **From 095 (2026-12-27):** a profile is found by the process of the focus window, which in an application that shows web pages (WebView2: `msedgewebview2.exe`) or a store application can be another than the window's own. Per app, exclude it on the settings' *Applications* page by its own name and check that the tray says so; where it does not, note which process the focus is in.

## References
ARCHITECTURE §5.5, §6, §10; ADR-0008, ADR-0010, ADR-0024, ADR-0025.

## Projects and interfaces
`App`, `Platform.Windows`, `E2E.Tests`, `docs/testing/`, `data/eval/regression/`.

## Acceptance criteria
- [ ] Matrix complete for every installed app; each row pass/fail with notes.
- [ ] Zero unwanted changes in the 15-minute protocol in every app; any found is fixed or blocks this ticket.
- [ ] Password fields, KeePassXC and elevated/RDP windows: no buffering, no action (confirmed via the content-free diagnostics counters).
- [ ] New regression cases added and green in EvalHarness.

## Test plan
Manual matrix protocol; E2E regression tests for every fixed injection issue; EvalHarness regression set. Golden forbidden cases (password, `Unknown`, excluded apps) re-checked end-to-end.

## Definition of Done (CLAUDE.md)
- [ ] Acceptance criteria restated, tests listed, task list created
- [ ] Tests written first and observed failing for the right reason (for each fix)
- [ ] Smallest change that makes them pass
- [ ] `dotnet build -warnaserror` and `dotnet test` fully green on Windows incl. `RequiresDesktop`
- [ ] EvalHarness gates: run (regression set grew); green
- [ ] Self-review against this ticket, ARCHITECTURE and CLAUDE.md; no dead code or untracked TODOs
- [ ] Docs updated (app matrix, RISKS, ticket status, ROADMAP board); commit message references `#098`
- [ ] Report: matrix summary, fixes, new cases, deferred items, open questions
