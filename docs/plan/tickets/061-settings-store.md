# 061 — Settings store [cloud]

| Field | Value |
|---|---|
| Milestone | M5 — UserData |
| Environment | `cloud` |
| Size | S |
| Status | Done |
| Blocked by | 031 |
| Blocks | 090, 093 |

## Goal
A human-readable, robust `settings.json` (ARCHITECTURE §8).

## Scope
**In**
- Model: enabled languages, hotkeys, app-profile overrides, feedback (flash, sound), retroactive pair rule, UI language, autostart, update check (default off).
- Defaults; per-field validation (invalid value → default for that field + diagnostic).
- Atomic write (temp file + rename); unknown fields preserved for forward compatibility.
- Corrupt file → backed up, defaults used, diagnostic raised.
- Change notification for the engine and the UI.
- **From 023:** the engine takes the enabled languages as a set (the constructors' seventh argument; BCP-47 primary subtags, as `LayoutInfo.Language`) and keeps a copy: a change in the settings needs a new engine or an engine input that replaces the set. A layout of a disabled language is no candidate; a token typed in one is still converted to an enabled language.
- **From 031:** the app-profile overrides are a profiles document (format: `data/profiles/README.md`), which `AppProfiles.WithUserOverrides(json, sink)` merges on the built-in profiles field by field; invalid overrides are dropped whole with `ProfileDiagnostic.InvalidUserProfiles` counted, so the store may hold them as that JSON text. The engine takes them in `EngineSettings.Profiles` when it is created.

- **From ADR-0035 (2026-12-08):** the model also holds the typo-correction mode (`off`, `hotkey`, `hint` default,
  `auto`), *hide hint text* (default off) and the *accept typo fix* hotkey (unassigned). The per-app limit `typo:
  hint|off` is part of the profile overrides. Core's `EngineSettings.TypoMode` comes with 082/085; if this ticket runs
  first, add the fields with their defaults and let 093 hand them to the engine.

**Out:** UI (093–095).

## References
ARCHITECTURE §8, §10; ADR-0013.

## Projects and interfaces
`UserData` (settings store), `UserData.Tests`.

## Acceptance criteria
- [x] Round-trip preserves all fields, including unknown ones. `SettingsStoreTests.SavedSettings_AreReadBack_AfterARestart`, `AFileWithEveryField_IsReadAsWritten`, `UnknownFields_AtTheTopAndInsideTheGroups_ArePreserved_WhenTheSettingsAreSaved`.
- [x] An invalid field falls back to its default; the other fields are kept. `AnInvalidField_FallsBackToItsDefault_TheOtherFieldsAreKept_AndItIsCounted` (28 cases over the 16 fields), `AGroupThatIsNoObject_GivesEachOfItsFieldsTheDefault`, `AnInvalidValue_StaysInTheFile_WhenOtherFieldsAreSaved`, `AnInvalidValue_IsReplaced_WhenTheUserSetsThatField`; `HotkeyChordTests` (41).
- [x] A write interrupted after the temp file is written leaves the previous file intact (simulated). `AWriteInterruptedAfterTheTemporaryFile_LeavesThePreviousFileIntact`, `ATemporaryFileLeftByAnInterruptedWrite_IsNotRead_AndIsRemoved`, `AFailedWrite_StillAppliesAndNotifiesTheChange`.
- [x] A corrupt file is backed up and defaults are loaded. `ACorruptFile_IsBackedUp_AndTheDefaultsAreLoaded` (9 files), `AnInvalidUtf8File_IsCorrupt`, `ASecondCorruptFile_IsBackedUpBesideTheFirst`, `AFileOfANewerFormat_IsSetAside_AndTheDefaultsAreLoaded`, `AFileThatCannotBeRead_LeavesTheDefaultsInMemoryOnly_AndIsNotTouched`.
- [x] Update check and retroactive pair rule default to off. `TheDefaults_AreTheDocumentedOnes`, `WithNoFile_TheDefaultsAreLoaded_NothingIsCounted_AndNoFileIsWritten`.

## Test plan
Unit tests on temporary directories. No golden pairs.

## Definition of Done (CLAUDE.md)
- [x] Acceptance criteria restated, tests listed, task list created
- [x] Tests written first and observed failing for the right reason (against stubs that compiled: a store that reads and writes nothing, a chord check that accepts everything: 87 of 135 failed)
- [x] Smallest change that makes them pass
- [x] `dotnet build -warnaserror` and `dotnet test` fully green (no skipped tests): 2751 tests on Linux in 8 projects
- [x] EvalHarness gates: n/a
- [x] Self-review against this ticket, ARCHITECTURE and CLAUDE.md; no dead code or untracked TODOs
- [x] Docs updated (ARCHITECTURE §8; CONTEXT: user settings; tickets 085, 090, 093, 094, 095; ticket status, ROADMAP board); commit message references `#061`
- [x] Report: what was done, test counts, deferred items, open questions

## Implementation notes (2026-12-09)
- **Decisions (user, 2026-12-09)**, asked before the tests were written, where the ticket read two ways:
  - *Hotkeys* are text with a checked syntax (`HotkeyChord`): the manual-conversion trigger (`double:RightCtrl`,
    `double:RightShift`, `Pause`), the double-tap interval, and four chords (`Ctrl+Shift+K`), null when unassigned.
    The store checks the syntax only; conflicts and the chord model of the platform are 074's and 094's.
  - *Enabled languages* default to en, ru and uk; an empty list is valid (093 warns and keeps the engine paused).
  - *An invalid value stays in the file* until the user sets that field, as unknown members do, so a typo in a hand edit
    is never lost silently.
  - *A file of a newer format* is set aside (`settings.json.newer-*`) and the defaults are loaded, as 060 does with a
    newer database.
- **Decided while implementing, from the docs:** feedback flash on and sound off (ARCHITECTURE §10: "optional sound");
  UI language `system` by default; autostart off (an opt-in of onboarding, 097); the double-tap interval 150–600 ms in
  whole milliseconds; a chord key other than F1–F24 and Pause needs Ctrl, Alt or Win (a chord is swallowed, 074: Shift+K
  would eat a capital K); overrides are checked with `AppProfiles.WithUserOverrides`, so the store never hands 090 a
  document the engine would drop; a `format` member is optional; `Save` is synchronous on the caller's thread (the file
  is small and written rarely); `Changed` is raised after the write, also when it failed (fail-open: the settings apply);
  external edits of the file while the app runs are not watched.
