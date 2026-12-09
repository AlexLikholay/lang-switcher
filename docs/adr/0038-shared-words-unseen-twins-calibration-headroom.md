# ADR-0038: Shared words, unseen twins and calibration headroom

Status: Accepted · 2026-12-09 (ticket 059; chosen by the user, option A, on the prototype measurements below) · Amends ADR-0007, ADR-0023, ADR-0026, ADR-0036; ARCHITECTURE §5.4 steps 4, 7, 8, §6, §11.1

## Context
Ticket 059 listed the tokens behind each target ADR-0023 still missed on the gate split (`eval misses`) after tickets
055–058 (recall uk→ru 75.97 %, ru→uk 86.06 %; wrong-language en→uk 1.29 per 10k). Two causes, both in the context
history (ADR-0007, ADR-0026), explain most of them; a third is in the calibration method.

1. **The veto labels words both languages share.** Russian and Ukrainian layouts type most letters alike, and many words
   are words of both (`так`, `все`, `мама`, `дома`). A Russian text typed on a Ukrainian layout is mostly such words
   (48,364 vetoes against 18,178 conversions, uk→ru, gate split), and each veto labels the history `uk`. So the history
   of a Russian text in the wrong layout says Ukrainian, the context prior weighs the as-typed Ukrainian reading up and
   the Russian text down by up to the prior's weight (4), and the conversion falls short of `T_act`. Of the 5,749
   correctable uk→ru tokens left as typed (all `InsufficientEvidence`), 4,972 had more `uk` labels than `ru` ones; of
   9,066 ru→uk (9,059 `InsufficientEvidence`), 4,220 more `ru` than `uk`. ADR-0036 already left a word of *another*
   language unlabelled for the same reason; a word of the current language *and* another is as weak a sign of either.
