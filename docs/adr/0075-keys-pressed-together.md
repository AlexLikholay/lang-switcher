# ADR-0075: Two keys pressed together are evidence of an extra letter

Status: Accepted · 2026-12-26 (ticket 129; accepted by the user before the code) · Amends ADR-0074; ARCHITECTURE §5.7 step 3, §11.1

## Context
A finger that hits a key with its neighbour types an extra letter (`привпет`). `Keystroke.TimestampMs` tells when each key went down, and nothing reads it for typos.
Ticket 129 measured what the times say, on KeyRecs (Zenodo 7886743, CC BY 4.0: 99 people copying English on desktop keyboards):

- **Extra neighbouring letter:** in 42 % of 179 such slips (95 % interval 35 to 50) the two keys went down within 20 ms, against 0.04 % of 19,278 neighbouring pairs in words typed right.
- **Every other slip** (a swap, a letter left out, a wrong letter) hardly differs in time from words typed right. All of them together would add 1 to 1.5 points of recall.

## Decision
1. **The sign.** A typo candidate that takes out an extra letter has it where that letter's key and a key beside it in the word are neighbours on the keyboard and went down at most **20 ms** apart.
   Doubled letters, swaps, left out and wrong letters have no such sign.
2. **Only one such pair.** Where any other two consecutive keys of the word went down within 20 ms, there is no sign: the times then come from a program, a remote session or a stalled system, not from
   a finger. This loses 1 of 59 slips in KeyRecs.
3. **It adds 5 to the Evidence** of the text with that candidate, for a typo of the current layout and a combined one alike. It never counts in a Margin, so the times never choose between two fixes.
4. **It only supports a fix the text already allows.** Every hard rule of ADR-0035, the dictionary and every threshold stay as they are, and so does the edit term. Missing or odd times (a clock that goes back) give no sign.
5. **The value is a weight,** `weights.together` in `thresholds.json` (format 7), set by hand from the replay: the corpora have no times, so the calibration cannot find it. The 20 ms are a constant of Core.
6. **Privacy.** Only the times of the keys of the token being decided are read, from the token buffer where they are already. Nothing about them is stored, logged or counted, and no model of the user is made (ADR-0011, ADR-0027).

## Measurement before acceptance
Each decision of the calibration recording weighed by the shares above, bonus 5 on Evidence alone. Gate split, en / ru / uk (calibration split alike). Decision 2 is not in it.

| | Today | With the sign |
|---|---|---|
| Synthetic typos corrected, % | 60.9 / 66.4 / 66.9 | 63.2 / 67.8 / 68.3 |
| Clean words changed (limits 9 / 8 / 8) | 7 / 8 / 5 | the same (under +0.01 expected) |
| Wrong fixes, typo mode | 3 / 23 / 15 | the same |
| Wrong fixes, combined | | one more in ru→uk with a chance of 42 %: 0.92 → 0.95 per 1,000 (limit 1) |

A bonus of 3 gives +1.8 / +1.1 / +1.0 points, 8 gives +2.5 / +1.6 / +1.6: 5 takes most of it. Counted in the Margin too, 5 would give +2.5 / +1.7 / +1.7, but the times would then choose between fixes.

## Consequences
- **A small gain:** 1.4 to 2.2 points on synthetic typos, of which 20 % are extra neighbouring letters. Of the slips people left in KeyRecs' text they are 12 %, so rather 0.8 to 1.3 points in use. Misspellings gain nothing.
- **The user sees it** in the mode `auto` as corrections that were hints before, and in `hint` as a few more hints. Hints on clean text were measured after acceptance (ticket 129): under 0.01 more words of some 250,000 per language.
- **An assumption:** that slips on the Russian and Ukrainian layouts have the times of the English ones. They come from the hand, but no data show it.
- **Windows** may give times in steps of about 16 ms. 20 ms then means the same step or the next: 43 % of the slips, 0.09 % of the right pairs.
- **EvalHarness and the golden suite** type keys 0 to 1 ms apart, so decision 2 keeps the sign out of them and their numbers stay as they are. To check the sign in the engine itself, `eval run` gets a reported,
  not gated, run whose typo tokens have times: every extra neighbouring letter with the sign, weighed by 42 %. KeyRecs itself does not enter the repository.

## Left out
- **Other slips by their times:** 1 to 1.5 points for a far larger rule on weak signs.
- **Statistics from the user's own machine:** not needed for one sign this clear.
- **Aalto's 136M Keystrokes:** research and non-commercial use only (ADR-0018).
