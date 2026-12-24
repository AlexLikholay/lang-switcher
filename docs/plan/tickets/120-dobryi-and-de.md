# 120 — Russian `добрый` against Ukrainian `добрій`, and Ukrainian `де` [cloud]

| Field | Value |
|---|---|
| Milestone | M7 — App, UI, onboarding |
| Environment | `cloud` |
| Size | M |
| Status | Done |
| Blocked by | 114 |
| Blocks | – |

## Goal
`добрый день` comes out in Russian at the start of a message whatever the layout, and `ти де?`, `де ти?` convert from US. Wishes of the user (manual
round of 114, 2026-12-24).

## Found (replayed on the real packs, pair on)
- **From US, `lj,hsq ltym␣`** is `добрый день` at session start, after English and after Russian labels, but `добрій день` after a single Ukrainian
  one: the context prior is a share, so one label weighs as much as eight (weight 6).
- **From the Ukrainian layout** the same keys type `добрій`, a word of the uk lexicon (a case form of `добра`), so the veto keeps it.
- Corpora, both splits: `добрій` has **no** token in 495,801 uk words; `добрый` has 37 in ru, 11 of them first in a document, 17 before `день`.
- **`nb lt&`** (`ти де?`) and `lt nb&` (`де ти?`): only short words, none listed (ADR-0006, ADR-0049). `де` has 667 uk tokens, 211 first in a document;
  `де ти` 57, `де ви` 23, `ти де` 2. Its keys `lt` have 3 clean en tokens, all `Lt.`; it is no word of the en lexicon.

- **From 121 (ADR-0062, 2026-12-24):** the history now ends with the message, so `lj,hsq ltym␣` as a message of its own is `добрый день` whatever came
  before. What is left of *A* is a Ukrainian word earlier in the same message, and the Ukrainian layout. `eval run --messages` measures both.

- **Measured (2026-12-24, prototypes on both splits):** ADR-0063, accepted by the user the same day. `добрій` is not without a frequency (class 9), so a rule on forms without one
  does not reach it.

## Scope
**In**
- *A:* measure on the calibration split, each alone: a prior that grows with the number of labels; a form without corpus tokens giving way at a sentence
  start to a frequent word of the same script (also from the uk layout, past the veto). List which other pairs each one changes.
- *B:* `де` from en as a listed short word (with the pair it takes `ти` along, ADR-0059) against a sentence-start word (`де ти?` only). Clean tokens of
  `lt`, `Lt.`, code and logs decide.
- A new ADR (amends ADR-0026, 0038, 0049 or 0056), accepted by the user before code.

**Out:** `где` after a Ukrainian history: the unseen twin keeps it on purpose (ADR-0038).

## References
ADR-0006, 0026, 0036, 0038, 0049, 0056, 0059; ARCHITECTURE §5.4 steps 2, 4, 6, 8, 9; `docs/eval/SHORT-WORDS.md`; tickets 039, 059, 112, 114.

## Projects and interfaces
`Core` (`DecisionPolicy`, `ScoredToken`), `data/sources`, `EvalHarness`, `data/thresholds` if the prior changes, `data/eval/regression`.

## Acceptance criteria
- [x] The ADR with the measurement: recall, false positives and wrong conversions per direction, the chat phrases before and after.
- [x] `lj,hsq ltym␣` after one Ukrainian word, `добрій день␣` on the Ukrainian layout, `nb lt&␣` and `lt nb&␣` as the ADR decides (regression cases).
- [x] Ukrainian text stays: `lj,hbq ltym␣`, and Ukrainian after a long Ukrainian history.
- [x] The gates pass; no threshold target is loosened.

## Test plan
Core tests and golden cases; regression cases on the real packs; EvalHarness gate split.

## Definition of Done (CLAUDE.md)
- [x] Acceptance criteria restated, tests listed, task list created
- [x] Tests written first and observed failing for the right reason
- [x] Smallest change that makes them pass
- [x] `dotnet build -warnaserror` and `dotnet test` fully green
- [x] EvalHarness gates
- [x] Self-review against this ticket, ARCHITECTURE and CLAUDE.md; no dead code or untracked TODOs
- [x] Docs updated; commit message references `#120`
- [x] Report: what was done, test counts, deferred items, open questions

