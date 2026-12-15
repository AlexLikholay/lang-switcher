# 085 — Typo modes, hints, hotkey, undo and learning [cloud]

| Field | Value |
|---|---|
| Milestone | M9 — Typo correction |
| Environment | `cloud` |
| Size | M |
| Status | Todo |
| Blocked by | 028, 031, 083 |
| Blocks | 087, 092, 093, 094, 095 |

## Goal
Everything the user meets in Core: the four modes, the typo hint and its lifetime, accepting it by hotkey, the
conversion cycle with typo texts, undo and journal, ignored hints and per-app limits (ADR-0035, ARCHITECTURE §5.7
steps 5–8).

## Scope
**In**
- **Modes** (`EngineSettings.TypoMode`, default `Hint`):
  - `Off` and `Hotkey`: no hint;
  - `Hint` and `Auto`: as 082 decides;
  - `Paused`: no hint and no automatic correction; the hotkey works.
- **App profile** field `typo: hint|off` (`data/profiles/README.md`, merged as the other fields). A `strict` profile
  allows hints only.
- **The hint:** `Engine.TypoHintChanged` (as-typed text, suggestion, language; or none), raised on the engine thread
  for the tray. The hint belongs to the last word while it can be replaced: the current token, or the previous token
  ended by Space (ADR-0025). It ends:
  - when the next token's first key is typed;
  - on any buffer reset trigger;
  - when it is accepted;
  - on a Backspace into its word.

  Never logged; its `ToString` prints lengths only.
- **Ignored hints:** a hint ended by the next token, its word unchanged, counts for (language, lower-cased form). The
  counters live in memory only. At 3, `AddTypoException(…, Ignored)`.
- **Conversion cycle** (ADR-0025): the hint's text first; then the layout texts and at most 3 typo texts by score
  (081's hard rules except case, no thresholds); then the original. On no pending hint the typo texts take their score
  place. Learning (ADR-0027) counts layout texts as before; typo texts teach nothing.
- **Accept typo fix** command (`Engine.AcceptTypoFix()`, any thread; an engine input, which 074's swallowed chord
  gives): types the hint's text in place of its word (verified where the focus can read text) and ends the hint;
  nothing without a hint.
- **From 074 (ADR-0040):** the chord arrives as `HotkeyPressed(Hotkey.AcceptTypoFix)` among the keyboard events;
  `Engine.OnHotkeyAsync` does nothing for it yet: make it do what `AcceptTypoFix()` does (the test
  `HotkeyTests.TheAcceptTypoFixHotkey_ChangesNothing_UntilTypoCorrectionComes` then changes). The event is no key: it
  does not end the hint's word or a conversion cycle by itself.
- **Undo** of an automatic typo correction: `AddTypoException(…, Undo)` for the as-typed word. Undo of a combined one
  records layout exceptions (083).
- **Journal:** `CorrectionJournalEntry.Kind` (`Layout`, `Typo`). "Never like this" for a typo entry records a typo
  exception (`Manual`). Hotkey-accepted typo fixes are journalled as manual entries of kind `Typo`.
- A typo hint and the hotkey's typo texts only where the focus is `NotPassword`.
- **From 061:** the settings hold the mode as `UserSettings.TypoCorrection` (`TypoCorrectionMode` in UserData: `Off`, `Hotkey`, `Hint` default, `Auto`; JSON `off|hotkey|hint|auto`) and `HideHintText`; Core's `EngineSettings.TypoMode` takes its own enum, which 093 maps. The store checks profile overrides with `AppProfiles.WithUserOverrides`, so overrides that use `typo` are invalid (their default, none, is used and their text kept in the file) until this ticket adds `typo` to the profiles format.

**Out:** tray (087); settings and journal UI (092–095); the SQLite store (086).
- **From 082 (2026-12-15):** `EngineSettings.TypoMode` (Core's `TypoMode`: `Off`, `Hotkey`, `Hint` default, `Auto`) is read
  when the engine is created. A hint is `Decision.Hint(reason, as-typed, suggestion)`: the engine counts
  `TypoDiagnostic.Hint` and replays the boundary as for the reason (`Engine.DecideAsync`); publish it there. A typo
  correction is `Decision.Convert` with `Kind = CorrectionKind.Typo` and set `TypoAutoVerified`/`TypoAutoUnverified`; the
  journal entry and its undo carry the kind (`CorrectionJournalEntry.Kind`), and the undo records no exception yet (its
  `UndoExceptions` are empty for a typo text): add the typo exception there. Profiles do not limit the mode yet; a profile
  requiring verification the text cannot give lets the verified set decide and verification stop the correction.
- **From 083 (2026-12-15):** a combined correction is `Decision.Convert` with `CorrectionKind.Typo`, a combined set
  (`ThresholdSetId.CombinedAuto*`) and `CombinedExceptions` (the layout exceptions its undo records, already recorded by
  the engine's undo with source `undo`); its journal entry has those `UndoExceptions`, a typo correction's has none, which is
  how the undo's typo exception (`undo`) must tell them apart: record it only for a typo entry without layout exceptions. A
  hint may be a combined text (`Decision.Hint` with the combined text as the suggestion, `combined.hint` met). The cycle's
  typo texts (ADR-0035) can come from `TypoStage.Combined` too.

## References
ARCHITECTURE §4.2, §5.6, §5.7, §6; ADR-0014, ADR-0024, ADR-0025, ADR-0027, ADR-0035; CONTEXT *Typo hint*, *Ignored hint*, *Typo-correction mode*, *Conversion cycle*; tickets 027, 028, 031.

## Projects and interfaces
`src/LangSwitcher.Core` (`Engine`, `EngineSettings`, `AppProfiles`, `CorrectionJournal`, the conversion cycle), `data/profiles`, `tests/LangSwitcher.Core.Tests`, `tests/golden`.

## Acceptance criteria
- [ ] Replayed streams for each mode on `пирвет␣`:
  - `Off`: nothing, and no typo text in the cycle;
  - `Hotkey`: no hint, and the cycle gives `привет`;
  - `Hint`: a hint, and the hotkey gives `привет`;
  - `Auto`: corrected.
- [ ] The hint ends on the next token's first key, a mouse click, a focus change, a Backspace into its word, and after
      Enter or Tab is never raised.
- [ ] Three ignored hints of one word record one typo exception; after it, no hint for that word; a restart (new
      engine) starts the counters again.
- [ ] `typo: off` in a profile stops hints and corrections there; `strict` gives hints only; `Paused` gives none.
- [ ] Undo of an automatic typo correction records a typo exception; the journal shows the entry's kind; "Never like
      this" records one.
- [ ] No hint and no typo text where the password status is `Unknown`, even with `passwordUnknown: allow`.

## Test plan
Core.Tests: replayed keystroke streams on the fake platform, golden cases for each mode, unit tests of the hint lifetime and counters.

## Definition of Done (CLAUDE.md)
- [ ] Acceptance criteria restated, tests listed, task list created
- [ ] Tests written first and observed failing for the right reason
- [ ] Smallest change that makes them pass
- [ ] `dotnet build -warnaserror` and `dotnet test` fully green (no skipped tests)
- [ ] EvalHarness gates: unchanged on the gate split
- [ ] Self-review against this ticket, ARCHITECTURE and CLAUDE.md; no dead code or untracked TODOs
- [ ] Docs updated (ARCHITECTURE §5.6, §5.7, §6, CONTEXT, `data/profiles/README.md`, ticket status, ROADMAP board); commit message references `#085`
- [ ] Report: test counts, deferred items, open questions
