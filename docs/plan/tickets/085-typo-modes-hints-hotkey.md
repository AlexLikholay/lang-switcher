# 085 — Typo modes, hints, hotkey, undo and learning [cloud]

| Field | Value |
|---|---|
| Milestone | M9 — Typo correction |
| Environment | `cloud` |
| Size | M |
| Status | Done |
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
- [x] Replayed streams for each mode on `пирвет␣`:
  - `Off`: nothing, and no typo text in the cycle;
  - `Hotkey`: no hint, and the cycle gives `привет`;
  - `Hint`: a hint, and the hotkey gives `привет`;
  - `Auto`: corrected.
- [x] The hint ends on the next token's first key, a mouse click, a focus change, a Backspace into its word, and after
      Enter or Tab is never raised.
- [x] Three ignored hints of one word record one typo exception; after it, no hint for that word; a restart (new
      engine) starts the counters again.
- [x] `typo: off` in a profile stops hints and corrections there; `strict` gives hints only; `Paused` gives none.
- [x] Undo of an automatic typo correction records a typo exception; the journal shows the entry's kind; "Never like
      this" records one.
- [x] No hint and no typo text where the password status is `Unknown`, even with `passwordUnknown: allow`.

## Test plan
Core.Tests: replayed keystroke streams on the fake platform, golden cases for each mode, unit tests of the hint lifetime and counters.

## Definition of Done (CLAUDE.md)
- [x] Acceptance criteria restated, tests listed, task list created
- [x] Tests written first and observed failing for the right reason
- [x] Smallest change that makes them pass
- [x] `dotnet build -warnaserror` and `dotnet test` fully green (no skipped tests)
- [x] EvalHarness gates: unchanged on the gate split
- [x] Self-review against this ticket, ARCHITECTURE and CLAUDE.md; no dead code or untracked TODOs
- [x] Docs updated (ARCHITECTURE §5.6, §5.7, §6, CONTEXT, `data/profiles/README.md`, ticket status, ROADMAP board); commit message references `#085`
- [x] Report: test counts, deferred items, open questions

