# 113 — Several short words before the corrected word [cloud]

| Field | Value |
|---|---|
| Milestone | M7 — App, UI, onboarding |
| Environment | `cloud` |
| Size | M |
| Status | In progress |
| Blocked by | 108, 112 |
| Blocks | 104 |

## Goal
With the retroactive pair on, every short word right before the corrected word converts with it: `z d vfufpbyt␣` → `я в магазине␣`.
Today the pair takes one word: `z в магазине` (the user's manual round, 2026-12-23).

## Found on the real packs (2026-12-23, replayed by EvalHarness, US, Russian and Ukrainian installed, pair on)
The buffer keeps one previous token, so the words before it are out of reach:

| Typed on US | Now | Meant |
|---|---|---|
| `z d vfufpbyt␣` | `z в магазине␣` | `я в магазине␣` |
| `z yt gjqle␣` | `z не пойду␣` | `я не пойду␣` |
| `z yt pyf.␣` | `z не знаю␣` | `я не знаю␣` |
| `yt d rehct␣` | `yt в курсе␣` | `не в курсе␣` |
| `nj z yt pyf.␣` | `nj z не знаю␣` | `то я не знаю␣` |
| `zr nb cghfdb␣` | `zr ти справи␣` | `як ти справи␣` |
| `ns yt pyftim␣` | `ns не знаешь␣` | `ты не знаешь␣` (`ns` is an en word: 112) |

Words after a corrected one are no such case: the layout is switched by then, unless the language was left open and US kept.

## Scope
**In**
- Collect such phrases in ru, uk and en (short-word runs of the corpora by frequency), and measure how many short words each length of
  run wins back and what it gets wrong.
- A new ADR (amends ADR-0006), accepted by the user before code: how many short words, that each meets the pair's conditions and all go
  in the long word's direction, and what happens where one of them does not (proposed: the run stops there; the words nearer to the
  long one still convert).
- The buffer keeps the run (same focus, single Spaces, no reset); the plan replaces it whole; undo and the third Backspace restore or
  delete it whole; the journal shows it as one entry.

**Out:** short words alone, with no long word after them (ADR-0006, 0049); a short word typed after a deletion (114).

- **From 112 (ADR-0056):** `ns` was never an en word (only `NS`); `ты` lost the pair's Margin to `ті`, and `ns yt pyftim` needs only the
  longer run now. A short word that is an English word (`vs`, `db`) gives way only at a sentence start (`Token.SentenceStart`), so of a run
  only its first word can. For the first word of a field `Convert.Otherwise` holds the conversion without it: a run needs the same.

## To ask the user before code
- The longest run (proposed: 3 short words).
- A short word of one language against the context: after a Russian word, `s vfvf␣` gives `s мама␣`, not `і мама␣`, since the history
  already names Russian, where `s` is `ы` (ADR-0055 decision 4: the short word tells the language only where the history does not). The
  user met it in the round (point 2.4). Keep it, or let the short word win?

## References
ADR-0006, 0043, 0045, 0048, 0050, 0051, 0055; ARCHITECTURE §5.3, §5.4 step 9, §5.5; CONTEXT: previous token, retroactive pair
correction; tickets 030, 037, 108. 098's note on Notepad's autocorrect: a plan with a Space inside its text can be changed by it, and
longer runs have more of them.

## Projects and interfaces
`Core` (`TokenBuffer`, `DecisionPolicy`, `Engine`, undo and journal), `EvalHarness` (`Replay`, the `pair` set), golden suite.

## Acceptance criteria
- [ ] The ADR, accepted by the user, with the measurement.
- [ ] The table's rows convert as meant with the pair on and the real packs (`ns` as 112 decides); nothing changes with the pair off.
- [ ] Two Backspaces restore the whole run, a third deletes it whole where the option is on.
- [ ] A click, another boundary or a focus change inside the run ends it; an English short word in it stays (`I`, `a`, `to`).
- [ ] EvalHarness: `pair` false positives and wrong short words within ADR-0023's targets, before and after per direction.

## Test plan
Core tests and golden streams on the fake platform; regression cases on the real packs; EvalHarness gate split.

## Definition of Done (CLAUDE.md)
- [ ] Acceptance criteria restated, tests listed, task list created
- [ ] Tests written first and observed failing for the right reason
- [ ] Smallest change that makes them pass
- [ ] `dotnet build -warnaserror` and `dotnet test` fully green
- [ ] EvalHarness gates
- [ ] Self-review against this ticket, ARCHITECTURE and CLAUDE.md; no dead code or untracked TODOs
- [ ] Docs updated; commit message references `#113`
- [ ] Report: what was done, test counts, deferred items, open questions
