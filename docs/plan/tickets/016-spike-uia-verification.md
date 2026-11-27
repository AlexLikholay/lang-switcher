# 016 — Spike: UIA verification and password detection [win]

| Field | Value |
|---|---|
| Milestone | M1 — Tracer bullet & technical spikes |
| Environment | `windows-local` (manual checks in real applications) |
| Size | M |
| Status | Todo |
| Blocked by | 001 (human task H9: target apps installed where possible) |
| Blocks | 070, 071 |

## Goal
Measure, before building 070/071, whether UI Automation can verify text before the caret within 30 ms, detect password fields and read selections in the applications that matter.

## Scope
**In**
- Throwaway prototype under `spikes/uia/` (outside the solution build).
- Applications: Notepad (Win11), Word, Chrome, Edge, Firefox, Telegram Desktop, VS Code, Slack or Discord, Windows Terminal, conhost, a Java Swing app, KeePassXC, a browser `<input type=password>`.
- Per app: `TextPattern`/`TextPattern2.GetCaretRange` availability; time to read N chars before the caret (p50/p95 over ≥ 50 runs); `IsPassword` correctness; selection read; behaviour with `ConnectionTimeout`/`TransactionTimeout` ≈ 30 ms; whether `PasswordStatus` would be `Unknown`.
- Output: `docs/spikes/016-uia-verification.md` with the results table and recommendations (default `verification` and `passwordUnknown` per app for 031; implementation notes for 070/071).

**Out:** product code.

## References
ARCHITECTURE §5.5, §6, §11.2; ADR-0002, ADR-0008, ADR-0010, ADR-0024.

## Projects and interfaces
None in the solution; `spikes/uia/` and `docs/spikes/`.

## Acceptance criteria
- [ ] Results table complete for every listed app installed on the dev machine (missing apps marked "not installed").
- [ ] p50/p95 per app for caret-text reads; explicit go/no-go on the 30 ms budget.
- [ ] Password detection correct/incorrect/unknown per app; browser password fields tested in at least two browsers.
- [ ] Recommendations section consumed by 031, 070 and 071 (referenced from those tickets).
- [ ] RISKS R5–R7 updated with findings.

## Test plan
This spike's verification is its measurement protocol: scripted, repeatable runs (≥ 50 per measurement) documented with the script; no product tests. No golden pairs.

## Definition of Done (CLAUDE.md)
- [ ] Acceptance criteria restated, measurement plan listed, task list created
- [ ] Measurement script written first and checked on one app
- [ ] Smallest prototype that answers the questions
- [ ] `dotnet build -warnaserror` and `dotnet test` of the solution still green (spike code is outside it)
- [ ] EvalHarness gates: n/a
- [ ] Self-review; prototype clearly marked throwaway
- [ ] Docs updated (spike report, RISKS, ticket status, ROADMAP board); commit message references `#016`
- [ ] Report: findings, go/no-go, open questions
