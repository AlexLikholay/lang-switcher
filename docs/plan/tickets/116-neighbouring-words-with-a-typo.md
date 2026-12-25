# 116 — A typo in one word keeps its neighbour from converting [cloud]

| Field | Value |
|---|---|
| Milestone | M9 — Typo correction |
| Environment | `cloud` |
| Size | M |
| Status | Done |
| Blocked by | 083, 085, 113 |
| Blocks | 104 |

## Goal
A typo in one word of a phrase no longer leaves the other half in the wrong layout. The user types fast and mistypes often (manual
round of 2026-12-23): `lj,hbq` and `zr` stayed because the word itself, or the one after it, had a typo.

## Found on the real packs (2026-12-23, replayed by EvalHarness, US, Russian and Ukrainian installed, pair on)

| Typed on US | Mode `hint` (default) | Mode `auto` | Meant |
|---|---|---|---|
| `lj,hqb ltym␣` | `lj,hqb день␣` | `добрий день␣` | `добрий день␣` |
| `lj,bhq ltym␣`, `lj,hq ltym␣` | first word stays | first word stays | `добрий день␣` |
| `zr cghhfdb␣` | nothing | `zr справи␣` | `як справи␣` |
| `zr cghfbd␣` | nothing | nothing | `як справи␣` |

- **The pair never joins a typo correction.** `DecisionPolicy.WithPair` runs only for an exact layout conversion; `DecideTypo` returns its
  correction without it. So `zr` stays even where the long word is fixed by itself.
- **The next word's evidence is not used.** After `lj,hqb` the engine has a combined hint (`добрий`), which the next key ends. `ltym`
  then converts to Cyrillic, a strong sign that the word before it was meant so too, and nothing looks back.

## Scope
**In**
- *A:* a combined correction takes the short words before it along, as an exact conversion does (in number as 113 has it): made
  automatically, and by accepting a hint.
- *B:* a word left with a combined hint is corrected together with the next word, when that one converts exactly, in the same direction
  and right after it (same focus, one Space, nothing undone or deleted between).
- A new ADR (amends ADR-0006 and ADR-0035), accepted by the user before code, with the measurement of A and B apart: recall, wrong
  fixes, false positives. B needs a threshold set of its own between `combined.hint` and `combined.auto`.
- The plan replaces the whole phrase; undo and the third Backspace act on all of it; one journal entry of kind typo.
- EvalHarness: a mode that puts one typo into phrases typed in the wrong layout. Today every typo token is measured apart.

- **From 113 (ADR-0057):** the pair takes up to four short words: `DecisionPolicy.WithPair` over `TakesShortWord`, the words before the previous
  token from `TokenBuffer.Saved.Earlier`. The run stops at the first word that stays, so a mistyped word before the converted one ends it.

**Out:** which typos are found at all (117).

## To ask the user before code
- B in the mode `hint`: it changes a word the mode promises only to hint at. Proposed: in `auto` only; in `hint` the hint for the word before
  comes back after the second word converts, so that one press fixes it.
- Where B cannot choose between two fixes: leave the word (proposed), or change its layout and keep the typo (`добрйи день`)? The second is
  against ADR-0005 (dictionary words only) but leaves text the user can read.

## References
ADR-0005, 0006, 0035, 0050, 0051, 0055; ARCHITECTURE §5.4 step 9, §5.7; CONTEXT: typo hint, retroactive pair correction; tickets 083–085,
108, 113, 114.

## Projects and interfaces
`Core` (`DecisionPolicy`, `TokenBuffer`, `Engine`), `EvalHarness`, golden suite, `data/eval/regression`.

## Acceptance criteria
- [x] The ADR, accepted by the user, with the measurement. ADR-0072 (2026-12-25, before the code).
- [x] `zr cghhfdb␣` → `як справи␣` in `auto` with the pair on; the short word stays with the pair off. `TypoNeighboursTests`; golden `typo/z-gbhdtn-*`; `data/eval/regression/typo-neighbours.tsv`.
- [x] `lj,bhq ltym␣` and `lj,hq ltym␣` as the ADR decides, per mode: `добрий день␣` in `auto`, `lj,bhq день␣` with the hint for both in `hint`; `lj,hq` stays in every mode.
- [x] Forbidden: an English or unknown word before a converted one stays (`config ltym␣`, a name, code), and a word with a typo exception. `AWordThatIsNoTypo_OrNotRightBefore_Stays`, `AWordWithATypoException_Stays`; golden `forbidden/typo-*`; regression.
- [x] Undo restores the whole phrase and its layout; the third Backspace deletes it.
- [x] EvalHarness: every gate passes; the phrase mode reports recall and wrong fixes per direction. `eval run --typo-phrases`.

