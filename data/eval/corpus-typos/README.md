# Corpus typo list (ADR-0041, ticket 084)

Misspellings found in the clean evaluation corpora (`eval/corpora`, fetched by `eval fetch`), one file per language,
`<language>.tsv`: each line `<as-typed>\t<word meant>`, both lower-cased cores (letters and in-word characters, no edge);
empty lines and lines starting with `#` are skipped. `eval run`, `eval misses` and `eval calibrate` read it with
`--corpus-typos data/eval/corpus-typos`.

A typo correction of a clean token from a listed misspelling into its word is a *corpus typo fix*: counted apart, not a
false positive, in every rate (CONTEXT *Corpus typo fix*). Every other change of clean text stays a false positive,
a listed misspelling corrected into another word included.

Since ticket 131 (ADR-0076) an entry may be two words with the Space between them typed one key early or late (`lik eneedle\tlike needle`), as many Spaces on both sides of the tab.

## How entries are added

- Only by review, each entry in its sentence. List a form only where it is plainly a misspelling of the word given.
- Never list a name, a term, a foreign or Latin word, slang, a dialect or archaic form, an informal spelling
  (`somethin`, `fuckin`), a contraction written without its apostrophe (`thats`), a British or other spelling variant
  (`centre`, `colour`), or a form whose word meant is unclear (`noone`, `вообщем`, `приэтом`): those stay false positives.
- The list of ticket 084 was reviewed from every clean typo correction of both splits at `act` 11 / `margin` 2
  (`eval misses`): 1,147 pairs (en 511, ru 370, uk 266), of which 458 were listed (en 191, ru 126, uk 141).
- A new or changed corpus source can bring new misspellings: review its clean typo corrections the same way.
