# ADR-0036: A word of another enabled language stays as typed

Status: Accepted · 2026-12-08 (ticket 055; accepted by the user after a prototype measurement, below) · Amends ADR-0005, ADR-0006, ADR-0023; ARCHITECTURE §5.4 steps 4, 5, 9, §11.1

## Context
The veto (ADR-0005) keeps a token whose as-typed core is a word of the **current** language. It does not look at the
other enabled languages. Russian and Ukrainian layouts type most letters alike, so a Russian word typed on a Ukrainian
layout (or the reverse) is often right on screen already, yet no word of the current language: nothing vetoes it, and
the engine converts it to the text another layout types, Latin text in practice (`еще` → `tot`, `башт` → `,fin`,
`еге`, `берут`, `пгт`, `філії`). Ticket 052's calibration found these conversions most of the wrong-language
conversions uk→ru (20) and ru→uk (23) on the calibration split, and wrong-language is the constraint that keeps `act`
and `margin` high, so it also costs recall (uk→ru 67.7 %, ru→uk 75.4 % on the gate split).

The text the user sees is a word. On the governing principle (a false positive is far worse than a missed correction),
the engine has no business changing it.

## Decision
- **The rule.** Where a core that the veto judges (step 4) is no word of the current language but is a word of
  another **enabled language with a pack**, in that language's lexicon at its pack's minimum veto frequency or more, or
  in its user lexicon, nothing converts:
  - the **as-typed core**: the token ends in `NoAction(OtherLanguageWord)`, unless the token filter blocked every
    candidate (`Filtered`), exactly as the veto ends it;
  - a **candidate's core keys rendered in the current layout**: that candidate is dropped with `OtherLanguageWord`, as
    the veto drops it (`бкот`-style edge keys).
  
  The current language's veto is judged first; where both apply the reason is `Veto`.
- **Any enabled language, not only one of the current layout's script.** A lexicon holds only words of its pack's
  alphabet and in-word characters (merge normalisation, ticket 045), so with the v1 packs only a language of the
  current layout's script can match; stating the rule for every enabled language needs no script test and is the
  same predicate that typo correction uses ("no word of any enabled language", ADR-0035, ticket 081): one predicate in
  `DecisionPolicy`, the word test of one language, used for the current language (veto) and for the others.
- **A reason of its own,** `NoActionReason.OtherLanguageWord`, declared right after `Veto` (step 4): the content-free
  counters and EvalHarness tell it apart from the veto, whose semantics (and context-history label) it does not share.
- **No context-history label.** The veto labels the current language because the token is a confirmed word of it. Here
  the token may be a word of more than one language, and a label of a language other than the current layout's would
  raise that language's prior against every later as-typed text in that focus. Like the length rule and the filter, the
  rule records nothing (ADR-0026's list of what is recorded is unchanged). The calibration recording needs no new kind
  of decision.
- **The retroactive pair rule (step 9)** applies the same test to the short word: its as-typed core, and its text's core
  keys rendered in the current layout, must be no word of the current language **nor of another enabled language**.
- **Correctable token (amends ADR-0023):** its as-typed rendering is no valid word of the source language **nor of
  another enabled language** (lexicon at `minVetoFreq` or more). EvalHarness's classifier judges it after the veto, as the
  policy does, and reports such tokens as a class of their own, so the recall denominator change is visible.
- **Unchanged:** manual conversion (ADR-0014, ADR-0025) bypasses it as it bypasses the veto; selection conversion too.

## Consequences
- The wrong-language conversions of text already right on screen are gone; the calibration can lower `act` and
  `margin`, and recall in uk→ru and ru→uk should rise. Measured by re-running `eval calibrate` and the gate split
  (ticket 055).
- A token the user meant as a word of a third layout, whose rendering in the current layout happens to be a word of
  another enabled language, is no longer corrected automatically (a missed correction; manual conversion still works).
  Its count is in EvalHarness's report.
- Conversions between ru and uk are not affected in practice: they exist only where the keys type different letters
  in the two layouts (ы/і, э/є, ъ/ї, ё/ʼ), and then the as-typed core holds a letter the other language's alphabet
  lacks, so it cannot be a word of it. The rule acts on Cyrillic text both layouts type alike that the engine would
  convert to Latin, and on Latin text of a future second Latin pack.
- Diagnostics gain one reason; the golden suite must cover it (it covers every `NoActionReason`).

## Measurement before acceptance
A prototype of the rule, run on the gate split at the thresholds of ticket 052 (`normal.verified`, real packs):

| Direction (typed in → true language) | Corrected before | With the rule | Wrong / 10k before | With the rule |
|---|---|---|---|---|
| ru → en | 185,663 (97.36 %) | 185,144 (97.08 %) | 0.04 | 0.04 |
| uk → en | 185,938 (97.37 %) | 184,784 (96.77 %) | 0 | 0 |
| uk → ru | 16,204 (67.72 %) | 16,224 (67.80 %) | 0.69 (18) | 0 |
| ru → uk | 49,040 (75.44 %) | 49,107 (75.54 %) | 0.95 (23) | 0.08 (2) |

Clean-text FP unchanged in every language. The cost: about one English word in 165 typed on a Ukrainian layout, one in
370 on a Russian layout, is no longer corrected automatically (its rendering is a word of the other Cyrillic language);
the user chose it over silently changing correct text.

## Alternatives rejected
- **Report it as `Veto`.** Simpler, but the veto labels the context history with the current language, and the
  counters could no longer tell the two apart.
- **Label the other language.** Raises the prior of a language the user did not switch to; ambiguous where the word is
  in several lexicons. Can be revisited with data.
- **Weigh it in the score** (the other language's reading as one more as-typed reading). Still converts at high
  Evidence; a hard rule follows the governing principle and is explainable.
- **Only the current layout's script.** Equivalent with the v1 packs, but needs a script test and a second predicate for
  ADR-0035.
