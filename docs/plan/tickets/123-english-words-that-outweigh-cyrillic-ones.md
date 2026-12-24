# 123 — English abbreviations and rare words that outweigh common Cyrillic ones [cloud]

| Field | Value |
|---|---|
| Milestone | M7 — App, UI, onboarding |
| Environment | `cloud` |
| Size | M |
| Status | In progress |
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
- [ ] The measured list, with an outcome and a reason for each candidate that wins back 5 tokens or more.
- [ ] The ADR with false positives, wrong conversions and recall before and after, technical and chat phrases in English included.
- [ ] Regression cases for each word that changes, and for English text that must stay (`the db is down`, `tot`, `Lt. Smith`).
- [ ] The gates pass; no threshold target is loosened.

## Test plan
EvalHarness tests of the measurement; Core tests if a rule changes; regression cases on the real packs; the gate split.

## Definition of Done (CLAUDE.md)
- [ ] Acceptance criteria restated, tests listed, task list created
- [ ] Tests written first and observed failing for the right reason
- [ ] Smallest change that makes them pass
- [ ] `dotnet build -warnaserror` and `dotnet test` fully green
- [ ] EvalHarness gates
- [ ] Self-review against this ticket, ARCHITECTURE and CLAUDE.md; no dead code or untracked TODOs
- [ ] Docs updated; commit message references `#123`
- [ ] Report: what was done, test counts, deferred items, open questions
