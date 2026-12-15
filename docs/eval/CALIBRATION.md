# Calibration report

Calibrator 084.1, calibration split. Packs: en `e35f28159ea5c8253ce5909f2a4ffa71aa80db71e7eb1a575fd6732cf3bbfce4`, ru `433bcc5ecff09f131c1b542e9d8a567f203480249b928e1be5f4c2cb603a3d76`, uk `7b09a5fd80135850a3fa22e9f97694eecdbf27212f24d4b9d5c62a28d6517a42`. Corpora: authored `b2b8bdbe27f94d07a2ef863efc06469e03bb49e8dc04a026e917e34b24b1f90c`, corpus `0d66eb8db82e495b82c87b20e764d255aa3d9d72392ec18c2ba688627369b7ed`, corpusTypos `47e1e586af9c110f06ddaab3b00cdadb4c5c00ebb5681c887c4019593db1091c`.

Recordings: 2 (at most 4). The first with every weight 1 and the lowest thresholds, each later one with the thresholds calibrated on the one before; the last calibration is the result, the same thresholds as its recording's.

Recorded: 1,917,251 decisions, 835,500 of them scored; replayed under the recording's thresholds, every one is decided as the engine decided it.

| Language | Clean words |
|---|---|
| en | 278,178 |
| ru | 289,262 |
| uk | 246,946 |

## Chosen

Weights: lexiconFrequency 1, charModel 2, contextPrior 6, userLexicon 10 (not calibrated: no corpus has user data); the edit weight is the typo calibration's (below).

| Set | act | margin | Targets met on the calibration split |
|---|---|---|---|
| normal.verified | 10.75 | 5.5 | yes |
| normal.unverified, strict.verified, strict.unverified | 13 | 5.5 | yes |
| pair | 14.25 | 6.25 | yes |

### normal.verified (ALL CAPS with the stricter set)

| Language | False positives | Cap | FP / 10k |
|---|---|---|---|
| en | 12 | 22.25 | 0.4314 |
| ru | 2 | 23.14 | 0.0691 |
| uk | 5 | 19.76 | 0.2025 |

| Direction | Correctable | Corrected | Recall % | Wrong | Cap | Wrong / 10k |
|---|---|---|---|---|---|---|
| ru→en | 182,842 | 181,612 | 99.33 | 1 | 21.83 | 0.0366 |
| uk→en | 182,451 | 181,152 | 99.29 | 3 | 21.83 | 0.1099 |
| en→ru | 201,241 | 200,931 | 99.85 | 17 | 22.64 | 0.6008 |
| uk→ru | 26,223 | 25,279 | 96.40 | 1 | 22.64 | 0.0353 |
| en→uk | 174,714 | 173,814 | 99.48 | 12 | 19.31 | 0.4973 |
| ru→uk | 64,794 | 63,540 | 98.06 | 0 | 19.31 | 0.0000 |

### The stricter set (every token)

| Language | False positives | Cap | FP / 10k |
|---|---|---|---|
| en | 7 | 7.42 | 0.2516 |
| ru | 1 | 7.71 | 0.0346 |
| uk | 5 | 6.59 | 0.2025 |

| Direction | Correctable | Corrected | Recall % | Wrong | Cap | Wrong / 10k |
|---|---|---|---|---|---|---|
| ru→en | 182,842 | 181,099 | 99.05 | 1 | 21.83 | 0.0366 |
| uk→en | 182,451 | 180,628 | 99.00 | 3 | 21.83 | 0.1099 |
| en→ru | 201,241 | 200,889 | 99.83 | 12 | 22.64 | 0.4241 |
| uk→ru | 26,223 | 24,169 | 92.17 | 1 | 22.64 | 0.0353 |
| en→uk | 174,714 | 173,414 | 99.26 | 12 | 19.31 | 0.4973 |
| ru→uk | 64,794 | 62,387 | 96.29 | 0 | 19.31 | 0.0000 |

### pair (with normal.verified deciding the tokens)

| Language | Pair false positives | Cap |
|---|---|---|
| en | 0 | 2.23 |
| ru | 0 | 2.31 |
| uk | 0 | 1.98 |

| Direction | Short words corrected | Short words wrong |
|---|---|---|
| ru→en | 29491 | 0 |
| uk→en | 28455 | 0 |
| en→ru | 17808 | 1 |
| uk→ru | 101 | 0 |
| en→uk | 18960 | 0 |
| ru→uk | 1713 | 0 |

