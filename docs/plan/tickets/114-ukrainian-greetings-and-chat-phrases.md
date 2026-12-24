# 114 — Ukrainian greetings at the start, and chat phrases in evaluation [win]

| Field | Value |
|---|---|
| Milestone | M7 — App, UI, onboarding |
| Environment | `windows-local` |
| Size | M |
| Status | Done |
| Blocked by | 039, 071, 108 |
| Blocks | 104 |

## Goal
Common phrases convert at the start of a message, in Ukrainian first: `lj,hbq ltym␣` → `добрий день␣`, `zr cghfdb␣` → `як справи␣`.
In the manual round of 2026-12-23 the user got `lj,hbq день` and an unconverted `zr`, and asked whether the dictionaries need a sample
of spoken or chat phrases.

## Found so far (2026-12-23, replayed by EvalHarness on the real packs)
- **The dictionary has the words.** In a field that can be read both phrases convert (`zr` with the pair on): at the start, after English,
  Russian or Ukrainian words, after Enter and after a click. So do `привіт`, `дякую`, `доброго ранку`, `до побачення`, `що робиш`,
  `все добре`.
- **`zr`, reproduced: a short word typed right after a deletion takes no part in the pair.** One Backspace past the start of the token
  before it is enough: `⌫zr cghfdb␣`, a corrected text deleted and typed again, or `hello world␣` deleted first all give
  `zr справи␣`; on a new line it is `як справи␣`. Trying phrases on one line does this every time. Probably ADR-0043's stricter rule
  for a token after a Backspace; confirm it in the code. It is no matter of Ukrainian.
- `Zr cghfdb␣` with a capital keeps `Zr` in any field (112); `zr` keeps where the pair is off (its default).
- **`lj,hbq день␣` was most likely a typo in the first word** (the user, 2026-12-23: typing fast, not repeatable when typed cleanly).
  Replayed: `lj,hqb ltym␣` → `lj,hqb день␣`. That is ticket 116. The round's log has no `NoActionReason.VerifyUnavailable`, so a field
  that could not be read (ADR-0045 §3), which gives the same text, was not the cause.
- Phrases that do fail elsewhere: `,elm kfcrf␣` → `,elm ласка␣` (`будь`), `djyf d itwtyne␣` → `вона d itwtyne␣` (a mistyped form, no
  dictionary word: check the phrase before using it).

## Scope
**In**
- A short word typed after a deletion: ask the user whether the verifier's `Ok` for the pair as a whole is proof enough for it, as it is for
  a long word; this amends ADR-0043 or ADR-0045 with a new ADR.
- If the field could not be read or was read too late: which applications, how often at a first word, and whether an empty field can
  prove that the word stands alone. Changing ADR-0045 needs a new ADR and the user's decision.
- `xb␣` → `чи␣` failed once and then worked in the round (point 1.3): check a cold first reading as its cause.
- **Chat phrases in evaluation:** a set of everyday phrases per language (greetings, thanks, questions, short replies) typed in each wrong
  layout, first words included, whose recall the report shows. The corpora are encyclopaedia, treebank and Tatoeba text; 038 already
  noted that chat words win back little there. Authored phrases, or a source without NC or ND terms (ADR-0018, ADR-0023).
- From its misses decide on data: words or frequencies the packs lack (`data/sources`), or rules.

**Out:** capitals and English abbreviations (112), several short words (113), a typo in either word (116).

## References
ADR-0018, 0023, 0032, 0037, 0043, 0045, 0049, 0058, 0059, 0060; ARCHITECTURE §5.5, §11.1; `docs/eval/CORPORA.md`; tickets 035, 051, 056, 071, 098.

## Projects and interfaces
`EvalHarness`, `data/eval/`, possibly `Core`, `Platform.Windows` (`WindowsTextVerifier`) and the packs.

## Acceptance criteria
- [x] `zr cghfdb␣` typed again after a deletion converts as the user decides, and stays where the keys may join other text. ADR-0058:
      `PairAfterDeletionTests` (15), golden `pair/after-a-deletion*`, regression `chat-phrases/after-a-deletion*`.
- [x] The phrase set exists for en, ru and uk with its licence, and the report shows recall per direction, first words apart.
      `data/eval/phrases` (170, 204, 208 phrases), `eval run --phrases`; `PhraseModeTests`, `CliTests`, `RepositoryCorporaTests`.
