# 081 — Typo candidates and their hard rules [cloud]

| Field | Value |
|---|---|
| Milestone | M9 — Typo correction |
| Environment | `cloud` |
| Size | M |
| Status | Done |
| Blocked by | 055, 058 |
| Blocks | 082, 086 |

## Goal
For a token the layout pipeline leaves alone, find the typo candidates of the current layout's language, one edit away,
under every hard rule of ADR-0035 and within the latency budget. Nothing is scored or converted yet.

## Scope
**In**
- **The typo stage** (ARCHITECTURE §5.7 steps 1–2), in `DecisionPolicy` after §5.4. It runs only where:
  - §5.4 left no eligible candidate;
  - the as-typed core is no word of any enabled language (lexicon at any frequency, user lexicon);
  - the core has 5 letters or more;
  - the focus is `NotPassword`, the engine `Active` or `Degraded`;
  - the token is complete, without a dead key, and passed the token filter.

  Its reasons are counted content-free (`TypoReason`: e.g. `TooShort`, `WordOfEnabledLanguage`, `ExactCandidate`,
  `NotNotPassword`, `TitleCaseNotAtSentenceStart`, `TypoException`, `NoTypoCandidate`).
- **Generation:** every edit of distance 1 on Unicode scalars (substitute and insert from the pack's alphabet, delete,
  swap neighbours), never at the first letter, in-word characters kept in place. Each edited form is looked up through
  the lookup forms (case kept, ARCHITECTURE §5.4 step 10) in the lexicon and user lexicon. Forms that differ only by
  spelling variants (058's `ILanguageInfo` pairs) are one candidate, written as the user wrote the variant letter.
  An edit that only exchanges a variant is none.
- **Sentence start:** a Title-case core is a typo target only when the buffer's previous token ends in `.`, `!`, `?` or
  `…`, or its boundary was Enter. ALL CAPS and lower case are targets.
- **Typo exceptions:** `IUserStore` gains `HasTypoException(language, word)` and `AddTypoException(language, word,
  TypoExceptionSource)` (`Manual`, `Undo`, `Ignored`), compared in the lower-cased lookup form. In-memory reads and
  background writes, as the other members (ADR-0027). Core.Tests' `TestUserData` implements them; the SQLite store is
  086's.
- The edit's kind and position are kept with each candidate for 082's edit term.
- **Latency:** generation and lookup per token measured on the real packs, reported, p99 and maximum per language.
  If the stage alone exceeds 1 ms p99, stop and report: ADR-0035 then needs a pack index (RISKS R29).

- **From 055 (2026-12-08):** `DecisionPolicy.IsWordOf(language, pack, core)` is the word test of one language and
  `IsWordOfAnotherEnabledLanguage(language, core)` applies it to every other enabled language with a pack (ADR-0036):
  "no word of any enabled language" is `!IsWordOf(source, core) && !IsWordOfAnotherEnabledLanguage(…)`.

- **From 058 (2026-12-09):** `ILanguageInfo.SpellingVariants` maps each variant letter, lower and upper case, to its
  base letter of the same case (ru `ё→е`, `Ё→Е`; uk `ґ→г`, `Ґ→Г`; en none; empty for a pack built before 058). The
  lexicon has both spellings of every form with a variant letter, and both share one class (the join key folds them:
  uk `ґрати` 17, as `грати`). Test fixtures: `TestLanguages` in Core.Tests carries the same pairs.
- **From 080 (2026-12-13):** EvalHarness classifies typo tokens as this stage will judge them (`TypoClassifier`,
  `tools/EvalHarness/README.md`, *Typo and combined modes*), in this order: dead key, not rendered, short word (as-typed
  core or the candidate's core under 5 letters), filtered, veto or a word of another enabled language (any frequency, on
  the as-typed core and on the candidate's core keys rendered as typed), exact conversion, not at a sentence start, the
  original not in the lexicon. The case rule applies to **Title case only** (ALL CAPS is no name; decision of 2026-12-13,
  as §5.7 and ADR-0035's `ПИРВЕТ → ПРИВЕТ`). The harness judges the sentence start on the document's own previous token
  (ending in `.`, `!`, `?`, `…`; the first token follows none); the engine sees the previous token as rendered, which in
  combined mode is broken text: decide which one the rule reads and align the classifier if it differs. The ISO-block
  neighbours of 080's typos are `tools/EvalHarness/IsoKeyboard.cs` (scan codes, staggered rows); 082's edit term needs the
  same in Core: move it there and let the harness use it.

**Out:** scoring, sets, applying (082); combined candidates (083); modes and hints (085).

## References
ARCHITECTURE §5.4, §5.7; ADR-0005, ADR-0022, ADR-0035; CONTEXT *Typo correction*, *Edit*, *Typo candidate*, *Spelling variant*, *Typo exception*; tickets 023, 041, 055, 058.

## Projects and interfaces
`src/LangSwitcher.Core` (`DecisionPolicy`, a `TypoCandidates` generator, `IUserStore`), `tests/LangSwitcher.Core.Tests`.

## Acceptance criteria
- [x] Unit tests for each hard rule:
  - 4 letters;
  - a word of the current language, of another enabled language of the same script, and of the user lexicon;
  - an exact eligible candidate;
  - the first letter, and a swap of the first two letters;
  - Title case mid-sentence and at a sentence start;
  - a spelling-variant-only edit (`елка`/`ёлка`, `гудзик`/`ґудзик`);
  - a typo exception;
  - a password status other than `NotPassword`.
- [x] Each edit kind finds `привет` on fixture lexicons: substituted `пртвет`, left out `привт`, extra `приввет`,
      swapped `пирвет`;
      variants are merged and never added (`елко` gives `елка`, not `ёлка`).
- [x] Case kept: `ПИРВЕТ` finds `ПРИВЕТ`, `Пирвет` at a sentence start finds `Привет`.
- [x] Generation latency on the real packs reported (p99 ≤ 1 ms per token, or the ticket stops with a report).

## Test plan
Core.Tests unit tests on fixture lexicons; a latency test on the real packs (reported, as `DecisionLatencyTests`).

## Definition of Done (CLAUDE.md)
- [x] Acceptance criteria restated, tests listed, task list created
- [x] Tests written first and observed failing for the right reason
- [x] Smallest change that makes them pass
- [x] `dotnet build -warnaserror` and `dotnet test` fully green (no skipped tests)
- [x] EvalHarness gates: layout metrics unchanged on the gate split
- [x] Self-review against this ticket, ARCHITECTURE and CLAUDE.md; no dead code or untracked TODOs
- [x] Docs updated (ARCHITECTURE §5.7, §15, CONTEXT, RISKS R29, ticket status, ROADMAP board); commit message references `#081`
- [x] Report: latency, test counts, deferred items, open questions

## Implementation notes (2026-12-14)
- **Where:** `DecisionPolicy.TypoStageOf` runs after §5.4 ended in `NoAction` once its preconditions held (installed layout,
  complete, not manual, no dead key, a pack, rendered); `NotActive` and `PasswordUnknown` end the decision before. Rules
  and `TypoReason`s, in order: `NotNotPassword`, `TooShort` (< 5 scalars), `Filtered` (§5.4's `TokenFilter` reused, judged
  on the current layout), `WordOfEnabledLanguage` (the current language or an enabled one with a pack, any frequency or
  user lexicon; §5.4's veto verdict reused), `ExactCandidate` (a text candidate left after step 5, whatever the thresholds
  said), `TitleCaseNotAtSentenceStart`, `TypoException`, `NoTypoCandidate`. The order is `TypoClassifier`'s (080). The
  decision is unchanged; `IDecisionObserver.Decided` gained the `TypoStage` (reason or candidates). A reason is counted
  content-free through `IDiagnosticsSink` (EvalHarness: `TypoReason.*` counters, beside the decision's own).
- **Generator** `TypoCandidates` (one per pack's facts, cached by the policy): substitutions, letters left out, extra
  letters, swaps (`TypoEdit`, named as the typo was made, as the harness's synthetic typos), never at the first letter,
  in-word characters never touched, letters from the alphabet in the core's case (capitals in ALL CAPS), never a variant
  letter; a variant/base exchange is no edit; forms equal but for variants are one candidate, the one with the user's
  variant letters (`зелёеный` → `зелёный`). Lookups through the lookup forms on a reused buffer: a string only for a hit. A
  core with a non-BMP character gets none (no alphabet has one).
- **Decision of 2026-12-14 (080's open point):** the sentence start reads the buffer's previous token before the boundary,
  rendered in the current layout (ended by Enter, or complete and ending in `.`, `!`, `?`, `…`); none known without a
  previous token. The engine now passes that token for every decision (it did only for the retroactive pair). In typo
  mode it is the document's previous token, as `TypoClassifier` reads it; combined mode is 083's (note there).
- **`IUserStore`:** `HasTypoException`/`AddTypoException` with `TypoExceptionSource` (`Manual`, `Undo`, `Ignored`), lower-cased
  lookup form. `TestUserData` implements them; `SqliteUserStore` holds them in memory only, cleared by "delete all my
  data", until 086 persists them; the tracer's and the harness's stores have none.
- **Latency on the real packs** (`eval perf`, new metrics `typoCandidates.<language>.p99`/`.max`, gate slice, cloud
  container, 3 runs of 3 rounds): p99 en 55–59 µs, ru 239–249 µs, uk 235–239 µs, under 1 ms, so no pack index is needed
  (RISKS R29 updated). Maxima 0.15–1.4 ms (one round 2.6 ms), single slow calls with a large spread between rounds.
- **Decision latency** (`eval perf`, 3 interleaved pairs against master `680ffaa`): p50 7.4 → 9.7 µs (+30 %; +55 % before
  reusing §5.4's filter and veto), p99 54.7 → 152.6 µs (+173 %), as 080's typo-mode tokens now generate their candidates.
  Far under the 5 ms budget, but over the perf gate's 20 %: **decision of the user (2026-12-14)**, the perf reference moves
  to this ticket's implementation commit, in a commit of its own in this pull request (data/perf/reference.json), which
  becomes a commit of `master` when the pull request is merged with a merge commit.
- **Layout metrics unchanged:** `eval run` of the gate split (`normal.verified`, real packs) on master and on this branch:
  `report.json` identical but for the added `TypoReason.*` counters (WordOfEnabledLanguage 998,889, TooShort 683,664,
  NoTypoCandidate 187,764, TitleCaseNotAtSentenceStart 99,792, Filtered 38,662, ExactCandidate 10,495).
- **Tests:** written first against stub types (41 failed for the missing behaviour). Core.Tests 1,274 → 1,329
  (`TypoCandidatesTests` 29, `DecisionPolicyTypoTests` 26), UserData.Tests 150 → 153 (`TypoExceptionsInMemoryTests`),
  EvalHarness.Tests 293 (9 `EvaluationTests` expect the `TypoReason.*` counters; `TotalDecisions` leaves them out as it
  does `Filter.*`). Whole suite on Linux 2,879 → 2,937, none failed or skipped. Stability (`docs/TEST-STABILITY.md` §1):
  no wall-clock bound, allocation count or desktop; the engine test runs on the fake platform and its fake time; failures
  show the stage's reason and candidates. §2: the changed classes (Core 82, UserData 3, EvalHarness 23 tests) ran 10
  times with the in-process runner and LanguagePacks.Tests beside them as load: 10 of 10 green.
- **CI:** [run 49386461805](https://github.com/AlexLikholay/lang-switcher/actions/runs/49386461805) (push) on `5996903`
  (the reference move on top of `665cc76`): every job green: build and test on `ubuntu-latest` 2,937 tests and on
  `windows-latest` 3,680, none failed or skipped; Language packs; the five quality gates; Perf gate against the moved
  reference.
- **Open for later tickets:** 082 (score the candidates, `IsoKeyboard` to Core, latency on top of 081's), 083 (sentence
  start in combined mode), 086 (persist the typo exceptions in place of the in-memory set).
