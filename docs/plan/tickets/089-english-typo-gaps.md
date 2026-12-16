# 089 — English gaps of typo correction: British spellings, contractions without an apostrophe [cloud]

| Field | Value |
|---|---|
| Milestone | M9 — Typo correction |
| Environment | `cloud` |
| Size | M |
| Status | Done |
| Blocked by | 084 |
| Blocks | — |

## Goal
Take out of English typo correction the two kinds of false positives ticket 084 found that are neither real misspellings
nor names (ADR-0041, decision of the user of 2026-12-15: tickets of their own, not 084's), so that `typo.auto` can come
down and typo recall rise towards ADR-0035's 60 %.

## Scope
**In**
- **British spellings.** The en lexicon is SCOWL's en_US: `centre`, `travelling`, `behaviour`, `favourite`, `colour`,
  `organised`, `realise`, `metres` are no words of it, so the typo stage turns them into their US forms (about 40 % of the
  en clean typo corrections at act 14 on the calibration split, ticket 084's notes). Add British forms to the en pack (for
  example LibreOffice's `en_GB` Hunspell dictionary from the same SCOWL source and licence, pinned like `en_US`), measure
  the pack's size and load time (RISKS R12), and check what the larger lexicon does to the layout metrics (a word of en
  vetoes more: recall ru→en, uk→en, and FP) on the gate split; recalibrate if the layout gates move.
- **Contractions without an apostrophe.** `thats`, `theres`, `heres`, `Theyre`, `youre`, `arent`, `havent`, `elses` are
  turned into `that`, `there`, `here`, `There`, `your`, `agent`, `haven`, `else`: a word with its apostrophe left out,
  corrected into another word (Evidence 25–27). Decide a rule (an ADR amending ADR-0035), for example: no typo candidate
  where inserting an in-word character of the pack (the apostrophe) into the as-typed core gives a word of the lexicon —
  the engine never adds the apostrophe either.
- Recalibrate the typo sets (`eval calibrate`, ticket 084's method) and report typo recall against ADR-0035's 60 %; if it
  is met on the gate split, make it a gate again (ADR-0041).

**Out:** names and slang the lexicons lack (no data), real-typo data (088).

## References
ADR-0012, ADR-0035, ADR-0041; tickets 045, 084; RISKS R12, R28.

## Projects and interfaces
`data/sources/en.json`, `tools/LangPackBuilder`, `src/LangSwitcher.Core` (typo stage), `tools/EvalHarness`,
`data/thresholds/thresholds.json`.

## Acceptance criteria
- [x] British forms are words of the en pack, pinned and licensed; the layout gates hold on the gate split.
- [x] Contractions without an apostrophe get no typo candidate (a golden case each for `thats` and `theres`), by an ADR.
- [x] The typo sets recalibrated; typo recall per language reported against 60 %.

## Test plan
LangPackBuilder tests for the source; Core tests and golden cases for the rule; calibration and gate runs.

## Definition of Done (CLAUDE.md)
- [x] Acceptance criteria restated, tests listed, task list created
- [x] Tests written first and observed failing for the right reason
- [x] Smallest change that makes them pass
- [x] `dotnet build -warnaserror` and `dotnet test` fully green (no skipped tests)
- [x] EvalHarness gates: all green on the gate split
- [x] Self-review against this ticket, ARCHITECTURE and CLAUDE.md; no dead code or untracked TODOs
- [x] Docs updated; commit message references `#089`
- [x] Report

## Implementation notes (2026-12-16)
- **Decisions of the user (2026-12-16),** asked before any change because the ticket's example was wrong: LibreOffice's
  `en_GB` is not SCOWL's (it is LGPL-3.0, maintained apart, with thousands of names added). Chosen: (1) **SCOWL's own
  en_GB-ise** (size 60 like en_US, `LicenseRef-SCOWL`), over en_GB-large and LibreOffice's; (2) the rule inserts **only the
  apostrophe**, not the hyphen; (3) it applies to the current layout **and** each candidate layout (combined). ADR-0042.
- **British spellings:** `data/sources/en.json` gains `Hunspell en_GB-ise (SCOWL)`, release 2026.02.25 from
  `downloads.sourceforge.net` (redirects to a mirror; SHA-256 pinned), expanded by the `hunspell` adapter beside en_US.
  en: 123,679 → 129,427 forms; lexicon 1.26 → 1.30 MB, character model 1.50 → 1.52 MB, pack 2.75 → 2.83 MB; load 4.0 ms
  against 3.8–4.3 ms for master's pack in pairs (RISKS R12). Spot list: `colour`, `favourite`, `centre`, `travelling`,
  `organised`, `realise`, `metres`, `behaviour` (master's pack fails it). `livestream` and `influencer`, words of
  `oov-words` and forbidden cases of the regression set, are words of SCOWL 2026: they stay as typed, now by the veto, so
  their expected reason is `NoAction(Veto)` (the regression README: an expectation follows from the word's presence in its
  dictionary); the text expected is unchanged.
- **Left-out apostrophe** (`LeftOutApostrophe` in Core, `TypoReason.LeftOutApostrophe` after `WordOfEnabledLanguage`): one
  U+0027 inserted at each inner position of the layout's core rendering, looked up in its language's lexicon (any
  frequency) and user lexicon through the lookup forms, only where the pack's in-word characters have an apostrophe form;
  each form built on the stack. `TypoClassifier` classes such a typo token `LeftOutApostrophe` (gate split: en 28,
  uk 1 typo tokens), so the recall's denominator follows the policy. The stage's reason stays the latest any layout
  reached: a candidate layout stopped by the rule while the current one finds nothing reports `NoTypoCandidate`.
- **Gate split** (`normal.verified`, corpus typo list), three runs: A = the rule on master's packs and thresholds, B = the
  rule and the new en pack, C = B recalibrated (committed).
  | Metric | master (084) | A | B | C |
  |---|---|---|---|---|
  | Gate | passed | passed | failed (2 regression cases above) | passed |
  | Clean typo corrections en / ru / uk | 1 / 4 / 1 | 0 / 4 / 1 | 0 / 4 / 1 | 0 / 4 / 1 |
  | Corpus typo fixes en / ru / uk | 13 / 9 / 7 | 13 / 9 / 7 | 13 / 9 / 7 | 13 / 9 / 7 |
  | Typo recall en / ru / uk % | 30.80 / 34.89 / 39.34 | 30.82 / 34.89 / 39.34 | 30.74 / 34.89 / 39.34 | 31.66 / 35.92 / 40.77 |
  | Typo wrong fixes en / ru / uk | 1 / 15 / 12 | 1 / 15 / 12 | 1 / 15 / 12 | 1 / 15 / 12 |
  | Combined wrong fixes ru→en / uk→en | 26 / 20 | 26 / 20 | 14 / 9 | 14 / 9 |
  | Typo hints / 1k en / ru / uk | 0.70 / 0.37 / 0.29 | 0.66 / 0.37 / 0.29 | 0.37 / 0.37 / 0.29 | 0.67 / 0.78 / 0.55 |
  Layout metrics: false positives of clean text unchanged (en 4, ru 1, uk 8 layout); with the en pack the broken passes
  changed in the third decimal (en→ru wrong-language 0.577 → 0.539 per 10,000, recall into en +0.001 points). Combined recall C: ru→en 75.76, uk→en 75.69, en→ru 69.95, uk→ru 43.56, en→uk 68.37,
  ru→uk 63.28 %. Authored sets: no false positive; typo hints en 7, ru 3, uk 14 (uk 3.8 per 1,000 of its 3,667 words;
  hints are reported, ADR-0041; the calibration caps hints of the corpus and authored sets together).
- **Calibration** (calibrator `084.1`, 949 s in the cloud container): `w5` 8 (the grid's top again), `typo.hint`
  11.5/0.5 → 8/1, `typo.auto.*` 19.5/19 → 19.5/17, `combined.hint` 11.5/0.5 → 8/1, `combined.auto.*` 21/20.25 → 21/19.5;
  the layout weights and sets unchanged. Lowest typo recall on the calibration split 32.12 %.
- **Typo recall against 60 %: not met** (31.7 / 35.9 / 40.8 %); it stays reported (ADR-0041), no gate added. Why the
  sets came down so little: `eval misses` with `typo.auto` at 14/6 shows that the British spellings and contractions are
  gone from the clean typo corrections, but the authored sets, capped at zero corrections (ADR-0041), keep one: the OOV
  word `upsert` → `upset` at Evidence 19.32 (calibration split), which alone holds `typo.auto`'s act at 19.5. The corpora's
  remaining harm at Evidence 19–22 is informal forms (`somethin`, `walkin`, `fuckin'`, `freakin`), names (`Mader`,
  `Boddy`, `Kling`, `Туччи`, `Хенсон`) and foreign or dialect words (`bossa`, `grande`, `днесь`, `"Музіка"`), plus
  misspellings the corpus typo list lacks (`aways`, `noone`, `amoung`).
- **Golden suite on the real packs:** 21 differences from the fixture outcomes (the same with master's packs), for review;
  new among them only `typo/thats-without-contraction`, as the real en lexicon has `that's`.
- **Tests** (written first, each seen failing for its reason: candidates found where the rule gives none, the spot words
  and the source missing): Core.Tests 1,520 → 1,535 (`DecisionPolicyTypoTests` +10, `DecisionPolicyCombinedTests` +2,
  golden cases `typo/thats-left-out-apostrophe`, `typo/theres-left-out-apostrophe`, `typo/thats-without-contraction`),
  EvalHarness.Tests 404 → 406 (`TypoClassifierTests` +2; `ReportWriterTests.Markdown_HasTheTypoTables` reads the new
  column of the classes), LangPackBuilder.Tests 264 → 273 (`RepositorySourcesTests` +1, `RepositorySpotWordsTests` +8).
  Whole suite on Linux 3,250 → 3,276, none failed or skipped. Stability (`docs/TEST-STABILITY.md` §1): no wall-clock
  bound, thread, desktop or allocation count; the policy on fakes and fixed lexicons; failures name the reason and
  candidates. §2: the changed classes (Core 217, EvalHarness 38, LangPackBuilder 26 tests) ran 10 times with the
  in-process runner and LanguagePacks.Tests beside them as load: 10 of 10 green.
- **CI:** [run 49917666896](https://github.com/AlexLikholay/lang-switcher/actions/runs/49917666896) (push) on `388df10`:
  every job green: build and test on `ubuntu-latest` and `windows-latest`, Language packs (the new en source fetched
  through SourceForge's redirect, the spot list found), the five quality gates, Perf gate.
- **Open for later tickets:** whether the authored OOV cap should keep a single word (`upsert`) from setting `typo.auto`
  (a decision on ADR-0041); `w5` at the grid's top again (084's question stands); informal `-in`/`-in'` forms and names
  are the next harm in en.