- [x] Every miss of the set has a cause; those fixed here have a regression case, the others a ticket or a reason. *Misses* below;
      `data/eval/regression/chat-phrases.tsv` (27 cases).
- [x] The gates pass; no threshold is loosened. Numbers below; CI.

## Test plan
EvalHarness tests of the new set; regression cases on the real packs; a manual round in the application found; Windows tests, with
repeated runs per `docs/TEST-STABILITY.md` §2, if the verifier changes.

## Definition of Done (CLAUDE.md)
- [x] Acceptance criteria restated, tests listed, task list created
- [x] Tests written first and observed failing for the right reason (8 for the pair after a deletion, 6 before a listed word, 7 for the
      not-words; the phrase mode's tests were written before its code, which did not compile without it)
- [x] Smallest change that makes them pass
- [x] `dotnet build -warnaserror` and `dotnet test` fully green on Windows incl. `RequiresDesktop`: 5135 tests in 11 projects (5095 before)
- [x] EvalHarness gates (below; CI)
- [x] Self-review against this ticket, ARCHITECTURE and CLAUDE.md; no dead code or untracked TODOs
- [x] Docs updated; commit message references `#114`
- [x] Report: what was done, test counts, deferred items, open questions

## Implementation notes (2026-12-23)
- **Is a ticket like this needed for Russian?** (asked by the user) No ticket of its own: this one's phrase set was planned for all three
  languages, and the causes are shared. Of the correctable words of the phrases en→ru and en→uk convert alike, first words 100 % in both. What kept Russian
  phrases was `где` (`ult`, 720 tokens of the corpora) and a listed short word that left the word before it (`z на работе`); both are fixed here.
- **The pair after a deletion (ADR-0058).** The cause was as the ticket guessed: `DecisionPolicy.TakesShortWord` refused an incomplete token.
  It now judges it as a complete one, and `Decision.Convert.Otherwise` with `Place` (`RequiredPlace`) holds the conversion without it, which the
  engine takes unless the text read stands alone.
- **The pair before a listed short word (ADR-0059),** found by the phrases. Two tests held ADR-0049's rule and changed with the user's decision.
- **`ult` out of the en pack (ADR-0060).** The user chose it knowing that `use my ult␣` becomes `use my где␣`; a sentence-start rule was proposed.
- **`xb␣` → `чи␣`, failed once:** a cold first *verification* was not the cause: the round's log has no `NoActionReason.VerifyUnavailable` at all.
  Not proved, but possible: the field was not classified yet. The log has classifications of up to 571 ms and 9 to 25 missed deadlines per ten
  minutes; until then the focus counts as not readable, where a listed word stays by design (`ShortWord`, ADR-0049). No change.
- **A field that could not be read** was no cause either (as the ticket had found); ADR-0045 stays as it is.

### Phrases, before and after
Set `pair`, all phrases, the engine's switches refused. Whole phrases corrected; raw recall of first / later words, short words included:

| Direction | Whole before → after | First words, % | Later words, % | Correctable, first / later, % |
|---|---|---|---|---|
| en→ru | 174 → 176 of 204 | 89.2 → 91.7 | 91.7 → 92.2 | 100 / 100 |
| en→uk | 171 → 172 of 208 | 85.1 → 86.1 | 84.7 → 85.1 | 100 / 99.4 |
| ru→en | 130 → 141 of 170 | 85.3 → 92.4 | 91.7 → 92.5 | 95.0 / 98.9 |
| uk→en | 126 → 136 of 170 | 82.9 → 89.4 | 86.6 → 88.2 | 94.1 / 97.1 |

Wrong 0 in every direction; typed in their own layout nothing changes. With the pair off (its default) en→ru 115 of 204 and en→uk 97 of 208 phrases
are corrected whole. Played with the layout really switched, the pair on: en→ru 182 → 187, en→uk 175 → 176, ru→en 145 → 157, uk→en 141 → 152.

### Misses, set `pair`
| Words | Cause | What about it |
|---|---|---|
| `don't`, `it's`, `can't`, `I'm`, `let's`, `what's`, `you're` | frequency class 0: the en list splits at the apostrophe | ticket 118 |
| `будь` (`,elm`), `був` (`,ed`) | the comma key split off: `elm` is an English word, `ed` short | ticket 119 |
| `это` (`'nj`), `хто` (`[nj`), `жди` (`;lb`), `теж` (`nt;`), `їду`, `їси` | punctuation key at the edge, short core (§5.4 step 2) | by design; 119 looks at `,` and `;` |
| `як ти`, `де ти`, `а ти`, `що це`, `і я`, `ну` alone and the like | only short words, no long or listed one to confirm them (ADR-0006) | by design |
| `ну` (`ye`) | an English word; the `pair` Evidence is not reached (ADR-0056) | by design |
| `ты`, `ти` before a word of both languages (`ты дома`, `ты на работе`) | `ты` and `ті` too close while no language is known (ADR-0055) | by design |
| `роботі` (`hj,jns`) first in the history | `Ambiguous` with ru `роботы` (ADR-0026) | by design |
| `here` (`руку`), `the` (`еру`), `hey` (`рун`), `new` (`туц`), `ask` (`філ`), and ru, uk words typed on each other's layouts (`ты` is `ті`) | a word of the language typed in, or of another enabled one (ADR-0036) | by design |
| `ок` (`jr`), `at` (`фе`), `па` (`gf`), one-word replies | short words not listed (ADR-0049) | by design |
| `christmas`, `пока-пока` | no form of the lexicon (`Christmas` with a capital) | by design (ADR-0005) |

### Measured on the gate split
Local packs built on Windows (their bytes differ from CI's Linux ones; the forms are the same), `master`'s packs and code → this branch:
- **`normal.verified`:** FP en 4, ru 5, uk 9; wrong ru→en 3, uk→en 0, en→ru 14, uk→ru 0, en→uk 16, ru→uk 2, all unchanged. Recall unchanged; `где` adds 363
  correctable tokens en→ru, all corrected (raw recall 75.66 → 75.80 %).
- **`pair`:** short words right ru→en 41,280 → 42,024, uk→en 38,862 → 39,439, en→ru 42,654 → 42,944, en→uk 43,688 → 43,982, ru→uk 2,913 → 2,940, uk→ru 884;
  wrong ones, wrong conversions and changes of clean text unchanged. Authored sets: no false positive with either set.
- **Regression set** 208 cases (27 new), 0 failures. **Golden suite on the real packs:** 35 differences, none new.
- **`calibrate-short`:** the replay decides every token of the calibration split as the engine did; `short.verified` found as committed.
- **Checked by mutation:** eight in Core, each failing a test. Two survived at first: one showed a condition that changed nothing (removed), the other a
  test too weak (the user's layout switch in the short word; strengthened).
- **Stability self-check** (`docs/TEST-STABILITY.md` §1): the new tests replay keystrokes on fake time, read files or call the harness; no thread, timer, wall
  clock or session state of their own: no check applies. **Repeated runs** (§2): Core.Tests `PairAfterDeletionTests`, `ShortWordRunTests`,
  `ListedShortWordTests`, `GoldenSuiteTests`; EvalHarness.Tests `PhraseModeTests`, `CliTests`, `RepositoryCorporaTests`; LangPackBuilder.Tests
  `SourceManifestTests`, `RepositorySourcesTests`: 10 of 10 each, the three projects running beside each other. No test of Platform.Windows, E2E or App changed.
- **CI:** [run 51416365386](https://github.com/AlexLikholay/lang-switcher/actions/runs/51416365386) (push) on `73bac82`: all 9 jobs green (both test
  jobs, packs, the five quality gates, perf gate); on `windows-latest` 5135 tests in 11 projects, on `ubuntu-latest` 4070 in 8, none failed or
  skipped. The gate's numbers and the phrases are those measured locally; `docs/packs/README.md` is its pack report.
- **Manual round (the user, 2026-12-24; Notepad and Telegram, pair on, typo mode `auto`):** no difference reported but three, none new here, each replayed on
  the same packs. (1) `ult ns&` and `ns ult&` stayed in Telegram once and could not be repeated: they stay after four or more Ukrainian labels in the
  field (`Ambiguous`, the unseen twin of ADR-0038), and the history expires after 10 minutes. The log has 4 `Ambiguous` and no refused verification.
  (2) `добрій день` in Telegram: `lj,hsq ltym` (`добрый`) gives it after a single Ukrainian label. (3) `nb lt&` (`ти де?`) stays: two short words, none
  listed (ADR-0006). Ticket 120 has (2) and (3).
