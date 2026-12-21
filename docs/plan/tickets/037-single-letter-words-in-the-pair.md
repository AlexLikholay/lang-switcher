# 037 — One-letter words in the retroactive pair [cloud]

| Field | Value |
|---|---|
| Milestone | M7 — App, UI, onboarding |
| Environment | `cloud` |
| Size | M |
| Status | Todo |
| Blocked by | 030, 035, 052 |
| Blocks | 039, 104 |

## Goal
With the retroactive pair on, a one-letter word before a corrected word is corrected with it: `z ljvf␣` gives
`я дома␣`, `d gfhrt␣` gives `в парке␣`. Today only the long word converts (`z дома`, `d парке`), found in 093's manual
round (2026-12-21) with the real packs. The user calls this a certain source of frustration. The pair converts short words
well in general: on the calibration split it corrected 17,807 short words en→ru with 1 wrong (`docs/eval/CALIBRATION.md`).

## Scope
**In**
- Reproduce both cases with the real packs, and find which rule stops the short word. Hypotheses, none checked:
  - the en lexicon (Hunspell `en_US`) lists every letter as a word, so the short word's as-typed form is "a valid word in
    the source language" (ADR-0006 (d), ARCHITECTURE §5.4 step 9);
  - the `pair` set's Evidence for one letter is too low;
  - the short word was unproved (ADR-0045) where the field started.
- Fix the cause found, in the pack or in the rule. Where the fix changes a decision recorded in ADR-0006, ADR-0036 or
  ADR-0045, propose a new ADR first and stop for the user's decision (CLAUDE.md).
- Forbidden cases beside the golden ones: `I am`, `a dog`, a lone letter, a one-letter word of the current language
  (`в`, `и`, `я` typed in Russian), and the reverse direction (`ш` → `i`, `ф` → `a`).

**Out:** a short word converted on its own (039); short words of 2 letters, unless the cause found is the same.

## References
ADR-0006, 0023, 0036, 0045; ARCHITECTURE §5.4 steps 2, 4 and 9; CONTEXT: short word, retroactive pair correction;
ticket 030.

## Projects and interfaces
`Core` (`DecisionPolicy`'s pair), possibly `LangPackBuilder` (en word forms) and the packs; golden suite; EvalHarness.

## Acceptance criteria
- [ ] The cause is named in the notes, with the reproduction.
- [ ] `z ljvf␣` → `я дома␣` and `d gfhrt␣` → `в парке␣` with the pair on and the real packs (golden cases); nothing
      changes with the pair off.
- [ ] The forbidden cases above stay as typed.
- [ ] EvalHarness: `pair` false positives and short words wrong within ADR-0023's targets; short words corrected per
      direction reported before and after.

## Test plan
Core tests and golden pairs on the fake platform with fixture lexicons; one golden set against the real packs;
EvalHarness gate split.

## Definition of Done (CLAUDE.md)
- [ ] Acceptance criteria restated, tests listed, task list created
- [ ] Tests written first and observed failing for the right reason
- [ ] Smallest change that makes them pass
- [ ] `dotnet build -warnaserror` and `dotnet test` fully green
- [ ] EvalHarness gates
- [ ] Self-review against this ticket, ARCHITECTURE and CLAUDE.md; no dead code or untracked TODOs
- [ ] Docs updated; commit message references `#037`
- [ ] Report: what was done, test counts, deferred items, open questions

## Implementation notes (2026-12-21)
- **Reproduced** on the real packs (SHA-256s of `docs/packs/README.md`), EvalHarness regression run with the pair on,
  en and ru installed: `z ljvf␣` → `z дома␣`, `d gfhrt␣` → `d парке␣`. Also: `ш руддщ␣` → `i hello␣` and `ф руддщ␣` →
  `a hello␣` on the Russian layout, two of the forbidden cases, convert today. With Ukrainian installed too, both golden
  cases end with US kept and no target language (`дома` is a word of ru and uk): a cause of its own.
- **Cause:** the en lexicon holds every Latin letter (Hunspell en_US lists them; `z` class 13, `d` 17), so condition (d)
  of ADR-0006 keeps the short word. uk holds `г`, `е`, `л`, `м`, `с`, `т`, `ц` beside its real one-letter words; ru holds
  only real ones.
- **Decisions of the user (2026-12-21):** fix it in the packs with a list of one-letter words per manifest (not en only,
  not a Core rule); forbid one-letter pairs into Latin text through an ADR. ADR-0047 proposed; waiting for acceptance
  before any code. The case with Ukrainian installed was the user's setup in 093's round: a ticket of its own is proposed.
