# ADR-0042: No typo candidate for a word whose apostrophe was left out

Status: Accepted · 2026-12-16 (ticket 089; chosen by the user) · Amends ADR-0035; ARCHITECTURE §5.7

## Context
Ticket 084 found English contractions written without their apostrophe among the harmful typo corrections of clean text:
`thats`, `theres`, `heres`, `Theyre`, `youre`, `arent`, `havent`, `elses` were turned into `that`, `there`, `here`, `There`,
`your`, `agent`, `haven`, `else` (Evidence 25–27, far above any `typo.auto` set that leaves recall). Each is a word of the
lexicon with its apostrophe left out (`that's`, `there's`, …), which the user meant and the engine never offers: the
typo stage never adds an in-word character (ADR-0035, ticket 081), so the only candidates are other words one letter
away. Such a correction changes a valid word into a different one, a false positive by the governing principle, and
thresholds cannot keep it out without giving up the recall the typo sets are calibrated for (ADR-0041).

The same holds wherever a pack's language writes an apostrophe inside words: a Ukrainian `память` typed for `пам'ять` is
not a misspelling of another Ukrainian word either.

## Decision
- **New hard rule of the typo stage.** A layout gets no typo candidate when inserting one apostrophe between two of its
  core rendering's characters gives a word of that layout's language (its lexicon at any frequency, or its user lexicon,
  looked up through the lookup forms, case kept). It applies to the current layout's as-typed core and to each candidate
  layout's core rendering for combined correction alike (decision of the user, 2026-12-16), like ADR-0035's other
  per-layout rules.
- **Only the apostrophe** (decision of the user, 2026-12-16): where the pack's in-word characters include an apostrophe
  form (`'`, `ʼ`, `’`; the lookup forms unify them as U+0027); the hyphen is not inserted. A pack without an apostrophe
  among its in-word characters (ru) is not affected.
- The engine still never adds the apostrophe itself: the word stays as typed. A layout conversion is unchanged.
- **Order.** The rule follows *a word of an enabled language* and comes before *an exact candidate*: content-free as
  `TypoReason.LeftOutApostrophe`. EvalHarness's `TypoClassifier` follows it (a synthetic typo token whose own core with an
  apostrophe is a word is no correctable typo token).

## Consequences
- The contractions of ticket 084 stay as typed; the rule costs one lexicon lookup per inner position of each layout's core
  rendering (a few per token, far inside the stage's 1 ms, RISKS R29).
- A real misspelling whose apostrophe-inserted form happens to be a word is not corrected: a missed correction, which the
  governing principle prefers.
- No new data or user setting.
