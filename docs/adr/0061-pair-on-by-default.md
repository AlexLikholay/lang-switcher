# ADR-0061: The retroactive pair is on by default, and CI gates it

Status: Accepted · 2026-12-24 (ticket 122; decision of the user, on the measurement below) · Amends ADR-0006, ADR-0023, ADR-0057, ADR-0059; ARCHITECTURE §5.4 step 9, §8, §11.1

## Context
ADR-0006 made the retroactive pair optional and off by default, before it had been measured. Since then ADR-0048 and ADR-0055 to ADR-0059
widened it, and its cost stayed the same. A new user who never opens the settings gets `z ljvf␣` → `z дома␣`. The user
asked for it to be on (2026-12-24).

CI gates `normal.verified`, with the pair off. Once the default changes, that is no longer what users get. The set `pair` is only reported, and
the pair in a field whose text cannot be read, or in an application with the `strict` profile, was never measured.

## Measurement before acceptance
Gate split, the committed thresholds and packs, pair off → on. FP: changes of clean text (en 283,652 words). Wrong: conversions to a wrong
language.

| Field and profile | FP en | FP ru | FP uk | Wrong en→ru | Wrong en→uk | Raw recall en→ru, % | Raw recall en→uk, % | Raw recall ru→en, % |
|---|---|---|---|---|---|---|---|---|
| normal, readable | 4 → 5 | 5 | 9 | 14 → 15 | 16 | 75.80 → 91.38 | 76.34 → 94.12 | 77.56 → 82.47 |
| normal, not readable | 4 → 5 | 4 | 7 | 12 → 13 | 14 | 69.74 → 86.11 | 69.74 → 86.51 | 65.48 → 77.21 |
| strict, readable | 4 → 5 | 0 | 6 | 4 → 5 | 14 | 72.92 → 91.14 | 73.92 → 93.68 | 67.27 → 79.71 |
| strict, not readable | 4 → 5 | 0 | 6 | 12 → 13 | 14 | 69.74 → 86.11 | 69.74 → 86.51 | 65.48 → 77.21 |

- One false positive and one wrong conversion more in each row; the other directions' wrong conversions do not change.
- `eval gate` passes with the pair on, every check at its present limit. Highest: FP uk 9 and wrong en→uk 16 (0.66 per 10,000), both the
  same with the pair off. The authored sets have no false positive in any row, and the regression set has no failure.
- Chat phrases corrected whole, first row: en→ru 115 → 176 of 204, en→uk 97 → 172 of 208, ru→en 114 → 141 and uk→en 107 → 136 of 170; none wrong.
- Decision latency does not change measurably (`eval perf` taken in turn, 3 runs off and 2 on: p50 14.3–14.8 and 14.1–15.9 µs, p99 438–457 and 442–449 µs;
  the budget is 5 ms).
- With the default changed in a prototype, the only golden cases that end otherwise are the four that show the pair turned off,
  and in the regression set the six that do.

## Decision
1. **The pair is on by default,** in `UserSettings` and in `EngineSettings`. It stays one switch in the settings.
2. **A settings file that names the field keeps its value.** The store writes every field on each save, so whoever changed any setting before
   has `false` in the file and keeps the pair off until they turn it on. There is no migration: the file does not tell a choice from an old
   default, and no version was released. A file without the field, or with an invalid value in it, gets the new default.
3. **CI gates both `pair` and `normal.verified`,** each on the corpora, the authored sets and the regression set, at the same limits.
   `pair` is what a user gets; `normal.verified` alone is what one who turns the pair off gets, and the base of the calibration.
4. **The other sets are measured with the pair on** (`normal.unverified`, `strict.verified`, `strict.unverified`), as users get them. They stay
   reported, not gated.
5. **The golden and regression cases run with the pair on** unless a case says `retro=off`.

No rule, weight or threshold changes, and no limit of a gate.

## Consequences
- `z ljvf␣` → `я дома␣` for a new user without a visit to the settings.
- **Notepad's autocorrect becomes a matter of the default.** It can corrupt text typed after a Space inside a plan (`привет мир` →
  `привет ррр`, ticket 072), and a pair's plan has such Spaces. That was a risk of an option; now every new user on Windows 11 may meet it.
  Ticket 098 measures and decides it, and blocks the release (104), so it must be settled before v1.
- The corpora hold hardly any text that mixes languages in one layout, so the measurement shows the gain better than the risk (ADR-0057).
  An undo restores the whole pair, and the switch turns it off.
- The branch protection of `master` must also require `Quality gate (pair)`; until the user adds it, a red one does not stop a merge.
- `eval perf` still types its slice without the pair, so that the perf reference stays comparable.
- The raw recall of the three reported sets steps up once, as in the table.

## Alternatives
- **Gate `pair` alone.** Simpler, but nothing would guard those who turn the pair off, and the required check `Quality gate (normal.verified)`
  would no longer mean anything.
- **Turn the pair on in existing files too.** It would override a choice the user may have made.
- **On only where the text can be read.** Safer on paper, but the other fields show the same cost and win back as much.
- **Wait for 098.** Notepad would be settled first, but the default would then get no use before the release.
