# 010 — Runtime layout maps + snapshots [win]

| Field | Value |
|---|---|
| Milestone | M1 — Tracer bullet & technical spikes |
| Environment | `windows-local` |
| Size | M |
| Status | Todo |
| Blocked by | 004 (human task H4: layouts installed) |
| Blocks | 014, 015, 020, 073 |

## Goal
`ILayoutService.Installed` returns runtime layout maps built from `ToUnicodeEx`, and `tools/LayoutMapDump` writes layout-map snapshots that let Core and EvalHarness run on Linux against real Windows layouts.

## Scope
**In**
- `Platform.Windows` layout-map builder: `GetKeyboardLayoutList`; for each HKL, the alphanumeric scan codes (incl. OEM_102) × {none, Shift, AltGr, Shift+AltGr} × Caps {off, on} via `ToUnicodeEx` with flag `0x4`; dead keys recorded and dead-key state cleared safely; HKL → LANGID → BCP-47; opaque `LayoutId` (KLID).
- Snapshot format (DTO, reader, writer) in `Platform.Fake` (consumed by 014/020).
- `tools/LayoutMapDump --klid <KLID>… --out data/layouts/`: may load a non-installed layout temporarily (`LoadKeyboardLayout` with `KLF_NOTELLSHELL`) and must unload it.
- Committed snapshots: `00000409` (US), `00000419` (Russian), `00000422` (Ukrainian), `00020422` (Ukrainian Enhanced), `00010419` (Russian Typewriter), plus `data/layouts/README.md` (Windows build, how to regenerate).

**Out:** layout-list change notifications and user-switch detection (073); switching (013).

## References
ARCHITECTURE §5.2; ADR-0003, ADR-0020; CONTEXT: layout map, layout-map snapshot.

## Projects and interfaces
`Platform.Windows` (`ILayoutService.Installed`), `Platform.Fake` (snapshot format), `tools/LayoutMapDump`, `Platform.Windows.Tests`, `Platform.Fake.Tests`.

## Acceptance criteria
- [ ] `Installed` returns one entry per installed HKL with BCP-47 `en`, `ru`, `uk` for the three base layouts.
- [ ] Map facts hold (integration tests): US `0x10`→`q`, Shift+`0x1E`→`A`, `0x33`→`,`; Russian `0x10`→`й`, `0x33`→`б`, `0x34`→`ю`; Ukrainian `0x1F`→`і`, `0x1B`→`ї`, `0x28`→`є`; Caps Lock upper-cases letters; Ukrainian Enhanced exposes `ґ` (via its AltGr or key position, as captured).
- [ ] Dead keys are flagged, and building maps does not corrupt keyboard state (a subsequent `ToUnicodeEx` translation in the test is clean).
- [ ] Snapshot round-trip: live map → JSON → loaded map equals the live map.
- [ ] Running `LayoutMapDump` leaves the user's installed layout list unchanged (before/after comparison).
- [ ] Snapshots and README committed.

## Test plan
Windows-only integration tests (no `RequiresDesktop` needed: no hooks, no injection); Linux unit tests for the snapshot serializer. No golden pairs yet (014 starts them).

## Definition of Done (CLAUDE.md)
- [ ] Acceptance criteria restated, tests listed, task list created
- [ ] Tests written first and observed failing for the right reason
- [ ] Smallest change that makes them pass
- [ ] `dotnet build -warnaserror` and `dotnet test` fully green on Windows (incl. `RequiresDesktop`, if any)
- [ ] EvalHarness gates: n/a
- [ ] Self-review against this ticket, ARCHITECTURE and CLAUDE.md; no dead code or untracked TODOs
- [ ] Docs updated (ticket status, ROADMAP board); commit message references `#010`
- [ ] Report: what was done, test counts, deferred items, open questions
