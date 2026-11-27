# 001 — Solution skeleton [win]

| Field | Value |
|---|---|
| Milestone | M0 — Skeleton & guardrails |
| Environment | `windows-local` (creates the `Platform.Windows` and `App` projects) |
| Size | M |
| Status | Todo |
| Blocked by | — (human task H1: .NET 10 SDK installed) |
| Blocks | 002, 003, 004, 016 |

## Goal
A buildable, testable, empty solution containing every project of ARCHITECTURE §3 (including the ADR-0020 additions), with shared build settings that enforce warnings-as-errors.

## Scope
**In**
- **First commit of the session:** verify the project block in `.gitignore` (`data/raw/`, `data/downloads/`, `artifacts/`, `*.lspack`, `eval/corpora/`, `CLAUDE.local.md`, `.claude/settings.local.json`, `.idea/` — already present since `c887161`) and add any entry the skeleton needs that the VisualStudio template does not cover.
- `global.json` pinning the .NET 10 SDK (`rollForward: latestFeature`).
- `Directory.Build.props`: nullable enabled, `TreatWarningsAsErrors`, latest analysis level, deterministic builds, `IsAotCompatible`/`IsTrimmable` for `src/*`, `GenerateDocumentationFile` for `Platform.Abstractions`.
- `Directory.Packages.props` (central package management), `.editorconfig`.
- Solution file (`LangSwitcher.slnx`) with all `src`, `tools` and `tests` projects from ARCHITECTURE §3; project references exactly as the §3 graph.
- Windows projects (`Platform.Windows`, `App`, `LayoutMapDump`, `Platform.Windows.Tests`, `App.Tests`, `E2E.Tests`) target `net10.0-windows` with `EnableWindowsTargeting=true`; the Windows-only test projects set `IsTestProject=false` when `$(OS) != Windows_NT` (ADR-0020).
- xUnit v3 in every test project, with one smoke test each (e.g. the assembly under test loads).
- `App` is an empty `WinExe` that exits immediately (Avalonia is added in 091).

**Out:** product code; CI (003); architecture rules (002); Avalonia (091).

## References
ARCHITECTURE §3; ADR-0001, ADR-0020; CLAUDE.md "Commands".

## Projects and interfaces
All projects are created; none has public API yet.

## Acceptance criteria
- [ ] `dotnet build -warnaserror` succeeds on Windows from a clean clone.
- [ ] `dotnet test` on Windows discovers and passes the smoke test of every test project (count reported).
- [ ] A deliberately introduced compiler warning fails the build (demonstrated, then reverted).
- [ ] Project references match the §3 graph (no extra edges); listed in the report.
- [ ] `.gitignore` contains the project block; `git status` is clean after build + test.
- [ ] Linux behaviour (Windows-only test projects not run) is verified by the CI job of 003; noted in the report as pending until then.

## Test plan
- Smoke test per test project.
- Manual: build-warning check; clean-clone build.
- No golden pairs or metrics (no engine behaviour).

## Definition of Done (CLAUDE.md)
- [ ] Acceptance criteria restated, tests listed, task list created
- [ ] Tests written first and observed failing for the right reason
- [ ] Smallest change that makes them pass
- [ ] `dotnet build -warnaserror` and `dotnet test` fully green on Windows (no skipped tests)
- [ ] EvalHarness gates: n/a (no engine behaviour)
- [ ] Self-review against this ticket, ARCHITECTURE and CLAUDE.md; no dead code or untracked TODOs
- [ ] Docs updated (ARCHITECTURE / CONTEXT if needed, this ticket's status, ROADMAP board); commit message references `#001`
- [ ] Report: what was done, test counts, deferred items, open questions
