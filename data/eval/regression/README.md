# Regression set

Golden cases from real reports (ADR-0015, ADR-0023; ticket 050): what a user typed where, and what the engine must do
there. One `*.tsv` file per topic, in the format of the golden suite (`tests/golden/README.md`); cases are authored from
the report, never copied from user text, and decide on the real packs.

EvalHarness runs every file of this directory on the real packs (`eval run … --regression data/eval/regression`) and
lists each case that ends otherwise than it expects in its report.

- `authored.tsv` (ticket 051): the forbidden cases of the authored evaluation sets (`data/eval/authored/`): code, logs,
  URLs, e-mails and paths the token filter blocks, abbreviations in ALL CAPS, names, words typed after the user's own
  switch in mixed-language chat, and words shared by Russian and Ukrainian; and (ticket 080) words of the `oov-words`
  sets, valid words the lexicons lack, which no rule may change. Each expectation follows from the rules of
  ARCHITECTURE §5.4 and the word's presence in its language's dictionary, not from a run.
- `spelling-variants.tsv` (ticket 058): words written without their variant letter, which the packs have since the
  spelling variants (`uelpbr` on US → `гудзик`, whose dictionary form is `ґудзик`).
- `one-letter-words.tsv` (ticket 037, ADR-0047): one-letter words in the retroactive pair, from 093's manual round
  (`z ljvf␣` → `я дома␣` with the pair on), and the one-letter words that must stay as typed beside them.
- `pair-three-layouts.tsv` (ticket 108, ADR-0055): the same with US, Russian and Ukrainian installed, where the long word is
  a word of both languages; a short word of one language tells which.
- `sentence-start.tsv` (ticket 112, ADR-0056): short words the en lexicon blocks (`Zr`, `vs`, `vb`, `db`), at a sentence start and in the middle
  of one, and English words that start a sentence before a corrected word.
- `chat-phrases.tsv` (ticket 114, ADR-0058, ADR-0059, ADR-0060): greetings at the start of a message, a short word typed right after a deletion
  (`⌫zr cghfdb␣` → `як справи␣`), short words before a listed one (`z yf␣` → `я на␣`), and `где`, which `ult` blocked.
- `short-word-runs.tsv` (ticket 113, ADR-0057): two to five short words before a corrected word (`z d vfufpbyt␣` → `я в магазине␣`), and what ends such a
  run: an English word, another boundary than one Space, a click, another focus.
- `preferred-twin.tsv` (ticket 120, ADR-0063): `добрый` against `добрій` from US and on the Ukrainian layout, Ukrainian text that must stay beside it, and `де`
  (`lt`) alone, in a phrase and as the shell's `-lt`.
- `blocked-words.tsv` (ticket 123, ADR-0066): words the lexicons keep that give way to a text of another script (`туче` → `next`, `tot` → `еще` after Russian), technical and
  chat English, Russian and Ukrainian that must stay, and the known cost (`Іру` → `She`); and `the` first in a message (ticket 125, ADR-0069).
- `leading-letter-key.tsv` (ticket 119, ADR-0067): words that start with the comma or the semicolon key on US (`,elm` → `будь`, `;bd` → `жив`), English words after a stray comma and
  HTML tags that must stay, and the known cost (`:bd` → `Жив`); and `був` (`,ed`) wherever English does not come before it (ticket 125, ADR-0069).
- `apostrophes.tsv` (ticket 118, ADR-0068): English words with an apostrophe typed on a Cyrillic layout (`вщтэе` → `don't`, `Шєь` → `I'm`), first and after words of
  that layout's language, and letters with `э` or `є` between them that must stay.
- `twin-word.tsv` (ticket 127, ADR-0070): a word that gives way to its twin in a message of the other Cyrillic language (`букві` → `буквы` after eight Russian words), Ukrainian text, first words
  and quotations that must stay, and the known cost (`Милій` → `Милый`).
- `dominant-twin.tsv` (ticket 137, ADR-0078): common words over their rare twins (`мі` → `мы`, `біло` → `было`, `мены` → `мені`), Ukrainian and Russian text that must stay (`нота мі`, `ті люди`,
  `договор мены`), and the known cost (`біло на`, `рык льва`).
- `telling-word.tsv` (ticket 138, ADR-0079): a word of one language alone that both Cyrillic layouts type alike lets the next word give way (`она біла` → `она была`, `може усы` → `може усі`); what must stay: a word after a name
  (`Сергей біла`), after the user's own switch, after a word of the layout's language, without a Russian layout; and the known cost (`вообще біла`).
- `earlier-word.tsv` (ticket 139, ADR-0080): such a word corrects the words before it (`Ті хорошо` → `Ты хорошо`, `ті так хорошо`, `усы дуже`), and one undo restores them; Ukrainian text that must stay, with a Russian word
  after it too (`надворі біла вообще`, `Милій мамі вообще`); and the known cost (`біла вообще`, `ті люди хорошо`).
- `one-letter-twins.tsv` (ticket 140, ADR-0081): `ы` and `э` alone on the Russian layout (`ы` → `і`, `в нас э` → `в нас є`); what must stay: after a word that Russian alone has (`пишется ы`), with punctuation (`э...`), without a
  Ukrainian layout; and the known cost (`буква ы`, `э нет`).
- `typo-evidence.tsv` (ticket 117, ADR-0074): typos corrected in the mode `auto` (`пирвет`, `gbhdtn`, `активированый`, the first word of a field), and what must stay: two close
  fixes (`человке`), an unknown short word (`upsert`), names, a capitalised word that is not first.
- `moved-space.tsv` (ticket 131, ADR-0076): a Space typed one key early or late moved in the mode `auto` (`приве ткак`, `ghbdt nrfr`, `th eother`) and offered in `hint`; what must stay: a word beside a fragment
  (`last sa`), two real words, a Space added or missed, and `п оэтому`, where one word is as good a guess.