## Implementation notes (2026-12-24)
- **ADR-0063** (accepted by the user before code; every variant's measurement is there). The prior stays as it is: one that grows with the labels costs wrong conversions en→uk
  (14 → 18, calibration split) and false positives; a general rule for twins changes correct Ukrainian (`Милій мамі`, `біло`).
- **`добрый` is a preferred twin:** a new list of the packs (`preferredTwins`), read by `ScoredToken.Preferred` (from US) and `DecisionPolicy.DecideVetoed` (on the Ukrainian layout).
  Both decide inside `ScoredToken`, so that EvalHarness's replay and calibration decide as the engine does.
- **`де` is a listed short word from en;** no listed short word converts right after a hyphen, or `[ $a -lt 5 ]` would become `-де 5`.
- **Found while testing:** a twin in the user's dictionary has to keep its place on both paths, and an undo of `добрый` typed on the Ukrainian layout has to record its exception.
- **`Lt nb&␣` → `Де ти?␣`** (the user, after the first version: at a sentence start `Де` must win over *lieutenant*): ADR-0063, decision 4. A listed short word leads there by the
  margin, as a preferred twin does. The regression case that held `Lt` before a Russian word (112) changes with it. Other English words of the kind: ticket 123.
- **The start of a line is a sentence start (ADR-0064),** from the user's check of a build: in Slack `vs` and `Lt` stayed first in an empty field, and in Notepad on the line after
  their own switch. The verifier now tells the place of a text from one read (`PlaceBeforeCaretAsync`). Slack messages sent with the mouse: ticket 124.
- **An older defect found by its Windows test (071):** in a classic multiline Edit control the first word of a line was never corrected, `ghbdtn␣` included. The control moves over CR LF as
  over one character, and the text was cut to the length asked for, so the word lacked its last letter until the deadline. `UiaFocusReader` now takes up to twice the length;
  `ATokenAfterALineBreak_StandsAlone`. The first CI run and 50 of 50 repeated runs failed on it before the fix.
- **What stays by design:** `Lt` after a full stop and the user's own layout switch in one line, where no sentence start is known (as for ADR-0056's words); `добрій` after a Ukrainian word on the Ukrainian layout.

### Measured
- **Gate split, before → after:** `pair` FP en 5, ru 5, uk 9 unchanged; wrong en→ru 15 → 16 (`Жиль де Рэ`, ADR-0063), en→uk 16, ru→en 3, ru→uk 2, uk→en 0, uk→ru 0 unchanged; short words
  right en→uk 43,982 → 43,995, en→ru 42,944 → 42,947; recall uk→ru 96.30 → 96.33 %. `normal.verified` FP en 4, ru 5, uk 9 unchanged, wrong en→ru 14 → 15. Authored sets: no
  false positive with either set. Every other check of `eval gate` is within its limit.
- **Chat phrases corrected whole:** uk→ru 15 → 17 of 36, en→uk 172 → 173 of 208, the others the same; none wrong.
- **Regression set** 231 cases (`preferred-twin.tsv`, 18 new), 0 failures. **Golden suite on the real packs:** 35 differences of 260, as before.
- **`calibrate-short`:** the replay decides every token of the calibration split as the engine did; `short.verified` found as committed (17.5 / 30).
- **Tests:** 4212 on Linux in 8 projects (4146 before), none skipped. 21 of the new ones failed before the engine changed.
- **Checked by mutation:** 20 in Core. Seven survived at first: two showed conditions that changed nothing (removed), five got tests; now each of the rest fails one. Five more for decision 4: one survived and got a test.
- **Stability self-check** (`docs/TEST-STABILITY.md` §1): keystrokes on fake time, files read or the harness called; no thread, timer or wall clock of their own: no check applies.
  **Repeated runs** (§2), the four projects beside each other: Core.Tests `PreferredTwinTests`, `SentenceStartTests`, `ListedShortWordTests`; EvalHarness.Tests `ListedShortWordMetricsTests`; LangPackBuilder.Tests
  `SourceManifestTests`, `PackPipelineTests`, `RepositorySourcesTests`; LanguagePacks.Tests `PackRejectionTests`, `PackRoundTripTests`, `PackLexiconProviderTests`: 10 of 10 each.
- **CI:** [run 51623189888](https://github.com/AlexLikholay/lang-switcher/actions/runs/51623189888) (push) on `d803ab7`: all 9 jobs green (both test jobs, packs, the five quality gates, perf gate);
  5266 tests in 11 projects on `windows-latest`, 4201 in 8 on `ubuntu-latest`, none failed or skipped. The packs' SHA-256 are those of `docs/packs/README.md`.
- **CI with decision 4:** [run 51628780227](https://github.com/AlexLikholay/lang-switcher/actions/runs/51628780227) (push) on `7a289c2`: all 9 jobs green, and the pull request's run too; 5277 tests in
  11 projects on `windows-latest`, 4212 in 8 on `ubuntu-latest`, none failed or skipped. Gate split, `pair`: short words right en→uk 43,995 → 44,101; false positives and wrong
  conversions as above.
- **CI with ADR-0064:** [run 51643490812](https://github.com/AlexLikholay/lang-switcher/actions/runs/51643490812) (push) on `9ca082f`: all 9 jobs green; 5302 tests in 11 projects on `windows-latest`, 4222 in 8 on
  `ubuntu-latest`, none failed or skipped. Regression set 233 cases, 0 failures; the gate's numbers as above. **Repeated runs on Windows** (§2):
  [flake-rate run 51643489300](https://github.com/AlexLikholay/lang-switcher/actions/runs/51643489300), the verifier and caret-text tests of `Platform.Windows.Tests`, 50 `windows-latest` runs, 0 failures. Core.Tests
  `SentenceStartTests`, `MessageEndTests` and Platform.Fake.Tests `FakeTextVerifierTests`: 10 of 10. The Windows tests read real Edit and RichEdit controls, the first read warmed; failures describe the provider.
- **Manual check (the user, 2026-12-24; Slack and Notepad, Windows 11):** with the prototype of ADR-0064 `vs␣` and `Lt nb&␣` convert first in Slack's field, and `Lt nb&␣` on Notepad's next line. A Slack
  message sent with the mouse, or another chat opened, does not end the message: ticket 124, which blocks the release (104) by the user's decision.
