# 109 — A third Backspace deletes the undone word [cloud]

| Field | Value |
|---|---|
| Milestone | M7 — App, UI, onboarding |
| Environment | `cloud` |
| Size | M |
| Status | Todo |
| Blocked by | 105 |
| Blocks | 106, 104 |

## Goal
A user who undid a correction often wants the word gone, to type it anew. After the undo's second Backspace (ADR-0050) a
third one deletes the whole undone word, instead of one letter (the user's wish; an option).

## Decisions of the user (2026-12-22)
1. **Time:** the third Backspace counts within a window of its own, from the undo, as the undo window may be almost over by
   then. 3 s by default, with a length of its own that the user can set (proposed by the user).
2. **What ends it:** any other non-modifier key, a click, a focus change, as for the undo window. Backspace then deletes a
   letter again.
3. **Only a new press counts,** as in ADR-0050. A Backspace held down deletes letter by letter.
4. **A retroactive pair is deleted whole,** both words and the Space between them: the user took back one correction of both,
   and `yt` left alone is no word they want.
5. **The text is checked first** where the field can be read: the undone text stands right before the caret. Otherwise the
   Backspace is an ordinary one.

## To ask the user before code
- Whether the option is off by default (proposed: yes, as the other options of undo; it deletes more than one key usually does).
- The range of the window's length (proposed: that of the undo window, ticket 106).

## Scope
**In**
- A new ADR amending ADR-0050 with the decisions above, written first and accepted by the user.
- Core: the window after an undo and its step; undo pending again from the second Backspace's release on; the plan that
  deletes the undone text, types nothing and keeps the layout the undo restored.
- Every kind of correction: layout, typo, combined, pair.
- Afterwards the token is empty and the token before it the previous one; the word typed anew is decided as the first time
  (ADR-0043). The rule of undos counts nothing more, and the deletion records no exception.
- `EngineSettings`: the option and the window's length, applied live.

**Out:** the stored settings and their controls (106); undo from the journal (ADR-0028).

## Notes
- **From 105:** `TokenBuffer.Saved` has the undone token and the one before it; for a pair the text to delete is the undone
  correction's as-typed text, both words. `ReplacementPlan` with an empty text has not been used under a closing yet: check it on
  both platforms. The second Backspace is held, so its release reaches the engine as the key-up the gate swallows.
- Where the text cannot be read, the undo itself goes on (ADR-0025's ticket 027): nothing came between it and the third
  Backspace, so the deletion is proposed to do the same. The ADR says so or not.

## References
ADR-0021, 0025, 0043, 0050; ARCHITECTURE §5.1, §5.6; CONTEXT: undo window, undo, undone token, gate arming.

## Projects and interfaces
`Core` (`Engine`, `TokenBuffer`, `EngineSettings`), `Platform.Fake`, golden suite; `Platform.Abstractions` only if a deletion needs
to be told from an undo.

## Acceptance criteria
- [ ] The ADR, accepted by the user.
- [ ] Option on: `ghbdtn␣`, three Backspaces → empty text, the layout before the correction; `ghbdtn␣` typed anew converts
      (golden).
- [ ] The same for a typo and a combined correction; `yt ,ele␣` corrected as a pair, three Backspaces → both words gone and the
      text before them untouched (golden).
- [ ] Option off: the third Backspace deletes one letter (golden).
- [ ] After the window's timeout, any other key, a click or a focus change, and for a Backspace held down: letter by letter.
- [ ] Where the text before the caret is not the undone text, the Backspace is ordinary.

## Test plan
Core tests on fake time and golden streams; `InputGateTests` if the gate changes; repeated runs per `docs/TEST-STABILITY.md` §2.
An E2E test on Windows lands with 106.

## Definition of Done (CLAUDE.md)
- [ ] Acceptance criteria restated, tests listed, task list created
- [ ] Tests written first and observed failing for the right reason
- [ ] Smallest change that makes them pass
- [ ] `dotnet build -warnaserror` and `dotnet test` fully green
- [ ] EvalHarness gates
- [ ] Self-review against this ticket, ARCHITECTURE and CLAUDE.md; no dead code or untracked TODOs
- [ ] Docs updated; commit message references `#109`
- [ ] Report: what was done, test counts, deferred items, open questions
