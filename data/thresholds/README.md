# Thresholds

The scoring weights and threshold sets of the decision policy (ARCHITECTURE §5.4 steps 6 and 7, ADR-0023, ticket 024). `LangSwitcher.Core.Thresholds.Parse` reads `thresholds.json`; the build copies it to `thresholds/thresholds.json` next to the app, where the app reads it (ticket 090), and next to the Core tests. Ticket 052 calibrates the values on corpora with `EvalHarness calibrate` (`tools/EvalHarness/README.md`), which writes them with their provenance. Ticket 082 added the edit weight and the typo sets (format 3), the only format the reader reads; ticket 083 the combined sets; ticket 084 calibrates them (`EvalHarness calibrate`, its typo calibration). Ticket 039 (ADR-0049) added `short.verified` (format 4); ticket 116 (ADR-0072) `combined.next` (format 5); ticket 117 (ADR-0074) `weights.length` and `weights.capital` (format 6); ticket 129 (ADR-0075) `weights.together` (format 7), the only format the reader now reads.

## Format 8 (ticket 131)

The members of format 7 below, with one more set, after `combined`:

```json
  "space": {
    "auto": { "act": 20, "margin": 5 }
  }
```

- `space.auto`: a Space typed one key early or late moved to its place, and the hint of it (ADR-0076; ARCHITECTURE §5.7 step 10). Required, both positive and finite; no order with another set, as its scores are in bits of two whole words.
  Chosen by hand on the measurement in ADR-0076: no calibration searches it. `calibrate-typo` keeps it; `calibrate` writes one that no score reaches, so set it again after that.
- Format 7 is not read any more: it has no such set.

## Format 7 (ticket 129)

The members of format 6 below, with one more weight, `"together": 5`, after `capital`:

- `weights.together`: what the Evidence of a typo text gains where the extra letter its fix takes out went down together with a neighbouring key (ADR-0075; ARCHITECTURE §5.7 step 3). Required, finite and 0 or
  more; 0 leaves the term out. Set by hand: the corpora have no key times, so no calibration finds it; `EvalHarness calibrate-typo` keeps it.
- Format 6 is not read any more: it has no such weight.

## Format 6 (ticket 117)

The members of format 5 below, with two more weights:

```json
  "weights": {
    "...": "as format 5",
    "edit": 1,
    "length": 1.25,
    "capital": 5
  }
```

- `weights.edit` now scales a value for each kind of edit, in units of the frequency class (ADR-0074; ARCHITECTURE §5.7 step 3), no longer 0 and −1.
- `weights.length`: what the Evidence of a typo text gains with each letter of its core over 5, up to 12. `weights.capital`: what it loses where the core is in Title case. Both required, finite and 0 or
  more; 0 leaves the term out.
- `EvalHarness calibrate-typo` calibrates the three weights and the typo and combined sets on the layout sets of the file given and keeps the rest; it writes `combined.auto.verified`'s values as `combined.next`, so
  set that by hand again. The provenance's `typo` names its calibrator; `harness`, `packs` and `corpora` are those of the layout sets.
- Format 5 is not read any more: it has no such weights.

## Format 5 (ticket 116)

The members of format 4 below, with `combined.next`:

```json
  "combined": {
    "hint": { "act": 8, "margin": 1 },
    "next": { "act": 16, "margin": 10 },
    "auto": { "...": "as format 3" }
  }
```

- `combined.next` (ADR-0072): a mistyped word corrected with the word after it, which converted exactly (ARCHITECTURE §5.7 step 9). Required; at least
  `combined.hint`'s and at most `combined.auto.verified`'s, `act` and `margin` each. Chosen by hand on the measurement in ADR-0072: `EvalHarness calibrate`
  does not search it and writes `combined.auto.verified`'s values, so set it again after a calibration.
- Format 4 is not read any more: it has no such set.

## Format 4 (ticket 039)

The members of format 3 below, with `short`:

```json
{
  "format": 4,
  "...": "as format 3",
  "pair": { "act": 14, "margin": 6 },
  "short": {
    "verified": { "act": 12, "margin": 6 }
  },
  "typo": { "...": "as format 3" }
}
```

- A *sentence-start word* converted on its own (ADR-0056) decides with `normal.verified`; it has no set of its own.
- `short.verified` (ADR-0049): the set of a *listed short word* converted on its own (ARCHITECTURE §5.4 step 2), only where
  the text can be read. Required; each threshold at least `normal.verified`'s. Calibrated on its own by
  `EvalHarness calibrate-short` (every other value kept) or after `pair` by `EvalHarness calibrate`.
