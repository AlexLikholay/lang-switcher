# 087 — Typo hint in the tray [win]

| Field | Value |
|---|---|
| Milestone | M9 — Typo correction |
| Environment | `windows-local` |
| Size | S |
| Status | Done |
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
ARCHITECTURE §9, §10; ADR-0011, ADR-0027, ADR-0035, ADR-0046; tickets 085, 090, 091.

## Projects and interfaces
`App` (tray view model, resources), `App.Tests`, `LangSwitcher.E2E.Tests`.

## Acceptance criteria
- [x] View-model tests: a hint shows the hint icon and the tooltip text; *hide hint text* hides it; the end of the hint
      restores the icon. `TrayViewModelTests`; the pictures `TrayIconImagesTests`.
- [x] Resource keys in en, ru and uk. `UiTextsTests`.
- [x] The extended sentinel test is green. `PrivacySentinelTests` (hints, the automatic correction and its undo, the tooltip).
- [x] Manual: the hint icon is legible on light and dark taskbars. With the user, 2026-12-20 (below).

## Test plan
`App.Tests` (view models, resources); E2E sentinel test; manual checklist.

## Definition of Done (CLAUDE.md)
- [x] Acceptance criteria restated, tests listed, task list created
- [x] Tests written first and observed failing for the right reason
- [x] Smallest change that makes them pass
- [x] `dotnet build -warnaserror` and `dotnet test` fully green on Windows incl. `RequiresDesktop`
- [x] EvalHarness gates: n/a
- [x] Self-review against this ticket, ARCHITECTURE and CLAUDE.md; no dead code or untracked TODOs
- [x] Docs updated (ARCHITECTURE §10, RISKS R18, ticket status, ROADMAP board); commit message references `#087`
- [x] Report: test counts, deferred items, open questions

## Implementation notes (2026-12-20)
- **Found before the code: Windows keeps tray tooltips in the registry**, where ADR-0035's words in the tooltip would be typed
  content on disk (ADR-0027). Measured on Windows 11 26H2 (build 26300) with a probe's icon: `InitialTooltip` is the tooltip
  an icon was first added with; a change, the removal and a second adding left it. Windows 10's `IconStreams` hold a tooltip
  too, the first or the last is not known. **Decision of the user:** the words only on Windows 11 22H2 (build 22621) and
  later, elsewhere the generic text (ADR-0046). The icon's first tooltip never has a hint.
- **Design** (ARCHITECTURE §10): `ITrayHost.TypoHint` and `CanToolTipHoldTypedText`; `AppTrayHost` keeps the hint the engine
  published last and raises `Changed`; `TrayIconLook.HasHint`, an orange tile with a wavy line (`TrayIconPalette`,
  `TrayIconDrawing`); `TrayViewModel` shows the hint in place of the state and layout lines, each word cut to 40 characters;
  texts `TooltipTypoHint`, `TooltipTypoHintWithoutWords`.
- **Accepting a hint stays on the hotkeys:** the click that opens the tray's menu ends the hint (085's and 091's notes).
- **Manual round** (Notepad, real packs of CI run 50626708061, Release): the icon, its tooltip, the end with the next word,
  acceptance with double Right Ctrl, the end with a click, light and dark theme: the user confirmed that all of it works.
  Afterwards neither the registry nor the app's data directory held the words typed.
- **Tests:** App.Tests 191 → 204; E2E.Tests 37 → 40; 4428 in 11 projects (4412 before), none failed or skipped, on the dev
  machine. The view-model, picture and resource tests failed first on stubs (15 failures). The E2E tests were written after
  the code and not checked by mutations; `AHintInTheTooltip_…` prints how many registry values hold the app's ordinary
  tooltip (8 on the dev machine), which shows that its search finds what Windows keeps.
- **Stability self-check** (`docs/TEST-STABILITY.md` §1):
  - *Start before subscribe:* a hint published before the tray subscribed is not shown, safe (the next one is); the tests
    subscribe before they type.
  - *Published is not idle:* the undo waits for undo pending, as 090's; `AHintInTheTooltip_…` types again until a hint was
    accepted, as the app in a process of its own cannot tell when it follows the window.
  - *Timing bounds run alone:* E2E.Tests run `Alone`; its one second before the registry is read is no bound: a slower
    Windows could only hide a finding, never fail the test.
  - *Fakes keep their own time:* the flash runs on `FakeTimeProvider`.
  - *Cold first paths:* the sessions warm the first text read (090).
  - *Leave the session as found:* the session switches the layout back; the app's process is stopped.
  - *Failures name their cause:* the waits print the session's state; a registry finding names the value, not its content.
  - *Allocation counts, build residue, spread repeats, record before publish:* not applicable.
- **Repeated runs** (`docs/TEST-STABILITY.md` §2), at `b7a83fa`, 50 on `windows-latest` each, 0 failures: `App.Tests` whole
  ([50640426831](https://github.com/AlexLikholay/lang-switcher/actions/runs/50640426831)); `PrivacySentinelTests` ([50640437269](https://github.com/AlexLikholay/lang-switcher/actions/runs/50640437269)).
- **CI:** [run 50640416824](https://github.com/AlexLikholay/lang-switcher/actions/runs/50640416824) (push) on `b7a83fa`: every job green (both test jobs, packs, five quality gates,
  perf gate); on `windows-latest` 4428 tests in 11 projects, on `ubuntu-latest` 3506 in 8, none failed or skipped.
- **Open for later tickets:** 104 (the tooltip on Windows 10, noted there).
