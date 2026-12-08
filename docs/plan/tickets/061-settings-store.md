# 061 — Settings store [cloud]

| Field | Value |
|---|---|
| Milestone | M5 — UserData |
| Environment | `cloud` |
| Size | S |
| Status | Todo |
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
- [ ] Round-trip preserves all fields, including unknown ones.
- [ ] An invalid field falls back to its default; the other fields are kept.
- [ ] A write interrupted after the temp file is written leaves the previous file intact (simulated).
- [ ] A corrupt file is backed up and defaults are loaded.
- [ ] Update check and retroactive pair rule default to off.

## Test plan
Unit tests on temporary directories. No golden pairs.

## Definition of Done (CLAUDE.md)
- [ ] Acceptance criteria restated, tests listed, task list created
- [ ] Tests written first and observed failing for the right reason
- [ ] Smallest change that makes them pass
- [ ] `dotnet build -warnaserror` and `dotnet test` fully green (no skipped tests)
- [ ] EvalHarness gates: n/a
- [ ] Self-review against this ticket, ARCHITECTURE and CLAUDE.md; no dead code or untracked TODOs
- [ ] Docs updated (ticket status, ROADMAP board); commit message references `#061`
- [ ] Report: what was done, test counts, deferred items, open questions
