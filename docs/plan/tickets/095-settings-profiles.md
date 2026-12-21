# 095 — Settings: app profiles and exclusions [win]

| Field | Value |
|---|---|
| Milestone | M7 — App, UI, onboarding |
| Environment | `windows-local` |
| Size | S |
| Status | Todo |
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
- [ ] Overriding an app to `disabled` stops corrections there immediately (E2E).
- [ ] Setting `passwordUnknown: allow` requires a confirmation that explains the risk.
- [ ] Removing an override restores the built-in behaviour.
- [ ] Strings localised.

## Test plan
`App.Tests`; `RequiresDesktop` E2E for live application.

## Definition of Done (CLAUDE.md)
- [ ] Acceptance criteria restated, tests listed, task list created
- [ ] Tests written first and observed failing for the right reason
- [ ] Smallest change that makes them pass
- [ ] `dotnet build -warnaserror` and `dotnet test` fully green on Windows incl. `RequiresDesktop`
- [ ] EvalHarness gates: n/a
- [ ] Self-review against this ticket, ARCHITECTURE and CLAUDE.md; no dead code or untracked TODOs
- [ ] Docs updated (ticket status, ROADMAP board); commit message references `#095`
- [ ] Report: what was done, test counts, deferred items, open questions
