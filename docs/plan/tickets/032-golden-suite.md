# 032 — Golden-pair regression suite [cloud]

| Field | Value |
|---|---|
| Milestone | M2 — Core on the fake platform + golden pairs |
| Environment | `cloud` |
| Size | S |
| Status | Todo |
| Blocked by | 025, 026, 027, 028, 030, 031 |
| Blocks | 050 |

## Goal
One data-driven golden suite that runs every golden pair and forbidden case through the full engine on the fake platform, and later feeds the EvalHarness regression set.

## Scope
**In**
- `tests/golden/golden-pairs.tsv`: id, as-typed text, current layout (KLID), setup (focus, profile, password status, history, settings), action (boundary / manual / undo), expected surface text, expected layout, expected reason.
- Runner in `Core.Tests` with fixture lexicons (authored, Apache-2.0) and layout snapshots.
- All golden pairs from 014–031 migrated, plus forbidden cases for every `NoAction` reason.
- `tests/golden/README.md`: how to add a case.
- **From 022:** `C:\temp` has two keyings on US: the backslash key `2B`, which the filter blocks for every candidate, and the ISO key left of Z (`56`), which types ґ in Ukrainian, so that Ukrainian passes the filter and eligibility stops `СЖґеуьз`: cover both. `приvet` needs a layout that types letters of two scripts, which no snapshot does: Core.Tests builds one, `Layouts.RussianWithLatinLetters` (Russian with v, e and t). The filter's forbidden cases end in `NoAction(Filtered)`.
- **From 023:** this ticket's golden pairs, in `DecisionPolicyTests` and `EngineOnTheFakePlatformTests`: forbidden `ns`, `yf`, `b` (`ShortWord`, the policy only: the gate holds no boundary before 3 printable keys), `it.` (`ShortWord`, though `шею` is Russian), `hello`, `her`, `,the` (`Veto`), `ghbdtn` and `Ghbdtn` with an exception en→ru (`Exception`), `ghbdtn` with Russian disabled (`NoCandidate`); allowed `nfr` → `так` with the layout kept (ru and uk installed), `rjn` → `кот` from the user lexicon, `ghbdtn/` → `привет.`.
- **From 024:** a conversion needs Evidence and Margin at least the threshold set's: golden pairs that convert decide with the committed thresholds (`TestThresholds.Committed`, read from `thresholds/` next to the tests) on fixture lexicons with classes and character models (`TestLexicons.WithClass`, `WithLogProb`; `DecisionPolicyScoringTests.Fixture`). The hard-rule tests decide with `TestThresholds.Lowest`, under which a text converts when it scores higher than the as-typed text and every other text. Setup gains the profile's mode and verification and whether the focus can read text; expected reasons gain `VerificationRequired` and `InsufficientEvidence`.
- **From 025:** this ticket's golden pairs, in `DecisionPolicyTieBreakTests` and `EngineOnTheFakePlatformTests`: `ghbdsn` → `привіт` at session start (its Russian rendering is no word), `ghbdsn` with `привыт` a word too `Ambiguous` at session start and that layout's text after the user's switch to Ukrainian or Russian (committed thresholds), `nfr` → `так` with US kept at session start and with the Ukrainian layout after a Ukrainian label. Setup gains the context history (language labels, oldest first) and the last manual layouts (`ManualLayouts.Of`); through the engine, `KeystrokeScript.SwitchLayout` is the user's switch and `Wait` lets a history expire (10 minutes).
- **From 026:** `CorrectionFlowTests` (Core.Tests) runs the whole correction on the fake platform without manual arming (the engine arms itself for a `NotPassword` focus); verification reads the surface, `AutoCorrect` gives `Mismatch`, `CanReadText = false` gives `Unavailable` without asking. After a ru correction the context prior can tie `руддщ` with `hello`: suites that convert both ways should use words that the context does not tie (see `BothWays` there).
- **From 027:** `UndoWindowTests` (Core.Tests) runs the undo on the fake platform (golden pairs `ghbdtn␣` + Backspace → `ghbdtn␣`, the 3 s window on fake time, what closes it, Enter/Tab, verification, the exceptions of a text of two languages): reuse them as golden pairs.
- **From 028:** the manual-conversion golden pairs are in `ManualConversionTests` (`ghbdtn` + double Right Ctrl → `привет`, ru, again → `ghbdtn`, US; `vfif` → `маша`; Enter/Tab; learning after two kept conversions; "add last word" `kek`), the hotkey's timing in `ManualConversionHotkeyTests`.

