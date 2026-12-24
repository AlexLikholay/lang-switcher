# 124 — The end of a message sent with the mouse, where the field shows a line break [win]

| Field | Value |
|---|---|
| Milestone | M7 — App, UI, onboarding |
| Environment | `windows-local` |
| Size | S |
| Status | Done |
| Blocked by | 120, 121 |
| Blocks | 104 |

## Goal
A message sent with the mouse or Ctrl+Enter ends in Slack and Microsoft Teams as it does elsewhere, so that the next one is not judged by its language (ADR-0062); and a chat is not judged by the language of the chat before it.

## Found (2026-12-24, in 120)
- ADR-0062 finds such an end by reading: nothing at all may be before the first words. An empty Slack field shows white space there, by all signs a line break
  (ADR-0064), so the reading answers `LineStart` and the history of the message before stays.
- **Reproduced by the user in Slack (2026-12-24, Windows 11, a build of 120 that has ADR-0064's rule):** `привіт дякую сьогодні гарна дуже хочу гуляти` sent with the mouse, the switch to US,
  `ult ns&␣` stays as typed. That is the unseen twin of ADR-0038 with the message before in the history. 121's manual round had reported such a message as working,
  without saying in which messenger.
- **It crosses chats (the user, the same day):** the Ukrainian phrase in one chat, then another chat opened, the switch to US, `ult ns&␣`: it stays there too. So Slack's chats share one
  focus context, and ADR-0062's reading for "another chat opened in the same element" fails for the same reason. This is the case that matters: at the user's work one
  person often writes Ukrainian to one colleague and Russian to another, while two Cyrillic languages in one chat are rare.
- **Microsoft Teams has the same defect, Viber and Telegram do not** (the user, the same day). Slack and Teams both draw their field with Chromium, Viber and Telegram do not, so the
  cause is probably Chromium's and other such applications have it too (**not checked**).
- **The phrase matters:** `ult` converts whatever the history with fewer than four Ukrainian labels. `привіт як справи, давно не бачились` gives three (`давно` and `не` are words
  of both languages, `як` is short), so it proves nothing sent once.
- A line break alone cannot decide it: after Shift+Enter the first word of a line has one before it too, and that is the same message.

## Scope
**In**
- The case above as the test: `где ты?` is right.
- See what the field shows before the first word: which characters, and whether they are the field's own or of the page before it (a text range in Chromium may leave its
  element). Content-free: code points of white space only.
- A rule that tells an empty field from a new line, for example only line breaks up to the start of the element. A new ADR, accepted by the user before code.
- Teams as a full case beside Slack; Viber and Telegram as the ones that work and must go on working. A look at Discord and at a chat in a browser, which are Chromium too.

**Out:** the sentence start (ADR-0064).

## References
ADR-0032, 0045, 0062, 0064; ARCHITECTURE §6; tickets 016, 071, 098, 121.

## Projects and interfaces
`Platform.Windows` (`UiaFocusReader`, `CaretTextComparison`), possibly `ITextVerifier`, `Core` (`Engine.FindMessageStartAsync`).

## Acceptance criteria
- [x] What each messenger shows before the first word of an empty field, recorded.
- [x] In Slack and in Teams: after a Ukrainian message sent with the mouse `ult ns&␣` → `где ты?␣`; after Shift+Enter it stays.
- [x] In Slack and in Teams: the same in another chat opened after a Ukrainian message or an unsent draft.
- [x] Viber and Telegram work as before.
- [x] The verification stays within its 30 ms.

## Test plan
Windows tests of the reading with repeated runs (`docs/TEST-STABILITY.md` §2); Core tests if the rule changes; a manual round.

## Definition of Done (CLAUDE.md)
- [x] Acceptance criteria restated, tests listed, task list created
- [x] Tests written first and observed failing for the right reason
- [x] Smallest change that makes them pass
- [x] `dotnet build -warnaserror` and `dotnet test` fully green
- [x] Self-review against this ticket, ARCHITECTURE and CLAUDE.md; no dead code or untracked TODOs
- [x] Docs updated; commit message references `#124`
- [x] Report: what was done, test counts, deferred items, open questions

