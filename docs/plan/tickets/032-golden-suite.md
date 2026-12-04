# 032 — Golden-pair regression suite [cloud]

| Field | Value |
|---|---|
| Milestone | M2 — Core on the fake platform + golden pairs |
| Environment | `cloud` |
| Size | S |
| Status | Done |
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
- [x] ≥ 60 cases; every `NoAction` reason and every conversion direction (en→ru, en→uk, ru→en, uk→en, ru↔uk) covered.
- [x] Includes at least: `ghbdtn→привет`, `руддщ→hello`, `ghbdsn→привіт`, `lzre.→дякую`, `k.,k.→люблю`; forbidden `ns`, `yf`, `b`, `hello`, `her`, `user_id`, `C:\temp`, password field, `Unknown` field, excluded app, session-start ambiguity.
- [x] A failing case reports its id and the actual vs expected outcome.
- [x] Runs on Linux in < 10 s.

## Test plan
The suite itself; a deliberately wrong expectation is shown to fail with a clear message (then reverted).

## Definition of Done (CLAUDE.md)
- [x] Acceptance criteria restated, tests listed, task list created
- [x] Tests written first and observed failing for the right reason (against a runner stub that compiled: 103 failures, every one `NotImplementedException`; the coverage tests on the data were green)
- [x] Smallest change that makes them pass
- [x] `dotnet build -warnaserror` and `dotnet test` fully green (no skipped tests): 1849 tests on Linux in 8 projects
- [x] EvalHarness gates: n/a (EvalHarness arrives in 050); golden suite green
- [x] Self-review against this ticket, ARCHITECTURE and CLAUDE.md; no dead code or untracked TODOs
- [x] Docs updated (ticket status, ROADMAP board, ARCHITECTURE §11.1, CONTEXT: golden case, ticket 050); commit message references `#032`
- [x] Report: what was done, case counts, deferred items, open questions

## Implementation notes (2026-12-04)
- **Files.** `tests/golden/golden-pairs.tsv` (102 cases), `tests/golden/lexicon.tsv` (the fixture lexicon, 23 words of en, ru and uk, authored, Apache-2.0), `tests/golden/README.md` (the format, the notation and how to add a case). Both TSV files are copied next to Core.Tests (`golden/`).
- **The format.** Columns `id`, `typed`, `layout`, `setup`, `action`, `expected`, `expected_layout`, `reason`. `typed` is typed with the keys of the starting layout, so that keys typed after a correction land in the layout it switched to, as the user's do; tokens in braces script the rest of what the user does (`{switch}`, `{keys}`, `{manual}`, `{click}`, `{foreign}`, `{focus other}`, `{wait}`), `␣ ⏎ ⇥ ⌫` stand for Space, Enter, Tab and Backspace. A history, a last manual layout and an expiry are typed before the case's token rather than given as data, so they go through the engine as the user's would. `setup` covers the layouts, focus, process (profile), user profile overrides, pause, the languages enabled and with packs, extra words, the user lexicon, exceptions, the retroactive pair setting, the surface's text, the application's autocorrect, the verifier, a slow decision and a fault.
- **The outcome** is the surface's whole text, the current layout and the reason: the last no action or correction outcome the engine counted (`RecordingDiagnostics.Events`, in order), `-` for none. A switch that is not confirmed is no outcome of its own. `ns`, `yf` and `b` end with `-`: the gate holds no boundary before 3 printable keys, so the engine decides nothing (the policy's `ShortWord` for them stays in `DecisionPolicyTests`; `it.` is the suite's `ShortWord`). Likewise the password field, the excluded applications, the elevated window, the unknown field and the pause end with `-` (the gate is not armed); `NotActive` and `PasswordUnknown` come with `armed=always`, a boundary held before the arming arrives (as `EngineStatesTests` does).
- **The scores.** Lexicon words score with their class and their per-character log-probability; every other string scores −4.5 per character and word end (`TestLexicons.UnlistedPerSymbol`), so the committed thresholds decide every case but none needs them lowered. `oeg` → `щуп` (class 1, −4.5) is the suite's `InsufficientEvidence`.
- **Counts.** 102 cases: 36 `Applied`, 2 `Undone`, 13 `ManuallyConverted`, 38 `NoAction(…)` (all 21 reasons), 13 `-`; directions en→ru, en→uk, ru→en, uk→en, ru→uk, uk→ru. `GoldenSuiteTests` has 113 tests: the 102 cases, the coverage checks (≥ 60 cases, every reason, every direction, the cases this ticket names, every case's layouts, action and tokens known), the failure message, and the parser's rejections.
- **Test support.** `Layouts.UsWithADeadApostrophe` and `Layouts.ById` (`DecisionPolicyTests` uses the shared layout now), `AlwaysArmedKeyboard` (moved out of `EngineStatesTests`), `RecordingDiagnostics.Events`, `TestLexicons.UnlistedPerSymbol`.
- **Migrated** from 014–031: the pairs and forbidden cases each ticket's "From" note names, as far as a case is one action's outcome. Left in their classes: what a case cannot observe (the journal's fields, plans, armings, counters other than the last, thread ids), the hotkey's timing (`ManualConversionHotkeyTests`), "add last word" (an engine command, no keystroke), the selection's 256/257 units and line breaks.
- **Runtime.** On Linux the class runs in about 0.6 s (the 10-minute expiry included: fake time); Core.Tests in about 3 s.
- **Shown failing:** `forbidden/hello` with the expectation `руддщ␣`, `00000419`, `Applied` fails with
  ```
  Golden case forbidden/hello (golden-pairs.tsv, line 65):
    expected: text "руддщ␣", layout 00000419, reason Applied
    actual:   text "hello␣", layout 00000409, reason NoAction(Veto)
  ```
  then reverted.
- **Two expectations corrected while writing**, both mine, checked against the tickets that decided them: `ghbdtn␣rfr␣` ends with `NoAction(Veto)` (как, typed after the correction, is vetoed), and `hello мир` becomes `руддщ мир` on the second press (029: the first is `hello vbh`); both are cases now.
- **CI:** [run 47373922542](https://github.com/AlexLikholay/lang-switcher/actions/runs/47373922542) (push) on `a52f0ee`: both jobs green (Linux 93 s, Windows 152 s); on `ubuntu-latest` 1849 tests in 8 projects, on `windows-latest` 2281 in 11, none failed or skipped. The first run, on `128e966`, failed on Windows in the failure-message test only: its expected raw string has CRLF in a Windows checkout; both sides are now compared without line endings. Every golden case passed on both.
- **Open for later tickets:** 050 runs these cases against real packs: the parser and runner are test code of Core.Tests (`Golden/`), so EvalHarness needs them shared (linked sources, as `tests/Shared/` does) and a lexicon provider of the packs in place of the fixture's; expectations that depend on the fixture's scores (e.g. `oeg`, `ghbdsn` with `привыт`) will differ and are to be listed, not changed.
