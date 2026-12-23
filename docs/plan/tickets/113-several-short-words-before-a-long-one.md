# 113 — Several short words before the corrected word [cloud]

| Field | Value |
|---|---|
| Milestone | M7 — App, UI, onboarding |
| Environment | `cloud` |
| Size | M |
| Status | Done |
| Blocked by | 108, 112 |
| Blocks | 104 |

## Goal
With the retroactive pair on, every short word right before the corrected word converts with it: `z d vfufpbyt␣` → `я в магазине␣`.
Today the pair takes one word: `z в магазине` (the user's manual round, 2026-12-23).

## Found on the real packs (2026-12-23, replayed by EvalHarness, US, Russian and Ukrainian installed, pair on)
The buffer keeps one previous token, so the words before it are out of reach:

| Typed on US | Now | Meant |
|---|---|---|
| `z d vfufpbyt␣` | `z в магазине␣` | `я в магазине␣` |
| `z yt gjqle␣` | `z не пойду␣` | `я не пойду␣` |
| `z yt pyf.␣` | `z не знаю␣` | `я не знаю␣` |
| `yt d rehct␣` | `yt в курсе␣` | `не в курсе␣` |
| `nj z yt pyf.␣` | `nj z не знаю␣` | `то я не знаю␣` |
| `zr nb cghfdb␣` | `zr ти справи␣` | `як ти справи␣` |
| `ns yt pyftim␣` | `ns не знаешь␣` | `ты не знаешь␣` (`ns` is an en word: 112) |

Words after a corrected one are no such case: the layout is switched by then, unless the language was left open and US kept.

## Scope
**In**
- Collect such phrases in ru, uk and en (short-word runs of the corpora by frequency), and measure how many short words each length of
  run wins back and what it gets wrong.
- A new ADR (amends ADR-0006), accepted by the user before code: how many short words, that each meets the pair's conditions and all go
  in the long word's direction, and what happens where one of them does not (proposed: the run stops there; the words nearer to the
  long one still convert).
- The buffer keeps the run (same focus, single Spaces, no reset); the plan replaces it whole; undo and the third Backspace restore or
  delete it whole; the journal shows it as one entry.

**Out:** short words alone, with no long word after them (ADR-0006, 0049); a short word typed after a deletion (114).

- **From 112 (ADR-0056):** `ns` was never an en word (only `NS`); `ты` lost the pair's Margin to `ті`, and `ns yt pyftim` needs only the
  longer run now. A short word that is an English word (`vs`, `db`) gives way only at a sentence start (`Token.SentenceStart`), so of a run
  only its first word can. For the first word of a field `Convert.Otherwise` holds the conversion without it: a run needs the same.

## To ask the user before code
- The longest run (proposed: 3 short words).
- A short word of one language against the context: after a Russian word, `s vfvf␣` gives `s мама␣`, not `і мама␣`, since the history
  already names Russian, where `s` is `ы` (ADR-0055 decision 4: the short word tells the language only where the history does not). The
  user met it in the round (point 2.4). Keep it, or let the short word win?

## References
ADR-0006, 0043, 0045, 0048, 0050, 0051, 0055; ARCHITECTURE §5.3, §5.4 step 9, §5.5; CONTEXT: previous token, retroactive pair
correction; tickets 030, 037, 108. 098's note on Notepad's autocorrect: a plan with a Space inside its text can be changed by it, and
longer runs have more of them.

## Projects and interfaces
`Core` (`TokenBuffer`, `DecisionPolicy`, `Engine`, undo and journal), `EvalHarness` (`Replay`, the `pair` set), golden suite.

## Acceptance criteria
- [x] The ADR, accepted by the user, with the measurement. ADR-0057 (decisions of the user, 2026-12-23: up to four short words, three was
      proposed; the run stops at the first word that stays; the history goes before the short word, as ADR-0055 has it).
- [x] The table's rows convert as meant with the pair on and the real packs (`ns` as 112 decides); nothing changes with the pair off.
      `data/eval/regression/short-word-runs.tsv` (29 cases).
- [x] Two Backspaces restore the whole run, a third deletes it whole where the option is on. `ShortWordRunTests`; golden `undo/run`,
      `undo/third-backspace-run`; the same on the real packs.
- [x] A click, another boundary or a focus change inside the run ends it; an English short word in it stays (`I`, `a`, `to`).
      `ShortWordRunTests`, `TokenBufferTests`; golden `forbidden/run-*`; the same on the real packs.
- [x] EvalHarness: `pair` false positives and wrong short words within ADR-0023's targets, before and after per direction (below).

## Test plan
Core tests and golden streams on the fake platform; regression cases on the real packs; EvalHarness gate split.

