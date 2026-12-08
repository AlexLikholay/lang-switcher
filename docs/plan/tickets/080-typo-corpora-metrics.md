# 080 — Typo corpora and metrics in EvalHarness [cloud]

| Field | Value |
|---|---|
| Milestone | M9 — Typo correction |
| Environment | `cloud` |
| Size | M |
| Status | Todo |
| Blocked by | 052 |
| Blocks | 084 |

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
- [ ] The generator is deterministic (same document, same typos) and never edits the first letter, never makes a word
      of an enabled language, and never only exchanges a spelling variant (unit tests per edit kind).
- [ ] `eval run` reports typo and combined modes; with today's engine every typo metric is 0 corrections, and the
      layout metrics are unchanged.
- [ ] The OOV authored set exists for en, ru and uk and runs as a corpus and as forbidden cases.
- [ ] The real-typo data search is recorded in `docs/eval/CORPORA.md` and RISKS R28.

## Test plan
`EvalHarness.Tests` (generator, classification, report schema); an `eval run` on the real packs (numbers in the ticket's notes).

## Definition of Done (CLAUDE.md)
- [ ] Acceptance criteria restated, tests listed, task list created
- [ ] Tests written first and observed failing for the right reason
- [ ] Smallest change that makes them pass
- [ ] `dotnet build -warnaserror` and `dotnet test` fully green (no skipped tests)
- [ ] EvalHarness gates: layout metrics unchanged on the gate split
- [ ] Self-review against this ticket, ARCHITECTURE and CLAUDE.md; no dead code or untracked TODOs
- [ ] Docs updated (ARCHITECTURE §11.1, CONTEXT, `tools/EvalHarness/README.md`, `docs/eval/CORPORA.md`, RISKS R28, ticket status, ROADMAP board); commit message references `#080`
- [ ] Report: corpora sizes, edit-kind mix, test counts, deferred items, open questions
