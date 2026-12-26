# ADR-0074: What counts as evidence for a typo

Status: Proposed · 2026-12-26 (ticket 117) · Amends ADR-0035, ADR-0041; ARCHITECTURE §5.7 steps 2–4, §11.1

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
5. **The sets,** found by the calibration: `typo.auto` 18.5 / 11.5 and `combined.auto` 23 / 12. The hint sets and `combined.next` are calibrated again under their present limits.
6. **The calibration keeps more distance from the limits:** clean typo corrections under 60 % of their cap (80 % today) and wrong fixes of `typo.auto` under 40 %. At 80 % it
   found sets that broke the English limit on the held-out half (12 corrections, 9 allowed). Where layout conversions alone fill 80 % of the cap on wrong fixes, the combined sets may use the rest of the full cap.
7. **The corpus typo list** (ADR-0041) gains the plain misspellings that the new terms bring up, about 40, each reviewed in its sentence.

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
| **Decisions 1–3 and 5–7** | **59 / 65 / 66** | **37 / 44 / 27** | **5 / 7 / 5** |

- **Wrong fixes** of synthetic typos: 0 / 7 / 2 of 28,020 / 39,113 / 34,237 (limits 28 / 39 / 34).
- **The first word of a field** (decision 4, measured beside a close variant of the sets): 42 more real ru typos right of 933, 2 more in uk, none in en; no clean word changed on either half.
- **Combined corrections** of real typos: ru→en 53 → 76 %, uk→en 51 → 75, en→ru 42 → 57, en→uk 37 → 52, ru→uk 28 → 41, uk→ru 18 → 33. Wrong fixes at most 0.85 per 1,000 (limit 1), without ADR-0072's words before.
- **`пирвет` and `gbhdtn`** have a Margin of 14: both become `привет`. `человке` (`человек` or `человеке`, 5.6) stays a hint.

## Consequences
- **More clean words change than today:** 17 against 3 in 780,000, about one in 46,000 (`findin` → `finding`, `comme` → `come`, `виступаючим` → `виступаючи`). It is still under the limit of one in 30,000, and one undo away.
- Typo recall passes ADR-0035's 60 % in ru and uk and misses it by a point in en, so it stays reported.
- The mode `auto` changes most; the default mode `hint` shows other hints, under the same limit.

## Left out, with numbers
- **A Margin of its own between fixes** (idea 1): with decisions 1–3 one Margin does as well.
- **Key timing** (idea 3): a perfect signal for slips would add at most about 14 points on synthetic ru typos. No corpus has times. A ticket of its own.
- **4-letter words:** 15 more English words changed in clean text at this set, over the limit alone. A ticket with a set of its own, or not at all.
- **Out of reach today,** share of the real corrections en / ru: a Space missed or added 1 / 10 %, two edits in 8 letters or more 10 / 3 %, a wrong first letter 1 / 3 %, 4 letters 2 / 2 %.
- **The user's own typos** (idea 6): stores what was typed (ADR-0027). A ticket of its own, if wanted.
