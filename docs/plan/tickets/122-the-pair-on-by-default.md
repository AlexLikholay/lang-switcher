# 122 — Short words convert with the next word by default [cloud]

| Field | Value |
|---|---|
| Milestone | M7 — App, UI, onboarding |
| Environment | `cloud` |
| Size | S |
| Status | Todo |
| Blocked by | 114 |
| Blocks | – |

## Goal
The retroactive pair is on for a new user. Wish of the user (2026-12-24): its effect on Cyrillic is too good to leave to those who open the settings.

## Found (gate split, ticket 114)
- Raw recall `normal.verified` → `pair`: en→ru 75.80 → 91.38 %, en→uk 76.34 → 94.12 %. Chat phrases corrected whole: en→ru 115 → 176 of 204, en→uk 97 → 172 of 208.
- Cost: false positives in clean text en 4 → 5 (283,652 words), ru 5, uk 9 unchanged; wrong conversions en→ru 14 → 15, the others unchanged. Within ADR-0023.

## Scope
**In**
- A new ADR (amends ADR-0006, optional and off by default), accepted by the user before code.
- The default of `UserSettings` and `EngineSettings`; a file that names the field keeps its value.
- `eval gate` judges what users get: the set with the pair on becomes the gated one, `normal.verified` alone stays gated or is reported, as the ADR decides.
- The settings page's text; golden and unit tests that rely on the default say their setting themselves.

**Out:** the rules of the pair.

## References
ADR-0006, 0023, 0048, 0055, 0057–0059; ARCHITECTURE §5.4 step 9, §8, §10, §11.1; tickets 030, 054, 061, 093, 113, 114. 098: Notepad's autocorrect and plans with Spaces inside.

## Projects and interfaces
`UserData`, `Core`, `App`, `EvalHarness`, `.github/workflows/ci.yml`.

## Acceptance criteria
- [ ] The ADR.
- [ ] Without a settings file, and with one that lacks the field, the pair is on; one that says `false` keeps it off.
- [ ] CI gates the default configuration, and it passes; no threshold is loosened.

## Test plan
UserData, Core and App tests; EvalHarness gate on both sets.

## Definition of Done (CLAUDE.md)
- [ ] Acceptance criteria restated, tests listed, task list created
- [ ] Tests written first and observed failing for the right reason
- [ ] Smallest change that makes them pass
- [ ] `dotnet build -warnaserror` and `dotnet test` fully green
- [ ] EvalHarness gates
- [ ] Self-review against this ticket, ARCHITECTURE and CLAUDE.md; no dead code or untracked TODOs
- [ ] Docs updated; commit message references `#122`
- [ ] Report: what was done, test counts, deferred items, open questions
