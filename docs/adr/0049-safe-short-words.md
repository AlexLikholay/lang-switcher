# ADR-0049: Listed short words convert on their own

Status: Accepted · 2026-12-21 (ticket 039; decisions of the user) · Amends ADR-0006, ADR-0012, ADR-0021, ADR-0023; ARCHITECTURE §5.4 step 2, §7, §11.1

## Context
ADR-0006 never converts a token of 1–2 characters on its own. The user decided on 2026-12-21 to "at least try the safe
variant first": convert a few reviewed short words (`щл␣` → `ok␣`, `рш␣` → `hi␣`), every other short word as before.
Ticket 038 measured each 1–2 letter word of each pack rendered in each other installed layout (`eval short-words`,
`docs/eval/SHORT-WORDS.md`), on the calibration split; ticket 039 ran the same command on the gate split.

Findings that shape the decision:
- **Safety is per direction, not per word.** `is` typed on the Russian layout is `шы`, no word and no clean occurrence;
  typed on the Ukrainian layout it is `ші`, a Ukrainian word. `вы` typed on the Ukrainian layout is `ві` (safe), on US
  `ds` (en 4, ru 13 clean occurrences, no word of any pack: the veto would not stop it).
- **No occurrence is bounded evidence:** about 250,000 clean words per language and split. Some candidates of the
  calibration split stand in the gate split's clean text (`we` → `цу`: ru 1, uk 1; `со` → `cj`: en 1), and a reviewer
  knows renderings the corpora lack: `ЦУ` (Russian abbreviation), `LF` (line feed), `ws` (WebSocket), `CJ`.
- **Renderings with a punctuation key** (`,s` for `бы`, `]]` for `її`, `b[` for `их`, `;t` for `же`): segmentation splits
  the key off (§5.4 step 1), so the as-typed core is not the rendering.
- **`ok`:** the en lexicon holds only `OK` (Hunspell en_US), and eligibility looks a word up in its exact and lower-cased
  form only, so `щл` → `ok` would not be eligible; `ЩЛ` → `OK` would.

## Decision
1. **A list per direction, in the target language's pack.** `data/sources/<lang>.json` gains `shortWords` (required, may
   be empty): an object of word → the languages from whose layouts it may be typed. Each word is 2 lower-case letters of
   the alphabet, a lexicon form of the pack in some case; each language is another language with a pack, none twice.
   The pack manifest carries it as `shortWords` (optional: a pack without it lists none; malformed → pack rejected).
   Where the lexicon holds a listed word only in another case (`OK`), the merge adds its lower-case form with that form's
   class, so `ok` is a word of en for every reader.
2. **The list (2-letter only; one-letter words stay as ADR-0006, ADR-0047 and ADR-0048 have them).** From 038's
   candidates on the calibration split that win back at least 50, with no punctuation key, less the reviewer's
   exclusions, plus the chat words the user named:
   - **en** from ru and uk: `to`, `of`, `on`, `be`, `do`, `an`, `my`, `me`, `or`, `so`, `up`, `no`, `go`, `am`, `ok`,
     `hi`; from ru only: `is`, `as`, `us` (their uk renderings `ші`, `фі`, `гі` are Ukrainian words).
   - **ru** from en: `на`, `он`, `от`, `но`, `ей`, `да`; from uk: `вы`, `бы`.
   - **uk** from en: `на`, `чи`, `ця`, `ні`; from ru: `із`, `зі`, `її`, `їх`, `ці`, `ні`, `їм`, `їй`.
   - Excluded on review: `we` (`цу`, ЦУ), `ці` from en (`ws`), `со` (`cj`), `им` (`bv`, B.V.), `ii`
     (`шш`), `pm`, `Mr`, `DE`, `Al` (abbreviations and names); every rendering with a punctuation key.
   - `да` from en (`lf`) is kept though `LF` (line feed) is common in technical text the corpora lack: the user's
     decision, on the data (no word of any pack, no clean occurrence in either split).
