# 030 — Retroactive pair correction [cloud]

| Field | Value |
|---|---|
| Milestone | M2 — Core on the fake platform + golden pairs |
| Environment | `cloud` |
| Size | S |
| Status | Todo |
| Blocked by | 024, 026 |
| Blocks | 032 |

## Goal
The optional (off by default) pair rule of ADR-0006: when a long word is corrected, the immediately preceding short word may be corrected in the same direction.

## Scope
**In** — conditions (a)–(e) of ADR-0006; the dedicated `pair` threshold set; one replacement plan covering the short token, its boundary and the long token; the setting is read from engine settings (default off).

- **From 021:** `TokenBuffer.Previous` is the token the last word boundary ended, with that boundary's kind, kept only while keys of the current token follow it: a reset trigger, another boundary, or a Backspace with no key of the current token to take back (it deletes the boundary) drop or replace it, which covers "a single boundary, no edits or resets in between" between the tokens (ADR-0006). The engine ends the token at the held boundary before it decides, so read the previous token before that. An incomplete previous token (`Token.IsIncomplete`) is no candidate for the pair.
- **From 023:** the length rule judges both cores, so a three-letter word with an ambiguous edge key is a short word too (`'nj` for `это`, `,sk` for `был`; ARCHITECTURE §5.4 step 2, decision of 2026-12-02): recall this rule may win back.
- **From 024:** `Thresholds.Pair` (Core) holds the committed `pair` set, required, positive and finite, but not ordered against the other sets (the validation rules of 024 do not name it); nothing reads it yet. `Scorer` scores a word in a language as the text candidates are scored.
- **From 026:** only an applied correction updates the context history and the journal; a `Partial` injection makes the buffer forget its previous token, so a retroactive pair never reaches across it. `Decision.Convert` names the threshold set that decided (`ThresholdSet`); `Unavailable` verification aborts a conversion only where a verified set decided.
- **From 027:** after an undo the buffer keeps the as-typed token as its previous token, with its Space (decision of 2026-12-04); the exceptions the undo recorded (every language of the text's layouts) make the policy refuse converting it again, so a retroactive step must go through the policy's exception check for it.
- **From 028:** a token converted manually carries `Token.IsManual` (also once it is the previous token): the pair rule must leave it alone, as the policy does (`NoAction(ManuallyConverted)`). `Token.IsLabelled` says whether its language is already the newest label of the context history.

**Out:** settings UI (093).

## References
ARCHITECTURE §5.4 step 9; ADR-0006, ADR-0023; CONTEXT: short word, retroactive pair correction.

## Projects and interfaces
`Core` (pair rule), `Core.Tests` on `Platform.Fake`.

## Acceptance criteria
- [ ] Setting off (default): `yt ,ele␣` → only `,ele` → `буду` is corrected; `yt` stays.
- [ ] Setting on: `yt ,ele␣` → `не буду␣` with one plan.
- [ ] Not applied when: an edit or reset happened between the tokens; the short word's as-typed form is a valid source word (`on`); its target rendering is not a lexicon word; the `pair` threshold is not met.
- [ ] Never applied to a short token separated by Enter or Tab.

## Test plan
Replayed streams on the fake platform with fixture lexicons; golden pairs above.

## Definition of Done (CLAUDE.md)
- [ ] Acceptance criteria restated, tests listed, task list created
- [ ] Tests written first and observed failing for the right reason
- [ ] Smallest change that makes them pass
- [ ] `dotnet build -warnaserror` and `dotnet test` fully green (no skipped tests)
- [ ] EvalHarness gates: n/a (EvalHarness arrives in 050)
- [ ] Self-review against this ticket, ARCHITECTURE and CLAUDE.md; no dead code or untracked TODOs
- [ ] Docs updated (ticket status, ROADMAP board); commit message references `#030`
- [ ] Report: what was done, test counts, deferred items, open questions
