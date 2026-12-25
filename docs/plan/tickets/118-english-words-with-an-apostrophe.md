# 118 — English words with an apostrophe typed on a Cyrillic layout [cloud]

| Field | Value |
|---|---|
| Milestone | M7 — App, UI, onboarding |
| Environment | `cloud` |
| Size | M |
| Status | Done |
| Blocked by | 114 |
| Blocks | – |

## Goal
`вщтэе␣` (Russian layout) and `вщтєе␣` (Ukrainian) become `don't␣`, as do `it's`, `can't`, `I'm`, `let's`, `what's`, `you're`.

## Found (ticket 114, 2026-12-23, real packs)
- **Every such form is in frequency class 0.** The en frequencies come from the OpenSubtitles list, whose tokens are split at the apostrophe: it
  has `don` (4,158,644), `'t` (9,628,970), `'s`, `'m`, and no `don't`. The lexicon has the words, so they are correctable tokens, and end in
  `NoAction(InsufficientEvidence)`.
- In the chat phrases they are all the correctable words missed ru→en (8 of 8) and uk→en (12 of 12).
- `don` gets a class of 23 that is mostly `don't`'s.

## Scope
**In**
- Weigh on the calibration split, with the quality gates: counts for these forms from a list that keeps them whole (wordfreq's en list, whose ru
  and uk lists ADR-0037 uses already), for these forms alone or for the whole pack; or counts derived from the split halves.
- A new ADR (amends ADR-0037 or ADR-0012), accepted by the user before code. Recalibrate where the classes of other words change.

**Out:** adding an apostrophe the user left out (ADR-0042).

## References
ADR-0012, 0018, 0023, 0037, 0042, 0068; ARCHITECTURE §7.2, §7.3; `data/sources/README.md`; tickets 045, 056, 089, 114.

## Projects and interfaces
`data/sources/en.json`, `LangPackBuilder`, `EvalHarness`, `data/thresholds`.

## Acceptance criteria
- [x] The ADR with the measurement: ADR-0068, accepted by the user before the code.
- [x] The seven forms above convert from both layouts on the real packs: `data/eval/regression/apostrophes.tsv` (32 cases).
- [x] The gates pass; no threshold target is loosened.

## Test plan
LangPackBuilder tests; regression cases on the real packs; EvalHarness gate split; the chat phrases before and after.

## Definition of Done (CLAUDE.md)
- [x] Acceptance criteria restated, tests listed, task list created
- [x] Tests written first and observed failing for the right reason
- [x] Smallest change that makes them pass
- [x] `dotnet build -warnaserror` and `dotnet test` fully green
- [x] EvalHarness gates
- [x] Self-review against this ticket, ARCHITECTURE and CLAUDE.md; no dead code or untracked TODOs
- [x] Docs updated; commit message references `#118`
- [x] Report: what was done, test counts, deferred items, open questions

## Implementation notes (2026-12-25)
- **Decided by the user:** counts from wordfreq's large en list for the words with an apostrophe only (ADR-0068). `it's` and `don't` are in class 22, `can't` 20, `what's` and `let's` 18; 0 before.
- **What changed:** the adapter `wordfreq-apostrophes` (`WordfreqAdapter` with a filter) and a source in `en.json`. No engine code, no threshold.
- **Attribution:** the en list has data of SUBTLEX, whose authors wordfreq's licence notes require to be credited; the ru and uk lists have none.
- **No recalibration.** Counting the halves (`don`, `'t`) beside the whole words adds 2.2 % tokens, so about 1 in 27 of the 50,000 most frequent words is one class lower (`colour` 15 → 14).
  `eval calibrate-short` finds `short.verified` as committed.

### Measured on the gate split, before → after
- **`pair`:** correctable recall ru→en 99.33 → 99.995 %, uk→en 99.33 → 99.9995 %; raw recall 91.08 → 91.60 % (1,449 words more), 90.83 → 91.41 % (1,611). en→ru 1 word more, en→uk 3 fewer.
- **`normal.verified`:** ru→en 1,294 more, uk→en 1,302 more.
- False positives (`pair` 5, 5, 9; `normal.verified` 4, 5, 9) and wrong conversions are the same in every direction. Authored sets: no false positive with either set. `eval gate` passed with both.
- **Chat phrases** corrected whole, `pair`: ru→en 146 → 153, uk→en 141 → 152 of 170; no correctable word of them is missed ru→en or uk→en any more.
- **Typo recall** en 31.7 → 31.5 % (reported).
- **Regression set** 335 cases (32 new), 0 failures; 22 of the new ones failed on the packs before. **Golden suite on the real packs:** 35 differences of 263, as before.
- **Tests:** 4332 on Linux in 8 projects (4329 before), none failed or skipped. The first full run had one failure, `PackLoadTimeTests` (56.88 ms of 50; rounds 10, 57, 58, 58, 45 ms) on code this
  ticket does not touch: a burst of load on the cloud container. The next full run passed, and the test alone 5 of 5 (8 to 10 ms).
- **Checked by mutation:** 4 in the adapter and its registration, each failing a test.
- **Stability self-check** (`docs/TEST-STABILITY.md` §1): the new tests read files; no thread, timer or wall clock: no check applies. **Repeated runs** (§2): `WordfreqAdapterTests` and `RepositorySourcesTests`, 10 of 10 with EvalHarness.Tests beside them.
- **CI:** [run 51752034150](https://github.com/AlexLikholay/lang-switcher/actions/runs/51752034150) (push) on `bec51cb`: all 9 jobs green (both test jobs, packs, the five quality gates, perf gate); 5424 tests in 11
  projects on `windows-latest`, 4332 in 8 on `ubuntu-latest`, none failed or skipped.

### Open for later tickets
- **`eval calibrate` does not finish on `master`:** at its second recording the replay differs from the engine in 7 decisions, with the packs before this ticket too. Not diagnosed; no ticket yet.
- `don` keeps class 23, mostly `don't`'s. No effect was found.
- `Еру` first in a message, `,ed` (ticket 125), undo in Word (126) and `букві` (127), from the manual round below.

### Manual round of 118, 119 and 123 (the user, 2026-12-25; Windows 11, Release build of `a4fdd8a`)
A checklist of 50 lines whose expected texts were first replayed on the same packs. The user went through all of them; every line but these is as expected:

| Line | Seen | Outcome |
|---|---|---|
| `Еру` first stays (123, ADR-0066) | as decided | the user wants `The`: ticket 125 |
| `dbl check` → `вид check`, `Іру бачив` → `She бачив` (123) | as decided | the user accepts the cost |
| `,ed` first stays (119, ADR-0067) | as decided | the user wants `був`: ticket 125 |
| `:bd` → `Жив` (119) | as decided | the user accepts the cost |
| Undo in Word | the second Backspace deletes a letter | not of these tickets: Word had made the first letter a capital; ticket 126 |

- `Ghbdtn` left in Word: with a typo (`ghbdn`, `ghbtdn`) the engine only hints and Word adds the capital; `Ghbdtn` spelled right converts on the same packs. Where it stayed in Word all the same, the likely cause is a reading
  over 30 ms (2 `VerifyUnavailable` in the log); not proved.
- The build was run with the user's own profile, not the empty one of the archive.
- A free test of everyday typing is left for the pre-release build before 104 (decision of the user).