## Definition of Done (CLAUDE.md)
- [x] Acceptance criteria restated, tests listed, task list created
- [x] Tests written first and observed failing for the right reason
- [x] Smallest change that makes them pass
- [x] `dotnet build -warnaserror` and `dotnet test` fully green: 4,030 tests on Linux in 8 projects (3,958 before)
- [x] EvalHarness gates
- [x] Self-review against this ticket, ARCHITECTURE and CLAUDE.md; no dead code or untracked TODOs
- [x] Docs updated; commit message references `#113`
- [x] Report: what was done, test counts, deferred items, open questions

## Implementation notes (2026-12-23)
- **Measured before the ADR:** prototypes of each length and rule on the gate split, and the runs of the corpora by length; in ADR-0057.
- **Core:** `TokenBuffer` keeps up to three tokens before the previous one (`EndedToken`, `Saved.Earlier`), each one Space from the next;
  whatever drops the previous token drops them, and an undo puts them back. `DecisionPolicy.WithPair` takes the short words one by one
  (`TakesShortWord`, the former rule for one word) and stops at the first that is not taken. `RetroactivePair` says how many it took and
  whether the farthest is unproved. Injection, undo, the third Backspace and the journal needed no change: they act on the plan's texts.
- **EvalHarness:** the observer, the recording and the replay hold every short word judged (`RecordedDecision.Pairs`), and the search of the `pair`
  set counts a word only where every nearer one converts. `Pair.Converted` counts short words, no longer conversions.
- **Settings page:** the text of the pair's setting names up to four words (en, ru, uk).
- **Gate split, set `pair`,** `master` → this branch, short words right / wrong: en→ru 39,880 / 1 → 42,654 / 1, en→uk 39,503 / 0 →
  43,688 / 0, uk→en 38,113 / 0 → 38,862 / 0, ru→en 41,163 / 1 → 41,280 / 1, ru→uk 2,911 / 0 → 2,913 / 0, uk→ru 884 / 0 unchanged. Raw
  recall en→ru 89.86 → 91.11 %, en→uk 91.89 → 93.96 %, uk→en 80.93 → 81.20 %, ru→en 82.16 → 82.21 %. Wrong conversions unchanged in every
  direction (15, 16, 0, 3, 2, 0); short words changed in clean text en 1 (0.35 per 100,000 words, target ≤ 1), ru 0, uk 0, unchanged. Authored
  sets: no false positive, no short word wrong.
- **Gate split, `normal.verified`:** `eval gate` passed; the pair is off there, FP en 4, ru 5, uk 9 as before. Regression set 181 cases (29
  new), 0 failures. `calibrate-short`: the replay decides every token as the engine did, `short.verified` found as committed. The `pair`
  thresholds are not recalibrated.
- **Golden suite on the real packs:** one new difference, `pair/run-starts-a-sentence`: its `word=` hides the pack's own list, as in
  `pair/vs-first-in-a-field`; without it the real packs give `мы не буду`.
- **Tests first:** 19 of the first 42 cases of `ShortWordRunTests` failed on the code of `master`, each on the missing run; the others expect
  that nothing more is taken.
- **Checked by mutation** (each failing a test, then reverted): the limit, up and down; Space alone; an empty token; the drop with the previous
  token; the restore; the unproved word; the exceptions of every word; the token's own text; the language told; the stop; what holds otherwise; the
  count; the replay's stop, the search's lowest Evidence, whose text each word has. Two survived at first and showed a flag gathered for nothing
  (removed) and a test too weak (replaced).
- **Stability self-check** (`docs/TEST-STABILITY.md` §1): the new tests replay keystrokes on fake time or call the buffer and the replay; no
  thread, timer, wall clock or session state of their own: no check applies. **Repeated runs** (§2): Core.Tests `ShortWordRunTests`,
  `TokenBufferTests`, `GoldenSuiteTests`, `ScoredTokenTests` (446 tests) and EvalHarness.Tests `CalibrationTests`, `ShortWordChangesTests` (35) 10
  of 10 each, with Platform.Fake.Tests running beside them.
- **CI:** [run 51400468353](https://github.com/AlexLikholay/lang-switcher/actions/runs/51400468353) (push) on `7331bec`: all 9 jobs green (both
  test jobs, packs, the five quality gates, perf gate); on `windows-latest` 5095 tests in 11 projects, on `ubuntu-latest` 4030 in 8, none
  failed or skipped.
- **Known limitation:** a run whose first word joins other text converts nothing, the long word included, as a pair does today (ADR-0045).
- **Not checked:** no manual round in a real application on Windows. 098 has the note on Notepad's autocorrect, which plans with Spaces inside
  meet more often now.
