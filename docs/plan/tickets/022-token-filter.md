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
