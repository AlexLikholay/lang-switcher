# 087 — Typo hint in the tray [win]

| Field | Value |
|---|---|
| Milestone | M9 — Typo correction |
| Environment | `windows-local` |
| Size | S |
| Status | Todo |
| Blocked by | 085, 091 |
| Blocks | 098, 104 |

## Goal
The user sees that a typo hint is pending, and what it suggests, without anything near the caret (ADR-0035).

## Scope
**In**
- The tray icon's hint state while `Engine.TypoHintChanged` reports a hint, over the language and engine-state icons
  of 091; back when it ends.
- Tooltip `as-typed → suggestion` (localised wording around the words). With *hide hint text* set, a generic text only.
- No balloon, toast or sound for a hint. The correction feedback of 091 (flash, optional sound) applies to automatic
  typo corrections like any correction.
- **Privacy sentinel** (090's E2E test) extended: hints, an automatic typo correction, its undo and an accepted fix
  leave nothing on disk but the typo exceptions the test created.

- **From 085 (2026-12-15):** subscribe to `Engine.TypoHintChanged` (`EventHandler<TypoHint?>`, raised on the engine thread: marshal to the UI thread, return at once): a `TypoHint` (`AsTyped`, `Suggestion`, `Language`, the language possibly null) while a hint is pending, `null` when it ends (also when the engine stops). It holds typed content: never log it (its `ToString` prints lengths only); the tooltip shows `AsTyped → Suggestion` unless *hide hint text* is set. A tray action "accept" calls `Engine.AcceptTypoFix()` (any thread); note that the tray click itself is a buffer reset trigger only once the engine sees it as one (a mouse button down ends the hint), so accept from the tray menu needs a design where the click does not end the hint first, or accept stays on the hotkeys.

- **From 091 (2026-12-19):** `TrayViewModel` reads everything anew on the UI thread (`ITrayHost.Changed`): add the hint to `ITrayHost` and `TrayIconLook`, its picture to `TrayIconDrawing`/`TrayIconPalette`. Windows cuts a tooltip at 127 characters. Avalonia names the menu's window after the tooltip, in memory only. A right click on the icon is a mouse button down, so it ends the hint before the menu opens.

**Out:** settings pages (093–096).

## References
ARCHITECTURE §9, §10; ADR-0011, ADR-0027, ADR-0035; tickets 085, 090, 091.

## Projects and interfaces
`App` (tray view model, resources), `App.Tests`, `LangSwitcher.E2E.Tests`.

## Acceptance criteria
- [ ] View-model tests: a hint shows the hint icon and the tooltip text; *hide hint text* hides it; the end of the hint
      restores the icon.
- [ ] Resource keys in en, ru and uk.
- [ ] The extended sentinel test is green.
- [ ] Manual: the hint icon is legible on light and dark taskbars.

## Test plan
`App.Tests` (view models, resources); E2E sentinel test; manual checklist.

## Definition of Done (CLAUDE.md)
- [ ] Acceptance criteria restated, tests listed, task list created
- [ ] Tests written first and observed failing for the right reason
- [ ] Smallest change that makes them pass
- [ ] `dotnet build -warnaserror` and `dotnet test` fully green on Windows incl. `RequiresDesktop`
- [ ] EvalHarness gates: n/a
- [ ] Self-review against this ticket, ARCHITECTURE and CLAUDE.md; no dead code or untracked TODOs
- [ ] Docs updated (ARCHITECTURE §10, RISKS R18, ticket status, ROADMAP board); commit message references `#087`
- [ ] Report: test counts, deferred items, open questions
