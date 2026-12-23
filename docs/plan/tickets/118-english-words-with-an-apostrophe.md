# 118 — English words with an apostrophe typed on a Cyrillic layout [cloud]

| Field | Value |
|---|---|
| Milestone | M7 — App, UI, onboarding |
| Environment | `cloud` |
| Size | M |
| Status | Todo |
| Blocked by | 114 |
| Blocks | – |

## Goal
`вщтэе␣` (Russian layout) and `вщтєе␣` (Ukrainian) become `don't␣`, as do `it's`, `can't`, `I'm`, `let's`, `what's`, `you're`.

## Found (ticket 114, 2026-12-23, real packs)
- **Every such form is in frequency class 0.** The en frequencies come from the OpenSubtitles list, whose tokens are split at the apostrophe: it
  has `don` (4,158,644), `'t` (9,628,970), `'s`, `'m`, and no `don't`. The lexicon has the words, so they are correctable tokens, and end in
  `NoAction(InsufficientEvidence)`.
- In the chat phrases they are all the correctable words missed ru→en (8 of 8) and uk→en (12 of 12).
- `don` gets a class of 23 that is mostly `don't`'s.

## Scope
**In**
- Weigh on the calibration split, with the quality gates: counts for these forms from a list that keeps them whole (wordfreq's en list, whose ru
  and uk lists ADR-0037 uses already), for these forms alone or for the whole pack; or counts derived from the split halves.
- A new ADR (amends ADR-0037 or ADR-0012), accepted by the user before code. Recalibrate where the classes of other words change.

**Out:** adding an apostrophe the user left out (ADR-0042).

## References
ADR-0012, 0018, 0023, 0037, 0042; ARCHITECTURE §7.2, §7.3; `data/sources/README.md`; tickets 045, 056, 089, 114.

## Projects and interfaces
`data/sources/en.json`, `LangPackBuilder`, `EvalHarness`, `data/thresholds`.

## Acceptance criteria
- [ ] The ADR with the measurement: recall, false positives and wrong conversions per direction, before and after.
- [ ] The seven forms above convert from both layouts on the real packs, or the notes say with numbers why not (regression cases).
- [ ] The gates pass; no threshold target is loosened.

## Test plan
LangPackBuilder tests; regression cases on the real packs; EvalHarness gate split; the chat phrases before and after.

## Definition of Done (CLAUDE.md)
- [ ] Acceptance criteria restated, tests listed, task list created
- [ ] Tests written first and observed failing for the right reason
- [ ] Smallest change that makes them pass
- [ ] `dotnet build -warnaserror` and `dotnet test` fully green
- [ ] EvalHarness gates
- [ ] Self-review against this ticket, ARCHITECTURE and CLAUDE.md; no dead code or untracked TODOs
- [ ] Docs updated; commit message references `#118`
- [ ] Report: what was done, test counts, deferred items, open questions
