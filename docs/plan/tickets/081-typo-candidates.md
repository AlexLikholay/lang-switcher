# 081 — Typo candidates and their hard rules [cloud]

| Field | Value |
|---|---|
| Milestone | M9 — Typo correction |
| Environment | `cloud` |
| Size | M |
| Status | Todo |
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
- [ ] Unit tests for each hard rule:
  - 4 letters;
  - a word of the current language, of another enabled language of the same script, and of the user lexicon;
  - an exact eligible candidate;
  - the first letter, and a swap of the first two letters;
  - Title case mid-sentence and at a sentence start;
  - a spelling-variant-only edit (`елка`/`ёлка`, `гудзик`/`ґудзик`);
  - a typo exception;
  - a password status other than `NotPassword`.
- [ ] Each edit kind finds `привет` on fixture lexicons: substituted `пртвет`, left out `привт`, extra `приввет`,
      swapped `пирвет`;
      variants are merged and never added (`елко` gives `елка`, not `ёлка`).
- [ ] Case kept: `ПИРВЕТ` finds `ПРИВЕТ`, `Пирвет` at a sentence start finds `Привет`.
- [ ] Generation latency on the real packs reported (p99 ≤ 1 ms per token, or the ticket stops with a report).

## Test plan
Core.Tests unit tests on fixture lexicons; a latency test on the real packs (reported, as `DecisionLatencyTests`).

## Definition of Done (CLAUDE.md)
- [ ] Acceptance criteria restated, tests listed, task list created
- [ ] Tests written first and observed failing for the right reason
- [ ] Smallest change that makes them pass
- [ ] `dotnet build -warnaserror` and `dotnet test` fully green (no skipped tests)
- [ ] EvalHarness gates: layout metrics unchanged on the gate split
- [ ] Self-review against this ticket, ARCHITECTURE and CLAUDE.md; no dead code or untracked TODOs
- [ ] Docs updated (ARCHITECTURE §5.7, §15, CONTEXT, RISKS R29, ticket status, ROADMAP board); commit message references `#081`
- [ ] Report: latency, test counts, deferred items, open questions
