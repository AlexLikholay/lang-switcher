# 112 — Short words an English abbreviation blocks, at a sentence start [cloud]

| Field | Value |
|---|---|
| Milestone | M7 — App, UI, onboarding |
| Environment | `cloud` |
| Size | M |
| Status | Done |
| Blocked by | 037, 039, 108 |
| Blocks | 113, 104 |

## Goal
At the start of a sentence `vs` typed on US becomes `мы` and `vb` becomes `ми`; in the middle `vs` stays. The user's reasoning
(manual round of 2026-12-23): English `vs` hardly ever starts a sentence, `мы` and `ми` often do, and a user who writes Cyrillic
and wants `vs` in the middle switches the layout by themselves.

## Found on the real packs (2026-12-23, replayed by EvalHarness, US, Russian and Ukrainian installed)
- `vs␣`, `vb␣` stay (`ShortWord`); with the pair on, `vs gjikb␣` → `vs пошли␣` and `vb gsikb␣` → `vb пішли␣`. The en lexicon
  (Hunspell en_US) holds the as-typed form as a word, so the pair's condition (d) of ADR-0006 keeps it, as it kept the letters
  before 037.
- The same with the pair on, before `ghbdtn` or `ghbdsn`: `ns` (`ты`), `pf` (`за`), `ye` (`ну`) stay.
- **Only with a capital, so exactly at a sentence start:** `zr cghfdb␣` → `як справи␣`, but `Zr cghfdb␣` → `Zr справи␣`;
  `nb ghbdsn␣` → `ти привіт␣`, but `Nb` stays. `Zr` and `Nb` look like the chemical symbols of the same dictionary (not checked
  in the source list).
- `docs/eval/SHORT-WORDS.md` (038), calibration split: `vs` stands in clean en text 4 times (gate split: 20) and would win back
  412 `мы`; `vb` 0 and 1,101 `ми`; `zr` 0 and 1,062 `як`; `pf` 0 and 1,330 `за` (uk) and 854 (ru); `ns` 0 and 744 `ты`.

## Scope
**In**
- Measure, before any rule: for each 1–2 letter word of the en pack that types a word of ru or uk, its clean occurrences and what
  it would win back, split into sentence start and elsewhere, and into lower case and capitalised.
- Propose a new ADR (it amends ADR-0006 and perhaps ADR-0049) and stop for the user's decision. Two parts to weigh apart:
  - *data:* abbreviations and symbols that are no words in running text (`Zr`, `Nb`, `Pf`) no longer block, as 037 did for letters;
  - *context:* a word that is real English (`vs`) blocks in the middle of a sentence, not at a known sentence start.
- What a *known sentence start* is: ADR-0035's (the previous token ends in `.`, `!`, `?`, `…`, or Enter) leaves out the first word of
  a field. Ask the user whether a field read as empty before the word counts too.

**Out:** several short words in a row (113).

## To ask the user before code
- On its own (`vs␣` → `мы␣`) or only with the word after it (`vs gjikb␣` → `мы пошли␣`). The first is what the user described; the
  second is safer, as the long word confirms the language. `vs` was kept off ADR-0049's list by the user's decision of 2026-12-21.
- `vs` and a Ukrainian layout: `vs` types `мі` there, `vb` types `ми`; on a Russian layout `vb` types `ми`, no Russian word.

## References
ADR-0006, 0035 (sentence start), 0036, 0045, 0047, 0049; ARCHITECTURE §5.4 steps 2, 4, 9; `docs/eval/SHORT-WORDS.md`; tickets 037–039.

## Projects and interfaces
`EvalHarness` (`short-words`), `Core` (`DecisionPolicy`), possibly `LangPackBuilder` and `data/sources/en.json`; golden suite;
`data/eval/regression`.

## Acceptance criteria
- [x] The measurement is in `docs/eval/SHORT-WORDS.md`; the ADR is accepted by the user. *Blocked by position and case*; ADR-0056
      (decisions of the user, 2026-12-23: `vs` and `vb` on their own, the first word of a field counts, only the symbols leave the pack,
      `ns` in this ticket).
- [x] `Zr cghfdb␣` → `Як справи␣` with the pair on and the real packs. `sentence-start/zr-spravy-capital`.
- [x] `vs` and `vb` at a sentence start as the ADR decides; in the middle `vs` stays. `SentenceStartTests`; golden `pair/vs-*`,
      `en-ru/vs-listed-first-in-a-field`, `forbidden/*vs-*`; regression `sentence-start/vs-*`, `vb-*`.
- [x] Forbidden cases: English sentences that start with a listed short word or abbreviation stay. Regression `sentence-start/english-*`
      (24 cases); golden `forbidden/pair-is-first-in-a-field`. **Not `vs` and `vb` themselves:** by the user's decision they convert there.
- [x] EvalHarness: every gate passes; short words changed in clean text 0; before and after per direction below.

## Test plan
Core and golden tests on the fake platform; regression cases on the real packs; EvalHarness gate split.

## Implementation notes (2026-12-23)
- **Measured:** `eval short-words` also writes `blocked-short-words.md` (`ShortWords.MeasureBlocked`); prototypes of each option on the
  gate split are in ADR-0056.
- **Found:** `ns` is not blocked by the en lexicon (it holds only `NS`): with the three layouts `ты` missed the `pair` Margin over `ті`,
  though the long word had named Russian. `ye` misses the `pair` Evidence and stays.
