# 125 — `The` and `був` as the first word of a message [cloud]

| Field | Value |
|---|---|
| Milestone | M7 — App, UI, onboarding |
| Environment | `cloud` |
| Size | S |
| Status | In progress (ADR-0069 proposed, waits for the user) |
| Blocked by | 118, 119, 123 |
| Blocks | – |

## Goal
First in a message `Еру␣` and `еру␣` (Russian or Ukrainian layout) become `The␣` and `the␣`, and `,ed␣` (US) becomes `був␣`. Wish of the user, 2026-12-25, from the manual round of 118, 119 and 123.

## Found (2026-12-25, the packs of 118)
- **`The`.** wordfreq has `the` 53,703 times per million words and the Ukrainian `еру` 2.8. In the corpora of both splits and the authored sets `The` is the first word of 1,153 English documents, `Еру` of none
  of 37,923 Ukrainian ones; in the middle of them `еру` stands 4 times. The lead is 17.3 and ADR-0066 asks for 17.5.
- **A lower act or a higher class everywhere is not safe.** With `the` one class higher (a prototype pack) the regression case `в еру технологій␣` became `в the технологій␣`.
  Of the blocked words of the same keys an act of 17.25 would add only `the` and `ctn` → `сет`.
- **`,ed`.** `був` leads `ed` by 7.9 and the act is 10.75, so it converts after Ukrainian only (ADR-0067). `,ed` stands nowhere in 567,569 English words. A lower act for every leading letter key is not
  safe: `<tr` → `Бек` leads by 6.1 to 6.6.

## Scope
**In**
- `the` first in a message or at a sentence start, from the ru and uk layouts; the middle of a sentence stays as ADR-0066 has it. Compare a list (as ADR-0056 and ADR-0063) with a lower act at a sentence start.
- `був` for `,ed` first in a message, as an exception of its own and not by the act of all such words; what follows an English word stays.
- A new ADR (amends ADR-0066 and ADR-0067) with the measurement, accepted by the user before code.

**Out:** `dbl`, `Іру` and `:bd`, whose cost the user accepted in the same round.

## References
ADR-0056, 0063, 0064, 0066, 0067; ARCHITECTURE §5.4 steps 2, 4, 5; `docs/eval/BLOCKED-WORDS.md`; tickets 112, 119, 120, 123.

## Projects and interfaces
`Core` (`DecisionPolicy`), `data/sources`, possibly `LangPackBuilder`, `EvalHarness` (replay), `data/eval/regression`.

## Acceptance criteria
- [ ] The ADR with false positives, wrong conversions and recall before and after.
- [ ] `Еру␣`, `еру␣` and `,ed␣` first in a message convert; `в еру технологій`, `word ,ed`, `,the` and `<tr` stay (regression cases on the real packs).
- [ ] `blocked-words/stays-eru-first` and `leading-letter-key/stays-buv-first`, which hold today's rule, change only as the ADR decides.
- [ ] The gates pass; no threshold target is loosened.

## Test plan
Core tests, regression cases on the real packs, the gate split with both sets, the chat phrases.

## Definition of Done (CLAUDE.md)
- [ ] Acceptance criteria restated, tests listed, task list created
- [ ] Tests written first and observed failing for the right reason
- [ ] Smallest change that makes them pass
- [ ] `dotnet build -warnaserror` and `dotnet test` fully green
- [ ] EvalHarness gates
- [ ] Self-review against this ticket, ARCHITECTURE and CLAUDE.md; no dead code or untracked TODOs
- [ ] Docs updated; commit message references `#125`
- [ ] Report: what was done, test counts, deferred items, open questions