2. **A Ukrainian word the lexicon lacks loses to its Russian twin whatever the context.** The keys that type `і`, `є`,
   `ї` in Ukrainian type `ы`, `э`, `ъ` in Russian, so a Ukrainian `-і` form typed on US renders a Russian `-ы` form
   ("twins"). Of the 31 wrong conversions en→uk, 29 are such twins: 17 whose Ukrainian form is no word of the uk lexicon
   (`общині`, `горці`, `гонці`, `приурочені`, `Музіка`), 12 whose Ukrainian form is a word of a far lower class
   (`залпі` 0 / `залпы` 11, `цифрі` 7 / `цифры` 15); the other 2 a `ґ` key at the token's edge that Russian types as `\` or `/`
   (`Гейґ` → `Гей\`). 22 of the 31 were typed with a history of `uk` labels only, 4 at session start. With one eligible text
   the Margin is +∞ (ADR-0026) and the tie-break never runs, so the history cannot keep the Russian twin out. The 6 uk
   false positives are the same case in clean text (`Музіка` → `Музыка`), and so are 8 wrong conversions en→ru
   (`Полтавщины` for `Полтавщині`).

3. **The calibration fills every cap.** The calibrator (ticket 052) picks the thresholds with the highest lowest recall
   whose false positives and wrong-language conversions on the calibration split reach their caps exactly. With the two
   rules above, it found weights where every recall is 98–99 % on the gate split, but wrong-language en→ru 26 of a cap of
   25.98 there (1.0008 per 10k), and `pair` one wrong conversion above its cap on the calibration split: a cap filled on
   one half is crossed on the other by a token of noise.

056's offline estimate (dative and locative `-і` forms against more frequent `-ы` genitives and plurals; rare forms
without a count) is confirmed for the second cause; the first was not in it.

## Decision
- **A shared word labels nothing.** Where the veto keeps a token (step 4) whose as-typed core is also a word of another
  enabled language with a pack (the test of ADR-0036, at that pack's `minVetoFreq`, or its user lexicon), the token stays
  as typed with `NoAction(SharedWord)`, a reason of its own declared right after `Veto`, and records no context-history
  label. A word of the current language alone is vetoed and labelled as before.
- **A strong history keeps a twin it cannot see.** Where the best text's layouts share one script and the context history
  prefers a language of that script that another candidate layout has and no text candidate has (its rendering is no
  word of its language), with at least 4 of the history's labels and at least three quarters of them, nothing converts:
  `NoAction(Ambiguous)`. Where that language has a text candidate, the scores and the tie-break decide as before.
- ADR-0026's list of what the history records loses the shared word; the tie-break order (context history → last manual
  layout → session start) is unchanged. In the scores the rule is a Margin of −∞ (`ScoredToken`), so that EvalHarness's
  replay decides it as the engine does.
- **Calibration headroom (amends ADR-0023's calibration).** The calibrator searches under 80 % of each target: false
  positives at most 0.8 per 10,000 clean words (`normal.verified`), 0.8 per 30,000 (the stricter sets), 0.8 per 100,000
  (`pair`), and wrong-language conversions at most 0.8 per 10,000 words of each direction. The targets themselves and the
  gate are unchanged: the headroom only keeps a calibration on one half of the corpora from filling a cap that the other
  half then crosses. The calibrator's version is `059.1`.

## Consequences
- Measured (gate split, recalibrated with the headroom): see "Measurement before acceptance" below and ticket 059.
- Recall rises wherever the context history is right: the calibration can raise the context prior's weight once the
  history no longer says Ukrainian for Russian text.
- The headroom costs recall at the margin: a conversion the full cap would allow may not happen.
- The cost: a Russian word in a field whose history is at least three-quarters Ukrainian (4 labels or more), typed on US,
  whose Ukrainian rendering is no word, stays as typed (missed, manual conversion still works).
- A word of both languages no longer tells the history anything: `так` typed on Ukrainian, then `nfr` on US, becomes
  `так` with US kept, as at session start (the golden case `ru-uk/nfr-after-shared-word`).
- Diagnostics gain one reason, `SharedWord`; the golden suite covers it.

## Measurement before acceptance
Prototypes on the gate split at the thresholds of ticket 058 (`normal.verified`; wrong per 10k):

| Variant | Recall uk→ru | Recall ru→uk | Wrong en→uk | Wrong en→ru | FP |
|---|---|---|---|---|---|
| Before | 75.97 % | 86.06 % | 1.29 | 0.31 | en 0.14, ru 0, uk 0.25 |
| Shared words unlabelled | 89.34 % | 93.38 % | 1.29 | 0.31 | unchanged |
| Both rules | 89.34 % | 93.38 % | 0.66 | 0.12 | unchanged |
| Both rules, recalibrated without headroom | 98.58 % | 99.65 % | 0.79 | **1.0008** | en 0.21, ru 0.11, uk 0.37 |
| Both rules, headroom 90 % | 98.42 % | 99.51 % | 0.54 | **1.0008** | en 0.39, ru 0.19, uk 0.37 |
| **Both rules, headroom 80 % (adopted)** | **96.27 %** | **98.04 %** | 0.62 | 0.58 | en 0.14, ru 0.04, uk 0.33 |
| Both rules, headroom 70 % | 96.18 % | 99.15 % | 0.50 | 0.89 | stricter sets' recall uk→ru 83.4 % |

The user chose 90 % first; it still crossed the gate (the calibrator moved to weights 6 / 10, where wrong-language
conversions en→ru are about 25 on each half, a spread of several tokens), and `pair` missed its target on the
calibration split. 80 % meets every target on the gate split for every set and was adopted (2026-12-09). The headroom
lowers no target and loosens no gate.

## Alternatives rejected
- **Recalibrate without headroom:** the last row above; the gate is crossed by a fraction of a token.
- **Trust the history against an eligible twin too** (tie-break whenever the history prefers the other language):
  measured en→ru wrong 8 → 59 per gate split: a broken Russian text gains `uk` labels from one legitimately Ukrainian twin
  (`Крім`), and the rule then converts to Ukrainian against higher Russian scores, a cascade.
- **Any history preference (one label):** en→ru wrong 8 → 49; 2 labels: 25.
- **The current layout's language as the twin too:** fixes the 6 uk FP but lowers recall uk→ru to 62.6 %.
- **No label for a conversion whose language the history itself chose** (identical ru/uk text): no effect.
