# 044 — Hunspell affix expansion [cloud]

| Field | Value |
|---|---|
| Milestone | M3 — Language packs |
| Environment | `cloud` |
| Size | M |
| Status | Todo |
| Blocked by | 043 |
| Blocks | 045 |

## Goal
Expand Hunspell `.aff`/`.dic` dictionaries (uk_UA, Lebedev ru) into full word-form lists at build time (no runtime morphology, ADR-0012).

## Scope
**In**
- PFX/SFX with conditions and strip strings; cross-product; flag types (char, long, num, UTF-8); continuation classes (two-level suffixes) as used by uk_UA and the Lebedev dictionary; `NEEDAFFIX`, `FORBIDDENWORD`, `ONLYINCOMPOUND` respected (such forms excluded).
- Streaming output (no full in-memory explosion).
- Reference comparison against Hunspell's `unmunch` (installed in CI from the Linux package) on a sample.

- **From 043:** the expander is an `IWordFormAdapter` (`ReadForms(path)`: forms in any order, repeats allowed), registered by name in `SourceAdapters`; the pipeline canonicalises apostrophes and merges forms itself.

**Out:** source-specific merging and frequencies (045).

## References
ARCHITECTURE §7.2, §7.3; ADR-0012.

## Projects and interfaces
`tools/LangPackBuilder` (expander adapter), `tests/LangPackBuilder.Tests`.

## Acceptance criteria
- [ ] Fixture `.aff`/`.dic` tests for every supported feature, with hand-written expected forms.
- [ ] On the real uk_UA and Lebedev dictionaries (CI, downloaded): form counts reported; a 1,000-entry sample matches `unmunch` output exactly, or each difference is explained in the ticket.
- [ ] Unsupported directives found in the real files are listed with their impact.

## Test plan
Fixture unit tests; CI reference comparison. Spot-check forms: `привіт`, `дякую`, `п'ять`, `люблю`, `хорошо`.

## Definition of Done (CLAUDE.md)
- [ ] Acceptance criteria restated, tests listed, task list created
- [ ] Tests written first and observed failing for the right reason
- [ ] Smallest change that makes them pass
- [ ] `dotnet build -warnaserror` and `dotnet test` fully green (no skipped tests)
- [ ] EvalHarness gates: n/a
- [ ] Self-review against this ticket, ARCHITECTURE and CLAUDE.md; no dead code or untracked TODOs
- [ ] Docs updated (RISKS R11, ticket status, ROADMAP board); commit message references `#044`
- [ ] Report: counts, differences, test counts, deferred items, open questions
