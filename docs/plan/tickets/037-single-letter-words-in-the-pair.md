# 037 — One-letter words in the retroactive pair [cloud]

| Field | Value |
|---|---|
| Milestone | M7 — App, UI, onboarding |
| Environment | `cloud` |
| Size | M |
| Status | Done |
| Blocked by | 030, 035, 052 |
| Blocks | 039, 104, 108 |

## Goal
With the retroactive pair on, a one-letter word before a corrected word is corrected with it: `z ljvf␣` gives
`я дома␣`, `d gfhrt␣` gives `в парке␣`. Today only the long word converts (`z дома`, `d парке`), found in 093's manual
round (2026-12-21) with the real packs. The user calls this a certain source of frustration. The pair converts short words
well in general: on the calibration split it corrected 17,807 short words en→ru with 1 wrong (`docs/eval/CALIBRATION.md`).

## Scope
**In**
- Reproduce both cases with the real packs, and find which rule stops the short word. Hypotheses, none checked:
  - the en lexicon (Hunspell `en_US`) lists every letter as a word, so the short word's as-typed form is "a valid word in
    the source language" (ADR-0006 (d), ARCHITECTURE §5.4 step 9);
  - the `pair` set's Evidence for one letter is too low;
  - the short word was unproved (ADR-0045) where the field started.
- Fix the cause found, in the pack or in the rule. Where the fix changes a decision recorded in ADR-0006, ADR-0036 or
  ADR-0045, propose a new ADR first and stop for the user's decision (CLAUDE.md).
- Forbidden cases beside the golden ones: `I am`, `a dog`, a lone letter, a one-letter word of the current language
  (`в`, `и`, `я` typed in Russian), and the reverse direction (`ш` → `i`, `ф` → `a`).

**Out:** a short word converted on its own (039); short words of 2 letters, unless the cause found is the same.

## References
ADR-0006, 0023, 0036, 0045; ARCHITECTURE §5.4 steps 2, 4 and 9; CONTEXT: short word, retroactive pair correction;
ticket 030.

