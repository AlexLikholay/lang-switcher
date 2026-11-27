# ADR-0020: Solution additions, test infrastructure and test categories

Status: Accepted · 2026-11-27 (planning session)

## Context
ARCHITECTURE §3 lists the product projects but not what is needed to test them. Core tests and EvalHarness need a fake platform. Linux CI cannot call `ToUnicodeEx`, yet Core must render key sequences through real layout maps. Tools need their own tests. The only networked component (update checker, ADR-0017) has no home. Platform.Windows integration tests install global hooks and inject real input, which needs an interactive desktop that a hosted CI runner may not provide.

## Decision
- **New projects**
  - `src/LangSwitcher.Platform.Fake` — fake implementations of every `Platform.Abstractions` port, an in-memory text surface (caret, selection; applies backspaces and text), a keystroke-script builder (text → key sequence through a layout map) and the layout-map snapshot format. References `Platform.Abstractions` only. Used by tests, EvalHarness and tools; never referenced by `App`.
  - `src/LangSwitcher.Updates` — the isolated update checker. The only assembly allowed to use network APIs. Referenced only by `App`.
  - `tools/LayoutMapDump` (Windows-only) — writes **layout-map snapshots** `data/layouts/<KLID>.json` from `ToUnicodeEx`. Snapshots are test/tool data only; the product still builds layout maps at runtime (ADR-0003 unchanged).
  - Test projects: `LangSwitcher.Architecture.Tests`, `LangSwitcher.Platform.Fake.Tests`, `LangPackBuilder.Tests`, `EvalHarness.Tests`, `LangSwitcher.Updates.Tests`, `LangSwitcher.App.Tests` (Windows), `LangSwitcher.E2E.Tests` (Windows; real hook + real engine against a test window).
- **Committed data:** `data/layouts/` (snapshots), `data/eval/` (authored evaluation sets, ADR-0023), `data/perf/baseline.json` (ADR-0023).
- **Test stack:** xUnit v3; built-in assertions or another permissively licensed library (not FluentAssertions ≥ 8, which is commercially licensed); NetArchTest or ArchUnitNET for architecture rules.
- **Test categories**
  - *Windows-only test projects* (TFM `net10.0-windows`) are not test projects on non-Windows hosts (`IsTestProject=false` when `$(OS) != Windows_NT`), so `dotnet test` stays green on Linux and runs everything on Windows.
  - `RequiresDesktop` trait — tests that install global hooks or inject input. Always run on Windows locally (unlocked session, hands off keyboard and mouse while they run) and mandatory in the Definition of Done of `[win]` tickets. CI runs them only if the hosted runner provides an interactive desktop (determined in ticket 011); otherwise CI excludes them by filter, and the workflow documents it.
- AOT/trim analyzers are enabled for all `src` projects from the start; the App publish mode is decided by measurement (ticket 100).

## Consequences
- Core and EvalHarness run on Linux against real layout data captured from Windows.
- Snapshots must be re-captured when Windows layouts change (rare); `LayoutMapDump` is their only producer.
- Architecture tests also enforce: `App` does not reference `Platform.Fake`; only `Updates` uses `System.Net.*`.
