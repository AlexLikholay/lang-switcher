# 034 — Exceptions after a corrected word is deleted [win]

| Field | Value |
|---|---|
| Milestone | M7 — App, UI, onboarding |
| Environment | `windows-local` |
| Size | M |
| Status | Todo |
| Blocked by | 033, 070, 072, 073 |
| Blocks | 093 |

## Goal
The second optional rule of ADR-0043, decision 4: deleting exactly the corrected word by Delete, by typing or by pasting over
the selection records its exceptions. Off by default.

## Scope
**In**
- Knowing the selection before the key that deletes it: the keys pass the hook at once, so it must have been read before.
  Measure first, on the applications of spike 016, which way is in time (UIA's selection events, or a read after each input
  that may change the selection) and what it costs. Nothing is read while the rule is off.
- The rule in `Core`: its conditions are ADR-0043's; a selection not read in time records nothing.
- Its setting, off by default; layout and typo corrections alike.

**Out:** a cut, a paste by mouse, a Backspace over the selection; the setting's control (093).

## References
ADR-0043; ADR-0027, ADR-0032; ARCHITECTURE §4.1, §5.6, §6; spike 016.

## Projects and interfaces
`Core`, `Platform.Abstractions`, `Platform.Windows`, `Platform.Fake`, `UserData`, `App`, their tests.

## Acceptance criteria
- [ ] Rule on: the corrected word selected (double click, Shift+arrows), then Delete, a printable key, Ctrl+V or Shift+Insert: its exceptions are recorded once.
- [ ] Nothing is recorded for: two words, Ctrl+A over other text, part of the word, a cut, Backspace, a word typed since the correction, another focus, an unreadable field, a late reading.
- [ ] Rule off: no selection is read and nothing is recorded.
- [ ] The hook and decision budgets hold.

## Test plan
Core tests on the fake platform; `RequiresDesktop` tests on real controls; a manual round in Notepad, Word, a browser and
Telegram.

## Definition of Done (CLAUDE.md)
- [ ] Acceptance criteria restated, tests listed, task list created
- [ ] Tests written first and observed failing for the right reason
- [ ] Smallest change that makes them pass
- [ ] `dotnet build -warnaserror` and `dotnet test` fully green on Windows incl. `RequiresDesktop`
- [ ] EvalHarness gates
- [ ] Self-review against this ticket, ARCHITECTURE and CLAUDE.md; no dead code or untracked TODOs
- [ ] Docs updated; commit message references `#034`
- [ ] Report: what was done, test counts, deferred items, open questions
