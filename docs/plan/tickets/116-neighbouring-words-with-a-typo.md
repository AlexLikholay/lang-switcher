# 116 — A typo in one word keeps its neighbour from converting [cloud]

| Field | Value |
|---|---|
| Milestone | M9 — Typo correction |
| Environment | `cloud` |
| Size | M |
| Status | Todo |
| Blocked by | 083, 085, 113 |
| Blocks | 104 |

## Goal
A typo in one word of a phrase no longer leaves the other half in the wrong layout. The user types fast and mistypes often (manual
round of 2026-12-23): `lj,hbq` and `zr` stayed because the word itself, or the one after it, had a typo.

## Found on the real packs (2026-12-23, replayed by EvalHarness, US, Russian and Ukrainian installed, pair on)

| Typed on US | Mode `hint` (default) | Mode `auto` | Meant |
|---|---|---|---|
| `lj,hqb ltym␣` | `lj,hqb день␣` | `добрий день␣` | `добрий день␣` |
| `lj,bhq ltym␣`, `lj,hq ltym␣` | first word stays | first word stays | `добрий день␣` |
| `zr cghhfdb␣` | nothing | `zr справи␣` | `як справи␣` |
| `zr cghfbd␣` | nothing | nothing | `як справи␣` |

- **The pair never joins a typo correction.** `DecisionPolicy.WithPair` runs only for an exact layout conversion; `DecideTypo` returns its
  correction without it. So `zr` stays even where the long word is fixed by itself.
- **The next word's evidence is not used.** After `lj,hqb` the engine has a combined hint (`добрий`), which the next key ends. `ltym`
  then converts to Cyrillic, a strong sign that the word before it was meant so too, and nothing looks back.

## Scope
**In**
- *A:* a combined correction takes the short words before it along, as an exact conversion does (in number as 113 has it): made
  automatically, and by accepting a hint.
- *B:* a word left with a combined hint is corrected together with the next word, when that one converts exactly, in the same direction
  and right after it (same focus, one Space, nothing undone or deleted between).
- A new ADR (amends ADR-0006 and ADR-0035), accepted by the user before code, with the measurement of A and B apart: recall, wrong
  fixes, false positives. B needs a threshold set of its own between `combined.hint` and `combined.auto`.
- The plan replaces the whole phrase; undo and the third Backspace act on all of it; one journal entry of kind typo.
- EvalHarness: a mode that puts one typo into phrases typed in the wrong layout. Today every typo token is measured apart.

- **From 113 (ADR-0057):** the pair takes up to four short words: `DecisionPolicy.WithPair` over `TakesShortWord`, the words before the previous
  token from `TokenBuffer.Saved.Earlier`. The run stops at the first word that stays, so a mistyped word before the converted one ends it.

**Out:** which typos are found at all (117).

## To ask the user before code
- B in the mode `hint`: it changes a word the mode promises only to hint at. Proposed: in `auto` only; in `hint` the hint for the word before
  comes back after the second word converts, so that one press fixes it.
- Where B cannot choose between two fixes: leave the word (proposed), or change its layout and keep the typo (`добрйи день`)? The second is
  against ADR-0005 (dictionary words only) but leaves text the user can read.

## References
ADR-0005, 0006, 0035, 0050, 0051, 0055; ARCHITECTURE §5.4 step 9, §5.7; CONTEXT: typo hint, retroactive pair correction; tickets 083–085,
108, 113, 114.

## Projects and interfaces
`Core` (`DecisionPolicy`, `TokenBuffer`, `Engine`), `EvalHarness`, golden suite, `data/eval/regression`.

## Acceptance criteria
- [ ] The ADR, accepted by the user, with the measurement.
- [ ] `zr cghhfdb␣` → `як справи␣` in `auto` with the pair on; the short word stays with the pair off.
- [ ] `lj,bhq ltym␣` and `lj,hq ltym␣` as the ADR decides, per mode.
- [ ] Forbidden: an English or unknown word before a converted one stays (`config ltym␣`, a name, code), and a word with a typo exception.
- [ ] Undo restores the whole phrase and its layout.
- [ ] EvalHarness: every gate passes; the phrase mode reports recall and wrong fixes per direction.

## Test plan
Core tests and golden streams on the fake platform; regression cases on the real packs; EvalHarness gate split.

## Definition of Done (CLAUDE.md)
- [ ] Acceptance criteria restated, tests listed, task list created
- [ ] Tests written first and observed failing for the right reason
- [ ] Smallest change that makes them pass
- [ ] `dotnet build -warnaserror` and `dotnet test` fully green
- [ ] EvalHarness gates
- [ ] Self-review against this ticket, ARCHITECTURE and CLAUDE.md; no dead code or untracked TODOs
- [ ] Docs updated; commit message references `#116`
- [ ] Report: what was done, test counts, deferred items, open questions
