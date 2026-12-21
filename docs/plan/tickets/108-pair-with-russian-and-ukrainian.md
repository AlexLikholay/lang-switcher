# 108 — The retroactive pair with Russian and Ukrainian both installed [cloud]

| Field | Value |
|---|---|
| Milestone | M7 — App, UI, onboarding |
| Environment | `cloud` |
| Size | M |
| Status | Todo |
| Blocked by | 037 |
| Blocks | 104 |

## Goal
With the retroactive pair on and US, Russian and Ukrainian installed, `z ljvf␣` at session start gives `z дома␣`, as it did
in 093's manual round (the user's setup), though ticket 037 makes it `я дома␣` with US and Russian only. Found in 037
(2026-12-21), opened at the user's request.

## Scope
**In**
- Reproduce on the real packs: `z ljvf␣` and `d gfhrt␣` with the three layouts installed, at session start and after
  Russian labels or a manual switch to Russian. Measured in 037 at session start: both end with US kept and the short
  word as typed.
- Name the rule that stops it. Hypothesis, not checked: `дома` types alike on the Russian and the Ukrainian layout and
  is a word of both lexicons, so the conversion names no target language (ARCHITECTURE §5.4 step 8, *identical text*),
  and step 9 asks for one ("same direction", ADR-0006, ticket 030).
- Where a fix changes ADR-0006, ADR-0026, ADR-0047 or ADR-0048, propose a new ADR first and stop for the user's decision.

**Out:** short words converted on their own (039); the ru/uk tie-break itself (ADR-0026) beyond what the pair needs.

## References
ADR-0006, 0026, 0036, 0047, 0048; ARCHITECTURE §5.4 steps 8, 9; tickets 030, 037.

## Projects and interfaces
`Core` (`DecisionPolicy`'s pair); golden suite; `data/eval/regression`; EvalHarness.

## Acceptance criteria
- [ ] The cause is named in the notes, with the reproduction.
- [ ] The user's decision on whether, and where, the pair converts a short word when the long word's language is left
      open; its golden cases with the three layouts installed.
- [ ] 037's forbidden cases still stay as typed with the three layouts installed.
- [ ] EvalHarness: `pair` false positives and wrong-language conversions within ADR-0023's targets.

## Test plan
Core tests and golden pairs on the fake platform; regression cases on the real packs; EvalHarness gate split.

## Definition of Done (CLAUDE.md)
- [ ] Acceptance criteria restated, tests listed, task list created
- [ ] Tests written first and observed failing for the right reason
- [ ] Smallest change that makes them pass
- [ ] `dotnet build -warnaserror` and `dotnet test` fully green
- [ ] EvalHarness gates
- [ ] Self-review against this ticket, ARCHITECTURE and CLAUDE.md; no dead code or untracked TODOs
- [ ] Docs updated; commit message references `#108`
- [ ] Report: what was done, test counts, deferred items, open questions