## Test plan
Core tests and golden streams on the fake platform; regression cases on the real packs; EvalHarness gate split.

## Definition of Done (CLAUDE.md)
- [x] Acceptance criteria restated, tests listed, task list created
- [x] Tests written first and observed failing for the right reason
- [x] Smallest change that makes them pass
- [x] `dotnet build -warnaserror` and `dotnet test` fully green
- [x] EvalHarness gates
- [x] Self-review against this ticket, ARCHITECTURE and CLAUDE.md; no dead code or untracked TODOs
- [x] Docs updated; commit message references `#116`
- [x] Report: what was done, test counts, deferred items, open questions

## Implementation notes (2026-12-25)
- **Decisions of the user** (ADR-0072): A and B with `combined.next` 16 / 10; in the mode `hint` the hint comes back for both words; a word between two fixes stays.
- **Measured before the ADR** with prototypes on both splits: the thresholds on the calibration split, then the gate split. 14 / 8 would have broken CI's limit on
  wrong fixes (ru→en 1.04 per 1,000).
- **Core:** `DecisionPolicy.WithWordsBefore` extends a conversion to the short words or to the mistyped word before it (`MistypedWordOf`); `DecideTypo` takes the short words for a
  combined correction and its hint. `Decision.Convert.HintAfter` carries the hint that comes back. The engine types a hint's phrase from the accept hotkey and the conversion cycle,
  closes the undo window on accepting, and counts an ignored hint only once the next token was decided.
- **Thresholds:** format 5 (`combined.next`). `eval calibrate` does not search it (`data/thresholds/README.md`).
- **Gate split, set `pair`,** before → after, combined recall % and wrong fixes per 1,000: en→ru 70.07, 0.64 → 76.58, 0.82; en→uk 68.54, 0.41 → 76.31, 0.61; ru→en 75.81, 0.50 → 82.78, 0.79; uk→en
  75.76, 0.32 → 82.59, 0.64; ru→uk 63.56, 0.85 → 67.34, 0.85; uk→ru 44.82, 0.33 → 46.79, 0.33. False positives, wrong conversions, typo recall and the authored sets unchanged. `eval gate` passed
  with `pair` and `normal.verified`. Regression set 392 cases (25 new), 0 failures.
- **Decision latency** (one run each in the cloud container, noisy): p99 366 → 427 µs, budget 5 ms.
- **Tests first:** 34 of the first 57 cases of `TypoNeighboursTests` failed on the old behaviour, a few of them for a class too low in the fixture; the others expect that nothing changes.
- **Checked by mutation:** 22 in Core. Nine survived at first: eight showed tests too weak (strengthened); the ninth, the guard against a word converted already, changes no outcome, as the
  text read keeps such a word anyway: it saves that reading.
- **Stability self-check** (`docs/TEST-STABILITY.md` §1): the new tests replay keystrokes on fake time, parse documents or call the harness; no thread, timer, wall clock or session state of
  their own: no check applies. **Repeated runs** (§2): Core.Tests `TypoNeighboursTests`, `ThresholdsTests`, `TypoHintTests`, `GoldenSuiteTests` and EvalHarness.Tests `TypoPhraseModeTests`,
  `CliTests`, 10 of 10 each, beside each other and Platform.Fake.Tests. `AppHostTests` (E2E) changed only in the format number of its invalid thresholds file.
- **Linux:** 4,519 tests in 8 projects, none failed or skipped (4,432 before).
- **For 117:** at session start a Ukrainian word with a typo on the Russian layout, or the reverse, is corrected into the wrong language 2–5 times per 1,000 phrases (the typo-phrase mode), before this
  ticket as after it: the current layout's own fix wins while no history tells the language.
- **Known limits:** `zr cghfbd␣` and `lj,hq ltym␣` stay (ADR-0072); a mistyped word typed right after a deletion takes no part; so does a capitalised first word of a field (117, idea 4).
- **Not checked:** no manual round in a real application on Windows; 098 has a note.
- **CI:** [run 51834477764](https://github.com/AlexLikholay/lang-switcher/actions/runs/51834477764) (push) on `c35c373`: all 9 jobs green (both test jobs, packs, the five quality gates, perf
  gate); on `windows-latest` 5,635 tests in 11 projects, on `ubuntu-latest` 4,519 in 8, none failed or skipped. The commits after it change docs only.