- Format 3 is not read any more: it has no set for listed short words.

## Format 3 (tickets 082, 083)

The members of format 1 below, with `weights.edit`, `typo` and `combined`, and with a `provenance` where the values are calibrated (format 2 below, with one more member):

```json
{
  "format": 3,
  "weights": {
    "lexiconFrequency": 1,
    "charModel": 1,
    "contextPrior": 1,
    "userLexicon": 10,
    "edit": 2
  },
  "normal": { "...": "as format 1" },
  "strict": { "...": "as format 1" },
  "pair": { "act": 14, "margin": 6 },
  "typo": {
    "hint": { "act": 14, "margin": 6 },
    "auto": {
      "verified": { "act": 24, "margin": 7 },
      "unverified": { "act": 26, "margin": 8 }
    }
  },
  "combined": {
    "hint": { "act": 16, "margin": 7 },
    "auto": {
      "verified": { "act": 32, "margin": 8 },
      "unverified": { "act": 34, "margin": 9 }
    }
  },
  "provenance": { "...": "as format 2", "typo": "calibrated (ticket 084, ADR-0041): ..." }
}
```

- `weights.edit` (`w5`): the weight of a typo candidate's edit term (ARCHITECTURE §5.7 step 3): 0 for a plausible edit, −1 for a substitution or an extra letter typed with a key far from the one it could have been meant for (ISO-block places of the current layout's scan codes). A typo candidate scores `S(w) + w5·edit`, its Evidence against the as-typed text, its Margin against every other text.
- `typo.hint`: a typo hint where the best typo candidate's Evidence and Margin reach it; `typo.auto.verified` and `typo.auto.unverified`: a typo correction (typo mode `auto`), on the path of §5.4 step 7 (verified where the text before the caret can be read; ALL CAPS takes `unverified`).
- Every member is required. Each `typo.auto` threshold is at least `typo.hint`'s, each `typo.auto.unverified` one at least `typo.auto.verified`'s (ADR-0035).
- `combined.hint`, `combined.auto.verified`, `combined.auto.unverified` (ticket 083): the same uses for a typo text with a *combined candidate* (another layout's rendering edited once, ARCHITECTURE §5.7). The same orders as `typo`, and each combined threshold at least the `typo` one of the same use (ADR-0035). Calibrated by ticket 084 with the typo sets (below); where no set meets the combined targets, both combined auto sets are at the calibration grid's bound (60 / 30), so that combined corrections stay hints (ADR-0035).
- `provenance` is optional: present for calibrated values, absent for values set by hand (the golden suite's fixture, `tests/golden/thresholds.json`). When present it has every member of format 2 and `typo`, not blank: where the typo sets and the edit weight come from. Ticket 084 calibrates them (`EvalHarness calibrate`: `w5` on a grid, the typo and combined sets under ADR-0035's targets, a typo correction of a listed corpus misspelling being no false positive, ADR-0041); before it, tickets 082 and 083 had committed provisional values chosen by hand.
- Formats 1 and 2 are not read: they have no typo sets. They are described below as the parts of format 3 they were.

## Format (version 1)

```json
{
  "format": 1,
  "weights": {
    "lexiconFrequency": 1,
    "charModel": 1,
    "contextPrior": 1,
    "userLexicon": 10
  },
  "normal": {
    "verified": { "act": 8, "margin": 3 },
    "unverified": { "act": 10, "margin": 4 }
  },
  "strict": {
    "verified": { "act": 10, "margin": 4 },
    "unverified": { "act": 12, "margin": 5 }
  },
  "pair": { "act": 14, "margin": 6 }
}
```

- `weights`: the weight of each term of a word's score in a language, `S = w1·class + w2·logP/(n+1) + w3·prior + w4·boost`:
  - `lexiconFrequency` (`w1`): the word's frequency class in the language's lexicon, already on a log scale (ticket 045); 0 for a word the lexicon does not have.
  - `charModel` (`w2`): the character model's natural-log probability of the word, its end included, divided by the number of its characters (Unicode scalars) plus one for the end: nats per symbol, at most 0. A log-probability outside the model's contract, not a finite number at most 0 (an unsmoothed −∞ included), leaves the word without a score, and nothing converts.
  - `contextPrior` (`w3`): the context prior, the share of the language's labels among those of the context history of the focus, from 0 to 1; 0 at session start (ticket 025).
  - `userLexicon` (`w4`): the boost of a word of the language's user lexicon, 1 for such a word and 0 otherwise.
- `normal`, `strict`: the threshold sets of the app profile's mode (ARCHITECTURE §6). `verified` decides where the focus lets the text before the caret be read; `unverified` where it does not, and for an as-typed core in ALL CAPS (ADR-0023).
- `pair`: the set of the retroactive pair (ARCHITECTURE §5.4 step 9, ticket 030); nothing reads it yet.
- `act` and `margin`, in units of the score: the best text candidate converts when its *Evidence*, its score less the as-typed text's, is at least `act`, and its *Margin*, its score less the second text candidate's, is at least `margin`. With one text candidate the Margin is +∞.
- The text candidates score as the best of their layouts, the as-typed text as the best of its readings in the current language: its own core and each eligible candidate's core keys rendered there (ticket 024).
- Files are UTF-8 without a byte order mark, indented by two spaces, with LF line ends and a final line end.

## Format 2 (ticket 052)

Format 1 with one more member, `provenance`, required, after `pair`: where calibrated values come from.

```json
  "provenance": {
    "harness": "052.1",
    "split": "calibration",
    "packs": { "en": "<sha-256>", "ru": "<sha-256>", "uk": "<sha-256>" },
    "corpora": { "authored": "<sha-256>", "corpus": "<sha-256>" }
  }
```

- `harness`: the calibrator's version (`EvalHarness`'s `CalibrationCommand.Version`).
- `split`: the corpus split calibrated on.
- `packs`: the SHA-256 of each pack file, by language.
- `corpora`: the SHA-256 of each corpus directory read: of its `<language>/<file>.txt` paths, each with its file's SHA-256, one per line in ordinal order (`CalibrationCommand.DirectoryHash`).
- Names are not blank, maps not empty, hashes SHA-256s in lowercase hex. `Thresholds.ToJson` writes format 3 as laid out here, the maps in ordinal order, numbers in their shortest form that reads back the same.

