# 088 — Real-typo corpora in EvalHarness [cloud]

| Field | Value |
|---|---|
| Milestone | M9 — Typo correction |
| Environment | `cloud` |
| Size | M |
| Status | Todo |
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
- [ ] Each source is pinned, passes the licence policy and is listed in the ledger; `eval fetch` reproduces the documents.
- [ ] `eval run` reports the real-typo mode per language; with today's engine every typo metric is 0 corrections.
- [ ] The edit-kind mix of real and synthetic typos is reported side by side.

## Test plan
`EvalHarness.Tests` (adapters on fixture files, the mode, report schema); an `eval run` on the real packs (numbers in the
ticket's notes).

## Definition of Done (CLAUDE.md)
- [ ] Acceptance criteria restated, tests listed, task list created
- [ ] Tests written first and observed failing for the right reason
- [ ] Smallest change that makes them pass
- [ ] `dotnet build -warnaserror` and `dotnet test` fully green (no skipped tests)
- [ ] EvalHarness gates: layout metrics unchanged on the gate split
- [ ] Self-review against this ticket, ARCHITECTURE and CLAUDE.md; no dead code or untracked TODOs
- [ ] Docs updated (ARCHITECTURE §11.1, CONTEXT, `tools/EvalHarness/README.md`, `docs/eval/CORPORA.md`, RISKS R28, ticket status, ROADMAP board); commit message references `#088`
- [ ] Report: sources and sizes, edit-kind mix, test counts, deferred items, open questions
