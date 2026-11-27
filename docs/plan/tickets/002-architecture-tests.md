# 002 — Architecture tests [cloud]

| Field | Value |
|---|---|
| Milestone | M0 — Skeleton & guardrails |
| Environment | `cloud` |
| Size | S |
| Status | Todo |
| Blocked by | 001 |
| Blocks | 004 |

## Goal
The dependency and API rules of ARCHITECTURE §3 and ADR-0020 are enforced by tests that fail on violation.

## Scope
**In** — `tests/LangSwitcher.Architecture.Tests` using NetArchTest or ArchUnitNET (choose one; record the choice and its licence here). Rules:
1. `Platform.Abstractions` references no project and no third-party package.
2. `Core` references only `Platform.Abstractions`.
3. `LanguagePacks` and `UserData` reference only `Core` (+ transitively `Abstractions`) among product projects.
4. `Platform.Windows` references only `Platform.Abstractions`; never `Core`.
5. Only `App` references `Platform.Windows`, `LanguagePacks`, `UserData`, `Updates`; `App` never references `Platform.Fake`.
6. `Core` uses no `System.Net.*`, no file-system or memory-mapped-file APIs, does not create threads, and has no P/Invoke (`DllImport`/`LibraryImport`).
7. Only `Updates` uses `System.Net.*` among `src` assemblies.
8. Public/protected signatures in `Platform.Abstractions` and `Core` use no `IntPtr`/`nint` and no types from `Microsoft.Win32.*`, `Windows.*` or `System.Windows.*` (no HWND/HKL/VK).
9. `LangPackBuilder` and `EvalHarness` do not reference `Platform.Windows`.

**Out:** code-style rules; per-ticket API rules (added by later tickets as needed).

## References
ARCHITECTURE §3, §13; ADR-0001, ADR-0011, ADR-0020.

## Projects and interfaces
`tests/LangSwitcher.Architecture.Tests` (+ a small fixture namespace or project with deliberate violations used only by negative tests).

## Acceptance criteria
- [ ] All nine rules pass on the real solution.
- [ ] Each rule has a negative test proving it fails on a deliberate violation (fixture), with a message naming the offending type or reference.
- [ ] Runs on Linux and Windows.

## Test plan
Positive test per rule against the product assemblies; negative test per rule against fixtures. No golden pairs or metrics.

## Definition of Done (CLAUDE.md)
- [ ] Acceptance criteria restated, tests listed, task list created
- [ ] Tests written first and observed failing for the right reason
- [ ] Smallest change that makes them pass
- [ ] `dotnet build -warnaserror` and `dotnet test` fully green (no skipped tests)
- [ ] EvalHarness gates: n/a
- [ ] Self-review against this ticket, ARCHITECTURE and CLAUDE.md; no dead code or untracked TODOs
- [ ] Docs updated (ticket status, ROADMAP board); commit message references `#002`
- [ ] Report: what was done, test counts, deferred items, open questions
