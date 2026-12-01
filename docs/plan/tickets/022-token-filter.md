# 022 — Per-candidate token filter [cloud]

| Field | Value |
|---|---|
| Milestone | M2 — Core on the fake platform + golden pairs |
| Environment | `cloud` |
| Size | S |
| Status | Todo |
| Blocked by | 021 |
| Blocks | 023 |

## Goal
Implement the token filter exactly as ADR-0022 defines it: shape rules on the as-typed core, character rules per candidate layout.

## Scope
**In** — shape rules (camelCase/PascalCase, ALL CAPS of length 2–4, mixed scripts not explainable by one layout); character rules (digits, `@`, `://`, `\`, `/`, `_`, inner `.`) that block candidate `Li` only if the producing key is also a non-letter in `Li`; `NoAction(Filtered)` when no candidate survives.

- **From 021:** `Segmentation.Interpret(keys, layout)` (Core) gives a token's interpretation in one layout: how many keys at its start and its end type only punctuation or symbols there, and the core between them, as key ranges (`Before`, `Core`, `After`); `null` when a key types nothing or is a dead key there. Run the filter on the core of each candidate's interpretation: the as-typed core is those keys rendered in the current layout, and each of its characters comes from one key, so the per-candidate rule can ask what that key types in the candidate. Digits are never split off (decision of 2026-12-01): `ghbdtn1` keeps its digit in the core, so the digit rule blocks it; `ghbdtn/` has the core `ghbdtn` both on US and in Russian (`/` types `.` there), as this ticket's golden list wants. Inner keys always stay in the core, inner `.`, `_`, `@`, `/` and `\` included. `DecisionPolicy.Decide` takes the `Token` the held boundary ended; a token that is not auto-convertible (incomplete, or with a dead key in the current layout) is no action before any rule.

**Out:** veto and eligibility (023).

## References
ARCHITECTURE §5.4 step 3; ADR-0005, ADR-0022; CONTEXT: token filter.

## Projects and interfaces
`Core` (token filter), `Core.Tests`.

## Acceptance criteria
- [ ] Blocked by the filter for every candidate (golden forbidden): `user_id`, `a1b2c`, `http://x`, `foo@bar`, `getValue`, `HTTP`, `ЖКХ`, `приvet`.
- [ ] Never converted, by the filter or later by eligibility (golden forbidden, checked end-to-end in 032): `C:\temp` — its punctuation may be letters in uk, so the filter alone need not block it.
- [ ] Passes the filter (golden allowed, ru candidate): `k.,k.` (люблю), `ghbdtn/` core (привет.), `[jhjij` (хорошо), `;bpym` (жизнь).
- [ ] A character rule blocks one candidate but not another when the key is a letter in one layout only (table test across en/ru/uk snapshots).
- [ ] Each rejection carries a distinct, content-free reason code.

## Test plan
Table-driven unit tests over snapshots; golden allowed/forbidden lists above.

## Definition of Done (CLAUDE.md)
- [ ] Acceptance criteria restated, tests listed, task list created
- [ ] Tests written first and observed failing for the right reason
- [ ] Smallest change that makes them pass
- [ ] `dotnet build -warnaserror` and `dotnet test` fully green (no skipped tests)
- [ ] EvalHarness gates: n/a (EvalHarness arrives in 050)
- [ ] Self-review against this ticket, ARCHITECTURE and CLAUDE.md; no dead code or untracked TODOs
- [ ] Docs updated (ticket status, ROADMAP board); commit message references `#022`
- [ ] Report: what was done, test counts, deferred items, open questions
