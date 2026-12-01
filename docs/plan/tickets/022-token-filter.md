# 022 — Per-candidate token filter [cloud]

| Field | Value |
|---|---|
| Milestone | M2 — Core on the fake platform + golden pairs |
| Environment | `cloud` |
| Size | S |
| Status | Done |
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
- [x] Blocked by the filter for every candidate (golden forbidden): `user_id`, `a1b2c`, `http://x`, `foo@bar`, `getValue`, `HTTP`, `ЖКХ`, `приvet`. `TokenFilterTests.GoldenForbidden_TypedOnUs_IsBlockedForEveryCandidate` (the first six on US, for Russian and Ukrainian, each with its reason), `Жкх_TypedInRussian_IsBlockedForEveryCandidate_ThoughItsEnglishCoreIsOneLetter` (for US and Ukrainian), `Приvet_TypedInALayoutOfTwoScripts_IsBlockedForEveryCandidate` (a layout built in the test, Russian with v, e and t: no snapshot types two scripts); in the policy `DecisionPolicyTests.GoldenForbidden_TypedOnUs_IsFiltered_ThoughTheRussianRenderingIsAWord`, `Жкх_…` and `Приvet_…`: `NoAction(Filtered)` though the candidate's rendering is in its lexicon.
- [x] Never converted, by the filter or later by eligibility (golden forbidden, checked end-to-end in 032): `C:\temp` — its punctuation may be letters in uk, so the filter alone need not block it. `TokenFilterTests.CTemp_WithTheBackslashKeyOfUs_IsBlockedForEveryCandidate` (`2B` types `\` in Russian and Ukrainian), `CTemp_WithTheIsoBackslashKey_PassesForUkrainian_WhereTheKeyTypesҐ` (the ISO key `56`: Russian blocked, Ukrainian passes, `СЖґеуьз`); `DecisionPolicyTests.CTemp_IsNeverConverted` (both keys: no action).
- [x] Passes the filter (golden allowed, ru candidate): `k.,k.` (люблю), `ghbdtn/` core (привет.), `[jhjij` (хорошо), `;bpym` (жизнь). `TokenFilterTests.GoldenAllowed_TypedOnUs_PassesForRussian`; `DecisionPolicyTests.GoldenAllowed_TypedOnUs_ConvertsToRussian` (`люблю`, `хорошо`, `жизнь`) and `GhbdtnAndASlash_IsNotFiltered` (the tracer looks up `привет.` whole until 023).
- [x] A character rule blocks one candidate but not another when the key is a letter in one layout only (table test across en/ru/uk snapshots). `TokenFilterTests.ACharacterRule_BlocksACandidateOnlyWhereTheKeyTypesANonLetter`, 10 rows: `/` (Russian blocked, Russian (Typewriter) types ё), `\` with the ISO key (Russian blocked, Ukrainian types ґ), `://` (Russian blocked, Russian (Typewriter) types Ж and ё), an inner `.` typed in Russian (US blocked, Russian (Typewriter) types ё), a digit (Russian blocked, Russian (Typewriter) types a hyphen, an in-word character); in the policy `DecisionPolicyTests.ACandidateTheFilterBlocks_LeavesTheOthers` (`f\hec` converts to Ukrainian `аґрус` though Russian's `а\рус` is a word too).
- [x] Each rejection carries a distinct, content-free reason code. `TokenFilterReason`, one value per rule; `TokenFilterTests.EachRule_RejectsWithAReasonOfItsOwn` (one case per rule, every reason once, in order) and `WhenSeveralRulesBlock_TheFirstRuleIsTheReason`; the policy's `Decision.NoAction` carries `NoActionReason.Filtered`.

## Test plan
Table-driven unit tests over snapshots; golden allowed/forbidden lists above.

## Definition of Done (CLAUDE.md)
- [x] Acceptance criteria restated, tests listed, task list created
- [x] Tests written first and observed failing for the right reason (against skeletons: 60 failed, the filter's 48 on `NotImplementedException`, the policy's 12 on their assertions, a conversion or another reason where `Filtered` was due; the 285 tests of before and 6 new guards passed; the 4 tests of the fourth decision then failed against the first implementation, which judged the candidate's core only; 5 tests added after it, for mutations no test caught yet (`шт/`, `U.S.A`, `rnj2nj` twice and in the policy), and `ёлкі`, which replaced `всё` in the test of one script that no single pack explains, were observed failing under their mutations)
- [x] Smallest change that makes them pass
- [x] `dotnet build -warnaserror` and `dotnet test` fully green (no skipped tests): 1086 tests on Linux in 8 projects; 22 mutations each failed the tests meant for them (below)
- [x] EvalHarness gates: n/a (EvalHarness arrives in 050)
- [x] Self-review against this ticket, ARCHITECTURE and CLAUDE.md; no dead code or untracked TODOs
- [x] Docs updated (ARCHITECTURE §5.4 step 3; CONTEXT: as-typed core, token filter, script; tickets 023, 026 and 032; ticket status, ROADMAP board); commit message references `#022`
- [x] Report: what was done, test counts, deferred items, open questions

## Implementation notes (2026-12-01)
- **Decisions (user, 2026-12-01)**, the first three asked before the tests were written, the fourth during the implementation:
  - *The shape rules judge the as-typed core*: the core of the current layout's own interpretation, rendered there, once per token; a shape rule blocks every candidate (the ticket's goal; ARCHITECTURE: "shape rules on `s_c`"). A candidate's core can lose the shape: `ЖКХ` typed in Russian is `:R{` on US, whose core is `R` alone.
  - *A letter's scripts are those of the packs whose alphabet has it*, and a letter no pack knows does not count; the core has mixed scripts when no one script explains all its letters. The as-typed text is rendered through one layout and no committed snapshot types letters of two scripts, so the rule fires only for a layout that does: the tests build one for `приvet`. `м'ята` (an in-word character, in no alphabet) and `ёлкі` (ё only in the Russian pack, і only in the Ukrainian one, both Cyrillic) pass.
  - *camelCase and PascalCase, on letters next to each other*: a lowercase letter right before an uppercase one (`getValue`, `GetValue`, `iPhone`), or two uppercase letters right before a lowercase one (`HTTPServer`; also the typo of two initial capitals, `GHbdtn` for ПРивет). `Нью-Йорк` typed on US (`Ym.-Qjhr`) and `O'Brien` pass.
  - *The character rules judge both cores*, asked when the implementation found the gap: the as-typed core and the candidate's core keys, both rendered in the current layout. On the candidate's core alone a digit at the edge escaped them where the candidate types punctuation with its key: Russian (Typewriter) types `№ - / " : , . _ ? %` on the digit row without Shift, so `ghbdtn1` is `привет№` there, its core `привет`, and it would have reached eligibility. The as-typed core keeps the digit (decision of 2026-12-01), so it blocks; the price is that a Typewriter user's word with punctuation typed on US is blocked too (`ghbdtn6`, привет,). Nothing changes for the standard layouts.
- **Read from the docs, not decided anew** (the safer reading where they say less):
  - *ALL CAPS of length 2–4*: 2 to 4 characters of the as-typed core, letters or not (the length of §5.4 step 2 is the core's rendered length), none of them lowercase, one or more uppercase: `A-B` is blocked; `U.S.A` (five characters) and `GHBDT` pass, `A` too.
  - *Code-like characters one at a time*: a digit (a Unicode decimal digit), `@`, `\`, `/`, `_`, a `.` with characters of its core on both sides, and each of the three characters of a `://`, which carries the reason `Url`; each blocks the candidate where its key types a non-letter. So `://` blocks where any of its keys does (`http://x` for Russian, whose slash keys type dots); a lone `:` is not code-like (`C:\temp`).
  - *A candidate's letters* are its pack's alphabet and in-word characters (ADR-0022): a digit whose key types a hyphen there does not block it, so `rnj2nj` passes for Russian (Typewriter), where it is `кто-то`, and converts in the policy (`DecisionPolicyTests.RnjDigitNj_ConvertsToКтоТо_ForRussianTypewriter_WhereTheDigitKeyTypesAHyphen`). ADR-0022's "digits are digits in every supported layout and therefore always block" does not hold for that layout; the rule is kept as the ADR states it (open question below).
  - *One reason per rejection*: the first rule in the order of `TokenFilterReason`, the shape rules in ADR-0022's order, then the character rules in the order of the list, wherever the characters stand (`user_1d` → `Digit`).
  - *The candidates* are the other installed layouts whose language has a pack, its lexicon and its facts (`ILanguageInfo`), and that render every key; a pack without facts makes no candidate, since its letters are unknown. `NoAction(Filtered)` only when there was a candidate and the filter blocked every one; with none there is nothing to filter.
  - *The filter comes before the veto* (ARCHITECTURE §5.4): `HTTP` is `Filtered` though it is an English word. The tracer's veto and eligibility follow the filter unchanged until 023, on whole renderings, so `ghbdtn/` passes the filter and still gets no action.
  - *`C:\temp`*: with US's backslash key (`2B`), which types `\` in Russian and Ukrainian too, the filter blocks every candidate; with the ISO key left of Z (`56`), which types ґ in Ukrainian, Ukrainian passes it and only eligibility stops `СЖґеуьз`. `http://x` passes the filter for Russian (Typewriter), whose colon and slash keys type Ж and ё, as ADR-0022 accepts ("code-like tokens whose punctuation maps to letters reach the eligibility step"): AC 1's "every candidate" is checked on the standard layouts.
- **Design** (Core internal; every member documented):
  - `TokenFilter` (readonly ref struct, a view of the token's keys): its constructor judges the as-typed core by the shape rules, with the current layout's map and the packs of the installed layouts' languages; `Judge(candidate map, candidate's pack)` → `TokenFilterReason?`, the shape verdict or the first character rule over both cores, `null` when the candidate passes. A layout that does not render every key is refused (`ArgumentException`): the policy judges only candidates that render them.
  - `TokenFilterReason`: `CamelCase`, `AllCaps`, `MixedScripts`, `Digit`, `At`, `Url`, `Backslash`, `Slash`, `Underscore`, `InnerDot`, declared in the order the rules are checked.
  - `NoActionReason` (`Unspecified`, the tracer's no actions until 023 names them; `Filtered`) and `Decision.NoAction(NoActionReason Reason)`.
  - `DecisionPolicy.Decide`: the preconditions as before; the candidates and the filter; none left → `Filtered`; then the tracer's veto and eligibility on the candidates that passed.
- **Tests:** Core.Tests gains 75 (360 in the project): `TokenFilterTests` 55, `DecisionPolicyTests` 34 (20 more). Test support: `TestLanguages` (the pack facts of en, ru and uk: alphabets in both cases, in-word characters, scripts), `TestLexicons.LanguageInfoFor` (those facts for a language with words), `Layouts.RussianTypewriter` and `Layouts.RussianWithLatinLetters` (built in the tests). The solution has 1086 tests on Linux.
- **Checked:** 22 mutations, each failing the tests meant for it and then reverted: the shape rules on the whole token or on each candidate's core, or their verdict ignored; the character rules ignoring the candidate, on one core only (either), without `://`, with a `.` code-like anywhere, with the last rule winning, with in-word characters as non-letters, without digits; camelCase without its second form or with any mixed case; ALL CAPS up to 5, from 1, or counting letters only; mixed scripts with an unknown letter as a script of its own, by language instead of script, or off; in the policy `Filtered` without a candidate, the filter's verdict ignored, the veto before the filter. The test project then passed 3 more runs each in Debug and in Release.
- **Known limitations** (each owned by the ticket named): the veto and eligibility still judge whole renderings (023); the reasons are not counted yet (026); a decision allocates for the filter's per-character work, measured by 053.
- **Open for later tickets** (also noted in those tickets): 023 (name the tracer's no actions and drop `NoActionReason.Unspecified`; the length rule goes before the filter; eligibility on cores makes `ghbdtn/` convert), 026 (count `NoActionReason` and the filter's reasons), 032 (`C:\temp` with both backslash keys; `приvet` needs the layout built in the tests).
- **Open question** (for the user, not blocking): ADR-0022 says digits always block, but its own rule lets a digit through where its key types an in-word character, as Russian (Typewriter)'s 2 key types a hyphen (`rnj2nj` → `кто-то`). Blocking digits for every candidate would change the ADR's rule: a new ADR.
