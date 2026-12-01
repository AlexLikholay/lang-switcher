# 021 — Token buffer, reset triggers, segmentation [cloud]

| Field | Value |
|---|---|
| Milestone | M2 — Core on the fake platform + golden pairs |
| Environment | `cloud` |
| Size | M |
| Status | Todo |
| Blocked by | 014, 020 |
| Blocks | 022, 023 |

## Goal
The full token-buffer semantics of CONTEXT and the ambiguous-edge-key segmentation of ADR-0003/ADR-0022.

## Scope
**In**
- Append/pop; every buffer reset trigger (mouse down, focus change, navigation keys, Delete, Escape, Ctrl/Alt/Win chords, user layout switch, foreign injected input); modifier-only presses are not triggers (ADR-0021).
- Previous token retained (for the pair rule) with its boundary kind.
- Focus not yet classified ⇒ nothing buffered and the current token is marked incomplete; password field ⇒ nothing buffered.
- Dead-key flag ⇒ token not auto-convertible.
- Segmentation: leading/trailing ambiguous keys as letter or punctuation per candidate layout; inner apostrophe/hyphen per `ILanguageInfo.InWordChars`.
- Parity: the 012 hook-counter spec table passes against this buffer.
- **From 011:** `KeyKind.Other` keys can type text that no layout map renders (numpad digits and operators with Num Lock on). Unless an `Other` key-down resets the buffer or marks the token unconvertible, the buffer drifts from the text; decide which, with a test.

- **From 012:** the spec table is `tests/Shared/PrintableKeyCountSpec.cs` (31 rows of input events and the count after them); link it into Core.Tests as `Platform.Windows.Tests` does and give every row's count with the token buffer. Function keys and the keys no layout map covers reset the count (decision of 2026-11-29, CONTEXT), which settles the `Other` question above: they reset the buffer; marking a token unconvertible on top remains possible. A shortcut (Ctrl, Alt or Win held) resets even for Space, Enter, Tab and Backspace.
- **From 014:** `TokenBuffer.Apply(InputEvent)` already gives every row's count: the spec table is linked into Core.Tests (`TokenBufferTests.Count_FollowsTheSpecTable`), so this ticket keeps it green while it adds the previous token, focus, the dead-key flag and segmentation. Its shortcut test is Core's own (`Ctrl`, `Alt` or `Win` in the modifiers); Platform.Windows has its own `KeystrokeExtensions.IsShortcut`. `Rendering.Render` gives `null` for a token with a key the layout does not render or with a dead key: an unknown as-typed text is no action, such a candidate is skipped.
- **From 020:** replayed streams run through `FakePlatform` (Platform.Fake): `KeystrokeScript.Press` gives navigation, Delete, Escape, function and other keys, shortcuts (`Press(kind, ModifierState.Ctrl)`) and modifier keys pressed alone; `Click()` is a mouse-down and `SwitchLayout(id)` the user's switch, each reported and resetting the fake gate's count. Foreign input and focus changes are not scriptable yet: add a script step (the source then reports `ForeignInput` and resets its count, as the hook does) and use `FakeFocusContextProvider.Publish`. The fake gate's counter passes the 012 spec table too (`PrintableKeyCounterTests` in Platform.Fake.Tests).

**Out:** filter (022); decisions (023+).

## References
ARCHITECTURE §5.1, §5.4 step 1; ADR-0003, ADR-0006, ADR-0010, ADR-0021, ADR-0022; CONTEXT: token buffer, buffer reset trigger, ambiguous edge key.

## Projects and interfaces
`Core` (token buffer, segmenter), `Core.Tests`.

## Acceptance criteria
- [ ] One test per reset trigger in CONTEXT; a test that Shift, Ctrl or Alt pressed alone does not reset.
- [ ] `ghbdtn?` in US yields the interpretations core `ghbdtn` + trailing `?` and, for ru, core `привет` + `,`.
- [ ] `lzre.` in US yields a uk interpretation `дякую` (`.` as the letter ю).
- [ ] An inner apostrophe stays inside the word for uk (`м'ята` typed in US through the uk apostrophe key per snapshot).
- [ ] A token containing a dead key is flagged not auto-convertible.
- [ ] The 012 spec table passes (hook counter and buffer agree).

## Test plan
Unit tests and replayed keystroke streams through the fake platform. Golden pairs: `ghbdtn? → привет,`, `lzre. → дякую` (segmentation level).

## Definition of Done (CLAUDE.md)
- [ ] Acceptance criteria restated, tests listed, task list created
- [ ] Tests written first and observed failing for the right reason
- [ ] Smallest change that makes them pass
- [ ] `dotnet build -warnaserror` and `dotnet test` fully green (no skipped tests)
- [ ] EvalHarness gates: n/a (EvalHarness arrives in 050)
- [ ] Self-review against this ticket, ARCHITECTURE and CLAUDE.md; no dead code or untracked TODOs
- [ ] Docs updated (CONTEXT if needed, ticket status, ROADMAP board); commit message references `#021`
- [ ] Report: what was done, test counts, deferred items, open questions
