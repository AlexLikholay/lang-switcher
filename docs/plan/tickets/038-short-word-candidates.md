# 038 — Short words measured for conversion on their own [cloud]

| Field | Value |
|---|---|
| Milestone | M7 — App, UI, onboarding |
| Environment | `cloud` |
| Size | S |
| Status | Done |
| Blocked by | 052 |
| Blocks | 039, 104 |

## Goal
Data for the user's decision of 2026-12-21: try converting a few short words on their own (`щл` → `ok`, `рш` → `hi`,
`jy` → `он`), but only words the data prove safe. Many pairs that look safe are not: `мы` typed on US is `vs`, `да` is
`lf`, `не` is `yt`, `ок` is `jr`. This ticket lists the candidates and measures each; 039 decides and converts.

## Scope
**In**
- An EvalHarness report of each 1–2 letter word of each pack, rendered in each other enabled layout:
  - the word's frequency class;
  - whether the rendering is a word of any enabled language's lexicon;
  - how often the rendering occurs in each clean corpus (each occurrence would be a false positive);
  - how often the word itself is typed in the wrong layout in the broken mode (what it would win back).
- A candidate list: no lexicon word, no occurrence in any clean corpus, sorted by what it wins back. Written to
  `docs/eval/SHORT-WORDS.md` for the user's review.

**Out:** any engine change (039).

## References
ADR-0006, 0023; ARCHITECTURE §5.4 step 2, §11; `docs/eval/CORPORA.md`.

## Projects and interfaces
`EvalHarness` (a new report command or a section of `eval run`), `EvalHarness.Tests`.

## Acceptance criteria
- [x] The report exists for en, ru and uk in each direction, reproducible from the pinned packs and corpora.
      `eval short-words`, all six directions; `docs/eval/SHORT-WORDS.md` (its report part byte-identical to the command's
      output on the packs of `docs/packs/README.md`, calibration split).
- [x] Known unsafe pairs (`vs`, `lf`, `yt`) are listed with their clean occurrences; known safe ones (`щл`, `рш`) are
      among the candidates, or the report says why not. `vs`: en 4 (gate: en 20), a word of en; `yt`: no clean
      occurrence, a word of en (`YT`); **`lf`: no clean occurrence and no word of any pack, so a candidate** (below);
      `щл` → `OK` and `рш` → `hi` are candidates.
- [x] Unit tests of the counting on a fixture corpus. `ShortWordsTests` (11).

## Test plan
`EvalHarness.Tests` with fixture packs and corpora; one run on the real data.

## Definition of Done (CLAUDE.md)
- [x] Acceptance criteria restated, tests listed, task list created
- [x] Tests written first and observed failing for the right reason (10 of 10 against stubs that compiled: 9 on
      `NotImplementedException`, the command's on the usage error; the upper-case case was added after the code and
      checked by mutation, below)
- [x] Smallest change that makes them pass
- [x] `dotnet build -warnaserror` and `dotnet test` fully green: 3614 tests on Linux in 8 projects (3603 before)
- [x] Self-review against this ticket, ARCHITECTURE and CLAUDE.md; no dead code or untracked TODOs
- [x] Docs updated; commit message references `#038`
- [x] Report: what was done, test counts, deferred items, open questions

## Implementation notes (2026-12-21)
- **Design:** `eval short-words --corpus --packs --split --out [--authored]` (`tools/EvalHarness/ShortWords.cs`:
  `ShortWords.Measure`, `ShortWordRendering`, `CleanCount`, `ShortWordsWriter`), from the packs and corpora alone, no
  engine. A pack has no listing of its forms, so a word is any string of 1–2 lower-case letters of the pack's alphabet that
  its lexicon holds in lower case, capitalised or in upper case (`OK`), at the highest class of the three. The rendering is
  its keys in each other installed layout, in lower case; one equal to the word (`а` in ru and uk) is left out. *Word of*:
  by the veto's test (the pack's `minVetoFreq`, every case). *Clean text*: corpus and authored sets apart, clean only, as
  calibration reads them; a token is the rendering when it is the rendering with edges that are no letters or digits
  around it, in any case, so a rendering with a punctuation key (`,s`) needs that key. *Wins back*: the word's tokens in
  its own corpus that its layout types. Candidate: no word of any language, no clean occurrence. Markdown lists the
  candidates and the others that win something back; the TSV every rendering. CONTEXT: *short-word rendering*,
  *short-word candidate*; ARCHITECTURE §11.1; `tools/EvalHarness/README.md`.
- **Split:** the list is measured on the calibration split, so that 039's gate on the held-out split stays a fair check
  (ADR-0023). The gate split was measured too (numbers in `docs/eval/SHORT-WORDS.md`).
- **Measured** (calibration split, 42,043 corpus and 2,200 authored documents, 6 s): 1,318 renderings; 664 candidates,
  261 of which win something back. Most: ru→en `to` → `ещ` 7,787, `of` → `ща` 6,332, en→uk/en→ru `на` → `yf` 4,117/3,994,
  ru→uk `і` → `ы` 3,429, ru→en `is` → `шы` 2,683. Of the 261, 19 stand in the gate split's clean text (`we` → `цу`, `і` →
  `ы`, `со` → `cj`).
- **Found:** `lf` (`да`) passes both tests: no pack holds it, and no corpus or authored file has `lf` in any case. The
  ticket called it unsafe; the corpora hold little technical text, where `LF` (line feed) is common. Left to the user's
  review in 039. `ок` is no word of the ru pack, so en→ru has no `jr` row. The en pack holds `OK`, not `ok`.
- **Checked by mutation** (each failing the test meant for it, then reverted): the clean count of the core alone (no
  punctuation key), without case folding in clean text and in wins back, a candidate that ignores clean text, the lexicon
  looked up in the exact form only, a rendering equal to the word listed.
- **Stability self-check** (`docs/TEST-STABILITY.md` §1): the tests read in-memory lexicons and documents, or write files
  into a temporary directory of their own; no thread, timer, wall clock or session state: no check applies.
  **Repeated runs** (§2): `ShortWordsTests` 10 of 10 with the xUnit v3 in-process runner, `Platform.Fake.Tests` running
  beside it in a loop as load.
- **CI:** [run 50868983897](https://github.com/AlexLikholay/lang-switcher/actions/runs/50868983897) (push) on `9dd36a1`: all 9
  jobs green (both test jobs, packs, the five quality gates, perf gate); on `windows-latest` 4627 tests in 11 projects, on
  `ubuntu-latest` 3614 in 8, none failed or skipped.
- **Open for later tickets:** 039 (`From 038`).
