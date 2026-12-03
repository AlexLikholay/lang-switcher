# 025 — Context history and same-script tie-break [cloud]

| Field | Value |
|---|---|
| Milestone | M2 — Core on the fake platform + golden pairs |
| Environment | `cloud` |
| Size | M |
| Status | Todo |
| Blocked by | 024 |
| Blocks | 026, 032 |

## Goal
Resolve same-script ambiguity (v1: ru/uk) from the focus context's history and the last manual layout of the script, never guessing at session start.

## Scope
**In**
- Context history per `FocusContextId`: last 5–10 language labels with timestamps; 10 min idle TTL (`TimeProvider`); recording rules of ADR-0026.
- Last manual layout per script, fed by user-initiated `LayoutChanged` events.
- Context prior term for the scorer (024).
- Tie-break: top two share a script and `Margin < T_margin` → context history → last manual layout → `NoAction(Ambiguous)` when their texts differ.
- Identical text (`так`): convert; switch the layout only if the tie-break resolves it.
- **From 023:** a text candidate keeps its set of layouts, and the plan switches the layout only when the set has one (`ReplacementPlan.TargetLayout` is null otherwise): `nfr` on US with Russian and Ukrainian installed already becomes `так` with US kept, this ticket's session-start case (`DecisionPolicyTests.Nfr_TypedOnUs_IsOneTextCandidate_Так_WithTheRussianAndUkrainianLayouts`). Two layouts of one language are one text candidate too (US and US-International, ticket 015: `TwoEnglishLayoutsThatTypeHelloAlike_AreOneTextCandidate`); a language label cannot pick between them, the last manual layout of their script can. A word of the current language is `NoAction(Veto)`: the context history records its language (ADR-0026).
- **From 024:** the scorer has no context-prior term yet: add it to `Scorer.Score` (Core) times `ScoringWeights.ContextPrior`, the `contextPrior` weight of `thresholds.json`, read and validated already. `DecisionPolicy.Choose` scores the text candidates, takes the best, and judges its Evidence over the as-typed text first (`NoAction(InsufficientEvidence)` below `T_act`; no tie-break can make up for it), then its Margin over the second text (`NoAction(Ambiguous)` below `T_margin`; equal best scores are a Margin of 0): the tie-break goes between the two. A text candidate scores as the best of its layouts and still switches the layout only when it has one.

**Out:** applying corrections (026).

## References
ARCHITECTURE §5.4 step 8, §6; ADR-0007, ADR-0026; CONTEXT: context history, last manual layout (per script), session start, script.

## Projects and interfaces
`Core` (context store, tie-break), `Core.Tests`.

## Acceptance criteria
- [ ] Golden: session start, `ghbdsn` (US) → `привіт` (uk) — the ru rendering `привыт` is not eligible, so no tie-break is needed.
- [ ] Session start, fixture keys whose ru and uk renderings are different valid words with low margin → `NoAction(Ambiguous)`.
- [ ] After a user-initiated switch to uk, the same case → uk.
- [ ] History in focus A says uk; focus B has none → B uses the last manual layout.
- [ ] After 10 min of fake idle time the history has expired.
- [ ] `nfr` at session start → text `так`, layout not switched; with uk history → text `так`, layout uk.
- [ ] Context history stores language labels and timestamps only (type-level test: no string field for words).

## Test plan
Unit tests with fake time; replayed streams through the fake platform; golden pairs above (fixture lexicons may contain synthetic words for the ambiguity case).

## Definition of Done (CLAUDE.md)
- [ ] Acceptance criteria restated, tests listed, task list created
- [ ] Tests written first and observed failing for the right reason
- [ ] Smallest change that makes them pass
- [ ] `dotnet build -warnaserror` and `dotnet test` fully green (no skipped tests)
- [ ] EvalHarness gates: n/a (EvalHarness arrives in 050)
- [ ] Self-review against this ticket, ARCHITECTURE and CLAUDE.md; no dead code or untracked TODOs
- [ ] Docs updated (ticket status, ROADMAP board); commit message references `#025`
- [ ] Report: what was done, test counts, deferred items, open questions
