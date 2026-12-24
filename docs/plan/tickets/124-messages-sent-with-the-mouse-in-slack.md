# 124 — The end of a message sent with the mouse, where the field shows a line break [win]

| Field | Value |
|---|---|
| Milestone | M7 — App, UI, onboarding |
| Environment | `windows-local` |
| Size | S |
| Status | Todo |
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
- [ ] What each messenger shows before the first word of an empty field, recorded.
- [ ] In Slack and in Teams: after a Ukrainian message sent with the mouse `ult ns&␣` → `где ты?␣`; after Shift+Enter it stays.
- [ ] In Slack and in Teams: the same in another chat opened after a Ukrainian message or an unsent draft.
- [ ] Viber and Telegram work as before.
- [ ] The verification stays within its 30 ms.

## Test plan
Windows tests of the reading with repeated runs (`docs/TEST-STABILITY.md` §2); Core tests if the rule changes; a manual round.

## Definition of Done (CLAUDE.md)
- [ ] Acceptance criteria restated, tests listed, task list created
- [ ] Tests written first and observed failing for the right reason
- [ ] Smallest change that makes them pass
- [ ] `dotnet build -warnaserror` and `dotnet test` fully green
- [ ] Self-review against this ticket, ARCHITECTURE and CLAUDE.md; no dead code or untracked TODOs
- [ ] Docs updated; commit message references `#124`
- [ ] Report: what was done, test counts, deferred items, open questions
