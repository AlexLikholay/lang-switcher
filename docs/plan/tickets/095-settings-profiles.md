# 095 — Settings: app profiles and exclusions [win]

| Field | Value |
|---|---|
| Milestone | M7 — App, UI, onboarding |
| Environment | `windows-local` |
| Size | S |
| Status | Done |
| Blocked by | 031, 085, 093 |
| Blocks | 104 |

## Goal
Users can see the built-in app profiles and override them per application (ADR-0008, ADR-0024).

## Scope
**In**
- List of built-in profiles (read-only, overridable) and user overrides.
- Per app: `mode` (normal/strict/disabled), `verification` (required/preferred), `passwordUnknown` (block/allow, with a warning when set to allow).
- Pick a process from running applications or type its name.
- Overrides saved via the settings store and applied live.
- **From 031:** the overrides are a profiles document (`data/profiles/README.md`): per process, only the fields the user changed, merged on the built-in profile; `mode: disabled` makes the engine `Excluded` there, and `mode: normal` enables a built-in exclusion again. The engine reads its profiles when it is created (`EngineSettings.Profiles`): applying them live needs an engine input that replaces them, or a new engine. The quirk `word.autocorrect` is the only one known.

- **From ADR-0035 (2026-12-08):** per app, typo correction *as set*, *hints only* or *off* (`typo` absent, `hint`,
  `off`; 085). A `strict` profile allows hints only, whatever the choice.
- **From 061:** the overrides are `UserSettings.ProfileOverrides`, the document as compact JSON text (null for none); `Save` refuses a document `AppProfiles.WithUserOverrides` would drop. An invalid document in the file is kept there while the defaults (none) apply.

- **From 085 (2026-12-15):** `typo` is in the profiles format (`hint` or `off`, `data/profiles/README.md`; format stays 1), parsed and merged field by field by `AppProfiles` (`AppProfile.Typo`, `TypoLimit`); overrides that use it are valid now. Its effect is a cap on the user's mode (`AppProfile.TypoModeFor`).

- **From 093 (2026-12-21):** profiles change live already: a saved `ProfileOverrides` reaches the engine through
  `Engine.ApplySettings`, which resolves the profile of the focus followed anew, so its state (`Excluded`) and arming change
  at once. A page is a `SettingsPage` added to `SettingsViewModel.Pages` with its `DataTemplate` in `SettingsWindow.axaml`.
  The settings window has no text input yet: typing a process name there is the first, and the engine corrects it as in
  any other application unless a profile excludes the app's own process.

**Out:** editing the built-in file itself.

## References
ARCHITECTURE §6, §10; ADR-0008, ADR-0010, ADR-0024.

## Projects and interfaces
`App` (profiles page), `App.Tests`.

## Acceptance criteria
- [x] Overriding an app to `disabled` stops corrections there immediately (E2E).
- [x] Setting `passwordUnknown: allow` requires a confirmation that explains the risk.
- [x] Removing an override restores the built-in behaviour.
- [x] Strings localised.

## Test plan
`App.Tests`; `RequiresDesktop` E2E for live application.

## Definition of Done (CLAUDE.md)
- [x] Acceptance criteria restated, tests listed, task list created
- [x] Tests written first and observed failing for the right reason
- [x] Smallest change that makes them pass
- [x] `dotnet build -warnaserror` and `dotnet test` fully green on Windows incl. `RequiresDesktop`
- [x] EvalHarness gates: n/a
- [x] Self-review against this ticket, ARCHITECTURE and CLAUDE.md; no dead code or untracked TODOs
- [x] Docs updated (ticket status, ROADMAP board); commit message references `#095`
- [x] Report: what was done, test counts, deferred items, open questions

## Implementation notes (2026-12-27)
- **Design:** ARCHITECTURE §10, ticket 095's bullet; CONTEXT: *Profile override*. Core: `AppProfileEntries` and
  `AppProfileFields` (public, the entries of a profiles document, read, changed and written back), so that the format stays
  known in Core alone; `AppQuirks` is public for it; the engine is unchanged. Platform.Windows: `RunningApplications`. App:
  `Settings/ProfilesPage.cs`, `ISettingsHost.RunningApplications`, `SettingsPage.Enter`; 34 texts in en/ru/uk.
- **Chosen without asking, for the user to object to:** the page is called *Applications* and is the last of the navigation; an
  application added changes nothing until a field is chosen; the built-in value is marked *(default)* and choosing it leaves the
  field out; the confirmation of an unknown password status is a text with two buttons in the row, and leaving the page or the
  window is a no; enabling a built-in exclusion again (a password manager) asks for no confirmation, as no document requires one.
- **The app's own process** has no profile, so a word typed in the page's name field is corrected as anywhere else.
- **A field of another process than its window** (a store application, an application that shows web pages): the profile found
  is that of the focus window's process (070), so `RunningApplications` lists both, and the user may have to add the inner one.
- **Tests:** Core.Tests 2746 → 2755 (`AppProfileEntriesTests` 9), App.Tests 370 → 402 (`ProfilesPageTests` 29,
  `SettingsWindowTests` +2, a source file +1), written first against stubs: 38 failed for that; those that passed expect no
  change. Platform.Windows.Tests 748 → 749 (`RunningApplicationsTests`), E2E.Tests 61 → 62 (`ProfileSettingsTests`), written
  with the code.
- **Changed tests:** the lists of the pages have *Applications*; `FakeSettingsHost` has running applications.
- **Checked by mutations:** 3 (allowed without asking, the question kept after leaving, the default saved), each caught, then reverted.
- **Stability self-check** (`docs/TEST-STABILITY.md` §1):
  - *Published is not idle:* the E2E test waits for the engine's state before it types.
  - *Cold first paths:* its first correction is typed until corrected (`TypeUntilCorrected`), as is the last.
  - *Leave the session as found:* the session ends its app and gives the layout back; the window tests close their windows.
  - *Failures name their cause:* the waits print the session's state; the list's test names the process and the count.
  - *Start before subscribe, timing bounds, allocation counts, build residue, spread repeats, the last input before a window comes
    to the front, fakes' time, record before publish:* not applicable.
- **Repeated runs** (§2): 50 on `windows-latest` each at `0b245ba`, 0 failures: App.Tests' settings classes, 96 tests
  ([52176657128](https://github.com/AlexLikholay/lang-switcher/actions/runs/52176657128)); the E2E test ([52176660246](https://github.com/AlexLikholay/lang-switcher/actions/runs/52176660246)); the list of
  running applications ([52176663398](https://github.com/AlexLikholay/lang-switcher/actions/runs/52176663398)). Core's `AppProfileEntriesTests` and `AppProfilesTests` 10 of 10
  locally, with LanguagePacks.Tests beside them as load.
- **Suite:** 6003 tests in 11 projects on the dev machine (5960 before), none failed or skipped.
- **CI:** [run 52176657859](https://github.com/AlexLikholay/lang-switcher/actions/runs/52176657859) (push) on `0b245ba`: all 9 jobs green (both test jobs, packs, five quality gates,
  perf gate); on `windows-latest` 6003 tests in 11 projects, on `ubuntu-latest` 4790 in 8, none failed or skipped.
- **Looked at:** the page rendered on the headless platform in Russian and Ukrainian. Not checked by hand in the real window
  (096: the round of every setting).
- **Open for later tickets** (also noted there): 096, 098.