The reader is strict. It rejects, with an `InvalidDataException` that names the member at fault:

- a format version other than 7; a missing or null member; an unknown member, which would go unread (a misspelt `verifed`); a member given twice; a number written as a string; anything that is no JSON object;
- a `weights.length`, `weights.capital` or `weights.together` that is not a finite number of 0 or more, and any other weight or threshold that is not a positive finite number: a threshold of 0 would convert a text that scores no higher than the as-typed text or than another text;
- an unverified threshold below its mode's verified one, and a strict threshold below the normal one of its path, `act` and `margin` each; a `typo.auto` threshold below `typo.hint`'s, a `typo.auto.unverified` one below `typo.auto.verified`'s, the same of `combined`, a `combined` threshold below the `typo` one of its use, and a `combined.next` threshold below `combined.hint`'s or above `combined.auto.verified`'s. Equal values are valid.

## Initial values

Not calibrated: chosen to be conservative until ticket 052 replaces them (calibration targets of ADR-0023: FP per clean word ≤ 1/10,000 for `normal.verified`, ≤ 1/30,000 for `normal.unverified` and `strict.*`, ≤ 1/100,000 for `pair`).

- With weights of 1, Evidence is roughly the difference of frequency classes plus that of the per-symbol log-probabilities. A likely word scores about −2 nats per symbol under its language's model, a text typed in the wrong layout about −4 to −5 under the current language's: a candidate's Evidence over such a text is about its class plus 2 to 3.
- `act` asks for that much over the as-typed text: 8 on `normal.verified`, rising to 12 on `strict.unverified`. A rare word, or a candidate against an as-typed text that is itself a word of the current language under the veto's frequency, stays as typed.
- `margin` keeps two plausible texts of the same keys (`привет` and `привіт`) from converting on a near tie: 3 to 5. Where the two are of one script, the same-script tie-break may still pick one, by the context history or the last manual layout of their script (ticket 025).
- `contextPrior` is 1: a history all of one language adds 1 to that language's score, the as-typed text's included where it is the current language; little against `act` and `margin`.
- `userLexicon` is 10: a word the user taught scores far above its rarity. It converts without reaching `act` (ADR-0043), so this weight only settles which text is best and by what margin.
- `pair` is the strictest; nothing reads it before ticket 030.

`ThresholdsTests.TheCommittedThresholds_AreValid` (Core.Tests) checks on every OS that this file is valid; the golden cases of `DecisionPolicyScoringTests` decide with it.
