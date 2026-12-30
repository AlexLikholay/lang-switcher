# 140 — One letter that is a word of the other Cyrillic language: `ы` → `і`, `э` → `є` [win]

| Field | Value |
|---|---|
| Milestone | M7 — App, UI, onboarding |
| Environment | `win` |
| Size | S |
| Status | Todo |
| Blocked by | 137 |
| Blocks | 104 |

## Goal
`ы␣` typed on the Russian layout becomes `і␣`, and `э␣` becomes `є␣`. Wish of the user, 2026-12-30, on what 137 left. It blocks the release (104) by the user's decision: v1 offers all three languages at once.

## Found (2026-12-30, after 137)
- Uk on ru, the documents typed whole on the Russian layout (138): `ы` for `і` stays 362 times and `э` for `є` 324 times, 686 of the 4,042 words left. Ru on uk: `є` for `э` 34 times.
- `ы` and `э` are no words of the ru pack (ADR-0047's list). `є` is one of the uk pack, a common Ukrainian word.
- **Why they stay:** a token of one key is never decided. The gate holds a boundary from 2 printable keys on (`HeldTokenLength`, ADR-0021 as ADR-0049 amends it), and the length rule keeps one letter (ADR-0006). Today such a letter converts only
  with the converted word after it (ADR-0047, ADR-0048).

## Scope
**In:** measure, then an ADR accepted by the user before the code (amends ADR-0006, ADR-0021, ADR-0049):
1. `і` and `є` from ru as listed words of one letter: clean Russian text with `ы`, `э` alone (letters named, `э...` in speech, lists), first in a message and after Russian.
2. The gate holding the boundary after one key: only where the current layout has such a word listed, or for every single letter; what the delay costs (ARCHITECTURE §11.2) and what the watchdog does.
3. Or without the gate: one letter goes with the word after it once that tells the language (139). Compare the two before choosing.

**Out:** `є` → `э`: a common Ukrainian word.

## References
ADR-0006, 0021, 0045, 0047, 0048, 0049, 0078; ARCHITECTURE §4, §5.4 steps 2, 9, §11.2; tickets 037, 039, 137, 138, 139.

## Projects and interfaces
`Platform.Windows` (`InputGate`), `Platform.Fake` (`FakeKeyboardSource`), `Core` (`DecisionPolicy`), `data/sources/uk.json`, `LangPackBuilder` and `LanguagePacks` (a listed word of one letter), `EvalHarness`.

## Acceptance criteria
- [ ] The measurement: letters won back, changes in clean Russian text, the boundary's delay after one key.
- [ ] As the ADR decides: `ы␣` → `і␣`, `э␣` → `є␣`; Russian text with the letters named stays (regression cases on the real packs).
- [ ] If the gate changes: its tests on Windows and the fake gate alike, 50 `flake-rate` runs (`docs/TEST-STABILITY.md` §2).
- [ ] The gates pass; no threshold target is loosened.

## Test plan
Core and gate tests first; regression cases; both splits of EvalHarness; `[win]` tests for the gate.

## Definition of Done (CLAUDE.md)
- [ ] Acceptance criteria restated, tests listed, task list created
- [ ] Tests written first and observed failing for the right reason
- [ ] Smallest change that makes them pass
- [ ] `dotnet build -warnaserror` and `dotnet test` fully green
- [ ] EvalHarness gates
- [ ] Self-review against this ticket, ARCHITECTURE and CLAUDE.md; no dead code or untracked TODOs
- [ ] Docs updated; commit message references `#140`
- [ ] Report: what was done, test counts, deferred items, open questions