- **Packs:** `notWords` and `sentenceStartWords` in `data/sources/<lang>.json`; the second goes into the pack manifest and
  `ILanguageInfo.SentenceStartWords`. en 129,380 → 129,372 forms; new SHA-256s in `docs/packs/README.md`. ru and uk change by the manifest only.
- **Core:** `Token.SentenceStart` from `TokenBuffer` (Enter; the text on screen, `ShowPrevious`; no token before);
  `DecisionPolicy.ListFor`, `WithPair`; `Decision.Convert.Otherwise` holds what applies where the text is not the first in its field, and
  the engine asks `ITextVerifier.TextBeforeCaretIsAsync`. Windows answers it from the read it already made (one character more than the
  token). `ThresholdSetId.ShortAtSentenceStart` is `normal.verified`; EvalHarness counts it with the listed short words, so the gate holds
  it to 1 per 100,000.
- **Narrower than the ADR's draft:** a word gives way only to a text of the same keys. `RetroactivePairTests` showed `it.` → `шею`.
- **Defect of 039 fixed:** an undo of a listed short word recorded no exception where the rule of undos is on: `UndoExceptionsFor` applied
  the length rule. `AfterAnUndo_AListedShortWordsExceptionIsRecordedToo` failed first.
- **Changed expectations (ADR-0056, decision 5):** golden `pair/ds-with-ukrainian-vi` and `RetroactivePairTests`' Margin test held the old
  reading (`ds буду`), now `вы буду`. The open language keeps its test (`pair/no-target-language-two-short-texts`).
- **Gate split, set `pair`,** `master` → this branch, short words right / wrong: en→ru 38,733 / 1 → 39,880 / 1, en→uk 35,119 / 0 →
  39,503 / 0, ru→en 40,902 / 1 → 41,163 / 1, uk→en 38,039 / 0 → 38,113 / 0, uk→ru 884 / 0 and ru→uk 2,911 / 0 unchanged. Raw recall
  en→ru 89.40 → 89.86 %, en→uk 89.97 → 91.89 %, ru→en 82.07 → 82.16 %, uk→en 80.90 → 80.93 %. Wrong conversions unchanged in every
  direction (15, 16, 3, 0, 0, 2); pairs in clean text en 1, ru 0, uk 0, unchanged.
- **Gate split, `normal.verified`:** `eval gate` passed; FP en 4, ru 5, uk 9; short words changed in clean text 0, corpora and authored; on their
  own `мы` 239 and `ми` 501 right, none wrong. Regression set 152 cases, 0 failures (44 new). `calibrate-short`: the replay decides every
  token as the engine did, `short.verified` found as committed.
- **Tests first:** 42 of the new tests failed against stubs that compiled, each on the missing rule. The tests of the measurement command
  were written with its code, and checked by mutation.
- **Checked by mutation** (each failing a test, then reverted): the start check, `Otherwise` and the same keys in the pair; the Margin's
  rivals; the start check, `Otherwise` and the set on its own; Enter; a sentence's end; the engine's use of the answer; the reason after a
  deletion; the undo's exceptions; EvalHarness's position, case and short-word count.
- **Stability self-check** (`docs/TEST-STABILITY.md` §1): the Core, pack and EvalHarness tests replay keystrokes on fake time or read memory:
  no check applies. The new `WindowsTextVerifierTests` case follows its neighbours (first read warmed, failures describe the provider).
  **Repeated runs** (§2): the new and changed classes of Core, EvalHarness, LangPackBuilder, LanguagePacks and Platform.Fake tests 10 of
  10 each, `Architecture.Tests` running beside them.
- **Repeated runs on Windows** (§2): [flake-rate run 51377154271](https://github.com/AlexLikholay/lang-switcher/actions/runs/51377154271) on
  `ff8d089`, `tests/LangSwitcher.Platform.Windows.Tests` with the verifier and caret-text tests: 50 `windows-latest` runs, 64 tests each, 0
  failures.
- **CI:** [run 51377151367](https://github.com/AlexLikholay/lang-switcher/actions/runs/51377151367) (push) on `ff8d089`: all 9 jobs green (both test
  jobs, packs, the five quality gates, perf gate); on `windows-latest` 5023 tests in 11 projects, on `ubuntu-latest` 3958 in 8, none failed or
  skipped.
- **Seen, not changed:** `cd ghbdtn␣` gives `св привет␣` with the pair on, on `master` too: the en lexicon holds `Cd` and `CD`, not `cd`.
- **Not checked:** no manual round in a real application on Windows. 098 should see whether a field's placeholder text counts as text
  before the caret there (then a first `vs` stays).

## Definition of Done (CLAUDE.md)
- [x] Acceptance criteria restated, tests listed, task list created
- [x] Tests written first and observed failing for the right reason
- [x] Smallest change that makes them pass
- [x] `dotnet build -warnaserror` and `dotnet test` fully green: 3,958 tests on Linux in 8 projects (3,883 before)
- [x] EvalHarness gates
- [x] Self-review against this ticket, ARCHITECTURE and CLAUDE.md; no dead code or untracked TODOs
- [x] Docs updated; commit message references `#112`
- [x] Report: what was done, test counts, deferred items, open questions
