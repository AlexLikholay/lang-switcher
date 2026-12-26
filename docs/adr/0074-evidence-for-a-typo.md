# ADR-0074: What counts as evidence for a typo

Status: Accepted · 2026-12-26 (ticket 117; accepted by the user, on the condition that decision 4 leaves layout conversion as it is; decision 8 and the changes under *Found while building it* came after that and were accepted the same day) · Amends ADR-0035, ADR-0041; ARCHITECTURE §5.7 steps 2–4, §11.1

## Context
In the mode `auto` `пирвет␣` and `gbhdtn␣` give only a hint. `typo.auto` asks for an Evidence of 19.5 and a Margin of 17, and corrects 6 % (en), 16 % (ru) and 11 % (uk) of
real typos. Every token the typo stage scored was recorded on both splits and decided again under each idea of the ticket:

- **The Margin of 17 is held by one word.** Within one language almost no fix is wrong from a Margin of 9 on. 17 keeps out one Ukrainian word typed on the Russian layout
  (`депутатфы`, 16.9): in ru→uk layout conversions alone fill 80 % of the cap on wrong fixes, so the search allows the typo sets none.
- **The length of the word is not used.** A long unknown word one letter from a known one is hardly a word of its own; a short one often is (`upsert`, `делле`, `путти`).
  This is the strongest single signal, and no idea of the ticket named it.
- **The kind of the edit matters more than the key.** Counted per possible edit, a left out letter is about 16 times likelier than any one wrong letter, and a missing half of a
  double letter (`програма` for `программа`) about 13 times likelier than that. The three languages and both halves of the corpora agree.
- **A capitalised unknown word is often a name** (`Boddy`, `Туччи`).

## Decision
1. **The edit term has a value for each kind of edit** instead of 0 and −1, in units of the frequency class: a missing half of a double letter +3; a left out letter, an extra
   double letter, a swap 0; a neighbouring key in place of the right one −2, beside it −2.5; any other wrong letter −4, extra letter −6. They lie between the counts of the
   real-typo corpora (calibration split) and the generator's even mix, as those corpora hold misspellings and few slips of the hand. The same for every language.
2. **The Evidence of a typo text grows with the word:** +1.25 for each letter of the as-typed core over 5, up to 12 letters.
3. **It falls by 5 for a Title-case core.**
4. **The first word of a field is a known sentence start,** where the text read shows nothing or a line break before it (ADR-0064). Without that reading it stays as typed. In `auto` only.
5. **The sets,** found by the calibration: `typo.auto` 18.5 / 9.75, `combined.auto` 23 / 13.25, both hint sets 11.25 / 1. A hint's margin is at least 1, as today. `combined.next` is
   19 / 11, by hand on the calibration split, as ADR-0072 has it.
6. **The calibration keeps more distance from the limits:** clean typo corrections under 60 % of their cap (80 % before), the wrong fixes `typo.auto` makes itself under 40 %, those of a combined direction
   under 60 %. At 80 % it found sets that broke the English limit on the held-out half (12 corrections, 9 allowed). Where layout conversions alone fill a direction's share, the typo and combined
   sets may use the rest of the full cap. A right fix is one into the original's text, whatever layout types it, as `eval run` counts it.
7. **The corpus typo list** (ADR-0041) gains 42 plain misspellings that the new terms bring up, each reviewed in its sentence.
8. **The other language is a rival too.** Russian and Ukrainian type most letters alike, so a mistyped word may be of either. Its fixes in a language whose layout types the same text count in the Margin, and
   are never made themselves. And as for a conversion (ADR-0038), a history strongly of a language that has no fix for the word keeps it as typed. Both only stop corrections; the conversion cycle ignores them.

No limit of ADR-0023, ADR-0035 or ADR-0041 changes. `thresholds.json` becomes format 6 (`weights.length`, `weights.capital`).

## Measurement before acceptance
Replayed, held-out gate split; the values were chosen on the calibration split. en / ru / uk. Limits on clean typo corrections: 9 / 8 / 8.

| | Synthetic typos corrected, % | Real typos corrected, % | Clean words changed |
|---|---|---|---|
| Today | 31 / 36 / 41 | 6 / 16 / 11 | 0 / 2 / 1 |
| A Margin of its own between fixes (idea 1) | 37 / 42 / 47 | 8 / 20 / 14 | **18** / 2 / 2 |
| Kinds of edits (idea 2) | 40 / 43 / 47 | 15 / 28 / 16 | 4 / 3 / 2 |
| Length alone | 46 / 54 / 56 | 14 / 26 / 16 | 0 / 2 / 1 |
| Capital letter alone | 31 / 35 / 40 | 6 / 16 / 11 | 0 / 2 / 1 |
| **Decisions 1–3 and 5–7** (as proposed: 18.5 / 11.5, 23 / 12) | **59 / 65 / 66** | **37 / 44 / 27** | **5 / 7 / 5** |

