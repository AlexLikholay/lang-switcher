# ADR-0047: One-letter words: a list per pack, and none converted into Latin text by the pair

Status: Accepted · 2026-12-21 (ticket 037; decisions of the user); decision 2 superseded by ADR-0048 the same day · Amends ADR-0006, ADR-0012; ARCHITECTURE §5.4 step 9, §7.3

## Context
Found in 093's manual round, reproduced on the real packs of `docs/packs/README.md` (ticket 037): with the retroactive
pair on, `z ljvf␣` gives `z дома␣` and `d gfhrt␣` gives `d парке␣`; only the long word converts.

**Cause:** the en lexicon holds every Latin letter as a word. Hunspell en_US lists each letter (`z/DNXTGJ`, `d/NXGJ`, the
nouns for the letters' names), the frequency list gives them classes (`z` 13, `d` 17, `a` 25, `i` 26), and `minVetoFreq`
is 0. So the short word's as-typed core `z` is "a valid word in the source language" and condition (d) of ADR-0006 keeps
it. The `pair` thresholds and ADR-0045 are not involved: no step after (d) is reached.

The uk lexicon has the same kind of entries from Hunspell uk_UA: besides the real words (`а`, `б`, `в`, `є`, `ж`, `з`,
`і`, `й`, `о`, `у`, `я`) it lists `г`, `е`, `л`, `м`, `с`, `т`, `ц` (abbreviations and letter names). The ru lexicon
(OpenCorpora) holds only real words: `а`, `в`, `и`, `к`, `о`, `с`, `у`, `я`. Dropping the Latin letters from en alone
would make `v`→`м`, `n`→`т`, `k`→`л`, `w`→`ц` eligible targets of an en→uk pair.

The reverse direction already converts today: `ш руддщ␣` gives `i hello␣`, `ф руддщ␣` gives `a hello␣` (Russian layout,
pair on). Lowercase `i` is no correct English, and one Latin letter after Cyrillic text is a weak signal: the ticket lists
both as forbidden cases.

## Decision
1. **A pack keeps a one-letter form only if its source manifest lists it.** `data/sources/<lang>.json` gains
   `oneLetterWords` (required; case-folded, as the lexicon looks up): en `a`, `i`; ru `а`, `в`, `и`, `к`, `о`, `с`, `у`,
   `я`; uk `а`, `б`, `в`, `є`, `ж`, `з`, `і`, `й`, `о`, `у`, `я`. The merge normalisation drops every other one-letter
   form, in either case, among the forms it drops (the stats report's "Dropped by the merge normalisation"). ADR-0006
   (d) and ADR-0023's "valid word" keep their wording: they judge the lexicon as built.
2. **The pair converts no one-letter short word into text of a Latin-script language.** A short word whose as-typed core
   is one character takes part in a pair only where its text's packs are not of Latin script (the manifest's `script`).
   With the v1 packs: en→ru and en→uk one-letter words pair, ru→en and uk→en do not. Two-letter short words are unchanged.

## Consequences
- `z ljvf␣` → `я дома␣`, `d gfhrt␣` → `в парке␣` with en and ru installed; `I am`, `a dog`, `в`/`и`/`я` typed in Russian
  and a lone letter stay as typed; `ш`→`i` and `ф`→`a` no longer convert.
- New pack bytes and SHA-256s (`docs/packs/README.md`); the forms count drops by the letters removed. Words of one letter
  are never auto-corrected alone (ADR-0006); any other reader of those forms (the character model's training, typo
  candidates, manual conversion) is checked and listed in ticket 037's notes.
- EvalHarness reports `pair` FP and short words wrong per direction before and after; the gates must stay green as they
  are, thresholds unchanged.
- With Ukrainian installed as well, `z ljvf␣` at session start still gives `z дома␣`: `дома` is a word of ru and uk, the
  conversion names no target language, and ADR-0006's "same direction" keeps the pair off. A cause of its own, left to a
  ticket of its own.

## Alternatives rejected
- **Drop the Latin letters from en only.** Opens en→uk pairs into abbreviations (`v`→`м`).
- **A rule in Core for one-letter short words, packs unchanged.** The lexicon would keep calling `z` an English word for
  every other reader (EvalHarness's classifier, the veto); the fault is in the data.
- **Raise `minVetoFreq`.** `d` is class 17, above many real words: no frequency separates letters from words.
