# 123 — English abbreviations and rare words that outweigh common Cyrillic ones [cloud]

| Field | Value |
|---|---|
| Milestone | M7 — App, UI, onboarding |
| Environment | `cloud` |
| Size | M |
| Status | Done |
| Blocked by | 120 |
| Blocks | – |

## Goal
No common Russian or Ukrainian word stays as typed on US only because its keys type an English abbreviation or rarity. Wish of the user (2026-12-24, after `Lt` in 120):
`Lt` is hardly the only one. So far each was found by hand: `zr`, `nb`, `wt`, `pf`, `kb`, `yb` (112), `ult` (114), `Lt` (120).

## Found (2026-12-24, the corpora of both splits and the authored sets; words typed with letter keys only)
Tokens of ru and uk whose keys on US type a word of the en lexicon, which the veto keeps, **and that no clean English text has in that case**:

| | Forms | Tokens | Of them 3 letters or more |
|---|---|---|---|
| ru | 34 of 54 blocked | 413 of 1,495 | 308 |
| uk | 34 of 49 blocked | 4,344 of 4,768 | 143 |

The most frequent; class in brackets, *lead* is the score of the Cyrillic word less the English one's, without context (`normal.verified`: act 10.75, margin 5.5):

| English | Cyrillic | Tokens | Lead |
|---|---|---|---|
| `db`, `Db` (9) | uk `ви` (22) | 1,860 | 20.6 |
| `vb`, `Vb` (5) | uk `ми` (22) | 2,179 | 26.9 (converts at a sentence start, ADR-0056) |
| `tot`, `Tot` (10) | ru `еще` (22) | 144 | 14.7 |
| `dbl`, `Dbl` (2) | ru, uk `вид` (18, 17) | 132 | 21.7 to 22.9 |
| `Ye` (14) | ru, uk `Ну` (20, 21) | 168 | 8.6, 10.0 |
| `uhf`, `Uhf` (8) | uk `гра` (17) | 32 | 12.5 |
| `Sp` (11) | uk `Із` (22) | 34 | 15.6 |
| `jr` (13) | uk `ок` (17) | 16 | 6.1 |
| `ctn` (2), `ctr` (3), `pkt` (2) | `сет`, `сек`, `зле` | 16 | 12.6 to 17.3 |

- Clean tokens of the corpora prove little for technical text and chats: people do write `db`, `tot`, `jr`, `ctr`. ADR-0056 and ADR-0060 kept `db`, `dbl` and `uhf` as words for that.
- A low lead is a reason to keep the English word: `tut` / `еге` 3.3, `lei` / `душ` 5.0, `Hen` / `Рут` −2.4.
- `lt` as a not-word was tried in 120: it changed `We met Lt Smith` and `use lt instead`. Dropping a form costs the middle of English text; giving way at a sentence start does not.

## Scope
**In**
- A repeatable measurement (an `eval` command, as `short-words` is for two letters): every form of the en lexicon whose keys type a ru or uk word, with both classes, the lead, clean
  occurrences by position and what a conversion wins back; words typed with punctuation keys too. Full lexicons, not only corpus words, so that chat words the corpora lack show up.
- For each candidate one of three outcomes, with the user: no word (`notWords`), gives way at a sentence start, or stays. Ask whether the last two can be **one rule by lead**
  instead of lists: a word of the current language gives way at a sentence start to any word that leads by the margin, as ADR-0063 has it for listed ones. That rule changed
  correct Ukrainian between ru and uk (`Милій мамі`, 120); between scripts it is not measured.
- Whether abbreviations can be told from words in the source (SCOWL marks them, Hunspell en_US does not).
- The other direction in short: ru and uk abbreviations that block common English words.
- A new ADR, accepted by the user before code.

**Out:** pairs of ru and uk words (120); words with an apostrophe (118); words that start with the comma key (119).

## References
ADR-0005, 0036, 0056, 0060, 0063; ARCHITECTURE §5.4 steps 2, 4, 9, §7.3; `docs/eval/SHORT-WORDS.md`; tickets 038, 112, 114, 120.

## Projects and interfaces
`EvalHarness`, `data/sources`, `LangPackBuilder` (`notWords` takes 2 or 3 letters now), possibly `Core` (`DecisionPolicy`), `data/eval/regression`.

## Acceptance criteria
- [x] The measured list, with an outcome and a reason for each candidate that wins back 5 tokens or more.
- [x] The ADR with false positives, wrong conversions and recall before and after, technical and chat phrases in English included.
- [x] Regression cases for each word that changes, and for English text that must stay (`the db is down`, `tot`, `Lt. Smith`).
- [x] The gates pass; no threshold target is loosened.

## Test plan
EvalHarness tests of the measurement; Core tests if a rule changes; regression cases on the real packs; the gate split.

