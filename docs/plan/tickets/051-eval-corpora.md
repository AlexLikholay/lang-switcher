# 051 — Evaluation corpora [cloud]

| Field | Value |
|---|---|
| Milestone | M4 — EvalHarness, calibration, CI gates |
| Environment | `cloud` |
| Size | M |
| Status | Todo |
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
- [ ] Stats report: words per language, source and split; each language ≥ 300k clean words in total, with both splits non-empty.
- [ ] Licence policy passes; a deliberately added NC entry fails it (demonstrated, reverted).
- [ ] Split determinism test (same input → same assignment).
- [ ] Each authored category has ≥ 200 lines per language where meaningful.

## Test plan
Unit tests for split and normalisation; licence check; stats report. Forbidden cases from authored sets become regression entries.

## Definition of Done (CLAUDE.md)
- [ ] Acceptance criteria restated, tests listed, task list created
- [ ] Tests written first and observed failing for the right reason
- [ ] Smallest change that makes them pass
- [ ] `dotnet build -warnaserror` and `dotnet test` fully green (no skipped tests)
- [ ] EvalHarness gates: run on the new corpora; report attached (gate enforced in 054)
- [ ] Self-review against this ticket, ARCHITECTURE and CLAUDE.md; no dead code or untracked TODOs
- [ ] Docs updated (CORPORA.md, RISKS R13, ticket status, ROADMAP board); commit message references `#051`
- [ ] Report: stats, test counts, deferred items, open questions
