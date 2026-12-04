# 041 — Lexicon FST [cloud]

| Field | Value |
|---|---|
| Milestone | M3 — Language packs |
| Environment | `cloud` |
| Size | M |
| Status | Todo |
| Blocked by | 040 |
| Blocks | 046 |

## Goal
The lexicon section: a minimal acyclic automaton of all word forms → quantized frequency class, with fast lookups. Resolves the open item "own DAFSA vs library" (ARCHITECTURE §16).

## Scope
**In**
- Decision recorded in this ticket: own DAFSA vs an Apache-compatible library (criteria: licence, size, lookup speed, AOT compatibility); ARCHITECTURE §16 updated accordingly.
- Build from a sorted `(word, freqClass:u8)` list; serialize into section `0x02`.
- `ILexicon.TryGetFrequency(ReadOnlySpan<char>)`; lookup normalisation: exact form, then lower-cased; apostrophe variants `'`, `ʼ`, `’` unified.
- Size and speed benchmarks.
- **From 023:** the policy looks words up as rendered, case included: `Ghbdtn` looks up `Привет` for eligibility, `Hello` on US looks up `Hello` for the veto. `ILexicon`'s contract says exact (ordinal, case-sensitive), this ticket "exact form, then lower-cased": settle which holds, in the interface's doc and the lookup, so that a capitalised word is vetoed and eligible alike. The fixtures and the tracer store lower-case forms, so a capitalised word is neither yet (`EngineOnTheFakePlatformTests.AnException_KeepsGhbdtnAndGhbdtnWithACapitalFromBeingConverted` stores `Привет`).
- **From 024:** the score's frequency term is the class `TryGetFrequency` gives for the exact form: a capitalised or ALL CAPS form scores the class stored for that form, 0 where it is absent, so how this ticket normalises case decides how such words score (`GHBDTN` scores as `ПРИВЕТ`).
- **From 028:** implicit learning adds the core's rendering as the conversion that reached the count typed it (`Ghbdtn` second → `Привет`), and "add last word" the core as shown; with case-sensitive lookups a capitalised entry helps only the capitalised form: decide the case of user-lexicon entries with the lexicon's.
- **From 040:** implement `IPackSectionReaders.ReadLexicon(ReadOnlyMemory<byte>)` (LanguagePacks) over section `0x02` as memory over the mapped file, without copying; the section starts 8-byte aligned. A reader that throws rejects the pack (`SectionUnreadable`).

**Out:** sources and frequency join (045).

## References
ARCHITECTURE §7.1, §16; ADR-0012.

## Projects and interfaces
`LanguagePacks` (lexicon builder and reader), `LanguagePacks.Tests`.

## Acceptance criteria
- [ ] Property test: 100k random words inserted → all found with the right class; 100k random non-inserted strings → none found.
- [ ] Case and apostrophe normalisation table-tested (`Привет`/`привет`, `п'ять`/`пʼять`/`п’ять`).
- [ ] Lookup p99 ≤ 10 µs on a 5M-form lexicon (keeps ~20 lookups per decision well inside 5 ms).
- [ ] Section size for 5M synthetic Cyrillic forms reported; > 20 MB is flagged in RISKS (R12).
- [ ] Deterministic: same input → identical bytes.

## Test plan
Property tests, normalisation tables, benchmarks. No golden pairs.

## Definition of Done (CLAUDE.md)
- [ ] Acceptance criteria restated, tests listed, task list created
- [ ] Tests written first and observed failing for the right reason
- [ ] Smallest change that makes them pass
- [ ] `dotnet build -warnaserror` and `dotnet test` fully green (no skipped tests)
- [ ] EvalHarness gates: n/a
- [ ] Self-review against this ticket, ARCHITECTURE and CLAUDE.md; no dead code or untracked TODOs
- [ ] Docs updated (ARCHITECTURE §16, RISKS R12, ticket status, ROADMAP board); commit message references `#041`
- [ ] Report: decision, benchmarks, test counts, deferred items, open questions