## The weight grid

Each point: the sets found, whether both meet their targets, and `normal.verified`'s lowest recall over the directions.

| charModel | contextPrior | normal.verified | stricter | Targets met | Lowest recall % |
|---|---|---|---|---|---|
| 0.5 | 1 | 14.5 / 4.75 | 14.5 / 4.75 | yes | 63.82 |
| 0.5 | 2 | 12.75 / 4.75 | 13.5 / 4.75 | yes | 78.26 |
| 0.5 | 4 | 10.75 / 4.75 | 11.5 / 4.75 | yes | 90.24 |
| 0.5 | 6 | 8.75 / 5 | 10 / 5 | yes | 94.85 |
| 0.5 | 8 | 9 / 3.75 | 9.5 / 3.75 | yes | 92.34 |
| 0.5 | 10 | 8.25 / 3.25 | 9.5 / 3.25 | yes | 91.43 |
| 0.5 | 12 | 6.25 / 3.25 | 9.5 / 3.25 | yes | 92.78 |
| 0.5 | 16 | 2.75 / 3.25 | 9.5 / 3.25 | yes | 93.03 |
| 0.5 | 20 | 2.75 / 3.25 | 9.5 / 3.25 | yes | 85.96 |
| 0.5 | 24 | 2.75 / 3.25 | 9.5 / 3.25 | yes | 74.97 |
| 1 | 1 | 14.75 / 5.5 | 15 / 5.5 | yes | 71.35 |
| 1 | 2 | 13.25 / 5.25 | 14 / 5.25 | yes | 82.36 |
| 1 | 4 | 12 / 4.75 | 12 / 4.75 | yes | 89.69 |
| 1 | 6 | 9.25 / 4.75 | 11 / 4.75 | yes | 95.94 |
| 1 | 8 | 8.25 / 4.25 | 10 / 4.25 | yes | 96.13 |
| 1 | 10 | 9.75 / 3.5 | 10 / 3.5 | yes | 91.44 |
| 1 | 12 | 8.5 / 3.5 | 10 / 3.5 | yes | 91.74 |
| 1 | 16 | 7.5 / 3.25 | 10 / 3.25 | yes | 87.80 |
| 1 | 20 | 5.25 / 3.25 | 10 / 3.25 | yes | 81.70 |
| 1 | 24 | 5.25 / 3.25 | 10 / 3.25 | yes | 74.66 |
| 1.5 | 1 | 14.75 / 6.25 | 15.75 / 6.25 | yes | 78.72 |
| 1.5 | 2 | 14.75 / 5.5 | 15 / 5.5 | yes | 79.89 |
| 1.5 | 4 | 11.75 / 5 | 13 / 5 | yes | 93.46 |
| 1.5 | 6 | 10.5 / 5 | 12 / 5 | yes | 95.45 |
| 1.5 | 8 | 10.5 / 4.25 | 10.75 / 4.25 | yes | 94.34 |
| 1.5 | 10 | 8.5 / 4 | 10.5 / 4 | yes | 95.75 |
| 1.5 | 12 | 10.5 / 4 | 10.5 / 4 | yes | 90.23 |
| 1.5 | 16 | 9.75 / 3.25 | 10.5 / 3.25 | yes | 84.09 |
| 1.5 | 20 | 10.25 / 3.25 | 10.5 / 3.25 | yes | 73.05 |
| 1.5 | 24 | 10.25 / 3.25 | 10.5 / 3.25 | yes | 71.86 |
| 2 | 1 | 15.25 / 7.25 | 16.25 / 7.25 | yes | 81.72 |
| 2 | 2 | 14.75 / 6.25 | 16.25 / 6.25 | yes | 85.23 |
| 2 | 4 | 12.25 / 5.5 | 14.5 / 5.5 | yes | 94.31 |
| 2 | 6 | 10.75 / 5.5 | 13 / 5.5 | yes | 96.40 |
| 2 | 8 | 10.5 / 4.75 | 11.75 / 4.75 | yes | 95.82 |
| 2 | 10 | 10.25 / 4.25 | 10.75 / 4.25 | yes | 94.96 |
| 2 | 12 | 10.25 / 4.25 | 10.75 / 4.25 | yes | 93.45 |
| 2 | 16 | 10.25 / 3.75 | 10.75 / 3.75 | yes | 87.80 |
| 2 | 20 | 10.25 / 3.5 | 10.75 / 3.5 | yes | 80.17 |
| 2 | 24 | 10.25 / 3.5 | 10.75 / 3.5 | yes | 72.95 |
| 3 | 1 | 16.5 / 7.5 | 17.5 / 7.5 | yes | 84.32 |
| 3 | 2 | 15.5 / 6.5 | 17.5 / 6.5 | yes | 88.90 |
| 3 | 4 | 13.5 / 6 | 17.5 / 6 | yes | 94.59 |
| 3 | 6 | 13.5 / 5.75 | 15.5 / 5.75 | yes | 94.54 |
| 3 | 8 | 13.75 / 5.75 | 13.75 / 5.75 | yes | 93.53 |
| 3 | 10 | 11.5 / 7.5 | 11.75 / 7.5 | yes | 95.84 |
| 3 | 12 | 10.75 / 7.5 | 11.75 / 7.5 | yes | 95.48 |
| 3 | 16 | 10.75 / 7.5 | 11.75 / 7.5 | yes | 92.66 |
| 3 | 20 | 10.75 / 7.5 | 11.75 / 7.5 | yes | 87.77 |
| 3 | 24 | 10.75 / 7.5 | 11.75 / 7.5 | yes | 81.35 |
| 4 | 1 | 17.5 / 8.25 | 18.5 / 8.25 | yes | 86.74 |
| 4 | 2 | 17 / 7.25 | 18.5 / 7.25 | yes | 88.88 |
| 4 | 4 | 17 / 6.75 | 18.5 / 6.75 | yes | 89.94 |
| 4 | 6 | 17 / 6.5 | 17.25 / 6.5 | yes | 90.37 |
| 4 | 8 | 14.5 / 8 | 16.75 / 8 | yes | 94.86 |
| 4 | 10 | 14.75 / 7.5 | 14.75 / 7.5 | yes | 93.84 |
| 4 | 12 | 14.25 / 19.25 | 14.25 / 19.25 | yes | 93.80 |
| 4 | 16 | 14.25 / 19.25 | 14.25 / 19.25 | yes | 90.61 |
| 4 | 20 | 14.25 / 19.25 | 14.25 / 19.25 | yes | 87.04 |
| 4 | 24 | 14.25 / 19.25 | 14.25 / 19.25 | yes | 81.31 |
| 6 | 1 | 20 / 10.25 | 20.75 / 10.25 | yes | 88.09 |
| 6 | 2 | 20 / 9.75 | 20.75 / 9.75 | yes | 88.65 |
| 6 | 4 | 20 / 9.75 | 20.75 / 9.75 | yes | 89.59 |
| 6 | 6 | 20 / 9.75 | 20.75 / 9.75 | yes | 90.09 |
| 6 | 8 | 20 / 10 | 20.5 / 10 | yes | 90.54 |
| 6 | 10 | 20 / 9.75 | 20.5 / 9.75 | yes | 90.29 |
| 6 | 12 | 20 / 23 | 20 / 23 | yes | 89.44 |
| 6 | 16 | 20 / 23 | 20 / 23 | yes | 87.83 |
| 6 | 20 | 20 / 23 | 20 / 23 | yes | 85.45 |
| 6 | 24 | 20 / 23 | 20 / 23 | yes | 81.33 |
| 8 | 1 | 25.5 / 12.5 | 25.5 / 12.5 | yes | 81.76 |
| 8 | 2 | 25.5 / 11.5 | 25.5 / 11.5 | yes | 82.32 |
| 8 | 4 | 25.5 / 11.5 | 25.5 / 11.5 | yes | 83.50 |
| 8 | 6 | 25.5 / 27 | 25.5 / 27 | yes | 84.42 |
| 8 | 8 | 25.5 / 27.75 | 25.5 / 27.75 | yes | 85.01 |
| 8 | 10 | 25.5 / 26.75 | 25.5 / 26.75 | yes | 84.79 |
| 8 | 12 | 25.5 / 26.5 | 25.5 / 26.5 | yes | 84.96 |
| 8 | 16 | 25.5 / 26.5 | 25.5 / 26.5 | yes | 84.48 |
| 8 | 20 | 25.5 / 27.75 | 25.5 / 27.75 | yes | 82.51 |
| 8 | 24 | 25.5 / 26.5 | 25.5 / 26.5 | yes | 80.08 |
## Typo correction

