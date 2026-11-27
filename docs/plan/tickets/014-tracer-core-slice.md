# 014 — Tracer Core slice [cloud]

| Field | Value |
|---|---|
| Milestone | M1 — Tracer bullet & technical spikes |
| Environment | `cloud` |
| Size | M |
| Status | Todo |
| Blocked by | 004, 010 |
| Blocks | 015, 020, 021 |

## Goal
The thinnest real Core path: key sequence → render → tiny-lexicon decision → `ReplacementPlan`, running in the single-threaded engine actor loop. M2 thickens this; nothing here is throwaway.

## Scope
**In**
- Minimal token buffer: printable keys append, Backspace pops, any other key resets.
- `Render(K, LayoutMap)`.
- Engine actor loop: consumes `Channel<EngineInput>` on one thread; awaited port calls resume on that thread (single-threaded continuation context).
- Tracer decision policy: convert iff `Render(K, Lc)` is not in the current language's lexicon and exactly one other layout's rendering is in its lexicon; else `NoAction`.
- Tests load layout-map snapshots (010) and use an in-test lexicon.

**Out:** segmentation, filters, veto thresholds, scoring, context (M2); any hard-coded dictionary in product code (the tracer's tiny dictionary lives in the 015 composition).

## References
ARCHITECTURE §5.3, §5.4 (subset), §15; ADR-0003, ADR-0004, ADR-0016.

## Projects and interfaces
`Core` (buffer, render, engine loop, decision policy), `Core.Tests`; uses `Platform.Fake` snapshot reader.

## Acceptance criteria
- [ ] Golden: US-layout keys `ghbdtn` + Space with lexicon {ru: привет, en: hello} → `Convert(ru)`, plan = 6 backspaces + `привет` + Space.
- [ ] Golden: Russian-layout keys `руддщ` + Space → `Convert(en)` with `hello`.
- [ ] Golden (forbidden): `hello` + Space in US → `NoAction`.
- [ ] `ghbdtnn` + Backspace + Space still converts.
- [ ] All engine work and awaited continuations run on the engine thread (asserted).
- [ ] Runs on Linux.

## Test plan
Unit tests (buffer, render with snapshots), replayed keystroke streams through the loop with stub ports, the golden pairs above.

## Definition of Done (CLAUDE.md)
- [ ] Acceptance criteria restated, tests listed, task list created
- [ ] Tests written first and observed failing for the right reason
- [ ] Smallest change that makes them pass
- [ ] `dotnet build -warnaserror` and `dotnet test` fully green (no skipped tests)
- [ ] EvalHarness gates: n/a (EvalHarness arrives in 050); golden pairs green
- [ ] Self-review against this ticket, ARCHITECTURE and CLAUDE.md; no dead code or untracked TODOs
- [ ] Docs updated (ticket status, ROADMAP board); commit message references `#014`
- [ ] Report: what was done, test counts, deferred items, open questions
