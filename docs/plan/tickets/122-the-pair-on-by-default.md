# 122 — Short words convert with the next word by default [cloud]

| Field | Value |
|---|---|
| Milestone | M7 — App, UI, onboarding |
| Environment | `cloud` |
| Size | S |
| Status | Done |
| Blocked by | 114 |
| Blocks | – |

## Goal
The retroactive pair is on for a new user. Wish of the user (2026-12-24): its effect on Cyrillic is too good to leave to those who open the settings.

## Found (gate split, ticket 114)
- Raw recall `normal.verified` → `pair`: en→ru 75.80 → 91.38 %, en→uk 76.34 → 94.12 %. Chat phrases corrected whole: en→ru 115 → 176 of 204, en→uk 97 → 172 of 208.
- Cost: false positives in clean text en 4 → 5 (283,652 words), ru 5, uk 9 unchanged; wrong conversions en→ru 14 → 15, the others unchanged. Within ADR-0023.

## Scope
**In**
- A new ADR (amends ADR-0006, optional and off by default), accepted by the user before code.
- The default of `UserSettings` and `EngineSettings`; a file that names the field keeps its value.
- `eval gate` judges what users get: the set with the pair on becomes the gated one, `normal.verified` alone stays gated or is reported, as the ADR decides.
- The settings page's text; golden and unit tests that rely on the default say their setting themselves.

**Out:** the rules of the pair.

## References
ADR-0006, 0023, 0048, 0055, 0057–0059; ARCHITECTURE §5.4 step 9, §8, §10, §11.1; tickets 030, 054, 061, 093, 113, 114. 098: Notepad's autocorrect and plans with Spaces inside.

## Projects and interfaces
`UserData`, `Core`, `App`, `EvalHarness`, `.github/workflows/ci.yml`.

## Acceptance criteria
- [x] The ADR. ADR-0061, accepted by the user before code (2026-12-24).
- [x] Without a settings file, and with one that lacks the field, the pair is on; one that says `false` keeps it off.
      `SettingsStoreTests.TheDefaults_AreTheDocumentedOnes`, `TheRetroactivePair_IsOnWhereTheFileLacksIt_AndAsTheFileSaysOtherwise` (3);
      `RetroactivePairTests.TheSetting_IsOnByDefault`, `AnEngineWithoutSettings_ConvertsTheShortWordToo`; App `EngineConfigurationTests`,
      `SettingsViewModelTests`.
- [x] CI gates the default configuration, and it passes; no threshold is loosened. `Quality gate (pair)` beside
      `Quality gate (normal.verified)`; `QualityGateTests` (5 more), `ShortWordChangesTests.TheReportedSets_AreMeasuredWithThePairOn` (3).

## Test plan
UserData, Core and App tests; EvalHarness gate on both sets.

## Definition of Done (CLAUDE.md)
- [x] Acceptance criteria restated, tests listed, task list created
- [x] Tests written first and observed failing for the right reason (12: 3 in Core, 2 in UserData, 4 in EvalHarness, 3 in App)
- [x] Smallest change that makes them pass
- [x] `dotnet build -warnaserror` and `dotnet test` fully green: 4082 tests in 8 projects on Linux (4070 before); Windows in CI
- [x] EvalHarness gates (below; CI)
- [x] Self-review against this ticket, ARCHITECTURE and CLAUDE.md; no dead code or untracked TODOs
- [x] Docs updated; commit message references `#122`
- [x] Report: what was done, test counts, deferred items, open questions

## Implementation notes (2026-12-24)
- **The default** is one initialiser in `UserSettings` and one in `EngineSettings`. `DecisionPolicy`'s own parameter stays off where it is not given,
  as its `typoMode`: the engine always passes the setting.
- **A stored `false` stays.** The store writes every field on each save, so a settings file saved before this ticket has the field.
- **EvalHarness:** the pair is on in every set but `normal.verified`; `eval gate` takes `normal.verified` or `pair`, both reports of the same set.
  `eval perf` and the calibration of the typo sets still type without the pair.
- **Golden format:** `retro` is `on` where a case does not say; ten cases that show the pair turned off (four golden, six of the regression set) now say
  `retro=off`. No expected text changed. The six were found by the gate: the first run after the change failed on them.
- **The settings page's text did not change:** it says what the switch does and never named a default.
- **Gate split, `eval gate`:** `normal.verified` FP en 4, ru 5, uk 9, wrong en→ru 14, en→uk 16; `pair` FP en 5, ru 5, uk 9, wrong en→ru 15, en→uk 16.
  Regression set 208 cases, 0 failures; golden suite on the real packs 35 differences, as before. The other sets are in ADR-0061.
- **Stability self-check** (`docs/TEST-STABILITY.md` §1): the new and changed tests replay keystrokes on fake time, read files or build a view model; no thread,
  timer, wall clock or session state of their own: no check applies. **Repeated runs** (§2): Core.Tests (5 classes, 411 tests), UserData.Tests
  `SettingsStoreTests` (103), EvalHarness.Tests `QualityGateTests` and `ShortWordChangesTests` (33): 10 of 10 each, beside each other and an `eval run`.
  App.Tests `EngineConfigurationTests` and `SettingsViewModelTests`:
  [flake-rate run 51579227339](https://github.com/AlexLikholay/lang-switcher/actions/runs/51579227339), 50 `windows-latest` runs, 0 failures.
- **CI:** [run 51579230246](https://github.com/AlexLikholay/lang-switcher/actions/runs/51579230246) (push) on `42b9621`: all 9 jobs green (both test jobs,
  packs, the five quality gates, perf gate); on `windows-latest` 5147 tests in 11 projects, on `ubuntu-latest` 4082 in 8, none failed or skipped. The
  gate's numbers are those above.
- **For the user:** add `Quality gate (pair)` to the required checks of `master` (H8).
- **Open for later tickets:** 098 (Notepad's autocorrect now concerns every new user; noted there).
