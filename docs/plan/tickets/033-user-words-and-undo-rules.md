# 033 — User words, undo without an exception, typing a word again [win]

| Field | Value |
|---|---|
| Milestone | M7 — App, UI, onboarding |
| Environment | `windows-local` |
| Size | M |
| Status | In progress |
| Blocked by | 027, 028, 061, 071, 085, 091 |
| Blocks | 034, 093 |

## Goal
A word the user added to the dictionary converts, and a correction taken back or deleted leaves no trace: the same word typed
again converts again (ADR-0043).

## Scope
**In**
- Decision 1: the user's word overrides Evidence.
- Decision 2: an undo records no exception by default; it removes the correction's label.
- Decision 3: an incomplete token after a Backspace is proved whole by count or by reading; the verifier's new question in
  `Platform.Abstractions`, `Platform.Windows` and `Platform.Fake`.
- Decision 4, first rule: exceptions after N undos, layout and typo alike; counters in memory; settings (off, N = 3, 1–10) in
  `UserSettings`, `SettingsStore` and `EngineSettings`.

**Out:** exceptions after other deletions (034); the settings' controls (093).

## References
ADR-0043; ADR-0013, 0014, 0025, 0027, 0035; ARCHITECTURE §5.1, §5.4 steps 6–7, §5.5 step 2, §5.6, §5.7 step 8, §8.

## Projects and interfaces
`Core`, `Platform.Abstractions` (`ITextVerifier`), `Platform.Windows`, `Platform.Fake`, `UserData`, `App`
(`EngineConfiguration`), their tests; golden suite.

## Acceptance criteria
- [ ] `asdfjkl;␣` on US with `фіваолдж` in the user lexicon converts after English labels, and where the text cannot be read; without the entry it stays as typed.
- [ ] A user word still yields to the filter, the veto, an exception, the Margin and verification; typo and pair sets are unaffected.
- [ ] Correction, Backspace: text and layout restored, no exception, the label removed; the word deleted letter by letter and typed again converts again.
- [ ] The corrected word selected, deleted with Backspace and typed again converts where the text can be read, and stays as typed where it cannot.
- [ ] Forbidden: keys joined to text before them (one Backspace too few or too many, a selection inside a word) stay as typed.
- [ ] With the rule on, the N-th undo records the exception and the one before does not; the same for a typo correction; nothing is persisted before that.
- [ ] Settings: defaults, range, invalid values, round trip.
- [ ] EvalHarness gates green, thresholds unchanged.

## Test plan
Core unit tests and replayed streams; golden pairs and forbidden cases; `SettingsStoreTests`; `Platform.Windows.Tests` for the
verifier on real controls (`RequiresDesktop`); repeated runs per `docs/TEST-STABILITY.md` §2.

## Definition of Done (CLAUDE.md)
- [ ] Acceptance criteria restated, tests listed, task list created
- [ ] Tests written first and observed failing for the right reason
- [ ] Smallest change that makes them pass
- [ ] `dotnet build -warnaserror` and `dotnet test` fully green on Windows incl. `RequiresDesktop`
- [ ] EvalHarness gates
- [ ] Self-review against this ticket, ARCHITECTURE and CLAUDE.md; no dead code or untracked TODOs
- [ ] Docs updated (ARCHITECTURE, CONTEXT, tickets, ROADMAP board); commit message references `#033`
- [ ] Report: what was done, test counts, deferred items, open questions