- **From 029:** the selection golden pairs are in `SelectionConversionTests` (`ghbdtn vbh` → `привет мир`, ru; `руддщ цщкдв` → `hello world`, US; `привіт` → `ghbdsn`; `hello мир` → `руддщ мир`; punctuation, digits and line breaks; the cycle back to the original; 256 and 257 units). Setup: `new FakePlatform(installed, current, script, text)` gives the surface its text, `KeystrokeScript.Select(start, length)` selects with the mouse (a reset trigger).
- **From 030:** the retroactive-pair golden pairs are in `RetroactivePairTests` (Core.Tests): with `EngineSettings { RetroactivePairCorrection = true }` (the 13-argument `Engine` constructor's last parameter) `yt ,ele␣` → `не буду␣` in one plan, `,sk ltkfnm␣` → `был делать␣`, `ds ,ele␣` → `вы буду␣`; setting off (default) `yt ,ele␣` → `yt буду␣`; forbidden: Enter, Tab or two Spaces between, a Backspace across the Space, a click, foreign input or navigation keys between, an incomplete short token (`x␣`, Backspace, `yt ,ele␣` → `xyt буду␣`), `on` and `it.` (source words), the source user lexicon, no target lexicon word, an exception, ALL CAPS `YT`, below the pair set's `T_act` or `T_margin` (`ds` with `ві` a Ukrainian word), a conversion with no target language (`yt nfr␣` with ru and uk), a long word left as typed; the undo of a pair restores both words and records both exceptions. The setup column needs the setting.
- **From 031:** the state and profile golden cases are in `EngineStatesTests` and `DecisionPolicyProfileTests` (Core.Tests): forbidden in a password field, in a field whose password status is unknown under the default profile (`NoAction(PasswordUnknown)` where a boundary is held), in `keepassxc.exe`, `1password.exe`, `mstsc.exe`, `vmconnect.exe` (`Excluded`), in an elevated window (`Unsupported`) and while paused (`NotActive`; manual conversion still works); allowed `ghbdtn␣` → `привет␣` in an unknown field whose profile allows it. Setup gains the focus's process name (`FocusSnapshots.FieldOf`), its elevation, the profile overrides (`EngineSettings { Profiles = AppProfiles.WithUserOverrides(json, sink) }`) and the pause (`Engine.Pause()` before `Run`, or on a click).

**Out:** real packs (they join via EvalHarness in 050).

## References
ARCHITECTURE §11.1, §11.3; ADR-0015, ADR-0023.

## Projects and interfaces
`Core.Tests`, `tests/golden/`.

## Acceptance criteria
- [ ] ≥ 60 cases; every `NoAction` reason and every conversion direction (en→ru, en→uk, ru→en, uk→en, ru↔uk) covered.
- [ ] Includes at least: `ghbdtn→привет`, `руддщ→hello`, `ghbdsn→привіт`, `lzre.→дякую`, `k.,k.→люблю`; forbidden `ns`, `yf`, `b`, `hello`, `her`, `user_id`, `C:\temp`, password field, `Unknown` field, excluded app, session-start ambiguity.
- [ ] A failing case reports its id and the actual vs expected outcome.
- [ ] Runs on Linux in < 10 s.

## Test plan
The suite itself; a deliberately wrong expectation is shown to fail with a clear message (then reverted).

## Definition of Done (CLAUDE.md)
- [ ] Acceptance criteria restated, tests listed, task list created
- [ ] Tests written first and observed failing for the right reason
- [ ] Smallest change that makes them pass
- [ ] `dotnet build -warnaserror` and `dotnet test` fully green (no skipped tests)
- [ ] EvalHarness gates: n/a (EvalHarness arrives in 050); golden suite green
- [ ] Self-review against this ticket, ARCHITECTURE and CLAUDE.md; no dead code or untracked TODOs
- [ ] Docs updated (ticket status, ROADMAP board); commit message references `#032`
- [ ] Report: what was done, case counts, deferred items, open questions
