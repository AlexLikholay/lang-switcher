# ADR-0068: Counts for English words with an apostrophe from wordfreq

Status: Accepted · 2026-12-25 (ticket 118; decision of the user on the measurement below) · Amends ADR-0012, ADR-0037; ARCHITECTURE §7.2, §7.3

## Context
The en frequencies come from the OpenSubtitles list, whose tokens are split at the apostrophe: `don` (4,158,644), `'t` (9,628,970), `'s` (14,291,013), and no `don't`. So every English
form with an apostrophe is a word of the lexicon in frequency class 0. Typed on a Cyrillic layout (`вщтэе`, `шеэы`) it ends in `NoAction(InsufficientEvidence)`. Those are most of the
correctable words still missed ru→en and uk→en on the gate split, and all of them in the chat phrases.

wordfreq's large en list (the list ADR-0037 uses for ru and uk, same commit and licence, CC BY-SA 4.0) keeps such words whole: 18,792 entries, `it's` 2.1 and `don't` 1.6 per 1,000 tokens.

## Decision
1. **The en pack takes the counts of forms with an apostrophe from wordfreq's large en list**, beside the OpenSubtitles list, which keeps every other form.
2. **An adapter of its own, `wordfreq-apostrophes`:** it reads a file as `wordfreq` does and gives only the entries with an apostrophe inside. The pipeline and the join do not change.
3. **The counts are taken as they are,** per 10⁹ tokens, though the OpenSubtitles list has 0.73·10⁹: the classes come out less than one class (0.44) higher than exact ones.
4. The thresholds stay as committed.

`it's` is then in class 22, `don't` 22, `I'm` 21, `you're` 21, `can't` 20, `let's` and `what's` 18.

## Measurement before acceptance
Packs built with the counts put in as a second list, committed thresholds, gate split, set `pair`.

| | Today | **Accepted: apostrophe forms only** | wordfreq for the whole en pack |
|---|---|---|---|
| Correctable recall ru→en / uk→en, % | 99.33 / 99.33 | **99.995 / 99.9995** | 99.996 / 100 |
| Raw recall ru→en / uk→en, % | 91.08 / 90.83 | **91.60 / 91.41** | 91.84 / 91.66 |
| Words more, ru→en / uk→en | | **1,449 / 1,611** | 2,113 / 2,309, but en→ru 240 and en→uk 701 **fewer** |
| False positives en, ru, uk | 5, 5, 9 | **5, 5, 9** | 5, 5, 11 |
| Wrong ru→en, uk→en, en→ru, uk→ru, en→uk, ru→uk | 3, 0, 16, 0, 17, 2 | **3, 0, 16, 0, 17, 2** | 3, 0, 9, 0, 17, 3 |
| Failed regression cases, of 303 | 0 | **0** | **14** |
| Chat phrases whole, ru→en / uk→en, of 170 | 146 / 141 | **153 / 152** | 153 / 152 |
| Typo recall en, % | 31.7 | **31.5** | 42.6 |

- The other directions move by at most 3 words (en→uk 3 fewer, en→ru 1 more). Authored sets: no false positive in any column.
- **Every form tried converts:** 34 contractions and possessives, each also with a capital where it starts with a small letter, first in a field from both layouts; ten of them after four Russian or Ukrainian words too.
- **No Russian or Ukrainian word has the keys of such a form:** of wordfreq's ru and uk lists only 12 fragments no lexicon has (`шэд`, `цєі`) do.
- `normal.verified`: ru→en 1,294 and uk→en 1,302 words more (raw recall 83.82 → 84.28 %, 82.08 → 82.55 %); false positives 4, 5, 9 and wrong conversions 3, 0, 15, 0, 17, 2 as before. `eval gate` passes with both sets.
- `eval calibrate-short` on these packs: the replay decides every token of the calibration split as the engine did, and `short.verified` comes out as committed (17.5 / 30).
- **The full `eval calibrate` could not be run:** at its second recording the replay differs from the engine in 7 decisions and it stops. It does the same on today's packs, so this is no effect of the counts.

## Consequences
- `вщтэе␣` → `don't␣`, `шеэы␣` → `it's␣`, `Шэь␣` → `I'm␣`, and from the Ukrainian layout (`вщтєе␣`).
- Possessives gain as the contractions do (`today's`, class 16).
- **The halves stay counted:** `don` keeps class 23, mostly `don't`'s, and the corpus counts about 2 % more tokens, so 1 word in 27 of the 50,000 most frequent is one class lower. The gate split shows no effect of it.
- The en pack has a second frequency source, in its ledger and in About, where the authors of SUBTLEX, a part of the en list, must be credited; `raw.githubusercontent.com` stays the host.
- A form neither list has, as a rare name's possessive, stays in class 0.

## Alternatives
- **wordfreq for the whole en pack.** More typo recall, but it is a change of every English class: with the committed thresholds it fails 14 regression cases (`the` first in a Ukrainian text, `lt`, `dbl`). It needs new thresholds, and `eval calibrate` does not finish (above).
- **Counts from the halves.** `'s` belongs to `it's`, `what's`, `let's` and every possessive alike, and the list does not say how much to which.
- **Counts scaled to the OpenSubtitles list's size.** The exact classes, for more code in the join; the gate split differs by 13 of 6,623 typo fixes and a handful of words.
