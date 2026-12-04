# 041 — Lexicon FST [cloud]

| Field | Value |
|---|---|
| Milestone | M3 — Language packs |
| Environment | `cloud` |
| Size | M |
| Status | Done |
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
- [x] Property test: 100k random words inserted → all found with the right class; 100k random non-inserted strings → none found. `LexiconTests.EveryInsertedWord_IsFoundWithItsClass_AndNoOtherWordIsFound` (lower-case Cyrillic and Latin words of 1–14 characters, some with an inner apostrophe or hyphen, random classes 0–255).
- [x] Case and apostrophe normalisation table-tested (`Привет`/`привет`, `п'ять`/`пʼять`/`п’ять`). `LexiconTests.ALookup_TriesTheExactForm_ThenTheLowerCasedForm_WithApostrophesUnified` (23 rows: `Привет`, `ПРИВЕТ`, `пРИВЕТ` find `привет`; `москва` and `МОСКВА` do not find `Москва`; `Нина` finds its own class, `НИНА` `нина`'s; `п'ять`, `пʼять`, `п’ять`, `П’ЯТЬ` find `п'ять`, `` п`ять `` does not); `LexiconFormsTests` (Core, 29); through the engine, `EngineOnTheFakePlatformTests.GhbdtnWithACapital_…`, `HelloWithACapitalOnUs_IsVetoed_…`, `AWordOfTheUsersLexicon_IsEligibleInAnyCase`, `…_VetoesInAnyCase`.
- [x] Lookup p99 ≤ 10 µs on a 5M-form lexicon (keeps ~20 lookups per decision well inside 5 ms). `LexiconBenchmarkTests`: 200k lookups (exact, capitalised, ALL CAPS, absent): p50 1.1 µs, p99 2.3 µs on the 4-core cloud container.
- [x] Section size for 5M synthetic Cyrillic forms reported; > 20 MB is flagged in RISKS (R12). 5,043,484 forms (465k random stems × one of five paradigms): 8.44 MB, 1.75 bytes per form; under 20 MB, recorded in R12 with the caveat that real forms share less (046 measures them).
- [x] Deterministic: same input → identical bytes. `LexiconTests.TheSameInput_GivesIdenticalBytes`.

## Test plan
Property tests, normalisation tables, benchmarks. No golden pairs.

## Definition of Done (CLAUDE.md)
- [x] Acceptance criteria restated, tests listed, task list created
- [x] Tests written first and observed failing for the right reason (the API in place with every member throwing `NotImplementedException`: every new LanguagePacks and `LexiconFormsTests` test failed on it; the four engine tests failed on the case-sensitive fixtures, e.g. `Ghbdtn GHBDTN ` stayed as typed, `Hello ` became `Руддщ `; the tracer's lookup test failed for `Привет`, `ПРИВЕТ`, `HELLO`, `Hello`)
- [x] Smallest change that makes them pass
- [x] `dotnet build -warnaserror` and `dotnet test` fully green (no skipped tests)
- [x] EvalHarness gates: n/a (EvalHarness is ticket 050; the case rule changes engine behaviour, which 050 measures on the real packs)
- [x] Self-review against this ticket, ARCHITECTURE and CLAUDE.md; no dead code or untracked TODOs
- [x] Docs updated (ARCHITECTURE §5.4 step 5, §7.1, §15, §16; CONTEXT: lexicon, lookup form, user lexicon; RISKS R12; tickets 042, 043, 045, 046, 050, 060; ticket status, ROADMAP board); commit message references `#041`
- [x] Report: decision, benchmarks, test counts, deferred items, open questions

## Implementation notes (2026-12-04)
- **Decision: own DAFSA**, not a library (ARCHITECTURE §16). DawgSharp is GPL-3.0 (or a paid licence): not Apache-compatible. Lucene.NET's FST is Apache-2.0, but in a 4.8 pre-release, marked experimental, a large dependency with its own serialisation (no lookups over our mapped section) and no known trimming/AOT support. The own automaton: about 380 lines with the reader, zero-copy, allocation-free, AOT-safe (no reflection).
- **Format** (ARCHITECTURE §7.1): each form is followed by an end arc (U+0000) whose target is its class, so the minimal automaton maps forms to classes; u32 counts, u32 first arc per state, u32 targets, u16 labels, root last, states numbered children first. `LexiconSection.Read` checks the structure once (12 ms for 5M forms), so a lookup stays inside the section and ends; a malformed section throws `InvalidDataException`, which rejects the pack (`SectionUnreadable`, `PackLexiconSectionTests`). Big-endian hosts are refused.
- **Builder:** `LexiconBuilder.Build(entries)`, incremental minimisation of sorted input (Daciuk et al.); input in ascending ordinal order, each form once, not empty, no U+0000, apostrophes as stored, else `ArgumentException`.
- **Case (from 023, 024, 028), decided here:** `ILexicon` looks up the exact form, then the lower-cased form (invariant culture), in both with `'`, `ʼ`, `’` unified as U+0027 (`LexiconForms` in Core, CONTEXT: lookup form). So a capitalised or ALL CAPS word is vetoed, eligible and scored as its lower-case form (`GHBDTN` scores as `привет`'s class), while a proper name stored capitalised is not found in lower case. The user lexicon matches in any case (`IUserStore.ContainsWord`: both sides lower-cased): its entries come from renderings, whose case is that of the moment (`Привет` learned at the start of a sentence), so a stored case means nothing there; learning still adds the rendering as converted (ticket 028's tests unchanged). The test fixtures (`TestLexicons`, `TestUserData`) and the tracer's lexicon follow the contracts; no existing Core test changed outcome. The tracer's `LooksUpWordFormsExactly` test asserted the old exact contract: replaced by `LooksUpTheExactForm_ThenTheLowerCasedForm` (Привет, ПРИВЕТ, HELLO, Hello found) and `FindsNoOtherForm` (its other rows, plus `hellos`).
- **No production `IPackSectionReaders` yet:** it needs 042's character-model reader; `LexiconSection.Read` is the lexicon half (042 composes them).
- **CI, first run** ([47381695963](https://github.com/AlexLikholay/lang-switcher/actions/runs/47381695963), `4a7c20a`): Linux green; on Windows `TracerHostTests.Latency_OfCorrectionsAndNoActions_IsMeasured` failed, the 15th `ghbdtn` left as typed. It ran while LanguagePacks.Tests' benchmark built 5M forms (16:59:52–17:00:10, the failure at 17:00:10) on the runner's 2 vCPUs, where a held boundary already took up to 137 ms (RISKS R22) against the gate's 150 ms watchdog: the watchdog opened the gate and the token went through unconverted, as fail-open requires. Fix: LanguagePacks.Tests holds the desktop session lock (`tests/Shared/Desktop`), so it never runs beside the projects that type into the session; no test, threshold or gate changed.
- **CI:** [run 47382658367](https://github.com/AlexLikholay/lang-switcher/actions/runs/47382658367) (push) on `486b7ff`: both jobs green (Linux 2 min, Windows 3 min); on `ubuntu-latest` 1996 tests in 8 projects, on `windows-latest` 2431 in 11, none failed or skipped.
- **Test counts:** LanguagePacks.Tests 115 (51 new), Core.Tests 1147 (33 new), App.Tests' `TracerLexiconTests` 19 (run on Linux with the in-process runner); whole run on Linux 1996 (1912 before).

## Open for later tickets
- **042:** add the production `IPackSectionReaders` (`LexiconSection.Read` + the character-model reader); decide whether the character model sees words in a lookup form.
- **043:** canonicalise (`LexiconForms.Canonicalize`), merge forms that become equal, sort ordinally, then `LexiconBuilder.Build`.
- **045:** store common words in lower case and proper names capitalised; apostrophes as U+0027; decide on ALL CAPS forms of proper names.
- **046:** report the real lexicon sections' sizes; flag R12 over 20 MB.
- **050:** the case rule widens the veto and eligibility to capitalised words: measure on the real packs.
- **060:** `ContainsWord` in any case, entries kept as added (`TestUserData` shows how).
