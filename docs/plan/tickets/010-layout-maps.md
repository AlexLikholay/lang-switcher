# 010 — Runtime layout maps + snapshots [win]

| Field | Value |
|---|---|
| Milestone | M1 — Tracer bullet & technical spikes |
| Environment | `windows-local` |
| Size | M |
| Status | Done |
| Blocked by | 004 (human task H4: layouts installed) |
| Blocks | 014, 015, 020, 073 |

## Goal
`ILayoutService.Installed` returns runtime layout maps built from `ToUnicodeEx`, and `tools/LayoutMapDump` writes layout-map snapshots that let Core and EvalHarness run on Linux against real Windows layouts.

## Scope
**In**
- `Platform.Windows` layout-map builder: `GetKeyboardLayoutList`; for each HKL, the alphanumeric scan codes (incl. OEM_102) × {none, Shift, AltGr, Shift+AltGr} × Caps {off, on} via `ToUnicodeEx` with flag `0x4`; dead keys recorded and dead-key state cleared safely; HKL → LANGID → BCP-47; opaque `LayoutId` (KLID).
- Snapshot format (DTO, reader, writer) in `Platform.Fake` (consumed by 014/020).
- `tools/LayoutMapDump --klid <KLID>… --out data/layouts/`: may load a non-installed layout temporarily (`LoadKeyboardLayout` with `KLF_NOTELLSHELL`) and must unload it.
- Committed snapshots: `00000409` (US), `00000419` (Russian), `00000422` (Ukrainian), `00020422` (Ukrainian Enhanced), `00010419` (Russian Typewriter), plus `data/layouts/README.md` (Windows build, how to regenerate).

**Out:** layout-list change notifications and user-switch detection (073); switching (013).

## References
ARCHITECTURE §5.2; ADR-0003, ADR-0020; CONTEXT: layout map, layout-map snapshot.

## Projects and interfaces
`Platform.Windows` (`ILayoutService.Installed`), `Platform.Fake` (snapshot format), `tools/LayoutMapDump`, `Platform.Windows.Tests`, `Platform.Fake.Tests`.

## Acceptance criteria
- [x] `Installed` returns one entry per installed HKL with BCP-47 `en`, `ru`, `uk` for the three base layouts. `WindowsLayoutServiceTests`: as many entries as `GetKeyboardLayoutList` and unique ids; with the base layouts loaded for the test where missing, `00000409` → `en`, `00000419` → `ru`, `00000422` → `uk`, each with its map.
- [x] Map facts hold (integration tests): US `0x10`→`q`, Shift+`0x1E`→`A`, `0x33`→`,`; Russian `0x10`→`й`, `0x33`→`б`, `0x34`→`ю`; Ukrainian `0x1F`→`і`, `0x1B`→`ї`, `0x28`→`є`; Caps Lock upper-cases letters; Ukrainian Enhanced exposes `ґ` (via its AltGr or key position, as captured). `LayoutMapFactTests` (18 facts; Enhanced has `ґ` on AltGr+`0x16` and on OEM_102 `0x56`), `CapsLockUpperCasesTheLetters` on all six captured layouts.
- [x] Dead keys are flagged, and building maps does not corrupt keyboard state (a subsequent `ToUnicodeEx` translation in the test is clean). US-International: `'` and Shift+`6` flagged (`DeadKeysAreFlagged`); every entry equals its key translated in isolation (`LiveTranslationTests`); after building, `e` translates to `e` and no dead key is pending; a dead key the user left pending yields no map (`PendingDeadKeyTests`, `RequiresDesktop`).
- [x] Snapshot round-trip: live map → JSON → loaded map equals the live map. `ASnapshotOfALiveMapReadsBackEqual` on six live layouts; format, determinism and strict reading in `LayoutMapSnapshotTests` (Linux).
- [x] Running `LayoutMapDump` leaves the user's installed layout list unchanged (before/after comparison). `LayoutMapCaptureTests` (list and keyboard settings in the registry, six KLIDs); the run that wrote the snapshots: list `F0A80422,04192000,04090409,F0010409` and 21 registry values identical before and after.
- [x] Snapshots and README committed. `data/layouts/*.json` (five keyboards) and `data/layouts/README.md`; `CommittedSnapshotTests` checks them on every OS.

## Test plan
Windows-only integration tests (no `RequiresDesktop` needed: no hooks, no injection); Linux unit tests for the snapshot serializer. No golden pairs yet (014 starts them).

## Definition of Done (CLAUDE.md)
- [x] Acceptance criteria restated, tests listed, task list created
- [x] Tests written first and observed failing for the right reason (first missing types; then against `NotImplementedException` skeletons 104 of 106 Windows and 57 of 58 Fake tests failed, the committed-snapshot tests on the missing directory; then with the modifier key state still empty exactly the 14 modifier-dependent facts failed)
- [x] Smallest change that makes them pass
- [x] `dotnet build -warnaserror` and `dotnet test` fully green on Windows (incl. `RequiresDesktop`, if any): 311 tests in 11 projects, none skipped
- [x] EvalHarness gates: n/a
- [x] Self-review against this ticket, ARCHITECTURE and CLAUDE.md; no dead code or untracked TODOs
- [x] Docs updated (ticket status, ROADMAP board); commit message references `#010`
- [x] Report: what was done, test counts, deferred items, open questions

