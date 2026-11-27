# 100 — Publish mode + Velopack installer [win]

| Field | Value |
|---|---|
| Milestone | M8 — Packaging, signing, release |
| Environment | `windows-local` (packaging/installer) |
| Size | M |
| Status | Todo |
| Blocked by | 090, 091, 097 |
| Blocks | 101, 102 |

## Goal
Choose the publish mode by measurement and ship a per-user Velopack installer (ADR-0017).

## Scope
**In**
- Measure NativeAOT vs ReadyToRun/JIT for `App`: tray-only memory, memory with UI open, cold start, Avalonia compatibility, hook latency. Record the decision as an ADR (lasting impact on build and debugging).
- Velopack per-user install (no admin), Windows 10 22H2+ / 11 x64; packs and licence files bundled; autostart honoured.
- Uninstall keeps user data unless the user chooses to remove it.
- Manual install / upgrade / uninstall on clean Windows 10 22H2 and Windows 11 VMs.

**Out:** release automation (101); update checks (102); signing (103).

## References
ARCHITECTURE §1.4, §11.2, §14; ADR-0015, ADR-0017, ADR-0020, ADR-0023.

## Projects and interfaces
`App` (publish profiles), installer configuration, `docs/release/`.

## Acceptance criteria
- [ ] Measurements table and the publish-mode ADR committed.
- [ ] Memory: < 80 MB tray only, < 150 MB with settings open (3 packs); cold start < 1.5 s — on the chosen mode.
- [ ] Install without admin rights succeeds on both VMs; the app starts and corrects `ghbdtn␣` in Notepad.
- [ ] Upgrade preserves settings and user data; uninstall leaves user data unless removal was chosen.

## Test plan
Measurements; manual VM checklist; smoke E2E on the installed build.

## Definition of Done (CLAUDE.md)
- [ ] Acceptance criteria restated, tests listed, task list created
- [ ] Tests written first and observed failing for the right reason (where automated)
- [ ] Smallest change that makes them pass
- [ ] `dotnet build -warnaserror` and `dotnet test` fully green on Windows incl. `RequiresDesktop`
- [ ] EvalHarness gates: run and green (publish mode must not change behaviour)
- [ ] Self-review against this ticket, ARCHITECTURE and CLAUDE.md; no dead code or untracked TODOs
- [ ] Docs updated (ADR, RISKS R17, ticket status, ROADMAP board); commit message references `#100`
- [ ] Report: measurements, decision, VM results, deferred items, open questions