- **Wrong fixes** of synthetic typos, without those of layout conversions: 0 / 7 / 2 of 28,020 / 39,113 / 34,237 (limits 28 / 39 / 34).
- **The first word of a field** (decision 4, measured beside a close variant of the sets): 42 more real ru typos right of 933, 2 more in uk, none in en; no clean word changed on either half.
- **Combined corrections** of real typos: ru→en 53 → 76 %, uk→en 51 → 75, en→ru 42 → 57, en→uk 37 → 52, ru→uk 28 → 41, uk→ru 18 → 33. Wrong fixes at most 0.85 per 1,000 (limit 1), without ADR-0072's words before.
- **`пирвет` and `gbhdtn`** have a Margin of 14: both become `привет`. `человке` (`человек` or `человеке`, 5.6) stays a hint.

## Found while building it
The engine itself on the gate split (`eval run`, set `pair`), before → after, en / ru / uk:

| | Before | After | Limit |
|---|---|---|---|
| Synthetic typos corrected, % | 31.5 / 35.9 / 40.8 | 60.9 / 66.5 / 67.0 | |
| Real typos corrected, of 1,684 / 933 / 897 | 104 / 84 / 53 | 614 / 282 / 136 | |
| Clean words changed by a typo correction | 0 / 4 / 1 (0 / 2 / 1 with the longer list) | 7 / 8 / 5 | 9 / 8 / 8 |
| Wrong fixes per 1,000 | 0.04 / 0.38 / 0.35 | 0.11 / 0.59 / 0.44 | 1 |

- **The proposed sets alone failed CI's limit** on wrong fixes ru→uk (1.06 per 1,000), and in phrases of four words in a field of their own a word went into the wrong Cyrillic language more often: uk→ru 28 (15 before),
  ru→uk 23 (7 before). Decision 8 brought these to 0.92, 0 and 5. With it the calibration moved `typo.auto`'s margin from 11.5 to 9.75.
- **Combined corrections,** recall % and wrong fixes per 1,000: ru→en 82.8, 0.79 → 79.8, 0.61; uk→en 82.6, 0.64 → 79.7, 0.54; en→ru 76.6, 0.82 → 75.6, 0.82; en→uk 76.3, 0.61 → 76.4, 0.67; ru→uk 67.3, 0.85 → 73.5, 0.92;
  uk→ru 46.8, 0.33 → 56.1, 0.49. Synthetic combined typos lose up to 3 points: the generator makes only neighbouring-key slips, which the edit term now trusts less.
- **The condition holds:** every metric of layout conversion, the chat phrases and the messages is the same as before, digit for digit, and so are the false positives that are no typo correction.
- **Speed** against the perf reference, five pairs: decision p50 +16 %, p99 +11 % (336 µs of 5 ms).

## Consequences
- **More clean words change than before:** 20 against 3 in 780,000 by the same list of misspellings, about one in 39,000 (`findin` → `finding`, `comme` → `come`, `виступаючим` → `виступаючи`). It is still under the limit of one in 30,000, and one undo away. Russian stands at 8 of
  the 8 allowed: a change of its pack or corpora may need a new calibration.
- Typo recall passes ADR-0035's 60 % in every language; ticket 130 makes it a gate again (ADR-0041).
- Decision 8 asks only the installed layouts of enabled languages: with one Cyrillic layout there is no such rival. `привт` stays either way: with Russian alone its best fix leads another Russian word by 7 to 9, under the
  margin of 9.75, and with Ukrainian installed `привіт` brings the lead to 1 to 3.
- The mode `auto` changes most; the default mode `hint` shows other hints, under the same limit.

## Left out, with numbers
- **A Margin of its own between fixes** (idea 1): with decisions 1–3 one Margin does as well.
- **Key timing** (idea 3): a perfect signal for slips would add at most about 14 points on synthetic ru typos. No corpus has times. A ticket of its own.
- **4-letter words:** 15 more English words changed in clean text at this set, over the limit alone. A ticket with a set of its own, or not at all.
- **Out of reach today,** share of the real corrections en / ru: a Space missed or added 1 / 10 %, two edits in 8 letters or more 10 / 3 %, a wrong first letter 1 / 3 %, 4 letters 2 / 2 %.
- **The user's own typos** (idea 6): stores what was typed (ADR-0027). A ticket of its own, if wanted.
