# Lang Switcher — agent instructions

## Session start
Every session, before any change, unasked, in this order:
1. **Sync.** `git fetch origin`, fast-forward the local `master` to `origin/master`, merge `origin/master` into the working branch if it lacks it. Done when `master` equals `origin/master` and `git merge-base --is-ancestor origin/master HEAD` succeeds.
2. **Read.** Done when each of these was read for this ticket:
   - `docs/ARCHITECTURE.md` — the accepted design. Do not deviate silently.
   - `CONTEXT.md` — domain glossary. Use these terms in code, tests, commits. New concept → add it to `CONTEXT.md` first.
   - `docs/plan/ROADMAP.md` and the ticket, with the "From NNN" notes other tickets left in it.
   - Every ticket in its *Blocked by*, with its implementation notes and "Open for later tickets". Each must be `Done`; if one is not, stop and report it.
   - The ADRs the ticket references, and the code and tests it touches.
3. **Baseline.** `dotnet build -warnaserror` and `dotnet test` on the synced branch. Done when both are green; a red baseline is reported before anything changes.
4. **Report** in one message: what the sync changed, the blockers' status, the baseline test counts. Then follow the workflow below.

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
2. Write the tests first (unit, golden pairs, replayed keystroke streams as relevant). Confirm they fail for the right reason. For every new or changed test, go through the stability self-check in `docs/TEST-STABILITY.md` §1.
3. Implement the smallest change that makes them pass.
4. Run `dotnet build` (warnings as errors) and `dotnet test`. Fix and re-run until fully green. Do not report done with red or skipped tests.
   New or changed tests then pass their repeated runs (`docs/TEST-STABILITY.md` §2: 10 local runs, or 50 `windows-latest` `flake-rate` runs for timing-bound, multi-threaded and Windows tests), with the run recorded in the ticket.
5. If the ticket touches engine behaviour: run EvalHarness (once it exists) and confirm the FP / recall / perf gates.
6. Self-review the diff against the ticket, ARCHITECTURE and this file. Remove dead code and TODOs that are not tracked.
7. Update docs touched by the change (ARCHITECTURE, CONTEXT, ticket status). Commit with a message referencing the ticket.
8. Push the working branch and wait for CI. When both CI jobs are green, record the run in the ticket (commit, push) and open a pull request to `master` without being asked: title `<Summary> (#NNN)`, body with the ticket's outcome, test counts and the CI run. Red CI: diagnose and report; no pull request.
9. Report: what was done, test results (counts), the stability checks that applied and the repeated runs, the pull request, anything deferred, open questions.

## Commands
- Build: `dotnet build -warnaserror`
- Test: `dotnet test`
- Core/LanguagePacks/UserData tests run on any OS; `Platform.Windows` tests require Windows.
- On non-Windows hosts the Windows-only test projects are not run (ADR-0020). Tests with the `RequiresDesktop` trait install global hooks and inject real input: run them on Windows in an unlocked session and do not touch the keyboard or mouse while they run. They are mandatory for `[win]` tickets.

## Context hygiene
One ticket per session where possible. If a ticket is too big for one session, split it and update the plan before continuing.