- **Design** (UserData): `UserSettings` (immutable record; `HotkeySettings`, `FeedbackSettings`, `ManualConversionTrigger`,
  `UiLanguage`, `TypoCorrectionMode`; equality compares the languages in order), `SettingsStore` (`Open`, `Current`,
  `Save`, `Changed`; `SettingsChangedEventArgs`), `SettingsFieldCodec` (internal: one entry per field with its place,
  reader and writer; `Save` validates by writing and reading each field back), `HotkeyChord`, `SettingsDiagnostic`,
  `SettingsField`. JSON through `System.Text.Json.Nodes` (no reflection: trim/AOT safe); duplicate members are refused
  (`JsonDocumentOptions.AllowDuplicateProperties = false`).
- **Tests:** UserData.Tests 136 (+108): `SettingsStoreTests` 67, `HotkeyChordTests` 41.
- **Checked:** 4 mutations, each failing the tests meant for it, then reverted: no raw value kept (1 failure), unknown
  members dropped (1), the file written in place (2), nothing set aside (11).
- **CI:** [run 48406492837](https://github.com/AlexLikholay/lang-switcher/actions/runs/48406492837) (push) on `976fc65`:
  every job green (Linux 174 s, Windows 208 s; packs, perf gate, five quality gates); on `ubuntu-latest` 2751 tests in
  8 projects, on `windows-latest` 3189 in 11 (UserData.Tests 136 on both), none failed or skipped.
- **Open for later tickets** (also noted in those tickets): 085 (`TypoCorrectionMode` lives in UserData; the profile
  field `typo` must join the profiles format before the store accepts overrides that use it), 090 (open the store, hand
  the engine its part), 093 (save through the store; `Changed` for live application), 094 (the chord syntax; the
  interval to `ManualConversionHotkey`), 095 (overrides as text through the store).
