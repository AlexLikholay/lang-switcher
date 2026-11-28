# 001 — Solution skeleton [win]

| Field | Value |
|---|---|
| Milestone | M0 — Skeleton & guardrails |
| Environment | `windows-local` (creates the `Platform.Windows` and `App` projects) |
| Size | M |
| Status | Done |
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
- [x] `dotnet build -warnaserror` succeeds on Windows from a clean clone.
- [x] `dotnet test` on Windows discovers and passes the smoke test of every test project (count reported).
- [x] A deliberately introduced compiler warning fails the build (demonstrated, then reverted).
- [x] Project references match the §3 graph (no extra edges); listed in the report.
- [x] `.gitignore` contains the project block; `git status` is clean after build + test.
- [x] Linux behaviour (Windows-only test projects not run) is verified by the CI job of 003; noted in the report as pending until then. Verified by 003's [run 1](https://github.com/AlexLikholay/lang-switcher/actions/runs/46084498749): the Linux job runs 8 of the 11 test projects, the Windows job all 11.

## Test plan
- Smoke test per test project.
- Manual: build-warning check; clean-clone build.
- No golden pairs or metrics (no engine behaviour).

## Definition of Done (CLAUDE.md)
- [x] Acceptance criteria restated, tests listed, task list created
- [x] Tests written first and observed failing for the right reason
- [x] Smallest change that makes them pass
- [x] `dotnet build -warnaserror` and `dotnet test` fully green on Windows (no skipped tests)
- [x] EvalHarness gates: n/a (no engine behaviour)
- [x] Self-review against this ticket, ARCHITECTURE and CLAUDE.md; no dead code or untracked TODOs
- [x] Docs updated (ARCHITECTURE / CONTEXT if needed, this ticket's status, ROADMAP board); commit message references `#001`
- [x] Report: what was done, test counts, deferred items, open questions

## Implementation notes (2026-11-27)
- **Test runner: VSTest mode with `xunit.v3.mtp-off`.** The `xunit.v3` 4.x package is an alias of `xunit.v3.mtp-v2`, which runs only in the MTP mode of `dotnet test` (opt-in via `global.json`). In MTP mode a project with `IsTestingPlatformApplication=true` is run whatever its `IsTestProject` value, so the ADR-0020 switch would not exclude the Windows-only test projects on Linux. `xunit.v3.mtp-off` + `xunit.runner.visualstudio` + `Microsoft.NET.Test.Sdk` keep the default VSTest mode, where the switch works as written. Consequence for 003/011: VSTest options apply (`--logger trx`, `--filter` on traits).
- **Test project references** (outside the §3 graph): each test project references only its subject. `Architecture.Tests` references the six OS-neutral `src` projects; how it inspects `Platform.Windows`, `App` and the tools is left to 002. `E2E.Tests` references `Platform.Windows` and `Core`.
- **Shared settings:** root `Directory.Build.props` (all projects); `src/Directory.Build.props` adds `IsAotCompatible`/`IsTrimmable` and, for `Platform.Abstractions` only, `GenerateDocumentationFile`; `tests/Directory.Build.props` adds the xUnit packages and `OutputType=Exe`. Plain `dotnet build` also fails on warnings (`TreatWarningsAsErrors`, `MSBuildTreatWarningsAsErrors`).
- **Linux behaviour** was simulated on Windows with `dotnet test --no-build -p:OS=Unix` (8 of 11 test projects run; the three Windows-only ones are not); the real check is pending CI (003).
- `.gitignore` already covered everything the skeleton produces (`bin/`, `obj/`, `TestResults/`, `*.trx`); no entry was added.
