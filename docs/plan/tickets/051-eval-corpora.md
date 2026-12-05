# 051 — Evaluation corpora [cloud]

| Field | Value |
|---|---|
| Milestone | M4 — EvalHarness, calibration, CI gates |
| Environment | `cloud` |
| Size | M |
| Status | Done |
| Blocked by | 050 (human task H3: corpus hosts reachable) |
| Blocks | 052 |

## Goal
Clean evaluation text for en, ru and uk that satisfies ADR-0023: no NC/ND sources, ≥ 300k words per language, a deterministic calibration/gate split, plus authored adversarial sets.

## Scope
**In**
- Download scripts with pinned versions and SHA-256 into `eval/corpora/` (git-ignored): Wikipedia samples (CC BY-SA), Tatoeba sentences (CC BY 2.0 FR), UD treebanks whose licences have no NC/ND (choose per language and record).
- Authored sets in `data/eval/` (Apache-2.0, written for this project): code snippets, logs, URLs/e-mails/paths, names and abbreviations, mixed-language chat lines, ALL CAPS, words shared by ru and uk.
- Corpus licence ledger `docs/eval/CORPORA.md`, checked by the 043 licence policy.
- Normalisation/tokenisation consistent with the harness; deterministic split by document hash into calibration and gate.
- List the corpus hosts (input for human task H3).
- The frequency source (OpenSubtitles) is excluded.
- **From 050:** the harness reads `<corpus>/<language>/*.txt` (UTF-8); each non-empty line is one *evaluation document*, a paragraph typed into a field of its own from session start (its context history builds over its tokens), so write a corpus as one paragraph or sentence per line. The split is the first byte of the SHA-256 of the line's UTF-8 text (below 128 calibration, else gate): `Corpus.SplitOf`; identical lines fall into one split, so deduplicate. Tokens are runs of non-white-space characters, typed with the language's layout's keys; a token with a character that layout cannot type (`«`, `—`, `…`, `’`, accented letters) is skipped and counted (`skipped` in the report): normalise such characters where the text keeps its meaning. Forbidden cases of the authored sets go to `data/eval/regression/*.tsv` in the golden suite's format (`tests/golden/README.md`). Measuring the character-model weight choice (ticket 042/045's open item) needs these corpora: done in 052.

**Out:** calibration (052).

## References
ARCHITECTURE §11.1; ADR-0015, ADR-0018, ADR-0023.

## Projects and interfaces
`tools/EvalHarness` (corpus scripts), `data/eval/`, `docs/eval/CORPORA.md`.

## Acceptance criteria
- [x] Stats report: words per language, source and split; each language ≥ 300k clean words in total, with both splits non-empty. `eval stats` (`CorpusStatsTests`); the report is in `docs/eval/CORPORA.md`: en 556,548, ru 548,567, uk 486,683 clean words.
- [x] Licence policy passes; a deliberately added NC entry fails it (demonstrated, reverted). `eval check` (`CorpusSourcesTests`, `CorpusCliTests.Check_PassesTheManifests_AndFailsOnAnNcSource`, `RepositoryCorporaTests`), a CI step; demonstrated in CI (below).
- [x] Split determinism test (same input → same assignment). `CorpusTests.Split_IsDeterministic_TheSameLineInTheSameSplit_WhateverItsFileOrNeighbours`.
- [x] Each authored category has ≥ 200 lines per language where meaningful. 14 sets of 230–300 distinct lines (`RepositoryCorporaTests.EachAuthoredSet_HasAtLeast200DistinctLines`).

## Test plan
Unit tests for split and normalisation; licence check; stats report. Forbidden cases from authored sets become regression entries.

## Definition of Done (CLAUDE.md)
- [x] Acceptance criteria restated, tests listed, task list created
- [x] Tests written first and observed failing for the right reason (72 failures on `NotImplementedException` stubs, the missing committed data and the mixed-text test's switch count; the split determinism test passed at once, as it pins ticket 050's behaviour)
- [x] Smallest change that makes them pass
- [x] `dotnet build -warnaserror` and `dotnet test` fully green (no skipped tests): 2387 tests on Linux (EvalHarness.Tests 130, 58 before)
- [x] EvalHarness gates: run on the new corpora; report below (gate enforced in 054)
- [x] Self-review against this ticket, ARCHITECTURE and CLAUDE.md; no dead code or untracked TODOs
- [x] Docs updated (CORPORA.md, ARCHITECTURE §3 and §11.1, CONTEXT, EvalHarness README, regression README, RISKS R13, tickets 052 and 054, ticket status, ROADMAP board and H3); commit message references `#051`
- [x] Report: stats, test counts, deferred items, open questions

## Implementation notes (2026-12-05)
- **Decided here** (with the user, 2026-12-05): Wikipedia as the wikitext of featured articles pinned by revision, with a stripper of our own (no Parquet dependency; the bytes of a revision never change); clean mode types a token its document's layout cannot type in another installed layout after the user's own switch, so that mixed-language text is measured (a change to 050's harness, ARCHITECTURE §11.1 updated); the ledger is the machine-read corpus manifests `data/eval/corpora/<language>.json` checked by the packs' `LicensePolicy`, with `docs/eval/CORPORA.md` as the human ledger a test keeps complete; authored categories where meaningful (code, logs, web once in en; names, chat, caps in en, ru, uk; shared words in ru and uk).
- **Sources** (ledger in `docs/eval/CORPORA.md`): Wikipedia en 60, ru 70, uk 90 featured articles, every n-th of the category in title order, revisions current on 2026-12-05 (CC BY-SA 4.0); UD r2.19 English-EWT, Russian-GSD, Russian-Taiga (train-a, dev, test) and Ukrainian-ParlaMint (CC BY-SA 4.0); Tatoeba from OPUS's release v2023-04-12 (CC BY 2.0 FR). Left out for NC terms: UD Ukrainian-IU, Russian-SynTagRus, English-GUM. Tatoeba's own exports are rebuilt daily and cannot be pinned, hence OPUS. `LicensePolicy` gains `LicenseRef-CC-BY-2.0-FR` (no SPDX id; attribution only) and becomes public.
- **Code** (`tools/EvalHarness`): `CorpusManifest` (format and licence policy; adapters `lines`, `conllu`, `wikitext`; optional `maxWords`), `Wikitext` (prose paragraphs: references, templates, tables, files, categories and interlanguage links go, links become their text, a paragraph keeping markup or under 6 tokens is dropped), `CorpusAdapters`, `CorpusText` (normalisation), `CorpusBuilder` (normalise, deduplicate across a language's sources, sample by the SHA-256 of `sample\n`+text so the sample leans to neither split), `CorpusStats`, `CorpusCommands` (`check`, `fetch`, `stats`). EvalHarness references LangPackBuilder for `LicensePolicy` and `SourceCache`; the HTTP client sends a generic `User-Agent`, as Wikimedia asks.
- **Harness change:** `Evaluation.TypedIn` picks a token's layout; clean runs script `SwitchLayout` before a token of another layout and back (a buffer reset trigger, as a user's switch is); `CleanMetrics.Switched`, the report's `Switched` column and `switched` field. The fixture corpus's metrics are unchanged.
- **Stats:** en 556,548, ru 548,567, uk 486,683 clean words; gate split 283,652 / 262,727 / 243,404 (table in `docs/eval/CORPORA.md`). `fetch` takes about 50 s and 140 MB of downloads.
- **First run at the committed thresholds** (packs of `docs/packs/README.md`, rebuilt here with the same SHA-256; gate split; Release, 4 vCPUs; 1 min 51 s for 2.36M typed words, 20k–29k words/s; decisions p50 7.1 µs, p99 54.4 µs):
  - Clean FP per 10k words: en 2.08 (59 of 283,652), ru 0.61 (16), uk 0.82 (20); capitalised en 6.3, ru 3.4, uk 3.0. Switched: ru 2,939, uk 2,179 tokens.
  - Recall over correctable tokens: ru→en 97.7 %, uk→en 97.7 %, en→ru 98.2 %, uk→ru 90.7 %, en→uk 89.8 %, ru→uk 85.1 %; wrong-language per 10k: en→uk 12.9, en→ru 2.7, uk→ru 2.5, ru→uk 1.8, others 0.04.
  - Golden suite on the real packs: the same 7 differences as ticket 050. Regression set: 36 cases, 0 failures.
  - Authored sets (both splits): FP only in en `chat`, 18 in 1,562 words (chat abbreviations that type Russian words in Russian); code, logs, web, names, caps and every ru and uk set: none.
- **Regression set:** `data/eval/regression/authored.tsv`, 36 forbidden cases (filtered code, logs and web tokens, ALL CAPS abbreviations, vetoed ALL CAPS words and names, words after the user's own switch, words ru and uk share), each expectation from the rules of §5.4.
- **CI:** [run 47511952247](https://github.com/AlexLikholay/lang-switcher/actions/runs/47511952247) (push) on `314b760`: both jobs green (Linux 3.5 min, Windows 2.1 min); on `ubuntu-latest` 2387 tests in 8 projects, on `windows-latest` 2822 in 11, none failed or skipped; the new step reported 3 corpus manifests, 10 sources.
- **Policy step demonstrated:** `93b6bf9` added UD Ukrainian-IU (`CC-BY-NC-SA-4.0`) to `data/eval/corpora/uk.json`; [run 47512303312](https://github.com/AlexLikholay/lang-switcher/actions/runs/47512303312) failed at "Licence policy of the evaluation corpora" on both OSes (tests not run). `6e18709` reverted it; [run 47512488927](https://github.com/AlexLikholay/lang-switcher/actions/runs/47512488927) green on both.
- **Seen in this session, not changed:** `CharModelBenchmarkTests.AQuery_TakesAtMost20MicrosecondsAtP99` (ticket 042) failed once in two local runs of LanguagePacks.Tests in the cloud container (p99 24.8 µs), and passed alone three times and in CI: a timing test on a shared CPU.

## Open for later tickets
- **052:** calibrate on `eval/corpora` (calibration split) and the authored sets; FP, ru/uk recall and wrong-language rates above miss their targets at the committed thresholds (numbers in 052's "From 051").
- **054:** fetch and cache the corpora in CI (hosts above, cache keyed by the manifests); decide whether the gate covers the authored sets.