## Definition of Done (CLAUDE.md)
- [x] Acceptance criteria restated, tests listed, task list created
- [x] Tests written first and observed failing for the right reason
- [x] Smallest change that makes them pass
- [x] `dotnet build -warnaserror` and `dotnet test` fully green
- [x] EvalHarness gates
- [x] Self-review against this ticket, ARCHITECTURE and CLAUDE.md; no dead code or untracked TODOs
- [x] Docs updated; commit message references `#123`
- [x] Report: what was done, test counts, deferred items, open questions

## Implementation notes (2026-12-24)
- **One rule by lead instead of lists (ADR-0066, accepted by the user before the engine changed, variant H).** A word the veto or ADR-0036 keeps gives way to the text of the same keys in another script that
  leads it by 17.5, the context included. No word was listed, and none became a not-word: the third outcome of the scope, one rule, replaces the choice per word. `docs/eval/BLOCKED-WORDS.md`
  has the outcome and reason of each word that wins back 5 tokens or more.
- **Found: the other direction is the larger one.** 53,613 and 57,937 tokens of English typed on the Russian and Ukrainian layout against 2,948 and 7,435 from US, `the` (`еру`) alone 33,150.
- **Measured with** `eval blocked-words`: it walks the target language's lexicon, so it finds words typed with punctuation keys and words the corpora lack.
- **Abbreviations in SCOWL** were not looked into: the lead tells them apart without a source that marks them.
- **Beyond the prototype:** a word that gives way takes the short words before it (`шт еру` → `in the`), found by a test; a word of the user lexicon gets no boost as the text given way to, else
  every user word would lift the veto on its keys (`forbidden/hello-user-word-on-its-keys`).
- **`EvalHarness`:** the replay and the calibration decide blocked words as the engine does; `calibrate-short` found `short.verified` as committed (17.5 / 30), every token of the calibration split decided alike.

### Changed test support, no expectation loosened
- `TestThresholds.Lowest` has `short.verified` out of reach, since at the lowest one every vetoed word gives way and no hard rule can be seen; the tests of listed short words use `LowestWithShortWords`, as before.
- The golden suite's fixture `short.verified` act 8 → 16: at 8 `hello vs ghbdtn` changed `vs`, which has to stay. All 260 cases expect what they did.
- `PreferredTwinTests.OnTheTwinsLayout_AListedTextOfAnotherScript_IsNoTwin`: `hello` led `руддщ` by 27, which gives way under ADR-0066; it leads by 17 now, so that the test still shows that the list does nothing there.

### Measured on the gate split, before → after
- **`pair`:** raw recall ru→en 82.47 → 91.08 %, uk→en 81.40 → 90.83 %, en→uk 94.18 → 94.77 %, en→ru 91.38 → 91.49 %; uk→ru 71.42 % and ru→uk 86.49 % unchanged. False positives en 5, ru 5, uk 9 and wrong conversions
  (3, 0, 16, 16, 2, 0) unchanged. `eval gate` passed.
- **`normal.verified`:** false positives 4, 5, 9 unchanged; `eval gate` passed. Authored sets: no false positive with either set. Chat phrases: none wrong.
- **Regression set** 267 cases (`blocked-words.tsv`, 34 new), 0 failures. **Golden suite on the real packs:** 35 differences of 260, as before.
- **Tests:** 4277 on Linux in 8 projects (4222 before), none skipped. 13 of the new ones failed before the engine changed.
- **Checked by mutation:** 24 in Core; eight survived at first: one showed a condition that changed nothing (removed), seven got tests.
- **Stability self-check** (`docs/TEST-STABILITY.md` §1): keystrokes on fake time, memory and files; no thread, timer or wall clock of their own: no check applies. **Repeated runs** (§2), three projects beside each other:
  Core.Tests `BlockedWordTests`, `ListedShortWordTests`, `ShortWordRunTests`, `SentenceStartTests`, `PreferredTwinTests`, `UndoWindowTests`, `GoldenSuiteTests`; EvalHarness.Tests `BlockedWordsTests`, `CalibrationTests`,
  `ShortWordsTests`; LanguagePacks.Tests `LexiconTests`: 10 of 10 each.
- **What stays by design:** `The` first in a message (`Еру`, 17.3) while Ukrainian is enabled; `tot`, `uhf` first; `ви` alone; `Ye`, `jr`, `her`, `here`; words with a punctuation key at the edge (`був` as `,ed`, `будь` as `,elm`: ticket 119).
- **The known cost:** `Іру` first in a Ukrainian message becomes `She`, `иге` becomes `but`, `dbl` first becomes `вид` (ADR-0066).
- **Manual round** (the user, 2026-12-25): with 118 and 119, in the notes of 118. `dbl` → `вид` and `Іру` → `She` are accepted; `The` first in a message is ticket 125.
- **CI:** [run 51670527575](https://github.com/AlexLikholay/lang-switcher/actions/runs/51670527575) (push) on `4a457f7`: all 9 jobs green (both test jobs, packs, the five quality gates, perf gate); 5369 tests in 11
  projects on `windows-latest`, 4277 in 8 on `ubuntu-latest`, none failed or skipped. The run before it, on `5171d82`, failed on a 503 while the Hunspell reference dictionaries were downloaded.