## Implementation notes (2026-11-29)
- **Decisions (user, 2026-11-29)**, asked because the ticket's "`LayoutId` (KLID)" and "one entry per installed HKL" contradict each other when one KLID backs two HKLs, and because of the measured dead-key behaviour:
  - **Layout id:** the KLID when the keyboard is installed under its own language (the KLID's low word); otherwise Windows' input-profile notation `LANGID:KLID`, e.g. `2000:00000419` (Russian under Russian (Ukraine) on the dev machine); `hkl:<HKL>` when a variant's KLID is unknown. Loading `00000419` for a test adds ru-RU (`04190419`) next to the installed ru-UA (`04192000`): two layouts, two ids. Snapshots stay keyed by KLID.
  - **Pending dead keys:** Space must type exactly a space in a layout before and after its map is built. Otherwise `WindowsLayoutService` gives the layout an empty map (it renders nothing, the engine stays silent for it) and `LayoutMapCapture`, hence LayoutMapDump, fails. ARCHITECTURE §5.2, CONTEXT (dead key), RISKS R24; 073 rebuilds such a map later.
  - **Tests load missing layouts temporarily**, as LayoutMapDump does, so they run on CI (en-US only) and on the dev machine, which has Ukrainian (Enhanced) instead of base Ukrainian (H4 differs there).
- **Measured on the dev machine** (Windows 11 26H2, build 10.0.26300.9974) before writing code:
  - `GetKeyboardLayoutList`: `F0A80422` (uk, Enhanced, registry Layout Id `00a8`), `04192000` (Russian under ru-UA, transient LANGID `0x2000`), `04090409` (US), `F0010409` (US-International, in the session but not in the user's language list: loaded by some program earlier). `Installed` reports all four. 64-bit handles are sign-extended (`0xFFFFFFFFF0A80422`); `Hkl` compares the 32 significant bits.
  - `LoadKeyboardLayoutW(klid, KLF_NOTELLSHELL)` from a background process loads the layout without activating it (foreground and own layouts unchanged); `UnloadKeyboardLayout` removes it; `HKCU\Keyboard Layout` and the language profile stay untouched. For an unknown KLID (`0000FFFF`) it returns the default layout `04090409` without an error, so `TemporaryKeyboardLayout` checks that the HKL it got is the requested keyboard under its own language. `KLF_SUBSTITUTE_OK` is not passed, so the user's substitutes (`00000422` → `00020422` here) do not apply.
  - **The dead-key state is session-wide:** a dead key left pending by one process changes another process's translations. Flag `0x4` keeps a translation from changing that state but not from reading it. Layouts without dead-key tables (US, Russian, Ukrainian) are not affected by a dead key pending in US-International; US-International is. So the builder never clears dead-key state ("cleared safely" holds because nothing ever sets it): clearing would consume the dead key the user is typing. Only `Translations` in the tests sets and completes one on purpose (`PendingDeadKeyTests`).
- **Platform.Windows**, all internal except `WindowsLayoutService` (`InternalsVisibleTo` LayoutMapDump and the tests): `Hkl`, `KeyboardLayoutIds` (KLID from the high word: base keyboard, `Fnnn` variant via the registry "Layout Id", `E0nn` IME), `KeyboardLayoutRegistry`, `LanguageTags` (LCIDToLocaleName → primary subtag, `und` if unnamed), `AlphanumericBlock` (48 keys), `ModifierKeyState` (Shift sets `VK_SHIFT`/`VK_LSHIFT`, AltGr `VK_CONTROL`/`VK_LCONTROL`/`VK_MENU`/`VK_RMENU`, Caps Lock the toggle bit of `VK_CAPITAL`), `ToUnicodeExTranslator` behind `IKeyTranslator`, `LayoutMapBuilder` (policy, tested on a scripted translator), `TemporaryKeyboardLayout`, `LayoutMapCapture`. P/Invoke through `[LibraryImport]` with span marshalling, DLL search limited to System32. `Installed` is a read-only collection.
- **`WindowsLayoutService`** implements `Installed` only. `Current` and `SwitchToAsync` throw `NotSupportedException` naming ticket 013, and `Changed` names ticket 073. 013's scope now lists `Current`, which no ticket owned.
- **Snapshot format** (`LayoutMapSnapshot`, Platform.Fake): format 1, described in `data/layouts/README.md`. System.Text.Json with a source-generated context (the product assemblies are trimmable). Cyrillic stays unescaped, indentation is two spaces, line ends are LF with a final one, and there is no BOM. Entries are written in map order, so output is deterministic. The reader is strict (unknown version or property, non-canonical scan code or modifiers, duplicates, wrong KLID → `InvalidDataException`). `Load(directory, klid)`/`Save(directory)` name files by KLID. `Platform.Fake.Tests` copies `data/layouts/*.json` next to the tests; 014/020 can do the same.
- **LayoutMapDump:** `--klid <KLID>… --out <directory>` (KLIDs upper-cased and deduplicated), Windows build from the registry (`10.0.26300.9974`), exit codes 0/1/2. The five snapshots have 192–196 entries each and no dead keys.
- **Tests:** `Platform.Windows.Tests` gains 105 tests (106 in the project) and now references Platform.Fake for the round trip; `Platform.Fake.Tests` gains 57 (58). Tests that load layouts, read the layout list or depend on the keyboard state share the collection "Keyboard layouts" with parallelization off. `RequiresDesktop` is the trait `Category=RequiresDesktop`; its only test leaves a dead key pending for a few milliseconds and needs no hook, so CI runs it until 011 decides the filter (comment in `ci.yml`). Solution: 311 tests on Windows, 203 on Linux.
- **Measurements** (RISKS log): building `Installed` for four layouts takes 46 ms the first time (JIT, registry), then a median of 6.7 ms.
- **Open for later tickets:** the language is the primary subtag only, so script subtags (`sr-Latn`) are dropped, which matters only for future packs. The CI run of this branch is pending the push.
