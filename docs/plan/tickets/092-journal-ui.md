# 092 — Correction journal window [win]

| Field | Value |
|---|---|
| Milestone | M7 — App, UI, onboarding |
| Environment | `windows-local` |
| Size | S |
| Status | Todo |
| Blocked by | 085, 091 |
| Blocks | 104 |

## Goal
Show the last 20 corrections with **Undo** and **Never like this** (ARCHITECTURE §10).

## Scope
**In**
- Window listing the in-memory journal (as-typed → result, language direction, time); nothing is persisted.
- **Never like this** → exception (source `manual`) via the engine.
- **Undo** from the journal per ADR-0028: enabled only when UIA verification confirms the corrected text is still immediately before the caret in the same focus context; it then restores the as-typed text (an exception only under the rule of undos, ADR-0043). Otherwise disabled; only **Never like this** is offered.
- **From 026:** `Engine.Journal` (internal `CorrectionJournal`, capacity 20, oldest first, in memory only) gives `CorrectionJournalEntry` records: time, focus context, source layout, target language and layout, whether the switch was confirmed, the as-typed text, the text, the boundary. Entries hold typed content: never log them (their `ToString` shows lengths only). There is no read model or event for a UI yet, and no undo or "never like this" entries (027).
- **From 027:** `CorrectionJournalEntry` now also holds `SourceLanguage`, `UndoExceptions` (what "Never like this" records: core keys, from, to, one for each language of the text's layouts) and `IsUndo`. An undo is journalled as an entry of its own (`IsUndo`; `AsTyped` is the correction's text it took back, `Text` the as-typed text it restored, `TargetLayout` the layout it switched back to, `UndoExceptions` empty). Journal Undo (ADR-0028) can build its plan as `Engine.UndoAsync` does.
- **From 029:** a selection's conversion is not journalled (decision of 2026-12-04).
- **From 028:** the journal also records manual conversions (`CorrectionJournalEntry.IsManual`, the text a conversion cycle ended on in place of the text before its first press, no undo exceptions); decide what Undo and "never like this" mean for them (ADR-0028 speaks of corrections).

- **From ADR-0035 (2026-12-08):** two tabs, *Layout* and *Typos*, by `CorrectionJournalEntry.Kind` (085); a
  combined correction is a typo entry. "Never like this" on a typo entry records a typo exception (085), on a layout
  entry the exceptions it records today.

- **From 085 (2026-12-15):** `CorrectionJournalEntry.Kind` tells the tabs; a typo entry has `TypoException` (the as-typed core and its language). Manual conversions that kept a typo text and accepted typo hints are typo entries with `IsManual`. "Never like this" is `Engine.NeverLikeThis(entry)` (internal, an engine input from any thread): a typo entry (a combined one included, decision of the user 2026-12-15) records its typo exception, a layout entry its `UndoExceptions`, each with source `manual`; an undo entry records nothing. There is still no read model or change event of the journal for a UI.

- **From 091 (2026-12-19):** the menu's item is there, disabled (`TrayApplication.axaml`): bind a command. The app has no window yet; the lifetime shuts down only explicitly (`TrayUi`), so a window may close freely and must be released then (no field keeps it). `AppTrayHost.IsTray` takes every Avalonia window of the process for the tray's menu: the language shown stays the last app's while the journal is in front. Texts go into `TextKey` and the three `Strings*.resx`.

- **From 033 (2026-12-20, ADR-0043):** an undo records no exception by default, so **Never like this** here is the only way to forbid an unwanted conversion at once. An undo from the journal must follow the same rule: it counts for the rule of undos (`Engine.CountUndo`) and removes the correction's label, nothing more.

**Out:** tray (091).

## References
ARCHITECTURE §10; ADR-0008, ADR-0011, ADR-0014, ADR-0028.

## Projects and interfaces
`App` (journal view), `App.Tests`.

## Acceptance criteria
- [ ] Shows exactly the engine's last 20 corrections, newest first.
- [ ] **Never like this** creates an exception; the same key sequence is not converted afterwards (E2E).
- [ ] **Undo** per ADR-0028: enabled and restoring the text when verification confirms it is right before the caret; disabled when the caret moved, the focus changed, or verification is unavailable (a test for each case).
- [ ] Closing the window releases it (memory check).
- [ ] All strings localised (en/ru/uk).

## Test plan
`App.Tests` view-model tests; `RequiresDesktop` E2E for "Never like this" and Undo.

## Definition of Done (CLAUDE.md)
- [ ] Acceptance criteria restated, tests listed, task list created
- [ ] Tests written first and observed failing for the right reason
- [ ] Smallest change that makes them pass
- [ ] `dotnet build -warnaserror` and `dotnet test` fully green on Windows incl. `RequiresDesktop`
- [ ] EvalHarness gates: n/a
- [ ] Self-review against this ticket, ARCHITECTURE and CLAUDE.md; no dead code or untracked TODOs
- [ ] Docs updated (ADR if needed, ticket status, ROADMAP board); commit message references `#092`
- [ ] Report: what was done, test counts, deferred items, open questions
