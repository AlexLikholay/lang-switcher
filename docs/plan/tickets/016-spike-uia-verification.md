# 016 — Spike: UIA verification and password detection [win]

| Field | Value |
|---|---|
| Milestone | M1 — Tracer bullet & technical spikes |
| Environment | `windows-local` (manual checks in real applications) |
| Size | M |
| Status | Done |
| Blocked by | 001 (human task H9: target apps installed where possible) |
| Blocks | 070, 071 |

## Goal
Measure, before building 070/071, whether UI Automation can verify text before the caret within 30 ms, detect password fields and read selections in the applications that matter.

## Scope
**In**
- Throwaway prototype under `spikes/uia/` (outside the solution build).
- Applications: Notepad (Win11), Word, Chrome, Edge, Firefox, Telegram Desktop, VS Code, Slack or Discord, Windows Terminal, conhost, a Java Swing app, KeePassXC, a browser `<input type=password>`.
- Per app: `TextPattern`/`TextPattern2.GetCaretRange` availability; time to read N chars before the caret (p50/p95 over ≥ 50 runs); `IsPassword` correctness; selection read; behaviour with `ConnectionTimeout`/`TransactionTimeout` ≈ 30 ms; whether `PasswordStatus` would be `Unknown`.
- Output: `docs/spikes/016-uia-verification.md` with the results table and recommendations (default `verification` and `passwordUnknown` per app for 031; implementation notes for 070/071).

**Out:** product code.

## References
ARCHITECTURE §5.5, §6, §11.2; ADR-0002, ADR-0008, ADR-0010, ADR-0024.

## Projects and interfaces
None in the solution; `spikes/uia/` and `docs/spikes/`.

## Acceptance criteria
- [x] Results table complete for every listed app installed on the dev machine (missing apps marked "not installed"). Every listed application was installed; the user installed Firefox for the spike. Word is installed but not activated: its documents are read-only, so reads were measured but nothing could be typed. Slack and Discord were both measured. See [docs/spikes/016-uia-verification.md](../../spikes/016-uia-verification.md).
- [x] p50/p95 per app for caret-text reads; explicit go/no-go on the 30 ms budget.
  - **Go:** a full read takes p95 2.6–5.6 ms in 11 applications, 18.5–19.0 ms in Word; one Telegram run of three reached 74 ms.
  - **Unavailable:** Java Swing, and Firefox's page document after its accessibility starts.
  - **Useless:** VS Code's editor always mismatches.
- [x] Password detection correct/incorrect/unknown per app; browser password fields tested in at least two browsers.
  - **Correct:** Chrome, Edge, Firefox and KeePassXC.
  - **Unknown:** Swing, because the frame answers for every field.
  - **Incorrect by `IsPassword` alone:** Firefox after a restart with the focus already in the password field; ADR-0033 makes it `Unknown`.
- [x] Recommendations section consumed by 031, 070 and 071 (referenced from those tickets): "From 016" notes in 031, 070 and 071, and in 072, 017 and 098.
- [x] RISKS R5–R7 updated with findings, and five rows added to the measurements log.

## Test plan
This spike's verification is its measurement protocol: scripted, repeatable runs (≥ 50 per measurement) documented with the script; no product tests. No golden pairs.

