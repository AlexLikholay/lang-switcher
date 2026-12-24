# ADR-0066: A word gives way to one of another script that leads it far enough

Status: Accepted · 2026-12-24 (ticket 123; decision of the user, variant H of the measurement below) · Amends ADR-0005, ADR-0036, ADR-0056; ARCHITECTURE §5.4 steps 4, 9

## Context
The veto (ADR-0005) keeps every word of the current language, however rare, and ADR-0036 every word of another enabled language. So `еще` stays `tot`, `ви` stays `db`.
Each case so far was found by hand and put on a list (ADR-0056, 0060, 0063).

`eval blocked-words` now lists them all, from the full lexicons (both splits, tokens a conversion would win back):

| Direction | Blocked words | That win back 5 tokens or more | Their tokens | The largest |
|---|---|---|---|---|
| en→ru | 535 | 37 | 2,948 | `ещё`, `всё`, `мы`, `еще` (`tot`), `вид` (`dbl`) |
| en→uk | 789 | 48 | 7,435 | `був`, `ми`, `ви` (`db`), `будь`, `між` |
| ru→en | 269 | 50 | 53,613 | `the` (`еру`), `in` (`шт`), `but` (`иге`), `if` (`ша`) |
| uk→en | 334 | 61 | 57,937 | `the`, `in`, `as` (`фі`), `at` (`фе`), `new` (`туц`) |

**The other direction is the larger one by far.** `the` typed on a Russian layout stays `еру`, a rare form in both the Russian and the Ukrainian lexicon: 33,150 tokens of about 500,000 English words.

The *lead*, the word's score less its blocker's, tells the two kinds apart: `the`/`еру` 17.3 to 23.2, `ви`/`db` 20.6, `вид`/`dbl` 22, but `her`/`рук` 7, `here`/`руку` 7, `cells`/`судді` −3.

## Decision
1. **One rule by lead instead of more lists.** A word that the veto or ADR-0036 keeps gives way to the text the same keys type in a layout of **another script** where
   that text's Evidence is at least **17.5**, `short.verified`'s act, and its Margin at least `normal.verified`'s. The Evidence is taken over the as-typed word's best
   reading in every enabled language that has it, **the context prior included**. So English before it in the message keeps `dbl` and `tot`, and Russian before it converts `tot` to `еще`.
2. **Short words in the pair:** in the middle of a sentence too, such a word of 1–2 letters joins the retroactive pair where it has that Evidence (`db` before a Ukrainian
   word, after Ukrainian), with the `pair` set's Margin. Alone it stays, as every short word that is on no list (ADR-0006). A word that gives way by 1 takes the short words
   before it as any conversion does: `шт еру` → `in the` after English.
3. **The conditions of ADR-0063:** normal profile, the text can be read, not in ALL CAPS, no word of the user lexicon in any enabled language. A word the user added gets
   no boost as the text it gives way to: by ADR-0043 it needs no Evidence, but the veto holds for it.
4. The two texts have the same keys: a word typed with a punctuation key at its edge (`будь`, `,elm`; `між`, `vs;`) stays (ticket 119 looks at the comma key).
5. The lists stay as they are, and none grows. Pairs of ru and uk words are untouched.

No weight, threshold or limit of a gate changes.

## Measurement before acceptance
Prototypes, set `pair`, committed thresholds and packs. "More" is broken tokens corrected beyond today's.

**Gate split.** False positives en 5, ru 5, uk 9 and wrong conversions (ru→en 3, uk→en 0, en→ru 16, en→uk 16, ru→uk 2, uk→ru 0) are the same in every row but the last.

| Variant | en→ru more | en→uk more | ru→en more | uk→en more |
|---|---|---|---|---|
| A: 10.75 at a sentence start, words of 3 letters or more | 14 | 6 | 75 | 295 |
| B: A, and 17.5 elsewhere | 108 | 44 | 1,100 | 740 |
| C: B, and the pair (2) | 280 | 1,405 | 4,071 | 2,826 |
| F: C, and words of both ru and uk | 280 | 1,405 | 21,298 | 20,040 |
| G: F, and words ADR-0036 keeps | 280 | 1,405 | 22,425 | 24,336 |
| **H: G without the lower threshold at a sentence start (accepted)** | **273** | **1,401** | **21,837** | **23,745** |
| E: C with lower thresholds (5.5, 10.75, 14.25) and short words alone | 363 | 1,508 | 4,332 | 3,030, and uk→ru **6 wrong** |

Raw recall with H: ru→en 82.47 → 90.25 %, uk→en 81.40 → 89.86 %, en→uk 94.18 → 94.77 %, en→ru 91.38 → 91.48 %.

**As implemented** (H, and the short words before a word that gives way): ru→en 24,168 more (raw recall 91.08 %), uk→en 26,471 (90.83 %), en→ru 287, en→uk 1,408; false positives and
wrong conversions as before.

**Calibration split,** G only: false positives (15, 4, 8) and wrong conversions the same; ru→en 21,613 more, uk→en 23,309 more.
**With G,** which changes more than H: no false positive in the authored sets, no phrase of the chat phrases wrong, regression set 0 failures of 233.

**Phrases written to break it** (172, each first in a field and after two words of its language), changed beyond today's:

| | G | H |
|---|---|---|
| Technical and chat English | 13: `tot up the numbers`, `uhf radio`, `pkt loss`, `ctr is low`, `dbl check` … | 2: `dbl check this` → `вид check this`, `Dbl espresso` |
| Russian | 11 | 4: `при иге монголов` → `при but монголов`, `Иге`, `иге`, `вшу` |
| Ukrainian | 13 | 4: `Іру бачив` → `She бачив`, `Іру`, `туц` (twice) |

`the db is down`, `restart db now`, `tot`, `Lt. Smith` stay with H.

## Consequences
- **Correct words that change, all rare:** `Іру` (the name *Іра*, accusative) first in a Ukrainian message becomes `She`; `иге` becomes `but` unless a word of Russian alone is before it;
  `dbl` first in an English message becomes `вид`. The corpora have none of them, so no gate shows it. The way out is an undo, *Never like this* or the user dictionary.
- **`The` first in a message stays `Еру`** while Ukrainian is enabled: its lead over the Ukrainian `еру` is 17.3. After an English word it converts.
- **Stays as typed:** `tot` and `uhf` first in a message (leads 14.7, 12.5), `Ye` (`Ну`, 8.6 to 10), `jr` (`ок`), `ви` alone, `her` and `here`.
- ADR-0036's reason, a Russian word typed on the Ukrainian layout, holds: wrong conversions uk→ru and ru→uk do not change.
- 17.5 is now the threshold of two rules; a new calibration of `short.verified` would move both.
- `tools/EvalHarness`' correctable tokens (ADR-0023) still leave vetoed words out, so only raw recall shows the gain.

## Alternatives
- **G**, a lower threshold at a sentence start: 2 to 3 % more for almost four times the changed phrases (37 against 10).
- **Lists only** (`еру`, `иге` out of the packs, `db` as a sentence-start word): safe and small, but each word by hand again, and `еру` and `Іру` are real words.
- **From US only** (en→ru, en→uk): no Russian or Ukrainian word ever changes, and 96 % of the gain is lost.
- **Leave out ADR-0036's words** (F with 17.5 only): keeps `при иге` on the Ukrainian layout, loses `but`, `next` and part of `in` there.
- **Abbreviations told from words in SCOWL's own lists:** not looked into; the lead does not need them.
