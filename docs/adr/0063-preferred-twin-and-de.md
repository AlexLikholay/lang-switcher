# ADR-0063: A preferred twin (`добрый`), and `де` as a listed short word

Status: Accepted · 2026-12-24 (ticket 120; decision of the user, on the measurement below) · Amends ADR-0026, ADR-0038, ADR-0049, ADR-0056; ARCHITECTURE §5.4 steps 2, 4, 7, 8, §7.1, §7.3

## Context
Two wishes of the user from the manual round of 114.

- **`добрый`.** After one Ukrainian word in the same message, `lj,hsq ltym␣` gives `добрій день␣`: one label moves the context prior as far as eight.
  On the Ukrainian layout the same keys type `добрій`, a word of the uk lexicon, which the veto keeps. The corpora (495,801 uk words) have
  no `добрій`; ru has 37 `добрый`, 11 of them first in a document.
- **`де`.** `nb lt&␣` (`ти де?`) and `lt nb&␣` (`де ти?`) are only short words, none of them listed, so nothing converts.

The ticket's idea of "a form without a frequency gives way" does not fit: `добрій` has frequency class 9 in the uk pack (`добрый` 16). The two
scores are 7.9 apart without context.

## Measurement before acceptance
Prototypes, set `pair`, the committed thresholds and packs.

**Calibration split.** Wrong: conversions to a wrong language. Short words right: en→uk.

| Variant | FP en / ru / uk | Wrong en→ru | Wrong en→uk | Short words right | `добрый` after 1 uk word | `добрій` on the uk layout |
|---|---|---|---|---|---|---|
| As it is | 15 / 4 / 8 | 17 | 14 | 44,128 | no | no |
| The prior grows to 4 labels | 15 / 4 / 8 | 15 | **18** | 44,108 | yes | no |
| The prior grows to 8 labels | **19** / 4 / **9** | 16 | **18** | 44,085 | yes | no |
| Any twin 7.9 ahead wins at a sentence start | 15 / 4 / **9** | **18** | 14 | 44,128 | yes | yes |
| `добрый` as a preferred twin (1) | 15 / 4 / 8 | 17 | 14 | 44,128 | yes | yes |
| `де` as a sentence-start word | 15 / 4 / 8 | 17 | 14 | 44,135 | – | – |
| `де` as a listed short word (2) | 15 / 4 / 8 | 17 | 14 | 44,156 | – | – |
| **1, 2 and 3 together** | **15 / 4 / 8** | **17** | **14** | **44,156** | **yes** | **yes** |

**Gate split,** the same prototypes:

| Variant | FP en / ru / uk | Wrong en→ru | Wrong en→uk | Short words right en→uk | Recall uk→ru, % |
|---|---|---|---|---|---|
| As it is | 5 / 5 / 9 | 15 | 16 | 43,982 | 96.30 |
| The prior grows to 4 labels | **6** / 5 / **11** | 6 | **18** | 43,961 | 97.22 |
| 1, with `де` as a sentence-start word | 5 / 5 / 9 | 15 | 16 | 43,986 | 96.33 |
| **1, 2 and 3 together** | **5 / 5 / 9** | **16** | **16** | **43,995** | **96.33** |

- The one wrong conversion more is in a Russian biography of `Жиль де Рэ`: the particle `де` converts, labels the history Ukrainian, and `Жанны` becomes `Жанні`;
  about a dozen words after it stay as typed. The harness refuses layout switches, so all of the text is typed on US.
- The growing prior has fewer wrong conversions en→ru here (6), but not on the calibration split, and more of everything else on both.
- The other directions' wrong conversions, the regression set (0 failures of 213) and the golden suite on the real packs (35 differences) do not change with 1, 2 and 3.
- Messages of two languages in one field (`--messages`): no wrong conversion more; one word of 16,196 less corrected en→ru.
- Chat phrases corrected whole: uk→ru 15 → 17 of 36, en→uk 172 → 173 of 208, the others the same, none wrong.
- Typo correction was left out of the prototypes; the full gate runs with the implementation.

**Which other words each one changes** (`eval misses`, calibration split):
- The growing prior (4 labels): 366 misses gone and 988 new, among them `,skf` → `біла` for `была`, and 98 `isn't` typed on the Ukrainian layout.
- Any twin 7.9 ahead: 41 gone, 2 new: `Біл` → `Был` in clean text, `сходы` for `c[jls`. Typed by hand, it also gives `Милій мамі␣` → `Милый мамы␣`,
  `Красивій␣` → `Красивый␣` and `біло␣` → `было␣`. No threshold separates these from `добрій`: `милій` is 9.9 behind, `біло` 11.4, `добрій` 7.9.
