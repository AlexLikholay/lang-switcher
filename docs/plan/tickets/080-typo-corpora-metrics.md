# 080 — Typo corpora and metrics in EvalHarness [cloud]

| Field | Value |
|---|---|
| Milestone | M9 — Typo correction |
| Environment | `cloud` |
| Size | M |
| Status | Done |
| Blocked by | 052 |
| Blocks | 084, 088 |

## Goal
Measure typo correction before it exists: typo corpora, the metrics and the report columns of ADR-0035. Data first,
so that every later M9 ticket shows its effect in numbers.

## Scope
**In**
- **Synthetic typos** (`tools/EvalHarness`): per document, deterministically (a hash of the text, as the split), choose
  tokens of 5 letters or more and apply one edit:
  - substitution by a key that neighbours in the document's layout map (scan-code positions of the ISO block);
  - deletion;
  - insertion of a neighbouring key or a doubled letter;
  - swap of two neighbouring letters.

  Never in the first letter, never only a spelling variant (058's pairs), and only where the result is no word of an
  enabled language. Record the original, the edit kind and the position, and report the mix of edit kinds.
- Modes: `typo` (typed in the document's own layout) and `combined` (typed with its layout's keys in each other
  installed layout), beside `clean` and `broken`.
- **Correctable typo token:** its original is in its lexicon and passes the token filter; classified like a broken
  token (the first hard rule that rules it out).
- **Metrics:**
  - typo recall per language and combined recall per direction;
  - wrong-fix rate per 1,000 typo tokens;
  - typo hints shown (rate);
  - for clean text: typo corrections (FP) and typo hints per clean word.

  `report.json`/`report.md` gain these, `null` where nothing was counted; the engine reports them through the observer
  and content-free counters, so the numbers stay 0 until 082 decides.
- **Authored set** `data/eval/authored/<language>/oov-words.txt` (≥ 200 lines per language): valid words the lexicon
  lacks (surnames written lower case, slang, brand names, terms, neologisms), which typo correction must leave alone.
  Its cases are forbidden cases in `data/eval/regression/authored.tsv`.
- Look for **real-typo data** without NC/ND terms (licence policy). If one is found, pin it as a corpus. Record the
  search either way (RISKS R28).

**Out:** typo candidates and decisions (081–083); calibration and gates (084).

## References
ARCHITECTURE §11.1; ADR-0023, ADR-0035; CONTEXT *Typo corpus*; tickets 050, 051, 052.

## Projects and interfaces
`tools/EvalHarness` (typo generator, modes, report), `tests/EvalHarness.Tests`, `data/eval/authored`, `data/eval/regression`, `docs/eval/CORPORA.md`, `tools/EvalHarness/README.md`.

## Acceptance criteria
- [x] The generator is deterministic (same document, same typos) and never edits the first letter, never makes a word
      of an enabled language, and never only exchanges a spelling variant (unit tests per edit kind).
- [x] `eval run` reports typo and combined modes; with today's engine every typo metric is 0 corrections, and the
      layout metrics are unchanged.
- [x] The OOV authored set exists for en, ru and uk and runs as a corpus and as forbidden cases.
- [x] The real-typo data search is recorded in `docs/eval/CORPORA.md` and RISKS R28.

## Test plan
`EvalHarness.Tests` (generator, classification, report schema); an `eval run` on the real packs (numbers in the ticket's notes).

## Definition of Done (CLAUDE.md)
- [x] Acceptance criteria restated, tests listed, task list created
- [x] Tests written first and observed failing for the right reason
- [x] Smallest change that makes them pass
- [x] `dotnet build -warnaserror` and `dotnet test` fully green (no skipped tests)
- [x] EvalHarness gates: layout metrics unchanged on the gate split
- [x] Self-review against this ticket, ARCHITECTURE and CLAUDE.md; no dead code or untracked TODOs
- [x] Docs updated (ARCHITECTURE §11.1, CONTEXT, `tools/EvalHarness/README.md`, `docs/eval/CORPORA.md`, RISKS R28, ticket status, ROADMAP board); commit message references `#080`
- [x] Report: corpora sizes, edit-kind mix, test counts, deferred items, open questions

## Implementation notes (2026-12-13)
- **Decisions of the user (2026-12-13):** one eligible token in 4 gets a typo on average; the case rule is on Title case
  only (§5.7; ALL CAPS stays correctable, as ADR-0035's `ПИРВЕТ → ПРИВЕТ`); hints are counted from the engine's counter
  `Typo.Hint`, which ticket 082 fills (no Core change here); the OOV set is lines of frames around OOV words; the real-typo
  data found are pinned by a ticket of their own, 088.
- **Generator** (`tools/EvalHarness/TypoGenerator.cs`, `IsoKeyboard.cs`): as `tools/EvalHarness/README.md` (*Typo and
  combined modes*) describes. Eligible: a token its own layout types, one key per character, no dead key, whose core is
  5 letters or more and letters only (so no apostrophe or hyphen words). Seeded by bytes 8–15 of the document's SHA-256
  (SplitMix64, fixed on every runtime).
- **Classifier** (`TypoClassifier.cs`) and **modes** (`Evaluation.PlayTypos`): typo and combined passes only for documents
  with a typo, separate from clean and broken, so the layout metrics cannot change; `report.json` gains `typo`,
  `combined` and four members per clean language (format number kept: members were only added, and `eval gate` reads
  by name).
- **OOV authored set:** `data/eval/authored/<language>/oov-words.txt`, en 125 words / 250 lines, ru 119 / 238, uk 94 /
  282; every word absent from every pack's lexicon in its lookup forms (checked against the packs built from
  `data/sources` on 2026-12-13). 36 forbidden cases (`authored/oov-<language>-<word>`, 12 per language) in
  `data/eval/regression/authored.tsv`: `NoAction(NotEligible)`, but `фейковый` `NoAction(InsufficientEvidence)` (its keys
  type the Ukrainian word `фейковій` in Ukrainian, so a candidate is scored). Real packs, calibrated thresholds: regression
  set 73 cases, 0 failures; authored sets with the OOV set FP 0 on both splits.
- **Real-typo data:** searched and recorded in `docs/eval/CORPORA.md` (*Real-typo data*) and RISKS R28: UA-GEC 2.0 (uk,
  CC BY 4.0), RUSpellRU (ru, MIT on the dataset card, LiveJournal texts), Wikipedia's misspelling list (en, CC BY-SA 4.0)
  usable; GitHub Typo Corpus not (no licence of its own). Pinned in 088.
- **`eval run` on the real packs, gate split** (41,478 documents; calibrated `normal.verified`): clean and broken metrics
  byte-identical to the same run before this ticket (`report.json` `clean` without the new members, `broken`, `inputs`).
  Typo metrics, every one 0 corrections and 0 hints:

  | Mode | Documents | Typo tokens | Correctable | Corrected | Wrong fixes (/ 1k) |
  |---|---|---|---|---|---|
  | en typo | 5,115 | 28,020 | 20,915 | 0 | 1 (0.04) |
  | ru typo | 8,555 | 39,113 | 32,323 | 0 | 11 (0.28) |
  | uk typo | 9,258 | 34,237 | 28,610 | 0 | 11 (0.32) |
  | ru→en combined | 5,115 | 28,020 | 20,712 | 0 | 3 (0.11) |
  | uk→en combined | 5,115 | 28,020 | 20,712 | 0 | 1 (0.04) |
  | en→ru combined | 8,555 | 39,113 | 31,735 | 0 | 12 (0.31) |
  | uk→ru combined | 8,555 | 6,145 | 5,338 | 0 | 1 (0.16) |
  | en→uk combined | 9,258 | 34,237 | 27,911 | 0 | 10 (0.29) |
  | ru→uk combined | 9,258 | 14,124 | 11,660 | 0 | 8 (0.57) |

  The wrong fixes are today's layout conversions of typo tokens into another layout's word. Edit-kind mix (typo mode,
  each language): substitution 20.0–20.4 %, deletion 19.8–19.9 %, insertion 19.9–20.0 %, doubled letter 19.7–20.1 %,
  swap 19.9–20.3 %. Not correctable, en / ru / uk typo mode: not at a sentence start 4,696 / 4,345 / 3,785; short word
  (a deletion of a 5-letter word) 1,504 / 1,365 / 1,267; not eligible 497 / 755 / 320; filtered 399 / 282 / 231; exact
  conversion 9 / 43 / 24. Combined uk→ru and ru→uk count fewer tokens: Russian and Ukrainian type most letters with the
  same keys (`NotBroken`). Clean text: typo corrections 0, typo hints 0 in every language.
- **Run time:** the gate split took 329 s in the cloud container (184 s before), as every document with a typo is typed
  three more times; CI's quality-gate jobs grow alike.
- **Tests:** EvalHarness.Tests 221 → 293 (`TypoGeneratorTests` 31, `TypoClassifierTests` 23, `TypoModesTests` 10, report
  and repository tests); the whole suite 2,807 → 2,879 on Linux, none failed or skipped. Tests were written before the
  code (missing types), and each rule was checked by breaking it (6 generator and 9 classifier tests failed).
  `EvaluationTests.Timing_…` now expects 30 / 24 / 9 words, as the fixture's en and ru documents have a typo and are typed
  in the typo modes too. Stability (`docs/TEST-STABILITY.md`): no timing, threads, desktop or allocation in these tests;
  failures name the values (token, position, counts). §2: the six new and changed classes (110 tests) ran 10 times with
  Core.Tests running beside them as load, 10 of 10 green.
- **CI:** [run 49159866666](https://github.com/AlexLikholay/lang-switcher/actions/runs/49159866666) (push) on `16cb152`:
  every job green (build and test on `ubuntu-latest` 2,879 tests and on `windows-latest` 3,622, none failed or skipped;
  Language packs; the five quality gates, `normal.verified` 4.3 min with the typo modes; Perf gate).
- **Open for later tickets:** 081 (classification order, Title case, the sentence start read from the document's own
  previous token, `IsoKeyboard` to move to Core), 082 (map the hint diagnostic to `Typo.Hint`), 084 (the report's fields;
  calibration's recording does not type the typo modes yet), 088 (real-typo data).