## Implementation notes (2026-12-24)
- **ADR-0065** (accepted by the user before code; what each messenger shows before the first word is in its table). The line break in Slack, Teams and Discord is the page's: a text
  range in Chromium leaves its element. Shift+Enter's line break is the field's own, so the two can be told apart by where the field starts.
- **`UiaFocusReader.ReadBeforeCaret`** compares the start of what it read with the start of the element's `DocumentRange`, only where the element has no caret range (Chromium) and a line break is right before the token, and
  leaves out what is before the field (`CaretTextComparison.WithinField`). `Core`, `ITextVerifier` and the fake platform are unchanged.
- **Found by the repeated runs:** at first the comparison was made in every element, and 2 of 50 runs failed ([51654991790](https://github.com/AlexLikholay/lang-switcher/actions/runs/51654991790)):
  `ATokenAfterALineBreak_StandsAlone` on an Edit control, read in 55 and 35 ms. Timed step by step on a throwaway branch ([51657718169](https://github.com/AlexLikholay/lang-switcher/actions/runs/51657718169), 20 runs that
  fail on purpose to print the times): the first `CompareEndpoints` of the process takes 1.2 to 14.6 ms, JIT 0.2 to 0.3 of it, the later ones 0.1 to 0.4 ms. Decision 4 of ADR-0065 (the user) limits it to
  elements without a caret range. The manual round was made before that; the path of Slack and Teams is the same, Telegram and Viber are read as before the ticket.
- **Not more conversions:** a line break already let a word stand alone and start a sentence; only `LineStart` becomes `TextStart`.
- **Why not simply read from the field's start:** in Edge that took 7.5 ms at 300 lines on top of a read of 10 ms; the comparison takes 0.1–0.6 ms at any length.
- **What no automatic test covers:** a field with a page around it. The tests check the rule on texts and the three new UIA calls on Edit and RichEdit controls; Chromium is the manual round's.

### Manual round (the user, 2026-12-24; Windows 11, Release build, default settings)
`привіт дякую сьогодні гарна дуже хочу гуляти` on the Ukrainian layout, then `ult ns&␣` on US:

| | Slack | Teams | Telegram | Viber |
|---|---|---|---|---|
| Sent with the mouse | `где ты?` | `где ты?` | `где ты?` | `где ты?` |
| After Shift+Enter | stays | stays | – | – |
| Another chat, a draft left in the first | `где ты?` | `где ты?` | `где ты?` | `где ты?` |

- **The log agrees:** 8 corrections applied, 2 `Ambiguous`, no refused verification. Verifications (20): p50 5.8 ms, p95 6.9 ms, at most 11.5 ms of 30.
- Discord was measured by the probe, not tried with the build. A chat in a browser was not checked: 098.

### Tests
- **5314 on Windows in 11 projects** (5302 before), none failed or skipped. 12 new in `Platform.Windows.Tests`: `CaretTextComparisonTests` (10), three of which failed before the rule, and
  `WindowsTextVerifierTests.TheFieldsOwnText_IsReadFromItsStart_AndItsStartCompared` (2). EvalHarness replays `Core`, which did not change; CI runs its gates.
- **Stability self-check** (`docs/TEST-STABILITY.md` §1): *cold first paths*, the control is read once before (`UiaReadWarmUp`); *failures name their cause*, the outcome gives the failed call's code and
  what was missing. No timing bound, no subscription. The desktop test runs in `KeyboardInputCollection`, with nothing beside it.
- **Repeated runs** (§2): [flake-rate run 51658823579](https://github.com/AlexLikholay/lang-switcher/actions/runs/51658823579) on `47c416d`, the verifier and caret-text tests of `Platform.Windows.Tests`,
  50 `windows-latest` runs, 0 failures (the first version: 2 of 50, above).
- **CI:** [run 51658824150](https://github.com/AlexLikholay/lang-switcher/actions/runs/51658824150) (push) on `47c416d`: all 9 jobs green; 5314 tests in 11 projects on `windows-latest`, 4222 in 8 on
  `ubuntu-latest`, none failed or skipped.
