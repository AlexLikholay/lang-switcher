# ADR-0072: A word with a typo and its neighbours convert together

Status: Accepted · 2026-12-25 (ticket 116; decisions of the user, on the measurement below) · Amends ADR-0006, ADR-0035, ADR-0057; ARCHITECTURE §5.4 step 9, §5.6, §5.7

## Context
A typo in one word of a phrase typed in the wrong layout leaves its neighbour as typed (ticket 116, real packs, pair on):

- **A.** `zr cghhfdb␣` in the mode `auto` gives `zr справи␣`. The combined correction (ADR-0035) never takes the short words before it.
- **B.** `lj,bhq ltym␣` gives `lj,bhq день␣`. The first word alone has a combined hint only: its best fix leads the next one by less than
  `combined.auto` asks for (19.5). The next word then converts, and that evidence is not used.

## Decision
### A. A combined correction takes the short words before it
1. A combined correction takes the short-word run before it as an exact conversion does: up to four words, each under every condition of the
   pair and the `pair` set (ADR-0006, ADR-0055 to ADR-0058). Only where the pair is on. A typo correction of the current layout takes none.
2. A combined hint covers the same run: its text is the whole phrase (`zr cghhfdb` → `як справи`), and accepting it types that.

### B. A converted word takes the mistyped word before it
3. A word that converts exactly takes the word right before it where that one was left as typed, one Space away, and has a combined candidate
   in the conversion's direction. Every hard rule of typo correction holds for it, a typo exception included. So `config ltym␣` keeps `config`.
4. **Mode `auto`:** it is corrected with the converted word where it meets a new threshold set, `combined.next`: act 16, margin 10. The margin is
   over every other typo text of the word, the current layout's language included.
5. **Mode `hint`, and in `auto` below that set:** the word stays, and its hint comes back for both words where `combined.hint` is met
   (`lj,bhq день` → `добрий день`), so that one press fixes it. It is not counted as ignored in between.
6. Where two fixes are too close the word stays as typed. Its layout alone is never changed: ADR-0005 allows dictionary words only.
7. Where the conversion names no language (`день`), the mistyped word may tell it, as a short word does (ADR-0055).
8. Only where the text can be read, and not in ALL CAPS. The short words before the mistyped one join where the pair is on. B itself follows the typo
   mode, not the pair's switch. A mistyped word that joins other text stays, and the word after it converts by itself.

### Both
9. It is one correction: one plan, one undo, one third Backspace (ADR-0051), one journal entry of kind typo.

## Measurement before acceptance
Prototypes, set `pair`, the committed weights and packs.

**Whole documents, gate split** (CI's combined mode, one word in four with a typo). Recall of correctable typo tokens, %, and wrong fixes per 1,000
typo tokens (CI's limit: 1). A alone changes neither.

| Direction | Today | **B at 16 / 10** | B at 14 / 10 | B at 14 / 8 |
|---|---|---|---|---|
| en→ru | 70.07, 0.64 | **76.58, 0.82** | 76.67, 0.89 | 78.83, 0.97 |
| en→uk | 68.54, 0.41 | **76.31, 0.61** | 76.61, 0.70 | 78.26, 0.88 |
| ru→en | 75.81, 0.50 | **82.78, 0.79** | 82.79, 0.82 | 84.85, **1.04** |
| uk→en | 75.76, 0.32 | **82.59, 0.64** | 82.60, 0.64 | 84.63, 0.86 |
| ru→uk | 63.56, 0.85 | **67.34, 0.85** | 67.70, 0.85 | 68.27, 0.85 |
| uk→ru | 44.82, 0.33 | **46.79, 0.33** | 46.94, 0.33 | 47.31, 0.33 |

False positives of clean text, the authored sets, and the regression set (0 failures) are as today (measured at 14 / 10, the looser of the two).

**Phrases, gate split:** 41,668 runs of four words, one with a typo, each in a field of its own, all six directions.

| | Today | A | A and B at 16 / 10 |
|---|---|---|---|
| Phrases right as a whole | 11,104 | 13,191 | 14,591 |
| Typo words right / wrong | 17,373 / 54 | 17,373 / 54 | 19,157 / 60 |
| Short words before the typo right, of 18,720 | 12,667 | 15,397 | 15,731 |
| Other words made another text | 37 | 37 | 42 |

Chat phrases with one typo, of 2,670: right as a whole 947 → 1,088 (A) → 1,138 (A and B).

**The danger of B** is a word of the layout typed in that no pack has (a name, a term), then a word in the wrong layout. Clean corpora never show it, so
pairs were made: 75,858 such words over both splits, each before three words of another language. At 14 / 10 B changed 4 of them, all with a
bracket or a sign at the edge or misspelt themselves.

The set was chosen on the calibration split: 14 / 10 gives 7,645 right fixes and 24 wrong ones, 16 / 10 gives 7,387 and 18, 14 / 8 gives 9,251 and 42.

## Consequences
- `zr cghhfdb␣` → `як справи␣`, `lj,bhq ltym␣` → `добрий день␣`, `ghbdnt rfr ltkf␣` → `привет как дела␣` in `auto`.
- **`lj,hq ltym␣` keeps its first word** in every mode: `добрй` is one letter from `добрий` and from `добрый`, and `день` is a word of both languages.
- `zr cghfbd␣` stays: the long word has no fix that is clear enough, and no word after it. Ticket 117.
- A wrong fix may now replace a word the user has already left behind. It is still one undo.
- An accepted hint may replace two words or more, and ends the undo window of the conversion it came back with.
- `thresholds.json` is format 5, with `combined.next`, chosen by hand on the measurement: `eval calibrate` does not search it.
- EvalHarness gains the typo-phrase mode, reported and not gated. CI's limit on combined wrong fixes holds for B as it does today.

## Alternatives
- **B at 14 / 8:** about 2 points more recall, but ru→en breaks CI's limit on wrong fixes.
- **B in the mode `hint` as well:** fewer key presses, but the mode promises to change no misspelt word by itself.
- **Change the layout and keep the typo** (`добрй день`): readable, but no dictionary word (ADR-0005), and nothing then tells a typo from a name.
- **Look past short words** (`lj,bhq yt ltym`): 256 more right fixes and 2 wrong ones on 42,000 phrases of the calibration split. The farther word is less
  surely of the same language. Rejected.
- **B after a combined correction too:** 1 more right fix, 6 more wrong words. Rejected.
