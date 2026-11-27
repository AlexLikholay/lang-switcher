# 071 — UIA text verifier [win]

| Field | Value |
|---|---|
| Milestone | M6 — Full Platform.Windows |
| Environment | `windows-local` |
| Size | M |
| Status | Todo |
| Blocked by | 016, 070 |
| Blocks | 090 |

## Goal
`ITextVerifier.TextBeforeCaretEndsWithAsync` confirms, within 30 ms, that the text before the caret ends with the as-typed token (ADR-0008).

## Scope
**In**
- `TextPattern2.GetCaretRange` (fallback per spike 016), read `len(expected) + 1` characters before the caret, compare.
- Runs on the platform worker; 30 ms budget; `Unavailable` on timeout or missing pattern; never throws to the engine.

**Out:** focus (070); selection (072).

## References
ARCHITECTURE §5.5 step 2, §11.2; ADR-0002, ADR-0008; spike 016.

## Projects and interfaces
`Platform.Windows` (`ITextVerifier`), `Platform.Windows.Tests`.

## Acceptance criteria
- [ ] `RequiresDesktop`: Edit and RichEdit test windows → `Ok` when the text matches, `Mismatch` when it does not (e.g. the app changed it).
- [ ] A slow test provider → `Unavailable` within 30 ms (+ 5 ms tolerance).
- [ ] Manual results for the spike-016 app list recorded (Ok / Mismatch / Unavailable and timing).

## Test plan
`RequiresDesktop` integration tests; timing assertions; manual checklist.

## Definition of Done (CLAUDE.md)
- [ ] Acceptance criteria restated, tests listed, task list created
- [ ] Tests written first and observed failing for the right reason
- [ ] Smallest change that makes them pass
- [ ] `dotnet build -warnaserror` and `dotnet test` fully green on Windows incl. `RequiresDesktop`
- [ ] EvalHarness gates: n/a
- [ ] Self-review against this ticket, ARCHITECTURE and CLAUDE.md; no dead code or untracked TODOs
- [ ] Docs updated (RISKS R5, ticket status, ROADMAP board); commit message references `#071`
- [ ] Report: what was done, test counts, timings, deferred items, open questions
