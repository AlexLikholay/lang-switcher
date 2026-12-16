# 088 — Real-typo corpora in EvalHarness [cloud]

| Field | Value |
|---|---|
| Milestone | M9 — Typo correction |
| Environment | `cloud` |
| Size | M |
| Status | Done |
| Blocked by | 080 |
| Blocks | — |

## Goal
Measure typo correction on real misspellings, not only on 080's synthetic ones (ADR-0035: "synthetic typos model real
ones only roughly"; RISKS R28). Split from 080 on 2026-12-13 (decision of the user): 080's search found usable data, and
using it needs adapters and a mode of its own.

## Scope
**In**
- **Pin the sources** found by 080's search (`docs/eval/CORPORA.md`, *Real-typo data*), each by HTTPS URL and SHA-256 in a
  manifest that passes the licence policy (`eval check`), with its ledger row in `docs/eval/CORPORA.md`:
  - uk: UA-GEC 2.0 (Grammarly, CC BY 4.0), pinned by commit (the repository has no release); its spelling annotations
    (`{error=>edit:::error_type=Spelling}`);
  - ru: RUSpellRU of ai-forever's spellcheck benchmark (MIT on the dataset card; the texts come from LiveJournal: record
    the provenance and confirm the terms before pinning);
  - en: Wikipedia's *Lists of common misspellings/For machines* (CC BY-SA 4.0), pinned by revision; word pairs without
    context.
- **Adapters** that read each format into documents whose typo tokens carry their original: the pairs of one edit
  (Damerau–Levenshtein 1) of a word of 5 letters or more whose first letter is kept, as 080's typos; other corrections are
  applied, so the rest of the text is clean.
- **A real-typo mode** beside 080's typo and combined modes, typing these pairs instead of generated typos, classified
  by 080's `TypoClassifier`; the report gains its sections (typo recall, wrong fixes and hints per 1,000 typo tokens, edit
  kinds as 080 counts them).
- Compare the edit-kind mix of the real data with 080's synthetic mix, and record whether the generator's mix should
  change (a decision for the user, not made here).