- The three together: 3 gone, 1 new (`rfatnthsq&`, `кафетерій?`), all through the labels of the words around them.

**`де`.** Its keys `lt` have three clean tokens in the en corpora, all `Lt.`, and none in the authored sets, code and logs included. They hold no shell, where
`-lt` is an operator: listed without decision 3, `if [ $a -lt 5 ]` typed first in a field becomes `if [ $a -де 5 ї`. A hyphen stands right before a
listed word of its own language twice in the corpora of all three languages (`-of`, `-на,`).

## Decision
1. **A preferred twin.** A pack may list a word of 3 letters or more with the languages from whose layouts it is preferred (`preferredTwins`); ru lists `добрый` from
   en and uk. Its twin is the text the same keys type in another layout of its script (`добрій`).
   - *From a layout of another script* (US): the twin is no rival of the listed word, unless its language has at least 4 of the history's labels
     and three quarters of them (ADR-0038's strong history). Then the scores and the tie-break decide as before.
   - *From a layout of the twin's language* (Ukrainian): at a sentence start (ADR-0056) the twin gives way though it is a word there, in the normal
     profile, where the text can be read, not in ALL CAPS, where the listed word leads by `normal.verified`'s margin, the context prior included. One Ukrainian label is enough to keep it.
2. **`де` is a listed short word from en** (ADR-0049). With the pair on it takes `ти` along (ADR-0059).
3. **A listed short word right after a hyphen stays as typed** (`-lt`, `-lf`): a hyphen before two letters is an option, not a word.
4. **At a sentence start a listed short word wins over a word of the current language** (decision of the user, 2026-12-24, after the manual check of the
   first version): `Lt nb&␣` → `Де ти?␣`, though `Lt` (*lieutenant*) is an English word. The conditions are those of 1 on the twin's layout: the first word of a field, or after
   Enter or `.`, `!`, `?`, `…`; a lead by `normal.verified`'s margin with the context prior included. On the real packs `Де` leads `Lt` by 6.1 of the 5.5 needed, so one English word
   before it in the message keeps `Lt`.

No weight, threshold or limit of a gate changes.

## Consequences
- `привіт lj,hsq ltym␣` → `привіт добрый день␣`; first in a message `добрій день␣` on the Ukrainian layout → `добрый день␣`; `nb lt&␣` → `ти де?␣`, `lt nb&␣` → `де ти?␣`.
- **`Добрій людині␣` first in a Ukrainian message becomes `Добрый людині␣`.** It is correct Ukrainian (*to a kind person*), and the corpora have none. The way out is an undo, which
  also records an exception. In the middle of a sentence, and after a Ukrainian word, `добрій` stays.
- **`lt` alone in technical English converts:** `lt means less` first in a field becomes `де means less`. After English words it stays (`use lt instead`).
- **`Lt Smith` first in a message becomes `Де Smith`.** `Lt. Smith` with its full stop stays, and so do `Hello. Lt Smith` and `We met Lt Smith`. The corpora have only `Lt.`,
  five times and never first. `Lt` is the only word that any listed short word meets (each checked in lower case and capitalised, where letter keys type it).
- The list starts with one word and grows only from reports, each word measured.
- **A twin in the user's dictionary keeps its place** on both paths: a user who adds `добрій` gets it.
- New bytes and SHA-256 of all three packs: each manifest carries the new list, empty in en and uk.

## Alternatives
- **`добрый` from US only.** Nothing correct is ever changed, but `добрій день` on the Ukrainian layout stays.
- **`де` at a sentence start only.** `де ти?` converts and `ти де?` does not; nothing in the middle of technical text changes.
- **`добрій` out of the uk lexicon,** as `ult` left the en one (ADR-0060). Tried: `моїй добрій␣` → `моїй добрый␣` in the middle of a Ukrainian sentence.
- **`lt` as a not-word of en** (ADR-0056). Tried for 4: the middle of English text changes too (`We met Lt Smith␣` → `We met Де Smith␣`, `use lt instead`).
- **A growing prior, or any twin far enough ahead:** the table above.
