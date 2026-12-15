# ADR-0041: Corpus typo list, and typo recall reported until the data allow a gate

Status: Accepted · 2026-12-15 (ticket 084; chosen by the user on the measurements below) · Amends ADR-0023, ADR-0035;
ARCHITECTURE §11.1

## Context
Ticket 084 calibrates the `typo.*` and `combined.*` sets under ADR-0035's targets. Since ticket 082 (decision of
2026-12-15) every change of a clean token counts as a false positive, typo corrections included. A diagnosis of the
calibration split (`eval misses`, every typo set at act 14 / margin 6, where typo recall is about 72 %) found how many clean
tokens the typo stage changes at each `act` of `typo.auto`, against a budget of about 7 per language (80 % of 1 per 30,000
clean words, ADR-0038):

| act | en | ru | uk |
|---|---|---|---|
| 14 (typo recall about 72 %) | 233 | 80 | 79 |
| 16 | 136 | 45 | 57 |
| 20 | 47 | 13 | 26 |
| 24 (ticket 082's provisional value; recall 12–18 %) | 24 | 2 | 9 |

1. **The clean corpora hold real misspellings.** Tatoeba sentences and the reviews of UD English EWT are written by people:
   at an Evidence of 20 or more almost every change is a misspelling of the corpus fixed into the word meant (`becuse` →
   `because`, `peopel`, `вообше` → `вообще`, `сьогодня` → `сьогодні`, `всьго`). Counting them as false positives holds
   `typo.auto` where it corrects almost nothing, and says nothing about what the user would see.
2. **The harmful changes are elsewhere:** valid words the lexicons lack (names, declined names, slang, terms: `Мунте`,
   `хоббит`, `авито`, `приквела`, `днесь`), English British spellings the en lexicon lacks (`centre`, `travelling`,
   `behaviour`; about 40 % of en's at act 14) and contractions written without an apostrophe (`thats` → `that`). They are
   false positives and stay so.
3. **The recall gate cannot be met now.** Even with the misspellings left out, the harmful changes alone at the `act`
   that gives 60 % typo recall (14–16) are three to five times the budget in every language. ADR-0035 gates typo recall
   of `typo.auto` at ≥ 60 % per language; kept, it would fail every run of `master` after calibration, and no calibration
   could pass it while the governing principle holds.

## Decision
- **Corpus typo list.** `data/eval/corpus-typos/<language>.tsv` lists misspellings found in the clean evaluation text,
  each line `<as-typed>\t<word>`: the misspelt form and the word meant, both lower-cased lookup forms. Each entry is
  reviewed by hand in its sentence; a form that could be a valid word (a name, a term, a dialect or archaic form, slang, a
  spelling variant) is never listed. The list is evaluation data: it holds words of the corpora, never user data.
- **A corpus typo fix is no false positive.** A change of a clean token by a typo correction (its new text is none an
  installed layout types with its keys) whose as-typed core and new core, lower-cased, are a listed pair counts as a
  *corpus typo fix*: reported per language, left out of the false positives and of the typo hints, in every rate (the
  layout gate's included). Every other change is a false positive, as before: a listed misspelling turned into another
  word too. The calibration counts the same way.
- **The authored sets are capped apart in the typo calibration,** by their own words, as the gate checks them (decision of
  the user of 2026-12-15, after the first calibration let two typo corrections of the OOV word `upsert` into en's
  pooled budget and the regression set's forbidden case `authored/oov-en-upsert` failed): at a few thousand words per
  language, no typo or combined correction of authored text is allowed. The layout calibration (ticket 052) is unchanged.
- **Typo recall is reported, not gated,** until the gate split meets ADR-0035's target (60 % per language for
  `typo.auto.verified`); a ticket then makes it a gate again. The target stays; it is not lowered. The calibration still
  chooses, among the sets that meet their false-positive and wrong-fix targets, the one with the highest lowest recall.
- **The gates of typo correction** (ADR-0035, on the gate split, `normal.verified`): per language, clean typo
  corrections of `typo.auto` ≤ 1 per 30,000 clean words and combined corrections of `combined.auto` ≤ 1 per 100,000, on
  the corpora and on the authored sets; wrong fixes of the `auto` sets ≤ 1 per 1,000 typo tokens per language (typo mode)
  and per direction (combined mode). Typo recall, combined recall and the hint rates are reported.
- The English data gaps are not this decision's: ticket 089 takes them, British spellings in the en pack (data; a pack
  change rechecks the layout gates) and contractions written without an apostrophe (a rule of the typo stage, by an ADR
  of its own).

## Consequences
- The false-positive rates of typo correction measure what the user would see as a wrong change, on corpora that are
  not free of misspellings. The list's review is the cost: each new or changed corpus source may need entries, and an
  entry wrongly listed would hide a false positive, which is why only plain misspellings are listed.
- Typo recall stays low (the measured value is in ticket 084's notes) until the British spellings, the contractions and
  real-typo data (ticket 088) let the sets come down. Users get few automatic typo corrections and, in the default `hint`
  mode, the hints the `typo.hint` set allows.
- A gate on typo recall returns by a ticket once the data meet it; dropping the target would need a new ADR.