## Implementation notes (2026-12-15)
- **Decisions of the user (2026-12-15):** (1) the conversion cycle's typo texts follow every rule of the typo stage
  (081/083) but the case rule, as the ticket and ARCHITECTURE §5.7 step 7 say (ADR-0035's shorter list read as a summary);
  (2) an app profile's `typo` is a cap on the user's mode, `Off` < `Hotkey` < `Hint` < `Auto`: `typo: off` gives `Off`, so
  the cycle has no typo texts there either, `typo: hint` and `strict` give at most `Hint`; (3) "never like this" on a
  combined entry records a typo exception (ADR-0035 to the letter), while its undo keeps 083's layout exceptions.
- **Profiles** (`AppProfile.Typo`, `TypoLimit`, `AppProfile.TypoModeFor`; `AppProfiles` reads `typo: hint|off`, format
  still 1, merged field by field): the policy decides typo correction with the profile's mode (`DecideOnce`, `DecideTypo`);
  an unknown limit is `Off`, an unknown mode caps at `Hint`. User overrides with `typo` are valid now (061's note).
- **The hint** (`Engine.TypoHintChanged`, public `TypoHint(AsTyped, Suggestion, Language)`, `ToString` lengths only):
  `Decision.Hint` now carries the language and layout of the text's narrowed layouts (as a conversion's) and the as-typed
  core with its language (`TypoWord`). Shown only at a held Space (the hint's word is the buffer's previous token and the
  last word); the policy still counts `TypoDiagnostic.Hint` after Enter or Tab, so EvalHarness's hint rate is unchanged.
  Ended by every input that closes an undo window (non-modifier key-down, held boundary, mouse button, foreign input, the
  user's layout switch), a focus snapshot that resets the buffer, a pause, a manual or selection conversion, its
  acceptance, a fault and the end of the run; not by modifiers, key-ups or a hotkey chord. A handler's fault is counted.
- **Ignored hints** (`IgnoredHints`, in memory): only a printable non-shortcut key starting the next token counts; the third
  of one (language, lower-cased form) records `AddTypoException(…, Ignored)`, and the count starts again.
- **Accept typo fix** (`Engine.AcceptTypoFix()`, `AcceptTypoFixCommand`; `HotkeyPressed(AcceptTypoFix)`): types the hint's
  text and Space over its word and Space under no closing, verified where the text can be read, switches to the hint's
  layout (a combined hint), labels its language, marks the token manual, drops the last word (no rendering of the keys),
  counts `CorrectionOutcome.ManuallyConverted` and journals a manual entry of kind `Typo` with its `TypoWord`.
- **Cycle** (`DecisionPolicy.ManualTargetsFor(…, ManualTypos)`, `TypoTextsFor`): asked of a second policy that counts
  nothing and has no observer; the typo stage runs on the token as shown with `caseRule: false`, texts scored as their best
  candidate (prior + `w5·edit`) in that candidate's layout, the best 3 merged by score after the layout texts; a pending hint
  of the token puts its text first. `ManualTarget.Typo`: a typo text teaches nothing, is journalled as kind `Typo`, leaves
  no last word. `DecideTypo`'s text building moved to `TypoTextsOf` (shared).
- **Undo, journal, never like this:** `Decision.Convert.TypoException` and `CorrectionJournalEntry.TypoException` (typo and
  combined corrections); the undo records it where the entry has no layout exceptions (so combined keeps 083's). Internal
  `Engine.NeverLikeThis(entry)` (`NeverLikeThisCommand`): typo entry → typo exception, layout entry → its undo exceptions,
  each `manual`; undo entries nothing.
- **`eval run` on the real packs, gate split** (`normal.verified`), against master `207afe2` run beside it: every metric of
  the corpora and of the authored sets identical (report.json equal outside the golden section), gate passed on both. No
  ignored hint reached a typo exception there, as a document is typed once. Golden suite on the real packs: 125 → 145
  cases, its differences 17 → 20 (the new `typo/пирвет-hotkey-manual×3`, `typo/пирвет-auto-accept` and
  `typo/пирвет-undo-then-again`, which the real lexicon and thresholds decide otherwise, as 082's cases), listed, not failed.
- **Tests:** written first against stubs (no-op `AcceptTypoFix`, `NeverLikeThis`, no hint events, `TypoModeFor` returning
  the user's mode): 24 `TypoHintTests`, 9 profile and 3 policy tests failed for that; `IgnoredHintsTests` checked by breaking
  the threshold and the lower-casing (5 failed). The 20 golden cases were run on master's code beside the branch: the 10
  that change behaviour failed there (accept, cycle, profiles, undo's exception), the 10 guards passed. Changed tests:
  `HotkeyTests.TheAcceptTypoFixHotkey_…` renamed (*without a typo hint*: still nothing, as the ticket foresaw);
  `EngineStatesTests.ManualConversion_ReachesALanguageWithoutAPack_…` now sets `TypoMode.Off`, as in the default `Hint` its
  cycle gets the typo text `привет` (one edit from `привыт`), which is this ticket's behaviour, its assertion unchanged; the
  `Decision.Hint` assertions name the new members. Core.Tests 1,438 → 1,520 (`TypoHintTests` 36, `IgnoredHintsTests` 3,
  profiles 20, policy 3, 20 golden cases); whole suite on Linux 3,090 → 3,172, none failed or skipped. Stability
  (`docs/TEST-STABILITY.md` §1): no wall-clock bound; engine tests on the fake platform and fake time; the accept command
  sent from the hint handler is ordered (the fake source ends only once the gate holds nothing); failures name the values.
  §2: the changed classes (374 tests) ran 10 times with LanguagePacks.Tests beside them as load: 10 of 10 green.
- **CI:** [run 49632155889](https://github.com/AlexLikholay/lang-switcher/actions/runs/49632155889) (push) on `29b2d48`
  (the implementation; the commits after it change docs only): every job green: build and test on `ubuntu-latest` 3,172
  tests and on `windows-latest` 3,915, none failed or skipped; Language packs; the five quality gates; Perf gate against the
  reference.
- **Open for later tickets** (also noted there): 086 (the three typo-exception sources), 087 (`TypoHintChanged`; a tray
  click is a mouse button down, which ends the hint), 092 (`Kind`, `TypoException`, `NeverLikeThis`; still no read model),
  093 (map `TypoCorrectionMode`), 094 (the accept chord), 095 (`typo` in the format).