3. **The rule (§5.4 step 2).** A token whose as-typed core is a short word still ends in `NoAction(ShortWord)`, unless
   one of its candidates types a listed word of its language, listed for the current layout's language, and:
   - the profile is `normal`, the field can be read and the core is not in ALL CAPS: only the verified set applies;
     `strict` and `normal.unverified` keep ADR-0006;
   - the verifier's `WordBeforeCaretIsAsync` finds it standing alone (ADR-0045 §1), as for every token. An unproved token
     (the first word of a field, after a click or a caret key; ADR-0045 §3) converts on the verifier's `Ok` as a long word
     does (decision of the user, 2026-12-21: `щл␣` as a chat message of its own becomes `ok␣`; `config` + click + `yf␣`
     stays, a `Mismatch`);
   - every other step holds as for a long word: the token filter, the veto and ADR-0036 on the as-typed core and on the
     candidate's core keys rendered in the current layout, exceptions, eligibility, the same-script tie-break;
   - Evidence and Margin reach a threshold set of its own, `short.verified` in `thresholds.json`, calibrated on the
     calibration split to 80 % of its target, never below `normal.verified`'s `act` and `margin`.
   A candidate that is not a listed word stays dropped with `ShortWord`. The correction is an ordinary one: one plan, one
   journal entry, its context-history label, undo, exceptions after an undo.
4. **Target and gate (amends ADR-0023).** Listed short words changed in clean text ≤ 1 per 100,000 words per language
   (the strictest target there), summed over the list, on the gate split: `eval gate` fails above it. The report lists
   each listed word's clean changes and its recall per direction (its wrong-layout occurrences in broken text that it
   corrected). `normal.verified`'s own gates (FP ≤ 1 per 10,000, wrong-language, recall) count these corrections too and
   stay as they are.

5. **The gate holds from 2 printable keys (amends ADR-0021; decision of the user, found while implementing).** ADR-0021
   held a boundary only after 3 printable keys, so the Space after `yf` passed at once and the engine never decided the
   token. An armed gate now holds a boundary after 2 or more printable keys (`HeldTokenLength` 3 → 2, in the Windows hook
   and the fake gate). Every 2-key token's boundary waits for its decision; an unlisted one ends at the length rule.
   A 1-key token still passes untouched.

## Consequences
- `щл␣` → `ok␣`, `рш␣` → `hi␣`, `yf␣` → `на␣`, `lf␣` → `да␣`, `ещ␣` → `to␣` in a readable field; `vs␣`, `ds␣`, `цу␣` stay as typed.
- The packs change (new SHA-256s); `ok` becomes an en word, so `ok` typed on US is vetoed (it was a short word anyway).
- A new language pack or layout gets no listed words from the others until it is measured and named in their lists.
- More automatic corrections of 2-letter tokens: each one costs the user an undo if wrong. The gate bounds the measured
  rate; the corpora hold little chat and technical text, so the list starts small and grows only from data.
- `NoActionReason.ShortWord` keeps its meaning for every unlisted word; no new reason. It is now counted for 2-key tokens
  too, whose boundary the gate used to let through undecided.
- The Space after every 2-letter word is held for the decision's time (§11.2's budgets apply); ADR-0021's "short tokens
  never delay a boundary key" now means tokens of one key.

## Alternatives rejected
- **One list per target language, any source layout.** `вы` would convert `ds` on US, which stands in clean text.
- **Every candidate of 038.** 664 renderings, most abbreviations or rare forms that win nothing back.
- **A Core rule from frequency classes.** `yt` (`YT`) and `vs` show that the data, not the class, separate safe from
  unsafe.
- **In the unverified sets too.** A field that cannot be read cannot prove that the word stands alone; ADR-0045 already
  keeps unproved tokens as typed there.
- **Never an unproved token.** A second guard against a wrong verifier answer, but the most common use, a short reply
  as the first word of a message, would never convert; the verifier's answer is trusted for long words already.