## Projects and interfaces
`Core` (`DecisionPolicy`'s pair), possibly `LangPackBuilder` (en word forms) and the packs; golden suite; EvalHarness.

## Acceptance criteria
- [x] The cause is named in the notes, with the reproduction.
- [x] `z ljvf␣` → `я дома␣` and `d gfhrt␣` → `в парке␣` with the pair on and the real packs (golden cases); nothing
      changes with the pair off. Golden `pair/z-ljvf`, `pair/d-gfhrt`, `pair/z-ljvf-off`; real packs
      `data/eval/regression/one-letter-words.tsv`; `RetroactivePairTests.AOneLetterShortWord_IsCorrectedIntoCyrillicText`.
- [x] The forbidden cases above stay as typed. Golden `forbidden/pair-*` (9) and the same on the real packs;
      `AOneLetterShortWord_IsNeverCorrectedIntoLatinText`, `ATwoLetterShortWord_IsStillCorrectedIntoLatinText`.
- [x] EvalHarness: `pair` false positives and short words wrong within ADR-0023's targets; short words corrected per
      direction reported before and after.

## Test plan
Core tests and golden pairs on the fake platform with fixture lexicons; one golden set against the real packs;
EvalHarness gate split.

## Definition of Done (CLAUDE.md)
- [x] Acceptance criteria restated, tests listed, task list created
- [x] Tests written first and observed failing for the right reason (LangPackBuilder: 17 of the new tests against stubs
      that compiled, each on the missing list or filter; Core: the 2 golden and 2 unit cases into Latin text, which
      converted `ш`→`i`, `ф`→`a`; the `z`/`d` cases passed on the fixture lexicon, which never listed the letters, and
      failed on the real packs only, 2 of 13 regression cases with the old packs and the new code)
- [x] Smallest change that makes them pass
- [x] `dotnet build -warnaserror` and `dotnet test` fully green: 3600 tests on Linux in 8 projects (3558 before)
- [x] EvalHarness gates (below; CI's quality gates)
- [x] Self-review against this ticket, ARCHITECTURE and CLAUDE.md; no dead code or untracked TODOs
- [x] Docs updated; commit message references `#037`
- [x] Report: what was done, test counts, deferred items, open questions

## Implementation notes (2026-12-21)
- **Reproduced** on the real packs (SHA-256s of `docs/packs/README.md` then), EvalHarness regression run with the pair
  on, en and ru installed: `z ljvf␣` → `z дома␣`, `d gfhrt␣` → `d парке␣`. Also: `ш руддщ␣` → `i hello␣` and
  `ф руддщ␣` → `a hello␣` on the Russian layout, two of the forbidden cases, converted then. With Ukrainian installed too,
  both golden cases end with US kept and no target language (`дома` is a word of ru and uk): a cause of its own (108).
- **Cause:** the en lexicon held every Latin letter (Hunspell en_US lists them: `z/DNXTGJ`; `z` class 13, `d` 17), so
  condition (d) of ADR-0006 kept the short word; the `pair` thresholds and ADR-0045 were never reached. uk held `г`, `е`,
  `л`, `м`, `с`, `т`, `ц` beside its real one-letter words; ru only real ones.
- **Decisions of the user (2026-12-21), ADR-0047:** a list of one-letter words per source manifest, for every pack (not
  en only, not a Core rule); no one-letter short word paired into Latin text. Ukrainian installed was the user's setup in
  093's round: ticket 108.
- **Design:** `oneLetterWords` in `data/sources/<lang>.json` (required, `SourceManifest.OneLetterWords`, checked as the
  spelling variants are); `LexiconNormalization.Keep` drops an unlisted one-letter form in either case, counted among the
  dropped forms; the pack manifest does not carry it. `DecisionPolicy.WithPair`: a short word whose as-typed core is one
  character returns the conversion unchanged where its text's packs are of Latin script. A guard on the target language
  as well survived its mutation (a text's candidates share one script) and was dropped. Mutation `== 1` → `<= 2` fails
  `ATwoLetterShortWord_IsStillCorrectedIntoLatinText` and an ADR-0036 test.
- **Packs:** en 129,427 → 129,379 forms (48 letters, `a`/`i` kept in both cases), uk 3,530,521 → 3,530,514, ru
  byte-identical; new en and uk SHA-256s in `docs/packs/README.md`. Other readers of the removed forms: the character
  models train on them no more (the gate split below is unchanged); typo candidates need 5 letters. Thresholds unchanged:
  `thresholds.json`'s provenance names the packs it was calibrated on, the previous ones.
- **Golden suite on the real packs:** the same 22 differences from the fixture's outcomes as on `master` (none new);
  regression set 89 cases, 0 failures.
- **Measured** (gate split, `master` with the old packs against this branch with the new ones, `eval run --set …`):
  - `normal.verified`: clean FP unchanged (en 4, ru 5, uk 9); recall and wrong-language unchanged but en→uk, one more
    correctable token corrected (174,341 → 174,342).
  - `pair`: short words the pair corrected (`Pair.Converted`), broken text: en→ru 16,449 → 39,522, en→uk 19,274 →
    34,120; ru→en 31,143 → 22,691, uk→en 30,028 → 21,720 (the one-letter words into Latin text, decision 2); uk→ru 68 and
    ru→uk 1,777 unchanged. Raw recall en→ru 79.27 → 88.38 %, en→uk 82.28 → 88.59 %, ru→en 78.54 → 75.53 %, uk→en 78.01 →
    75.05 %. Wrong-language unchanged (en→ru 15, en→uk 15, ru→en 2, ru→uk 2).
  - `pair` false positives in clean text: en 0 → 1 (0.35 per 100,000 words, target ≤ 1), ru and uk 0. The one is
    `b (cyt` → `и (сне` in an English document: the pair joins `cyt` → `сне`, a false positive of `normal.verified`
    already, now that `b` is no English word.
- **Stability self-check** (`docs/TEST-STABILITY.md` §1): the new tests replay keystrokes on fake time or build from
  in-memory sources; no thread, timer, wall clock or session state: no check applies. **Repeated runs** (§2): the new
  classes of Core.Tests (`RetroactivePairTests`, `GoldenSuiteTests`) and LangPackBuilder.Tests (`SourceManifestTests`,
  `LexiconNormalizationTests`, `PackPipelineTests`, `RepositorySourcesTests`) 10 of 10 each, with Platform.Fake.Tests
  running beside them.
- **CI:** [run 50848538305](https://github.com/AlexLikholay/lang-switcher/actions/runs/50848538305) (push) on `eb71c99`: all 9 jobs
  green (both test jobs, packs, the five quality gates, perf gate); on `windows-latest` 4613 tests in 11 projects, on
  `ubuntu-latest` 3600 in 8, none failed or skipped.
- **Open for later tickets:** 108 (above); 039 (the lists, `From 037`).
