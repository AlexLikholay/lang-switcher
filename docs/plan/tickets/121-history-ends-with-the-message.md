# 121 — The context history ends with the message [cloud]

| Field | Value |
|---|---|
| Milestone | M7 — App, UI, onboarding |
| Environment | `cloud` |
| Size | M |
| Status | Done |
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
ADR-0007, 0023, 0026, 0038, 0045, 0056, 0062; ARCHITECTURE §5.4 steps 6, 8, §6; CONTEXT: context history, context prior, sentence start; tickets 025, 059, 114, 120.

## Projects and interfaces
`Core` (`ContextHistories`, `Engine`), `EvalHarness`, golden suite, `data/eval/regression`.

## Acceptance criteria
- [x] The ADR with the measurement, mixed messages in one field included, before and after.
- [x] After eight Ukrainian words and Enter, `ult ns&␣` → `где ты?␣` and `lj,hsq ltym␣` → `добрый день␣`; the same after a message sent with the mouse, as the ADR decides.
- [x] Inside a message the history works as before; an undo and a manual conversion after Enter remove or replace no label of the message before.
- [x] The gates pass; no threshold is loosened.

## Test plan
Core tests and golden streams on the fake platform; regression cases; EvalHarness gate split; a manual round in a messenger.

## Definition of Done (CLAUDE.md)
- [x] Acceptance criteria restated, tests listed, task list created
- [x] Tests written first and observed failing for the right reason
- [x] Smallest change that makes them pass
- [x] `dotnet build -warnaserror` and `dotnet test` fully green
- [x] EvalHarness gates
- [x] Self-review against this ticket, ARCHITECTURE and CLAUDE.md; no dead code or untracked TODOs
- [x] Docs updated; commit message references `#121`
- [x] Report: what was done, test counts, deferred items, open questions

## Implementation notes (2026-12-24)
- **ADR-0062** (accepted by the user before code; the measurement is there). Enter ends the message; Shift+Enter and Tab do not; a message sent otherwise is
  found by reading at the first held word, with up to four words of one key before it.
- **Found in the measurement: the last manual layout.** With the history gone it decides every message anew, so clearing the history alone
  made an old switch worse (uk text, last manual ru: 25 → 78 wrong per 10,000). It now tells the language only until its message ends (`ManualLayout.TellsLanguage`),
  and after that only picks between layouts of one language.
- **A switch right before the first word** belongs to the new message, though it is older than the reading: `Engine` counts the word boundaries,
  clicks and shortcuts (`_words`) and compares places. A manual conversion of a first word labels it before its boundary; that label stays too.
- **One reading, not two:** its answer also serves the correction of the same text and ADR-0056's question. Nothing is read where there is nothing to end.
- **Which elements messengers use** decides nothing any more (ADR-0062, consequences).

### Measured
- **Gate split, `pair` and `normal.verified`, before and after:** every number of `report.json` but the golden and regression cases is identical: clean, broken,
  typo, combined, phrases, counters.
- **Golden suite on the real packs:** 38 → 35 differences of 260 (the 3 are new cases the old code fails). **Regression:** 213 cases, 4 → 0 failures (`messages.tsv`, 5 new).
- **Message mode** (`eval run --messages`, set `pair`, 3,000 messages per language), typed on US, wrong per 10,000 / recall %: uk between ru messages 0 / 99.0 whatever
  the last manual layout; ru between uk ones 0.9 / 99.9, with last manual uk 4.4 / 99.8; uk only 0.6 / 99.0, with last manual ru 8.1 / 98.9 (the first
  message of a field, before any Enter). The other directions: no wrong conversion, recall 96.4 to 97.7.
- **Tests:** 4146 on Linux in 8 projects (4082 before). `MessageEndTests` (47), `MessageModeTests` (6), golden cases (4) and others; 30 failed before the engine changed.
- **Checked by mutation:** 16 in Core. Seven survived at first and got tests; now each fails one.
- **Stability self-check** (`docs/TEST-STABILITY.md` §1): keystrokes on fake time, or the harness called; no thread, timer or wall clock of their own: no check applies.
  **Repeated runs** (§2): Core.Tests `MessageEndTests`, `ContextHistoriesTests`, `DecisionPolicyTieBreakTests`, `GoldenSuiteTests` and EvalHarness.Tests
  `MessageModeTests`, `CliTests`, 10 of 10 each, running beside each other.
- **CI:** [run 51594144569](https://github.com/AlexLikholay/lang-switcher/actions/runs/51594144569) (push) on `82e0fc0`: all 9 jobs green; 5211 tests in 11 projects on
  `windows-latest`, 4146 in 8 on `ubuntu-latest`, none failed.

### Manual round (the user, 2026-12-24; Telegram and Slack, Windows 11, default settings)
A Ukrainian message, then `ult ns&␣` on US. The user reports that it works as described:
- **After Enter, after sending with the mouse, and in another chat:** `где ты?`.
- **After Shift+Enter** (the same message): Slack keeps `ult ns&`, as decided; the log has its one `Ambiguous`, the unseen twin of ADR-0038. Telegram gave `где ты?`.
  The user calls neither a bug, though it looks like a double standard.
- **Why Telegram differs is not proved.** Likely the number of labels: replayed on the real packs, `ult` converts with fewer than four Ukrainian labels
  in the message and stays with four or more, and words of both languages (`погода`) give none. Not ruled out: Telegram gives UI Automation only the line of
  the caret as the text before it, so that a new line reads as a new message. The same sentence typed in both would tell; for 098.
- **The log:** no refused verification; verifications p50 3.4 to 4.1 ms, at most 16.6 ms. One decision of 44 took 45 ms (the reading is not in it; cause not looked for;
  the boundary was held 46 ms, under the watchdog's 150 ms); the others are within 2.5 ms at p95.
