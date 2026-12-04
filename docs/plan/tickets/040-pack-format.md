# 040 — Pack format and reader [cloud]

| Field | Value |
|---|---|
| Milestone | M3 — Language packs |
| Environment | `cloud` |
| Size | M |
| Status | Done |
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
- [x] Write → read round-trip preserves header, manifest and section bytes; two writes of the same input are byte-identical. `PackRoundTripTests`: `WriteThenRead_PreservesTheHeader`, `…TheManifest`, `…TheSectionBytes` (an unknown type and an empty section included), `TwoWritesOfTheSameInput_AreByteIdentical` (sections given in another order).
- [x] Corrupted body (checksum mismatch) → rejected with a reason. `PackRejectionTests.ACorruptedBody_IsRejectedForItsChecksum`, `ACorruptedSectionTable_…`, `APackCutInsideItsSections_…`, `TheRejection_NamesItsReason` (`PackFormatException.Reason` = `ChecksumMismatch`).
- [x] Unknown section type → ignored; section `0x10` present → ignored safely. `PackLexiconProviderTests.UnknownSectionsAndTheReservedWordModel_AreIgnored` (their payloads would make a section reader throw; the pack loads whole).
- [x] `formatVersion` major + 1 → rejected; minor + 1 → accepted. `PackRejectionTests.ANextMajorFormatVersion_IsRejected`, `AnOlderMajorFormatVersion_IsRejected`, `ANextMinorFormatVersion_IsAccepted`.
- [x] Manifest missing a required field → rejected. `PackRejectionTests.AManifestMissingARequiredField_IsRejected` (each of the 7 fields), `ASourceMissingARequiredField_IsRejected` (4), `AManifestWithAnInvalidField_IsRejected` (9), `AManifestThatIsNoJson_IsRejected`; unknown fields accepted (`AManifestWithUnknownFields_IsAccepted`).
- [x] Opening a 10 MB pack and resolving its sections takes < 50 ms (measured, reported). `PackLoadTimeTests`: median of 10 runs after a warm-up, file in the OS cache, checksum included: 5.9–6.1 ms in three runs on the 4-core cloud container (min 5.85, max 7.18).

## Test plan
Unit tests with synthetic packs; corruption and version tests; load-time measurement. No golden pairs.

## Definition of Done (CLAUDE.md)
- [x] Acceptance criteria restated, tests listed, task list created
- [x] Tests written first and observed failing for the right reason (the API in place with every member throwing `NotImplementedException`: all 63 new tests failed on it)
- [x] Smallest change that makes them pass
- [x] `dotnet build -warnaserror` and `dotnet test` fully green (no skipped tests)
- [x] EvalHarness gates: n/a
- [x] Self-review against this ticket, ARCHITECTURE and CLAUDE.md; no dead code or untracked TODOs
- [x] Docs updated (ARCHITECTURE §7.1 if the layout is refined, ticket status, ROADMAP board); commit message references `#040`
- [x] Report: what was done, test counts, deferred items, open questions

## Implementation notes (2026-12-04)
- **Byte layout** (ARCHITECTURE §7.1 refined), little-endian: magic `LSPK` · `formatVersion` u16 (major in the high byte, minor in the low; 1.0) · `packVersion` and language as u8-length-prefixed ASCII (SemVer 2.0; BCP-47 tag of letters and digits) · SHA-256 of the body. The **body** is everything after the checksum: u16 section count, entries (u16 type, u32 offset from the start of the file, u32 length) in ascending type order, then the sections in the same order, each aligned to 8 bytes (zero padding), so 041/042 can read u32/u64 arrays in place. The checksum covers the section table; the header fields before it are checked by themselves (magic, version, formats, and the manifest's language against the header's).
- **Checks when opening, in order:** size (at least a header, at most 2 GB: spans are int-indexed), magic, major version (before the checksum, so a pack of another major is `UnsupportedFormatVersion` whatever its body), header strings, checksum, section table (inside the file after the table, aligned, no overlap, no type twice), manifest present and valid. Each failure is a `PackFormatException` with a `PackRejection`; I/O failures are `Unreadable`.
- **Manifest JSON:** camelCase fields `language`, `script` (non-empty), `alphabet` (non-empty), `inWordChars` (may be empty), `minVetoFreq` (integer 0–255), `sources[]` (objects with non-empty `name`, `version`, `license`, `attribution`) and `licenses[]` (non-empty strings); all required, unknown fields ignored. `alphabet` and `inWordChars` are strings read as sets of `char`, so characters outside the BMP are rejected (`ILanguageInfo` holds `char`s). The writer writes the fields in this order, indented, letters unescaped, and refuses a manifest the reader would reject. Licence *policy* (NC/ND, SPDX ids) is 043's.
- **Zero-copy:** `PackReader` maps the file read-only and exposes it through a `MemoryManager<byte>` over the mapped pointer (`AllowUnsafeBlocks` in LanguagePacks); `TryGetSection` slices it. The memory is valid until the reader is disposed.
- **Providers:** `PackLexiconProvider.Load(pathsByLanguage, IPackSectionReaders, IDiagnosticsSink)` implements `ILexiconProvider`; `ILanguageInfo` comes from the manifest (`PackLanguageInfo`, frozen sets); `ILexicon` and `ICharModel` come from `IPackSectionReaders`, the seam 041 and 042 implement over sections `0x02` and `0x03` (tests use a fake). **All or nothing per language** (decision taken here, toward safety): Core uses `LanguageInfoFor` without the lexicon in places (candidate letters, scripts), so a half-loaded pack would let a language take part without its lexicon; a pack that is rejected, is of another language than it was loaded for (`LanguageMismatch`), lacks `0x02` or `0x03` (`MissingSection`) or whose section reader throws (`SectionUnreadable`, fail-open per ADR-0016) gives none of its parts, so 031 makes the engine `Degraded` for it. The rejection is in `LoadFailures` and counted (`IDiagnosticsSink.Count(PackRejection)`), content-free.
- **Test counts:** LanguagePacks.Tests 64 (63 new + the smoke test); whole run 1912 (1849 before).
- **CI:** [run 47377438247](https://github.com/AlexLikholay/lang-switcher/actions/runs/47377438247) (push) on `78aa599`: both jobs green (Linux 75 s, Windows 183 s); on `ubuntu-latest` 1912 tests in 8 projects, on `windows-latest` 2344 in 11, none failed or skipped.

## Open for later tickets
- **041, 042:** implement `IPackSectionReaders.ReadLexicon` / `ReadCharModel` over the section memory without copying it; sections start 8-byte aligned in the file. Keep the reader's objects valid only while the provider lives (it unmaps on `Dispose`).
- **043:** `PackWriter.Write(stream, packVersion, manifest, sections)` writes the pack; it checks the manifest's shape, not the licence policy. `PackSource` has name, version, license, attribution; add a URL there (a minor format change, ignored by older readers) if the ledger needs it.
- **090:** the composition root maps each enabled language to `<bcp47>.lspack` next to the app, loads them with `PackLexiconProvider.Load`, keeps the provider for the process's lifetime and can show `LoadFailures` (tray/About, 096).
