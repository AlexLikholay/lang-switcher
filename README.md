# Lang Switcher

[![CI](https://github.com/AlexLikholay/lang-switcher/actions/workflows/ci.yml/badge.svg?branch=master)](https://github.com/AlexLikholay/lang-switcher/actions/workflows/ci.yml?query=branch%3Amaster)

Open-source (Apache-2.0) Windows background app that detects words typed in the wrong keyboard layout (English / Russian / Ukrainian) and converts them — `ghbdtn` → `привет`, `руддщ` → `hello` — switching the layout when appropriate. A safer successor to the Punto Switcher idea: **when unsure, it does nothing.**

- Offline, no telemetry; typed text is never stored.
- Manual conversion: double Right Ctrl (cycles through candidates); right after a correction, one Backspace deletes its Space and a second one undoes it.
- User dictionary and exceptions with implicit learning.
- New languages via language packs.

## Documentation

- [Architecture](docs/ARCHITECTURE.md)
- [Architecture Decision Records](docs/adr/)
- [Domain glossary](CONTEXT.md)
- [Delivery roadmap](docs/plan/ROADMAP.md)

Status: implementation in progress (milestones M0 and M1 done: guardrails; runtime layout maps and their snapshots, the low-level keyboard hook, its input gate, the injector and the layout switch, and the engine's tracer slice in place; the composed app runs with `dotnet run --project src/LangSwitcher.App` and shows its tray icon (tickets 090, 091; packs in `packs\` next to it, else it runs Degraded); the UI Automation and layout-switching spikes measured; M2 under way: the engine runs end to end on a deterministic fake platform on Linux; its token buffer follows the focus, keeps the previous token and reads each token's edges per layout).

## Building

Requires the .NET 10 SDK.

```
dotnet build -warnaserror
dotnet test
```
