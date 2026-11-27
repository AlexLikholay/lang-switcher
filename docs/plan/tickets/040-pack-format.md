# 040 — Pack format and reader [cloud]

| Field | Value |
|---|---|
| Milestone | M3 — Language packs |
| Environment | `cloud` |
| Size | M |
| Status | Todo |
| Blocked by | 004 |
| Blocks | 041, 042, 043 |

## Goal
The `.lspack` container of ARCHITECTURE §7.1: writer for the builder, memory-mapped reader for the app, and the providers that expose packs to Core.

## Scope
**In**
- Header: magic `LSPK`, `formatVersion` (u16, major/minor), `packVersion` (semver), language (BCP-47), SHA-256 of the body; section table (type id, offset, length).
- Sections: `0x01` manifest (JSON: language, script, alphabet, inWordChars, minVetoFreq, sources[], licenses[]); `0x02`/`0x03` as opaque payloads here (formats in 041/042); `0x10` reserved; unknown types ignored.
- `PackWriter` (deterministic output) and `PackReader` (memory-mapped, span-based, zero-copy).
- Unknown `formatVersion` major → rejected; minor ahead → accepted.
- Providers implementing `ILexiconProvider`, `ILanguageInfo`, `ICharModel` that delegate to section readers; a load failure for a language is reported for `Degraded` (031).

**Out:** FST (041) and char-model (042) internals; building from sources (043+).

## References
ARCHITECTURE §7.1, §12; ADR-0012, ADR-0019.

## Projects and interfaces
`LanguagePacks`, `LanguagePacks.Tests`.

## Acceptance criteria
- [ ] Write → read round-trip preserves header, manifest and section bytes; two writes of the same input are byte-identical.
- [ ] Corrupted body (checksum mismatch) → rejected with a reason.
- [ ] Unknown section type → ignored; section `0x10` present → ignored safely.
- [ ] `formatVersion` major + 1 → rejected; minor + 1 → accepted.
- [ ] Manifest missing a required field → rejected.
- [ ] Opening a 10 MB pack and resolving its sections takes < 50 ms (measured, reported).

## Test plan
Unit tests with synthetic packs; corruption and version tests; load-time measurement. No golden pairs.

## Definition of Done (CLAUDE.md)
- [ ] Acceptance criteria restated, tests listed, task list created
- [ ] Tests written first and observed failing for the right reason
- [ ] Smallest change that makes them pass
- [ ] `dotnet build -warnaserror` and `dotnet test` fully green (no skipped tests)
- [ ] EvalHarness gates: n/a
- [ ] Self-review against this ticket, ARCHITECTURE and CLAUDE.md; no dead code or untracked TODOs
- [ ] Docs updated (ARCHITECTURE §7.1 if the layout is refined, ticket status, ROADMAP board); commit message references `#040`
- [ ] Report: what was done, test counts, deferred items, open questions
