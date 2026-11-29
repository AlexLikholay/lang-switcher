# 015 — Tracer bullet end-to-end in Notepad [win]

| Field | Value |
|---|---|
| Milestone | M1 — Tracer bullet & technical spikes |
| Environment | `windows-local` |
| Size | M |
| Status | Todo |
| Blocked by | 010, 011, 012, 013, 014 |
| Blocks | 090 |

## Goal
Real hook + gate + engine + injector + layout switch: typing `ghbdtn␣` in Notepad yields `привет␣` and switches the layout to Russian. This retires the integration risks early.

## Scope
**In**
- Minimal headless `App` host (no Avalonia yet): hook thread, engine thread, wiring of 010–014.
- Tracer-only rules, removed in 090: a hard-coded lexicon of ≤ 20 words; a **process allowlist containing only `notepad.exe`** (foreground process name), where the focused document is treated as `NotPassword`; everywhere else the engine is unarmed.
- Content-free latency logging: hook callback, decision, injection, switch confirmation.
- `tests/LangSwitcher.E2E.Tests` (`RequiresDesktop`): starts the host against a test window whose process is allowlisted through test configuration.

- **From 012:** the gate reports how long each closing held its keys (`KeyboardHookMetric.GateClosed`, content-free): the boundary delay to log. A boundary typed while an earlier one is held is held in turn (its own `BoundaryHeld`), so `ghbdtn rfr␣` typed fast gives the engine two closings, in order.
- **From 013:** wire `new WindowsTextInjector(source)` to the `WindowsKeyboardSource`: the correction is `ApplyAsync(plan, epoch)`, then `WindowsLayoutService.SwitchToAsync(target, 50 ms)`, then `OpenGate(epoch, ReplayClosingKey: false, target)`; a `NotInserted` result (the platform refused: foreign input during the hold, another foreground window, Ctrl/Alt/Win down, a later closing) opens with `ReplayClosingKey: true`. Inject under the second closing only after opening the first. Measured in a test window: `ApplyAsync` 2–4 ms for `привет␣`, the switch confirmed after 1–4 ms. A switch request moves every thread of the target's process (also the test process): E2E tests restore the layout by a request, not by `ActivateKeyboardLayout` alone. On the dev machine Russian is installed under Russian (Ukraine): its id is `2000:00000419`.
- **From 014:** the engine is `new Engine(source, layoutService, injector, lexicons)`; the host calls `Run(token)` on a thread it creates for the engine. `Run` returns when the token is cancelled or the source's events end (dispose the source), and rethrows a fault: the gate watchdog then replays what is held. The engine already does the 013 sequence above (inject under the epoch, switch on `Applied`, open without the closing key; otherwise open with it), and decides closings one at a time, in order. It publishes no gate arming yet (026, 031): the tracer host arms the source itself, by its allowlist rule. The tracer lexicon is an `ILexiconProvider` of the host's; a language without words has no pack, and the engine stays silent for its layouts. The engine reads `ILayoutService.Current` at each held boundary as the layout the token was typed in; a user's switch mid-word is not reported until 073. Fault injection for the watchdog criterion: e.g. a lexicon provider that throws ends `Run`.

**Out:** UI, UIA verification, profiles, packs, user data.

## References
ARCHITECTURE §4.1, §5, §5.5; ADR-0002, ADR-0004, ADR-0008, ADR-0009, ADR-0016, ADR-0021.

## Projects and interfaces
`App` (temporary host), `E2E.Tests`; consumes all M1 implementations.

## Acceptance criteria
- [ ] E2E: `ghbdtn␣` → `привет␣`; `hello␣` unchanged; `ghbdtn rfr␣` typed fast → `привет как␣` with the layout ending in Russian.
- [ ] E2E: killing the engine loop (fault injection) → typing still reaches the window (gate watchdog), no stuck keys.
- [ ] Manual (Notepad, Windows 11): the same three cases; in another application nothing changes. Result recorded in this ticket.
- [ ] Measurements recorded here and in RISKS: hook callback p99, decision time, boundary delay p95 (target < 50 ms without UIA).

## Test plan
`RequiresDesktop` E2E tests; manual checklist in Notepad; measurements. Golden pairs above.

## Definition of Done (CLAUDE.md)
- [ ] Acceptance criteria restated, tests listed, task list created
- [ ] Tests written first and observed failing for the right reason
- [ ] Smallest change that makes them pass
- [ ] `dotnet build -warnaserror` and `dotnet test` fully green on Windows incl. `RequiresDesktop`
- [ ] EvalHarness gates: n/a (EvalHarness arrives in 050)
- [ ] Self-review against this ticket, ARCHITECTURE and CLAUDE.md; tracer-only rules clearly marked and tracked by 090
- [ ] Docs updated (RISKS measurements, ticket status, ROADMAP board); commit message references `#015`
- [ ] Report: what was done, test counts, measurements, deferred items, open questions
