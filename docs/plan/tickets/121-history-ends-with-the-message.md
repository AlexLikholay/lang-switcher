# 121 — The context history ends with the message [cloud]

| Field | Value |
|---|---|
| Milestone | M7 — App, UI, onboarding |
| Environment | `cloud` |
| Size | M |
| Status | In progress |
| Blocked by | 114 |
| Blocks | – |

## Goal
A message is not judged by the language of the one before it. Who writes Russian and Ukrainian in one messenger gets each message right from its first word.

## Found (2026-12-24, after the manual round of 114; prototypes on the gate split, set `pair`, from US)
The history is kept per focus context (window and UI Automation element), the last 8 labels, for 10 minutes. A messenger with one input element for all
chats would share it between them (likely for Telegram, **not checked**).

| Variant | Wrong per 10,000 en→ru / en→uk | Recall, % | FP in clean en text |
|---|---|---|---|
| History as it is, text of one language | 0.58 / 0.66 | 99.77 / 99.54 | 5 |
| No history at all | 2.69 / 4.10 | 98.41 / 97.46 | 62 |
| Used for ties only (prior weight about 0) | 0.89 / 2.78 | 99.59 / 98.58 | not measured |
| The field starts with 8 labels of the other Cyrillic language | 177 / 128 | 24.1 / 25.9 | not measured |

- The last row overstates: the harness refuses layout switches, so every word is typed on US; in use the first words of a message suffer.
- Without history the targets of ADR-0023 are missed, so a setting that turns it off, or off by default, was not taken.
- `добрій день` after one Ukrainian message (ticket 120) is this too.

## Decided (the user, 2026-12-24)
Enter clears the history of the field. EvalHarness types each paragraph in a field of its own, so text of one language is expected to keep its numbers.

## Scope
**In**
- Enter ends the history of its focus context, after the token it ends was decided. Say what Shift+Enter (a new line in most messengers) and Tab do.
- **Messages that Enter does not end:** sent with the mouse or Ctrl+Enter, or another chat opened in the same element. Proposed: the first word of a field,
  read as such (`TextBeforeCaretIsAsync`, ADR-0056), starts without history. Weigh the extra read, and a decision made before it.
- Check whether Telegram, Viber and one Chromium messenger give each chat an element of its own; needs the user's Windows session.
- What the last manual layout does then for the first word (ADR-0026), and a mode of EvalHarness that types messages of two languages in one field.
- A new ADR (amends ADR-0007, 0026, 0038), accepted by the user before code.

**Out:** a setting for the history, unless this proves not enough; the weight of a single label (120).

## References
ADR-0007, 0023, 0026, 0038, 0045, 0056; ARCHITECTURE §5.4 steps 6, 8, §6; CONTEXT: context history, context prior, sentence start; tickets 025, 059, 114, 120.

## Projects and interfaces
`Core` (`ContextHistories`, `Engine`), `EvalHarness`, golden suite, `data/eval/regression`.

## Acceptance criteria
- [ ] The ADR with the measurement, mixed messages in one field included, before and after.
- [ ] After eight Ukrainian words and Enter, `ult ns&␣` → `где ты?␣` and `lj,hsq ltym␣` → `добрый день␣`; the same after a message sent with the mouse, as the ADR decides.
- [ ] Inside a message the history works as before; an undo and a manual conversion after Enter remove or replace no label of the message before.
- [ ] The gates pass; no threshold is loosened.

## Test plan
Core tests and golden streams on the fake platform; regression cases; EvalHarness gate split; a manual round in a messenger.

## Definition of Done (CLAUDE.md)
- [ ] Acceptance criteria restated, tests listed, task list created
- [ ] Tests written first and observed failing for the right reason
- [ ] Smallest change that makes them pass
- [ ] `dotnet build -warnaserror` and `dotnet test` fully green
- [ ] EvalHarness gates
- [ ] Self-review against this ticket, ARCHITECTURE and CLAUDE.md; no dead code or untracked TODOs
- [ ] Docs updated; commit message references `#121`
- [ ] Report: what was done, test counts, deferred items, open questions
