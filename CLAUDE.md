# Lang Switcher — agent instructions

## Read before any work
1. `docs/ARCHITECTURE.md` — the accepted design. Do not deviate silently.
2. `CONTEXT.md` — domain glossary. Use these terms in code, tests, commits. New concept → add it to `CONTEXT.md` first.
3. The ADRs in `docs/adr/` referenced by your task.
4. If `docs/plan/` exists: the roadmap and the ticket you are working on.

## Governing principle
A false positive (changing text the user did not want changed, or converting to the wrong language) is far worse than a missed correction. When unsure, the engine does nothing. Every trade-off resolves toward safety.

## Hard rules
- Code, comments, docs, commit messages: English. UI strings: resource files (en/ru/uk).
- Dependency rules from ARCHITECTURE §3 are mandatory: `Core` has no OS calls and no I/O; no Windows types (HWND, HKL, VK) in `Platform.Abstractions` or `Core`.
- Never log typed text. Never persist it, except the user-data records allowed by ADR-0027 (user lexicon entries, exceptions). No network I/O in Core.
- Changing a decision recorded in an ADR requires a new ADR (`docs/adr/NNNN-*.md`, status, context, decision, consequences) — propose it, do not just change code.
- Never delete, skip or weaken a test, and never loosen thresholds or CI gates, to make something pass. If a test seems wrong, stop and explain.
- If the docs are ambiguous or contradict each other, stop and ask instead of guessing.

## Workflow for every ticket (Definition of Done)
1. Restate the ticket's acceptance criteria and list the tests that will prove them. Create a task list.
2. Write the tests first (unit, golden pairs, replayed keystroke streams as relevant). Confirm they fail for the right reason.
3. Implement the smallest change that makes them pass.
4. Run `dotnet build` (warnings as errors) and `dotnet test`. Fix and re-run until fully green. Do not report done with red or skipped tests.
5. If the ticket touches engine behaviour: run EvalHarness (once it exists) and confirm the FP / recall / perf gates.
6. Self-review the diff against the ticket, ARCHITECTURE and this file. Remove dead code and TODOs that are not tracked.
7. Update docs touched by the change (ARCHITECTURE, CONTEXT, ticket status). Commit with a message referencing the ticket.
8. Report: what was done, test results (counts), anything deferred, open questions.

## Commands
- Build: `dotnet build -warnaserror`
- Test: `dotnet test`
- Core/LanguagePacks/UserData tests run on any OS; `Platform.Windows` tests require Windows.
- On non-Windows hosts the Windows-only test projects are not run (ADR-0020). Tests with the `RequiresDesktop` trait install global hooks and inject real input: run them on Windows in an unlocked session and do not touch the keyboard or mouse while they run. They are mandatory for `[win]` tickets.

## Context hygiene
One ticket per session where possible. If a ticket is too big for one session, split it and update the plan before continuing.