**Out:** gates on real-typo metrics (a later decision on data, as ADR-0035's recall target).

## References
ADR-0018, ADR-0023, ADR-0035; ARCHITECTURE §11.1; RISKS R28; tickets 051, 080.

## Projects and interfaces
`tools/EvalHarness` (manifests, adapters, mode, report), `tests/EvalHarness.Tests`, `data/eval/`, `docs/eval/CORPORA.md`,
`tools/EvalHarness/README.md`.

## Acceptance criteria
- [x] Each source is pinned, passes the licence policy and is listed in the ledger; `eval fetch` reproduces the documents.
- [x] `eval run` reports the real-typo mode per language; ~~with today's engine every typo metric is 0 corrections~~ with
      today's engine (typo correction since 082–084) its numbers are recorded below and the other modes are unchanged
      (decision of the user of 2026-12-16: the criterion was written before typo correction existed).
- [x] The edit-kind mix of real and synthetic typos is reported side by side.

## Test plan
`EvalHarness.Tests` (adapters on fixture files, the mode, report schema); an `eval run` on the real packs (numbers in the
ticket's notes).

## Definition of Done (CLAUDE.md)
- [x] Acceptance criteria restated, tests listed, task list created
- [x] Tests written first and observed failing for the right reason
- [x] Smallest change that makes them pass
- [x] `dotnet build -warnaserror` and `dotnet test` fully green (no skipped tests)
- [x] EvalHarness gates: layout metrics unchanged on the gate split
- [x] Self-review against this ticket, ARCHITECTURE and CLAUDE.md; no dead code or untracked TODOs
- [x] Docs updated (ARCHITECTURE §11.1, CONTEXT, `tools/EvalHarness/README.md`, `docs/eval/CORPORA.md`, RISKS R28, ticket status, ROADMAP board); commit message references `#088`
- [x] Report: sources and sizes, edit-kind mix, test counts, deferred items, open questions

## Implementation notes (2026-12-16)
- **Decisions of the user (2026-12-16):** the second criterion's "0 corrections" was written before typo correction
  existed (082–084): the real-typo mode reports today's numbers, and the other modes stay as they are; RUSpellRU is pinned
  under the dataset card's MIT, its LiveJournal provenance recorded (`docs/eval/CORPORA.md`); UA-GEC is pinned file by file
  at a commit (no release), not by the PyPI wheel; real-typo documents are split as corpus documents are, by the SHA-256 of
  the corrected text, and `eval run` reads those of its split.
- **Sources** (`data/eval/real-typos/<language>.json`, the corpus manifests' format and licence policy; `eval check` in
  CI; ledger *Real-typo corpora* in `docs/eval/CORPORA.md`): uk UA-GEC 2.0 at commit `4757f72` (CC BY 4.0; the GEC-only
  annotated files of the first annotator, train and test, 1,872 files by `raw.githubusercontent.com` URL and SHA-256);
  ru RUSpellRU of `ai-forever/spellcheck_benchmark` at revision `3395aa5` (MIT; train and test, `huggingface.co`, a new
  host); en Wikipedia's *Lists of common misspellings/For machines* at revision 1199637275 (CC BY-SA 4.0). A manifest of
  real-typo adapters may not mix in corpus adapters nor sample (`maxWords`).
- **Adapters and pairs** (`RealTypos.cs`: `RealTypoPairs`, `RealTypoAdapters`, `RealTypoCorpus`): `eval fetch` writes
  `eval/real-typos/<language>/<source>.tsv`, lines `typed<TAB>text`. A source text and its correction are normalised and
  aligned by the longest common subsequence of tokens; in a run of tokens replaced by as many, a pair whose cores are one
  edit apart (Damerau–Levenshtein 1), the original's of 5 letters or more, the first letter kept (case included), keeps the
  typed core inside the original's edges; every other correction is applied. UA-GEC keeps the `Spelling` annotations whose
  error and edit hold no white space as written and applies every other one, a line (paragraph) per document; Wikipedia's
  list gives one-word documents of one correction. Edit kinds as 080 counts them (a letter added beside the same letter is
  a doubled letter). Both splits: uk 1,355 documents / 1,819 typo tokens (of 7,685 spelling annotations, 1,820 are real typos
  by the rule; 517 more change the first letter's case too), ru 1,523 / 1,838 (of 4,008 sentences), en 3,326 / 3,326 (of
  4,103 pairs of one correction). Fetch took 212 s in the cloud container (1,872 UA-GEC files); a second fetch offline
  gave byte-identical files.
- **Mode** (`Evaluation.PlayRealTypos`, `eval run --real-typos <dir>`): each document typed in its own layout with its
  real typos through 080's typo pass (`TypoMode.Auto`, no combined pass), classified by `TypoClassifier`; a real typo whose
  typo or original its own layout cannot type is skipped and counted. `report.json` gains `realTypo` (as `typo`, plus
  `skipped` and `neighbourKeys`, empty without `--real-typos`); `report.md` gains *Real typos* with the edit kinds of real and
  synthetic typos side by side. CI checks the manifests only; it neither fetches nor runs the mode (reported, not gated).
- **`eval run` on the real packs, gate split** (`normal.verified`, calibrated thresholds, corpus typo list, golden and
  regression), against master `6c0294d` run beside it: `report.json` without `realTypo` byte-identical to master's (clean,
  broken, typo, combined, golden, regression). Real-typo mode:

  | Language | Documents | Typo tokens | Skipped | Correctable | Corrected | Typo recall (synthetic, typo mode) | Wrong fixes (/ 1k) | Hints / 1k |
  |---|---|---|---|---|---|---|---|---|
  | en | 1,684 | 1,684 | 2 | 1,583 | 99 | 6.25 % (30.80 %) | 0 (0) | 453 |
  | ru | 768 | 933 | 0 | 514 | 67 | 13.04 % (34.89 %) | 1 (1.07) | 298 |
  | uk | 680 | 897 | 5 | 479 | 51 | 10.65 % (39.34 %) | 0 (0) | 249 |

  Not correctable, en / ru / uk: not at a sentence start 43 / 223 / 88 (a Title-case word, most often a sentence's first,
  which the engine, like the classifier, cannot know to be at a sentence start at a field's start), veto (the typo is a word
  of its language) 6 / 93 / 239, other language's word 0 / 65 / 42, not eligible 44 / 15 / 20, short word 8 / 15 / 21,
  exact conversion 0 / 6 / 5, filtered 0 / 2 / 3. The run took 287 s (master 284 s).
- **Edit-kind mix, real against synthetic** (gate split, share of typo tokens; synthetic typo mode 19.7–20.3 % each):

  | Language | Substitution | Deletion | Insertion | Doubled letter | Swap | Substitutions and insertions by a neighbouring key |
  |---|---|---|---|---|---|---|
  | en | 21.0 % | 42.8 % | 13.2 % | 9.0 % | 14.0 % | 17.7 % (synthetic: all) |
  | ru | 44.8 % | 30.0 % | 12.0 % | 7.7 % | 5.5 % | 24.0 % |
  | uk | 58.3 % | 20.2 % | 11.6 % | 7.0 % | 2.9 % | 19.0 % |

  Real misspellings are mostly substitutions (ru, uk: largely orthographic, a letter for a like-sounding one, not a
  neighbouring key) and deletions (en), with few swaps; the generator's even mix of neighbouring-key edits overstates swaps,
  doubled letters and keyboard slips. **Whether the generator's mix should change is a decision for the user**, not made
  here (open question below).
- **Tests:** written first against stubs (68 failed: not implemented, unknown adapters, no manifests). EvalHarness.Tests
  337 → 404 (`RealTypoPairsTests` 34, `RealTypoAdaptersTests` 4, `RealTypoCorpusTests` 8, `RealTypoModeTests` 15, report 3,
  CLI 1, corpus CLI 1, repository 1; `RepositoryCorporaTests`' ledger test also reads the real-typo manifests); the whole
  suite on Linux 3,183 → 3,250, none failed or skipped, `dotnet build -warnaserror` clean. Stability
  (`docs/TEST-STABILITY.md` §1): no wall-clock bound, thread, desktop or allocation; engine runs on the fake platform and
  fake time; files in a temporary directory of each test; failures name the values. §2: the eight new and changed classes
  (132 tests) ran 10 times with the in-process runner, two `eval run` processes beside them as load: 10 of 10 green.
- **CI:** [run 49836823099](https://github.com/AlexLikholay/lang-switcher/actions/runs/49836823099) (push) on `b83a44c`:
  every job green: build and test on `ubuntu-latest` 3,250 tests and on `windows-latest` 3,993, none failed or skipped (the
  new step *Licence policy of the real-typo corpora* passed on both); Language packs; the five quality gates; Perf gate.
- **Open questions:** (1) change the generator's edit-kind mix (and substitutions beyond neighbouring keys) towards the real
  one, which would change typo recall and calibration (084's `typo.*` sets)? (2) Calibrate the typo sets on real typos too
  (the split is kept for that)? (3) The one ru wrong fix in 933 typo tokens is 1.07 per 1,000, over the 1/1,000 the typo
  gate holds synthetic typos to; not gated (ticket's *Out*), a sample of one.
- **Open for later tickets:** 089 (its recalibration can read the real-typo mode beside typo mode), a ticket to gate
  real-typo metrics once the data and the user decide (ADR-0035's recall target, ADR-0041).
