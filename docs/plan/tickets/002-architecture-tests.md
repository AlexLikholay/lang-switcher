# 002 — Architecture tests [cloud]

| Field | Value |
|---|---|
| Milestone | M0 — Skeleton & guardrails |
| Environment | `cloud` |
| Size | S |
| Status | Done |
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
- [x] All nine rules pass on the real solution.
- [x] Each rule has a negative test proving it fails on a deliberate violation (fixture), with a message naming the offending type or reference.
- [x] Runs on Linux and Windows. Linux verified; the tests are OS-neutral (metadata-only inspection, no OS conditions), and their first Windows run is the CI job of 003 — pending until then, as 001's Linux check was. Windows verified by 003's [run 1](https://github.com/AlexLikholay/lang-switcher/actions/runs/46084498749): 41 of 41 pass.

## Test plan
Positive test per rule against the product assemblies; negative test per rule against fixtures. No golden pairs or metrics.

## Definition of Done (CLAUDE.md)
- [x] Acceptance criteria restated, tests listed, task list created
- [x] Tests written first and observed failing for the right reason
- [x] Smallest change that makes them pass
- [x] `dotnet build -warnaserror` and `dotnet test` fully green (no skipped tests)
- [x] EvalHarness gates: n/a
- [x] Self-review against this ticket, ARCHITECTURE and CLAUDE.md; no dead code or untracked TODOs
- [x] Docs updated (ticket status, ROADMAP board); commit message references `#002`
- [x] Report: what was done, test counts, deferred items, open questions

## Implementation notes (2026-11-27)
- **Library: ArchUnitNET** (`TngTech.ArchUnitNET` 0.13.5, **Apache-2.0**, released 2026-10) for the type-dependency rules 6 and 7; NetArchTest.Rules (MIT) has had no release since 2021. ArchUnitNET reads assemblies with **Mono.Cecil** (0.11.6, **MIT**), which the tests also use directly where ArchUnitNET's model is not enough: P/Invoke (`[DllImport]` is a metadata flag, not an attribute) and rule 8 (effective visibility and the full structure of signatures). Transitive packages (CycleDetection, JetBrains.Annotations, Newtonsoft.Json, System.ValueTuple) are MIT. Versions live in `Directory.Packages.props`.
- **Rules 1–5 and 9 check declared references, not IL.** The compiler drops unused assembly references (today every assembly references only `System.Runtime`), so IL alone would let these rules pass vacuously. `ArchitectureSubjects.targets` evaluates every `src/*` and `tools/*` project with MSBuild while the test project builds (target injected through `CustomAfterMicrosoftCommonTargets`; nothing is built or restored) and embeds their project, package and plain assembly references in the test assembly. Evaluation includes `Directory.Build.props`/`.targets` and conditions, works on any OS and covers the net10.0-windows projects and the tools on Linux; SDK-implicit references (`IsImplicitlyDefined`) are excluded. Project references are transitive, as in SDK projects; messages name the chain (`via …`).
- **Rules 6–8 check built assemblies as metadata.** OS-neutral assemblies come from the test output (references of 001). `Platform.Windows` and `App` are referenced with `ReferenceOutputAssembly=false` and `SkipGetTargetFrameworkProperties=true`, so they are built first and read from their own output; the target records the paths. The product assemblies have no types yet, so these rules hold vacuously for now; `InspectionTests` makes sure nothing is skipped (exactly the §3 projects, references seen for OS-neutral, Windows-only and tool projects, every src assembly loaded).
- **Fixtures**, used only by the negative tests: `Fixtures/*.cs` holds deliberate API violations in `LangSwitcher.Architecture.Tests.Fixtures.*` namespaces, each next to a clean type that must not be reported; `Fixtures/ProjectGraph` is a mini-repository of project files with deliberate reference violations (each file states its own) and allowed development-only packages, isolated from the repository's build settings and never built. The built-assembly checks use this test assembly itself, which references xUnit, ArchUnitNET and Mono.Cecil. The test project sets `AllowUnsafeBlocks` for the `[LibraryImport]` and pointer fixtures.
- **Decisions** (the open questions of the first pass, decided with the user's go-ahead on 2026-11-27):
  - **Runtime packages:** rules 2 and 4 are strict, like rule 1: Core and Platform.Windows depend on no project other than `Platform.Abstractions` (directly or transitively), no package and no plain assembly reference. Rules 6 and 7 only see an assembly's own IL, so a package in Core could do I/O, networking or threading unseen; Platform.Windows sees every keystroke, and a runtime dependency there affects AOT, licensing and the supply chain. A runtime package in either needs an ADR. Rule 3 allows packages ("among product projects").
  - **Development-only packages** (`PrivateAssets="all"`, which NuGet writes for analyzers and source generators such as CsWin32) add no dependency to the built assembly and are not counted by rules 1, 2 and 4. As a backstop, `BuiltReferenceRules` checks the built Platform.Abstractions and Core: they reference only the .NET shared framework (and Core also Platform.Abstractions). This also catches a reference added by a package's build targets, which evaluation cannot see. Platform.Windows has no such backstop, because its framework (net10.0-windows) cannot be listed from a net10.0 test.
  - **Rule 5** covers the product (`src`) projects. Tools follow the §3 graph (they reference `LanguagePacks`; `LayoutMapDump` references `Platform.Windows`) and rule 9; test projects reference their subjects (001) and are not checked.
  - **Rule 6, file system:** the BCL file-system entry points listed in `Rules/ApiRules.cs` (`File`, `Directory`, `FileStream`, `Path`, `StreamReader`/`StreamWriter`, `ZipFile`, `System.IO.Enumeration`, …); in-memory streams stay allowed. **Threads:** `Thread`, `ThreadPool`, `System.Threading.Timer`, `System.Timers`, `Parallel`, `TaskFactory`, `Task.Run`, `Task.Start`, because Core has no threads of its own (§3, §4.1); `TimeProvider` (004) is not affected.
  - **Rule 6, extended** (§3 "no I/O, no OS calls", ADR-0011): Core makes no OS calls that bypass P/Invoke (`NativeLibrary`, `Marshal`, `Process`, any `Microsoft.Win32.*`, `Windows.*` or `System.Windows.*` type, not only in signatures) and writes no console, trace or telemetry output (`Console`, `Trace`, `TraceSource`, `System.Diagnostics.Tracing`, `System.Diagnostics.Metrics`, `Activity`/`ActivitySource`, `DiagnosticSource`). Core holds the typed text; it reports diagnostics only through `IDiagnosticsSink` (004). `Debug.Assert` and the managed-only `MemoryMarshal`/`CollectionsMarshal` stay allowed.
  - **Rule 8, extended** to every way a native handle can leak ("no HWND/HKL/VK"): besides `IntPtr`/`nint` and the Windows namespaces, also `UIntPtr`/`nuint`, pointers, function pointers and `System.Runtime.InteropServices.*` types (`SafeHandle`, `HandleRef`, `CLong`, `NFloat`, …). It covers externally visible types (nested ones only inside visible types): base types, interfaces, generic constraints and the types of public, protected and protected internal members, including generic arguments, arrays and by-ref. Attributes and modifiers (the `InAttribute` of an `in` parameter) are not part of a signature; a delegate's runtime `(object, IntPtr)` constructor is exempt.
- **Positive tests observed failing on real violations, then reverted:** a package added only through `src/Directory.Build.props` (rule 1), Core → Platform.Fake (rules 2, 3, 5), Platform.Windows → Core (4), a runtime package in Platform.Windows while a development-only one passed (4), a build-only EvalHarness → Platform.Windows reference (9), `HttpClient` in `App` (7), `HttpClient`, `IntPtr`, `[DllImport]`, `Thread`, `File` and a memory-mapped file in Core (6, 7, 8), `Console`, `NativeLibrary`, `nuint` and `SafeHandle` in Core (6 extended, 8), and a runtime library used by Core through a `PrivateAssets="all"` package, which passed the project graph and failed the built-assembly check (1/2 backstop).
- The tests run one at a time (`[assembly: Parallelization(Mode = ParallelMode.None)]`) because ArchUnitNET keeps static caches.
- Test counts on Linux: 41 in `LangSwitcher.Architecture.Tests` (the smoke test of 001 included), 48 in the solution (8 test projects run; the 3 Windows-only ones are not test projects on Linux, ADR-0020).
