# 024 — Scoring and threshold sets [cloud]

| Field | Value |
|---|---|
| Milestone | M2 — Core on the fake platform + golden pairs |
| Environment | `cloud` |
| Size | M |
| Status | Todo |
| Blocked by | 023 |
| Blocks | 025, 026, 030, 052 |

## Goal
Score eligible candidates and the as-typed text, compute Evidence and Margin, and apply the right threshold set from a versioned `thresholds.json`.

## Scope
**In**
- `S = w1·lexicon log-frequency + w2·char-model log-prob (length-normalised) + w3·context prior + w4·user-lexicon boost`.
- Evidence vs as-typed; Margin vs the second eligible candidate; Margin = +∞ for a single candidate.
- Threshold-set selection: profile mode (`normal`/`strict`) × verification path (`verified` if `CanReadText`, else `unverified`); ALL CAPS ≥ 5 → `<profile>.unverified`; `verification: required` without verification → `NoAction(VerificationRequired)`.
- `thresholds.json` schema (versioned) and parser (System.Text.Json source generation, AOT-safe); validation: all sets present; `unverified` ≥ `verified` and `strict` ≥ `normal` per threshold.
- Initial **conservative** (pre-calibration) values committed to `data/thresholds/thresholds.json`.
- A decision-latency micro-benchmark (reported, not gated).
- **From 023:** `DecisionPolicy.Decide` ends with the eligible candidates deduplicated into text candidates (private `TextCandidate`: the whole rendering, edges included, with its layouts, in the order of the installed layouts; ADR-0026). Until this ticket one text candidate converts and several are `NoAction(Ambiguous)`: score the text candidates and the as-typed text here (Margin +∞ for one text candidate). The hard rules before scoring stay as they are; `NoActionReason` lists them in step order, and the length rule and the veto judge both cores (ARCHITECTURE §5.4 steps 2 and 4).

**Out:** context prior source and tie-break (025); calibration (052).

## References
ARCHITECTURE §5.4 steps 6, 7, 10; ADR-0005, ADR-0023, ADR-0024; CONTEXT: score, evidence, margin, threshold set.

## Projects and interfaces
`Core` (scorer, threshold model and parser), `data/thresholds/thresholds.json`, `Core.Tests`.

## Acceptance criteria
- [ ] Threshold-set selection matrix (profile × verification × ALL CAPS) fully table-tested.
- [ ] A higher-frequency rendering scores higher, all else equal (monotonicity test).
- [ ] Golden: `ghbdtn` → `привет` converts with fixture data and initial thresholds; a constructed low-margin case → `NoAction(Ambiguous)`.
- [ ] Invalid `thresholds.json` (missing set, non-monotonic) is rejected with a clear error; the App later treats that as `Degraded`.
- [ ] Decision p99 on fixture data reported.

## Test plan
Unit tests with fake lexicon and char model; schema tests; golden pairs above; micro-benchmark.

## Definition of Done (CLAUDE.md)
- [ ] Acceptance criteria restated, tests listed, task list created
- [ ] Tests written first and observed failing for the right reason
- [ ] Smallest change that makes them pass
- [ ] `dotnet build -warnaserror` and `dotnet test` fully green (no skipped tests)
- [ ] EvalHarness gates: n/a (EvalHarness arrives in 050)
- [ ] Self-review against this ticket, ARCHITECTURE and CLAUDE.md; no dead code or untracked TODOs
- [ ] Docs updated (ticket status, ROADMAP board); commit message references `#024`
- [ ] Report: what was done, test counts, latency, deferred items, open questions