Recorded: 206,831 tokens scored by the typo stage in clean, typo and combined mode (the typo mode `hint`, the layout sets above); replayed under the recording's typo sets, every one is decided as the engine decided it. The replay keeps the recording's context history: a typo correction's history label is not replayed (`eval run` measures the engine). A typo correction of a listed corpus misspelling into its word is a corpus typo fix, no false positive (ADR-0041).

Edit weight `w5`: 8. Targets under 80 % (ADR-0038): typo corrections of clean text ≤ 1 / 30,000 words, combined ones ≤ 1 / 100,000, hints ≤ 1 / 1,000 per language; wrong fixes ≤ 1 / 1,000 typo tokens per language and direction.

| Set | act | margin | Targets met on the calibration split | Lowest recall % |
|---|---|---|---|---|
| typo.hint | 11.5 | 0.5 | yes | 89.71 |
| typo.auto.verified | 19.5 | 19 | yes | 31.27 |
| typo.auto.unverified | 19.5 | 19 | yes | 31.27 |
| combined.hint | 11.5 | 0.5 | yes | 92.99 |
| combined.auto.verified | 21 | 20.25 | yes | 43.52 |
| combined.auto.unverified | 21 | 20.25 | yes | 43.52 |

Clean text of the corpus, then of the authored sets, each capped apart as the gate checks them (decision of the user of 2026-12-15); hints of both together.

