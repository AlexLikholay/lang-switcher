# 131 — A Space missed, doubled or typed one key early [cloud]

| Field | Value |
|---|---|
| Milestone | M9 — Typo correction |
| Environment | `cloud` |
| Size | M |
| Status | Done |
| Blocked by | 117 |
| Blocks | – |

## Goal
Measure, then decide, whether the engine may put a Space right (`приве ткак` → `привет как`, `вобщемто`).

## Found (ticket 117, 2026-12-26)
- Among the corrections of the real-typo sources, 10 % in ru, 6 % in uk and 1 % in en differ in Spaces alone.
- The others out of reach today, share en / ru / uk: two edits in words of 8 letters or more 10 / 3 / 2 %, 4-letter words 2 / 2 / 1 %. A wrong first letter is 1 and 3 % in en and ru; the 40 % of uk
  are not looked into: most may be grammar (`у`/`в`), not typos.
- 4-letter words at ticket 117's sets change 15 more English words of clean text, over the limit alone.

## Scope
**In:** a measurement on the calibration split, synthetic and real, of one kind at a time; an ADR, accepted by the user, with the one that pays, or the numbers why none does.
**Out:** words of fewer than 5 letters.

## References
ADR-0035, 0045, 0072, 0074; ARCHITECTURE §5.7; tickets 116, 117.

## Projects and interfaces
`EvalHarness`, `Core` (`DecisionPolicy`, `TokenBuffer`).

## Acceptance criteria
- [x] The measurement, and the decision of the user. ADR-0076, accepted on 2026-12-26 before the code.

## Test plan
EvalHarness on both splits; Core tests if something is built.

## Definition of Done (CLAUDE.md)
- [x] Acceptance criteria restated, tests listed, task list created
- [x] Tests written first and observed failing for the right reason
- [x] Smallest change that makes them pass
- [x] `dotnet build -warnaserror` and `dotnet test` fully green
- [x] EvalHarness gates
- [x] Self-review against this ticket, ARCHITECTURE and CLAUDE.md; no dead code or untracked TODOs
- [x] Docs updated; commit message references `#131`
- [x] Report: what was done, test counts, deferred items, open questions

## Measurement (2026-12-26)
- **Result:** ADR-0076 (proposed), with the table of the kinds. A Space one key early or late pays; a missed, added or doubled one does not as an automatic correction.
- **How:** a throwaway command, not committed, scored every token and pair of neighbours of both splits outside the engine (1 pair in 8 with a slip of each kind, in each layout); a second one played such slips through today's engine
  in `auto` (every 8th pair of some 600 documents a language). It gets 0 to 1 % of the moved Spaces fully right in the layout typed in.
- **The shares under *Found*:** most of the real corrections that differ in Spaces are not slips. In Ukrainian most are Spaces around punctuation or grammar (`то ж`, `не зважаючи`); in Russian they are misspellings (`вобщем`, `небыло`, `тоесть`).
- **KeyRecs** (Zenodo 7886743, CC BY 4.0, as in ticket 129) gave how often each slip stays in a text. It does not enter the repository.
- **Baseline** before any change: 4,707 tests in 8 projects on Linux, none failed or skipped.

## Implementation notes (2026-12-26)
- **Core:** `DecisionPolicy.DecideMovedSpace` (`DecisionPolicy.MovedSpace.cs`), after the typo stage; `ThresholdSetId.SpaceAuto`; thresholds format 8 (`space.auto` 20 / 5, by hand). `TokenBuffer` keeps the text on screen of the previous token, in memory only.
- **EvalHarness:** `eval run --space-slips`, `spaceCorrections`, both limits in the gate, corpus typo entries of two words (3 in en). CI passes `--space-slips` for `pair`.
- **Numbers and the rules added while building:** ADR-0076, *Found while building it*. Clean text and authored sets: no Space moved wrongly in any language. Regression set 426 cases (15 new, `moved-space.tsv`), 0 failures.
- **Found by the runs, not by the first tests:** a fault where the word before is punctuation as typed (`,` is `б`), now a test.
- **Speed** (cloud container, five pairs against the commit before): decision p50 about +9 %, p99 unchanged within the noise. The perf gate decides in CI.
- **Tests first:** Core.Tests 2,683 → 2,746, EvalHarness.Tests 523 → 534; the behaviour tests seen failing with the stage switched off.
- **Stability self-check** (`docs/TEST-STABILITY.md` §1): keystrokes replayed on fake time, documents typed by the harness; no thread, timer, wall clock or session state of their own: no check applies. **Repeated runs** (§2): the new and changed classes of Core.Tests (488 tests) and EvalHarness.Tests (96 tests), 10 of 10 each, beside each other.
- **Linux:** 4,781 tests in 8 projects, none failed or skipped (4,707 before).
- **Open for later tickets:** a hint for a missed Space (`вобщем`, `тоесть`), ADR-0076, *Alternatives*.
- **Not checked:** no manual round in a real application on Windows; 098 has a note.
- **CI:** [run 51953509742](https://github.com/AlexLikholay/lang-switcher/actions/runs/51953509742) (push) on `82237cb`: all 9 jobs green (both test jobs, packs, the five quality gates, perf gate); on `windows-latest` 5,914 tests in 11 projects, on
  `ubuntu-latest` 4,781 in 8, none failed or skipped.
- **The perf gate failed on the pull request** ([run 51955122319](https://github.com/AlexLikholay/lang-switcher/actions/runs/51955122319)): decision p50 +23.2 % against the reference, limit 20 %; the same commit had passed at +16.7 %. The cause was this ticket's
  look at every token, about 8 points over the +4 to +14 % of the nine runs before it. Now a quick look (`DecisionPolicy.MayMoveSpace`) ends most tokens after one look-up of a word. The reports of `eval run` on a quarter of the gate split and on the authored sets are byte-identical
  before and after. [Run 51959447511](https://github.com/AlexLikholay/lang-switcher/actions/runs/51959447511) (pull request) and [run 51959443937](https://github.com/AlexLikholay/lang-switcher/actions/runs/51959443937) (push) on `b2751ad`: all 9 jobs green, p50 +14.4 and +11.5 %. The commits after it change docs only.
- **The perf reference moved to this ticket's merge** (`cd54353`, 2026-12-28, decision of the user): the decision had slowed by 12 to 18 % (p50) since the
  reference of 083, over many tickets, so unchanged code failed the gate on a slow runner. The limit stays 20 % (`data/perf/reference.json`, RISKS). Against the new
  reference 20 of 20 repetitions passed, p50 −1.3 to +6.0 % ([run 52269243562](https://github.com/AlexLikholay/lang-switcher/actions/runs/52269243562)); CI green ([run 52269214885](https://github.com/AlexLikholay/lang-switcher/actions/runs/52269214885)).
