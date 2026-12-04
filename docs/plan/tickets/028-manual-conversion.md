# 028 — Manual conversion of the last word + learning [cloud]

| Field | Value |
|---|---|
| Milestone | M2 — Core on the fake platform + golden pairs |
| Environment | `cloud` |
| Size | M |
| Status | Todo |
| Blocked by | 023, 026 |
| Blocks | 029, 032, 060, 074 |

## Goal
Double Right Ctrl converts the last word with cycling, switches the layout and learns from repetition (ADR-0014, ADR-0025, ADR-0027).

## Scope
**In**
- Detector: two Right Ctrl press/release cycles, no other key between, ≤ 300 ms apart (configurable); Ctrl is never swallowed.
- Target: the current token, or the just-finished token only if its boundary was Space.
- Candidates: every candidate layout, OOV allowed; veto, thresholds and eligibility bypassed; ordered by score, then the original; identical renderings deduplicated.
- Cycling state; switches the layout to the target; returning to the original restores the layout active before the first press.
- `PasswordField` → no-op; `PasswordStatus.Unknown` → allowed.
- Learning: in-memory counters per (K with Shift/Caps ignored, target language); at 2 → learned user-lexicon entry via `IUserStore`.
- "Add last word to dictionary" command (tray menu, optional hotkey — ARCHITECTURE §5.6): adds the last finished token's on-screen text to the user lexicon of its language (source `manual`); no-op in password or `Unknown` fields.

- **From 013:** a manual conversion is injected without a held gate (`heldGate: null`), after the openings asked for before; the injector refuses it (`NotInserted`) while Ctrl, Alt or Win is down, so convert on the second Right Ctrl release, not its press.
- **From 020:** `KeystrokeScript.Press(KeyKind.RightCtrl)` presses and releases Right Ctrl alone; `FakeTextInjector` applies a plan without a held gate at once, and a switch can take `FakeLayoutService.SwitchLatency`.
- **From 021:** `TokenBuffer.Current` is the current token and `TokenBuffer.Previous` the just-finished one, with the kind of the boundary that ended it (`BoundaryKind.None` when there is none: a reset trigger, a second boundary or a Backspace with no key of the current token to take back drops it). The buffer keeps nothing in a password field or while the focus is not classified. An incomplete token (`Token.IsIncomplete`) is not the text before the caret, so its Backspace count is unknown: converting it manually would damage the text.
- **From 023:** the policy's candidates are the other installed layouts of an enabled language with a pack that interpret the token and type other text than the as-typed text; identical renderings are deduplicated by the whole rendering, edges included (ARCHITECTURE §5.4 step 5). Eligibility looks up the rendering of the candidate's core, and exceptions are matched on the candidate's core keys: a learned user-lexicon entry is that core's rendering, counted per those keys, so that the next automatic decision finds it.
- **From 026:** a manual conversion should go the same way as an automatic one (`Engine.ConvertAsync`): verification only where the focus can read its text (`CanReadText`), a `Mismatch` aborts, then inject, switch, journal, context history. After `Partial` the buffer forgot its previous token (`TokenBuffer.ForgetPrevious`), so there is nothing to convert manually; after an engine fault the buffer was reset and the next token is incomplete.
- **From 027:** after an undo the token buffer keeps the as-typed token as its previous token, with its Space (decision of 2026-12-04), so the manual conversion of the just-finished token reaches it; the exceptions the undo recorded do not bind manual conversion (it bypasses them, ADR-0014). Double Right Ctrl is a modifier-only press and does not close an open undo window: a manual conversion must close it (`Engine.CloseUndoWindow`), or a Backspace after it would undo the automatic correction with text that is no longer before the caret. `DecisionPolicy.UndoExceptionsFor` gives a conversion's exceptions (every language of the text's layouts); `Engine.UndoAsync` shows the undo plan (backspaces for the text and its Space, the as-typed text, Space).

**Out:** selection (029); hotkey assignment and alternatives (074/094).

## References
ARCHITECTURE §5.6; ADR-0013, ADR-0014, ADR-0025, ADR-0027; CONTEXT: manual conversion, implicit learning, user lexicon.

## Projects and interfaces
`Core` (manual conversion, learning), `Core.Tests` on `Platform.Fake`.

## Acceptance criteria
- [ ] `ghbdtn` + double Right Ctrl (no boundary) → `привет`, layout ru; again → original `ghbdtn`, previous layout (the identical uk rendering is skipped).
- [ ] OOV: `vfif` → `маша` although not in the fixture lexicon.
- [ ] After an Enter boundary, double Right Ctrl does nothing to the previous token.
- [ ] Two manual conversions of `ghbdtn` / `Ghbdtn` to ru → learned entry; one conversion then an engine restart → no entry (counter not persisted).
- [ ] In a password field → nothing happens and nothing is buffered.
- [ ] Right Ctrl, then a letter, then Right Ctrl → not a hotkey; 400 ms apart → not a hotkey.
- [ ] "Add last word" after typing `kek␣` in US → en user-lexicon entry `kek`; afterwards `kek` is vetoed from conversion; in a password field nothing is added.

## Test plan
Replayed streams with fake time on the fake platform; golden pairs above.

## Definition of Done (CLAUDE.md)
- [ ] Acceptance criteria restated, tests listed, task list created
- [ ] Tests written first and observed failing for the right reason
- [ ] Smallest change that makes them pass
- [ ] `dotnet build -warnaserror` and `dotnet test` fully green (no skipped tests)
- [ ] EvalHarness gates: n/a (EvalHarness arrives in 050)
- [ ] Self-review against this ticket, ARCHITECTURE and CLAUDE.md; no dead code or untracked TODOs
- [ ] Docs updated (ticket status, ROADMAP board); commit message references `#028`
- [ ] Report: what was done, test counts, deferred items, open questions