## Definition of Done (CLAUDE.md)
- [x] Acceptance criteria restated, measurement plan listed, task list created
- [x] Measurement script written first and checked on one app (self-test on a child window's Edit and RichEdit, then Notepad with the user)
- [x] Smallest prototype that answers the questions
- [x] `dotnet build -warnaserror` and `dotnet test` of the solution still green (spike code is outside it)
- [x] EvalHarness gates: n/a
- [x] Self-review; prototype clearly marked throwaway
- [x] Docs updated (spike report, RISKS, ticket status, ROADMAP board); commit message references `#016`
- [x] Report: findings, go/no-go, open questions

## Implementation notes (2026-11-30)
- **Baseline:**
  - **Red at first:** the session had US-International (`F0010409`) loaded although it is not in the user's language list. That failed the precondition of `RuddshchAndSpace_OnRussian_BecomesHello_AndTheLayoutSwitchesToUs` (one English layout).
  - **After the unload:** the layout was unloaded with the user's consent (`UnloadKeyboardLayout`), and then 695 of 695 tests passed. Three full runs did not load it again, so the test suite's temporary loads of US-International were not the cause this time.
  - **Other failures were the user's activity:** two runs failed E2E tests whose window could not take the foreground while the user worked in another window.
- **Prototype** (`spikes/uia/`, throwaway, [README](../../../spikes/uia/README.md)):
  - A .NET 10 console application outside `LangSwitcher.slnx`. It calls UIA through the vtable slots of the `UIAutomationClient` type library in `UIAutomationCore.dll`, dumped on the machine with the ids and GUIDs.
  - Modes: `selftest` (a hidden child window's Edit and RichEdit), `hang` (that window's STA thread blocked), and `measure` (the focused field, on Ctrl+Shift+F9 or Ctrl+Shift+Y).
  - Test fields: `fields.html` and `SwingProbe.java`.
  - Raw results are content-free JSON lines in `spikes/uia/results/`, which is git-ignored.
- **Found while building it:**
  - **Timeouts:** UIA refuses timeouts under 50 ms. The first self-test ran with the defaults unnoticed, so the tool now stops when a timeout is refused. The timeouts are process-wide.
  - **Firefox's document:** the tool typed its probe into the field Firefox reported as its page document, and left it there, because the reads found no caret range. In round 2 that field was the test page's password field, the case ADR-0033 closes. Classifying the focus again for 1 s (from round 2 on) did not help, because the document answer outlived it.
- **Rounds** (61 measurements, 2,200 timed reads):
  - Round 1: every application.
  - Round 2: browsers reopened with the first query in the password field, plus Electron applications measured warm.
  - Round 3: MSAA role and state for the applications of round 1.
  - Round 4: how soon UIA shows a typed key.
  - The hang experiment ran three times.
- **Decisions** (proposed by the spike, accepted by the user on 2026-11-30):
  - [ADR-0032](../../adr/0032-uia-timeouts-and-caller-deadlines.md): 50 ms UIA timeouts, with budgets as the caller's deadlines. It amends ARCHITECTURE §4.1, which gave every UIA call a 30 ms timeout that UIA refuses; §11.2 names the 30 ms as the verifier's deadline.
  - [ADR-0033](../../adr/0033-resolved-element.md): the resolved element of ADR-0024. It amends ARCHITECTURE §6.
  - CONTEXT: *resolved element*.
- **CI:** [run 46507848856](https://github.com/AlexLikholay/lang-switcher/actions/runs/46507848856) (push) on `745150e`.
  - **First attempt:** failed one test on `windows-latest`, `WindowsLayoutServiceTests.SwitchToAsync_OfAWindowThatRefusesTheRequest_ReturnsFalseWhenTheTimeoutEnds` from ticket 013. A refusing window gave `false` after 79.7 ms, outside the test's 50–75 ms range. This ticket changes no code in the solution: the delay is runner timing (RISKS R22).
  - **Re-run of the failed job (attempt 2):** passed, 695 tests in 11 projects on `windows-latest` (116 s) and 280 on `ubuntu-latest` (84 s), none skipped.
  - **The test was left as it is:** whether its upper bound fits the shared runner is the user's decision.
- **Open for later tickets** (also noted in those tickets):
  - **031:** the profile defaults (terminals `verification: required`), plus the open question on VS Code.
  - **070:** the client, deadlines, password status, re-querying Chromium panes, first-query costs, interop, and console process names.
  - **071:** the caret path per application, the deadline, the result mapping, and the last key.
  - **072:** read the selection twice; consoles only through the clipboard.
  - **017:** focus-window threads.
  - **098:** what the spike could not check.
