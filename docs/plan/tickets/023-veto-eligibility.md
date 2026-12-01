# 023 — Length, veto, candidates, exceptions, eligibility [cloud]

| Field | Value |
|---|---|
| Milestone | M2 — Core on the fake platform + golden pairs |
| Environment | `cloud` |
| Size | M |
| Status | Todo |
| Blocked by | 021, 022 |
| Blocks | 024, 028 |

## Goal
The hard rules before scoring: short words, veto, candidate set, exceptions and dictionary-only eligibility, with identical renderings deduplicated.

## Scope
**In**
- Length: core length ≤ 2 → `NoAction(ShortWord)`.
- Veto: as-typed in the current lexicon with frequency ≥ `minVetoFreq`, or in the current language's user lexicon → `NoAction(Veto)`.
- Candidate set = installed layouts ∩ enabled languages ∩ available packs.
- Exceptions: drop candidates with an exception for (K with Shift/Caps ignored, from → to).
- Eligibility: rendering in the target's pack or user lexicon (v1: no OOV); none → `NoAction(NotEligible)`.
- Identical renderings merged into one text candidate carrying a set of layouts (ADR-0026).
- **From 014:** `DecisionPolicy.Decide` holds the tracer rule: exact lookups, no `minVetoFreq`, no user lexicon, exactly one eligible layout (identical ru/uk renderings count twice, so they are no action). This ticket replaces it with the steps above and gives `Decision.NoAction` its reasons. Already no action: a current layout that is not installed or whose language has no pack, keys it does not render.

- **From 015:** some programs load US-International (`F0010409`) into the session as a second English layout; it renders `руддщ`'s keys as `hello` like US, so the tracer rule saw two candidates and took no action (seen by the user in Notepad). The deduplication of identical renderings (ADR-0026) must merge them into one text candidate.
- **From 021:** the policy decides on the `Token` the held boundary ended (`Decide(token, current, installed)`; the engine passes `TokenBuffer.Previous` after the boundary ended the token). An incomplete token, and one with a dead key in the current layout, are no action already (`Token.IsAutoConvertibleIn`), before any lexicon lookup: give them their reasons here. `Segmentation.Interpret(keys, layout)` gives each layout's interpretation, so the length rule, the veto and eligibility work on cores. Mind which as-typed core the veto and the length rule judge: per candidate it is the candidate's core keys rendered in the current layout, which can differ from the current layout's own reading. `in.` on US reads as the core `in` in US (an English word of two letters); in Russian the dot key types ю, the core is `шью`, a Russian word, and the as-typed core of that interpretation is `in.`, neither short nor an English word. Judging length and veto on the current layout's own interpretation as well keeps `in.` from becoming `шью`. The tracer's plan replaces the whole token with its rendering in the target layout, edges included (`ghbdtn?` → `привет,`).
- **From 022:** `Decision.NoAction` carries a `NoActionReason`: `Filtered`, when the token filter blocked every candidate, and `Unspecified` for the tracer's other no actions; give each of those its reason here and drop `Unspecified`. `DecisionPolicy.Decide` already builds the candidates (the other installed layouts whose language has a pack, its lexicon and its `ILanguageInfo`, and that render every key) and runs the filter on them before the tracer's veto; the length rule goes before the filter (§5.4 step 2). Eligibility on cores makes `ghbdtn/` convert (the tracer looks up the whole rendering, `привет.`). `C:\temp` typed with the ISO key left of Z passes the filter for Ukrainian, where the key types ґ: only eligibility stops `СЖґеуьз`. Test support: `TestLanguages` (the pack facts of en, ru and uk, which `TestLexicons.LanguageInfoFor` returns), `Layouts.RussianTypewriter`.

**Out:** scoring (024); tie-break (025).

## References
ARCHITECTURE §5.4 steps 2, 4, 5; ADR-0005, ADR-0006, ADR-0007, ADR-0025, ADR-0026; CONTEXT: veto, candidate, eligible candidate, exception.

## Projects and interfaces
`Core` (decision pipeline stages), `Core.Tests`; uses `ILexiconProvider`, `ILanguageInfo`, `IUserStore` fakes.

## Acceptance criteria
- [ ] Golden forbidden: `ns`, `yf`, `b` → `ShortWord`; `hello` (US) → `Veto`; `her` (US, renders `рук`) → `Veto`.
- [ ] `nfr` (US) yields one text candidate `так` with layouts {ru, uk}.
- [ ] An exception (`ghbdtn`, en→ru) blocks `ghbdtn` and `Ghbdtn`; it does not block en→uk.
- [ ] A user-lexicon word in the current language vetoes; a user-lexicon word in the target makes an otherwise unknown rendering eligible.
- [ ] Candidate set excludes languages without a pack or disabled in settings.

## Test plan
Unit tests with fixture lexicons (authored, tiny); replayed streams through the fake platform. Golden pairs listed above.

## Definition of Done (CLAUDE.md)
- [ ] Acceptance criteria restated, tests listed, task list created
- [ ] Tests written first and observed failing for the right reason
- [ ] Smallest change that makes them pass
- [ ] `dotnet build -warnaserror` and `dotnet test` fully green (no skipped tests)
- [ ] EvalHarness gates: n/a (EvalHarness arrives in 050)
- [ ] Self-review against this ticket, ARCHITECTURE and CLAUDE.md; no dead code or untracked TODOs
- [ ] Docs updated (ticket status, ROADMAP board); commit message references `#023`
- [ ] Report: what was done, test counts, deferred items, open questions
