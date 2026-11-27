# 030 — Retroactive pair correction [cloud]

| Field | Value |
|---|---|
| Milestone | M2 — Core on the fake platform + golden pairs |
| Environment | `cloud` |
| Size | S |
| Status | Todo |
| Blocked by | 024, 026 |
| Blocks | 032 |

## Goal
The optional (off by default) pair rule of ADR-0006: when a long word is corrected, the immediately preceding short word may be corrected in the same direction.

## Scope
**In** — conditions (a)–(e) of ADR-0006; the dedicated `pair` threshold set; one replacement plan covering the short token, its boundary and the long token; the setting is read from engine settings (default off).

**Out:** settings UI (093).

## References
ARCHITECTURE §5.4 step 9; ADR-0006, ADR-0023; CONTEXT: short word, retroactive pair correction.

## Projects and interfaces
`Core` (pair rule), `Core.Tests` on `Platform.Fake`.

## Acceptance criteria
- [ ] Setting off (default): `yt ,ele␣` → only `,ele` → `буду` is corrected; `yt` stays.
- [ ] Setting on: `yt ,ele␣` → `не буду␣` with one plan.
- [ ] Not applied when: an edit or reset happened between the tokens; the short word's as-typed form is a valid source word (`on`); its target rendering is not a lexicon word; the `pair` threshold is not met.
- [ ] Never applied to a short token separated by Enter or Tab.

## Test plan
Replayed streams on the fake platform with fixture lexicons; golden pairs above.

## Definition of Done (CLAUDE.md)
- [ ] Acceptance criteria restated, tests listed, task list created
- [ ] Tests written first and observed failing for the right reason
- [ ] Smallest change that makes them pass
- [ ] `dotnet build -warnaserror` and `dotnet test` fully green (no skipped tests)
- [ ] EvalHarness gates: n/a (EvalHarness arrives in 050)
- [ ] Self-review against this ticket, ARCHITECTURE and CLAUDE.md; no dead code or untracked TODOs
- [ ] Docs updated (ticket status, ROADMAP board); commit message references `#030`
- [ ] Report: what was done, test counts, deferred items, open questions
