# ADR-0048: One-letter words pair into Latin text too; EvalHarness lists the pair's short words

Status: Accepted · 2026-12-21 (ticket 037; decision of the user) · Supersedes ADR-0047, decision 2; amends ARCHITECTURE §5.4 step 9,
§11.1

## Context
ADR-0047's decision 2 kept the retroactive pair from converting a one-letter short word into Latin text (`ш руддщ␣` stayed
`ш hello␣`). It came from the ticket's forbidden cases, not from data. Measured on the gate split (ticket 037), it cost
the pair 8,452 short words ru→en and 8,308 uk→en and saved no false positive:

- On the English corpus, 99 % of one-letter words before a word of 3 letters or more are `a` (10,685), `I` (5,768), `A`
  (490) and `i` (340). The pair turned them into their own text: `Ш рфму␣` → `I have␣`, `ф ауц␣` → `a few␣`. Wrong-language
  conversions ru→en stayed at 2 with and without the rule, and the pair had no false positive in Russian or Ukrainian
  clean text before it.
- Decision 1 of ADR-0047 already keeps every other Latin letter out of the en lexicon, so `ы руддщ␣` (`s`) stays as typed
  whatever this rule says.
- The one false positive of the pair in ticket 037 was the other direction: `b (cyt` → `и (сне`, a short word joined to a
  long word that was a false positive already. The risk of a one-letter pair is in the long word's conversion, not in
  the script.

## Decision
1. **No rule of script.** A one-letter short word takes part in a retroactive pair as any short word does (ARCHITECTURE
   §5.4 step 9), into every language. ADR-0047's decision 1 (the packs' one-letter words) stands.
2. **EvalHarness lists the short words a run changed** (`run`'s report, Markdown and JSON): a token of 1–2 keys, which only
   the pair changes, counted by its own text and the text it became, per clean language and per direction, right where
   the two are equal; the report shows each run's totals and its ten most frequent changes. A rule for a particular short
   word, or a stricter condition on the long word, is decided from these numbers, not before them.

## Consequences
- `ш руддщ␣` → `i hello␣`, `Ш руддщ␣` → `I hello␣`, `ф руддщ␣` → `a hello␣` with the pair on. The ru→en and uk→en short
  words ADR-0047 cost come back (measured in ticket 037).
- No change to the engine since `master` but the packs (ADR-0047, decision 1): `DecisionPolicy` is as it was.
- The report holds corpus words of 1–2 letters; it is written only into the output directory, as before.
- A false positive of a long word still takes the short word before it along. If the short-word list shows that this
  matters, a condition on the long word's Evidence is the next step, through a new ADR.

## Alternatives rejected
- **Only `a`, `A` and `I` into Latin text, not lowercase `i`.** Lowercase `i` is what the user typed (no Shift), common in
  chat; leaving `ш` keeps text that is no word of any language.
- **Keep decision 2.** Costs about 8,000 right corrections per direction on the gate split for no measured gain.
