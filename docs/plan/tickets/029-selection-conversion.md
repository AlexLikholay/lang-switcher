# 029 — Selection conversion (Core) [cloud]

| Field | Value |
|---|---|
| Milestone | M2 — Core on the fake platform + golden pairs |
| Environment | `cloud` |
| Size | S |
| Status | Todo |
| Blocked by | 028 |
| Blocks | 072 |

## Goal
Manual conversion of a UIA-reported (or clipboard-obtained) selection, per ADR-0025.

## Scope
**In**
- Triggered by the manual hotkey when `ISelectionReader` returns a non-empty selection within its timeout (and by the explicit "convert selection" hotkey through `IClipboardBridge`).
- Per word: detect the source layout by script (Cyrillic: letters unique to ru or uk, else the current or last manual layout of that script) and recover its key sequence via the inverse layout map.
- Each press converts the whole selection to the next target language; words already in the target's script stay; non-letters are preserved; the last step returns to the original.
- A documented maximum selection length; longer selections are ignored (fail-safe).
- Plan types over the selection; layout switches as in 028.
- **From 020:** `FakeTextSurface.Select(start, length)` sets the selection that `FakeSelectionReader` and `FakeClipboardBridge` read (each with `Delay` and an availability switch); a plan typed over the selection replaces it.

**Out:** UIA/clipboard implementation (072).

## References
ARCHITECTURE §5.6; ADR-0014, ADR-0025.

## Projects and interfaces
`Core` (selection converter), `Core.Tests` with `FakeSelectionReader` / `FakeClipboardBridge`.

## Acceptance criteria
- [ ] `ghbdtn vbh` → `привет мир`; `руддщ цщкдв` → `hello world`.
- [ ] `привіт` (uk-only letter) → en `ghbdsn`.
- [ ] `hello мир` converted to ru → `руддщ мир` (Cyrillic word unchanged).
- [ ] Punctuation, digits and line breaks are preserved.
- [ ] Cycling returns exactly the original selection.
- [ ] Over-long selection → no change.

## Test plan
Unit tests and fake-platform streams; golden pairs above.

## Definition of Done (CLAUDE.md)
- [ ] Acceptance criteria restated, tests listed, task list created
- [ ] Tests written first and observed failing for the right reason
- [ ] Smallest change that makes them pass
- [ ] `dotnet build -warnaserror` and `dotnet test` fully green (no skipped tests)
- [ ] EvalHarness gates: n/a (EvalHarness arrives in 050)
- [ ] Self-review against this ticket, ARCHITECTURE and CLAUDE.md; no dead code or untracked TODOs
- [ ] Docs updated (ticket status, ROADMAP board); commit message references `#029`
- [ ] Report: what was done, test counts, deferred items, open questions
