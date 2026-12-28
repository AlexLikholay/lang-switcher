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
- **From 006:** the first decision of a process is far slower than 015 measured (5.8–8.7 ms on the dev machine): on `windows-latest` (4 vCPUs) the E2E session's first decision took 45–105 ms over 100 runs, 47–58 ms with no other test process beside it, and every later one 0.2–0.4 ms (flake-rate run 48336655943). The gate's watchdog opens a held boundary after 150 ms, so after a start under load the first word can be let through as typed (fail-open), and even unloaded its boundary is held about 50 ms. A warm-up of the decision path before the gate is armed, or the publish mode (ReadyToRun, Native AOT), removes it; measure the first decision too.
- **From 007:** the first verification of a process, and its first selection read, read cold: on `windows-latest` the first read through a control's text path (RichEdit's provider, UIA's Win32 Edit proxy) took 30–58 ms, every later one 3–5 ms, past the 30 ms deadline, so the first verification after a start is `Unavailable` and that conversion does not happen (fail-safe). A warm-up of the read path, or the publish mode, removes it; measure the first read too.
- **From 075:** the hook's first callbacks are warmed by the keyboard source (first key-down 0.13–0.15 ms in a cold Debug test process, 8.9–15.6 ms without); the warm-ups of the decision, read and UIA paths are 090's start order or this ticket's publish mode (decision of 2026-12-13). Measure the first callback in the published app too. GC: keep the runtime's defaults (075's decision).
- **From 008:** cold first paths beyond the read: the first UI Automation client of a process took 201 ms to create on `windows-latest`, and its first focus reads failed past UIA's 50 ms timeouts for longer than the provider's 500 ms of reading again, so that focus was classified without capabilities until the focus changes (fail-safe: no verification, no selection); a RichEdit's first copy (OLE) reached the clipboard 110–314 ms after Ctrl+Insert, past the 100 ms clipboard budget (no selection). Both were seen with the test window in the test's own process; measure them against another process after a start.
- **From 090:** the app reads its packs from `packs\<language>.lspack` next to its executable (`AppOptions.Default`) and its thresholds from `thresholds\thresholds.json` (copied by the build): the installer puts the packs there. Measured on the dev machine with the real packs: cold start 312–378 ms (803–890 ms with the files cold); the decision warm-up of 090 takes 64–78 ms, yet the first decision after a start against another process still took 30–39 ms and the first verification 7.5–9 ms (fixture packs): measure both in the published app.
- **From 091:** tray only 13.3 MB private working set (Release, JIT, real packs), the tray shown 839 ms after the start (2.8 s with the files cold); the Russian and Ukrainian texts are satellite assemblies (`ru\`, `uk\` next to the app); the executable has no icon of its own yet.
- **From 092 (2026-12-20):** the app has no icon of its own (`ApplicationIcon`): the journal's window shows Windows' default one on the taskbar and in Alt+Tab.
- Velopack per-user install (no admin), Windows 10 22H2+ / 11 x64; packs and licence files bundled; autostart honoured.
- Uninstall keeps user data unless the user chooses to remove it.
- Manual install / upgrade / uninstall on clean Windows 10 22H2 and Windows 11 VMs.

- **From 096 (2026-12-28):** `LICENSE.txt` and `THIRD-PARTY-NOTICES.txt` lie next to the app and must be in the package: About opens them.
  Where the app is published self-contained, the .NET runtime ships with it: add its licence and notices (`ThirdPartyNotices.txt` of the SDK).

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