| Language | Text | Clean words | Typo corrections | Cap | Combined corrections | Cap |
|---|---|---|---|---|---|---|
| en | corpus | 272,896 | 4 | 7.28 | 0 | 2.18 |
| en | authored | 5,282 | 0 | 0.14 | 0 | 0.04 |
| ru | corpus | 285,840 | 2 | 7.62 | 0 | 2.29 |
| ru | authored | 3,422 | 0 | 0.09 | 0 | 0.03 |
| uk | corpus | 243,279 | 2 | 6.49 | 1 | 1.95 |
| uk | authored | 3,667 | 0 | 0.1 | 0 | 0.03 |

| Language | Corpus typo fixes | Hints | Cap |
|---|---|---|---|
| en | 25 | 222 | 222.54 |
| ru | 8 | 131 | 231.41 |
| uk | 15 | 74 | 197.56 |

| Mode | Typo tokens | Correctable | Corrected | Recall % | Wrong fixes | Cap |
|---|---|---|---|---|---|---|
| en typo | 26,877 | 20,100 | 6,285 | 31.27 | 6 | 21.5 |
| ru typo | 42,992 | 35,484 | 12,376 | 34.88 | 17 | 34.39 |
| uk typo | 33,952 | 28,386 | 11,099 | 39.10 | 13 | 27.16 |
| ru→en combined | 26,877 | 19,890 | 15,124 | 76.04 | 21 | 21.5 |
| uk→en combined | 26,877 | 19,890 | 15,105 | 75.94 | 21 | 21.5 |
| en→ru combined | 42,992 | 34,803 | 24,011 | 68.99 | 33 | 34.39 |
| uk→ru combined | 6,716 | 5,832 | 2,538 | 43.52 | 3 | 5.37 |
| en→uk combined | 33,952 | 27,636 | 18,714 | 67.72 | 25 | 27.16 |
| ru→uk combined | 14,149 | 11,649 | 7,273 | 62.43 | 11 | 11.32 |

### The edit-weight grid

| w5 | typo.auto.verified | Targets met | Lowest typo recall % | combined.auto.verified | Targets met | Lowest combined recall % |
|---|---|---|---|---|---|---|
| 0.5 | 19.75 / 19 | yes | 27.78 | 28.5 / 19 | yes | 13.15 |
| 1 | 19.5 / 19 | yes | 29.28 | 28 / 19 | yes | 14.51 |
| 1.5 | 19.5 / 19 | yes | 29.29 | 27.5 / 19 | yes | 16.29 |
| 2 | 19.5 / 19 | yes | 29.36 | 27 / 19 | yes | 18.16 |
| 3 | 19.5 / 19 | yes | 29.58 | 26 / 19 | yes | 21.93 |
| 4 | 19.5 / 19 | yes | 29.86 | 25 / 19 | yes | 26.06 |
| 6 | 19.5 / 19 | yes | 30.45 | 23 / 19 | yes | 34.98 |
| 8 | 19.5 / 19 | yes | 31.27 | 21 / 20.25 | yes | 43.52 |
