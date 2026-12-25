# Words the current layout blocks, and what became of each

The list ticket 123 asked for: every blocked word (CONTEXT) that wins back 5 tokens or more, with its outcome under ADR-0066 and the reason. Made from
`eval blocked-words` (`tools/EvalHarness/README.md`) on the packs of `docs/packs/README.md` and both splits of the corpora; the command also lists the words the corpora hardly have.

- *Lead:* the word's score less its blocker's, without context. *After its own language* 6 is added at most, after the blocker's 6 is taken off.
- *Gives way:* the word converts where the lead with its context is 17.5 or more. *In the pair:* a short word does so before a word that converts, and never alone, but for the listed ones: `мы` and `ми`
  (ADR-0056) and `Де` (ADR-0063) give way alone at a sentence start, and any short word blocked by its own layout's language joins the pair there by the `pair` set.
- *Clean:* tokens of the typed word in clean text, in this case.
- No word became a not-word, and none was listed: the rule replaces both.
- *Since ADR-0067* (ticket 119) a word whose only punctuation key is its first one, the comma or semicolon key (`,elm`, `<elm`, `;bk`), is no blocked word of this table's rule: it converts by its Evidence of 10.75 or
  more with the context, so `будь`, `Будь`, `жил` give way, `був` after Ukrainian, and `беру` and `берут` never. The rows are ticket 123's.
- *Since ADR-0069* (ticket 125) two words are listed: `the` and `The` give way at a sentence start by the margin, where no label is Russian or Ukrainian, and `був` and `Був` wherever English does not come before them.

## en→ru

gives way: 5 words, 255 tokens, in the pair: 2 words, 834 tokens, stays: 30 words, 1,859 tokens.

| Word | As typed | Classes | Lead | Clean | Wins back | Outcome | Why |
|---|---|---|---|---|---|---|---|
| ещё | to` | 22, 25 | -3.4 | 15,743 | 606 | stays | other keys: a punctuation key at the edge |
| всё | dc` | 23, 13 | 15.5 | 0 | 527 | stays | other keys: a punctuation key at the edge |
| Мы | Vs | 22, 11 | 16.6 | 1 | 477 | in the pair | short; leads after its own language |
| мы | vs | 22, 11 | 16.6 | 22 | 357 | in the pair | short; leads after its own language |
| еще | tot | 22, 10 | 14.7 | 0 | 135 | gives way | leads after its own language |
| всю | dc. | 19, 13 | 10.0 | 0 | 107 | stays | other keys: a punctuation key at the edge |
| вид | dbl | 18, 2 | 22.9 | 0 | 94 | gives way | leads by itself |
| Всё | Dc` | 23, 13 | 15.5 | 0 | 84 | stays | other keys: a punctuation key at the edge |
| Ну | Ye | 20, 14 | 8.6 | 3 | 75 | stays | leads too little |
| руки | herb | 18, 13 | 6.8 | 1 | 71 | stays | leads too little |
| Ещё | To` | 22, 25 | -3.4 | 118 | 63 | stays | other keys: a punctuation key at the edge |
| жил | ;bk | 16, 8 | 13.7 | 0 | 49 | stays | other keys: a punctuation key at the edge |
| руку | here | 17, 23 | -7.4 | 395 | 45 | stays | leads too little |
| ну | ye | 20, 14 | 8.6 | 3 | 41 | stays | leads too little |
| будь | ,elm | 17, 11 | 9.2 | 1 | 20 | stays | other keys: a punctuation key at the edge |
| хлеб | [kt, | 16, 10 | 12.1 | 0 | 17 | stays | other keys: a punctuation key at the edge |
| рук | her | 16, 22 | -7.9 | 1,065 | 17 | stays | leads too little |
| душ | lei | 15, 12 | 5.0 | 0 | 14 | stays | leads too little |
| базы | ,fps | 16, 8 | 13.6 | 3 | 11 | stays | other keys: a punctuation key at the edge |
| Будь | <elm | 17, 11 | 9.2 | 1 | 11 | stays | other keys: a punctuation key at the edge |
| Вид | Dbl | 18, 2 | 22.9 | 0 | 10 | gives way | leads by itself |
| штаб | inf, | 16, 7 | 12.2 | 0 | 10 | stays | other keys: a punctuation key at the edge |
| Еще | Tot | 22, 10 | 14.7 | 0 | 9 | gives way | leads after its own language |
| Св | Cd | 16, 13 | 3.9 | 0 | 9 | stays | leads too little |
| жди | ;lb | 14, 9 | 10.8 | 2 | 8 | stays | other keys: a punctuation key at the edge |
| пью | gm. | 14, 11 | 7.1 | 0 | 8 | stays | other keys: a punctuation key at the edge |
| берут | ,then | 15, 21 | -7.1 | 444 | 8 | stays | other keys: a punctuation key at the edge |
| шею | it. | 15, 25 | -13.4 | 3,056 | 8 | stays | other keys: a punctuation key at the edge |
| сет | ctn | 14, 2 | 17.3 | 0 | 7 | gives way | leads after its own language |
| увы | eds | 15, 7 | 9.6 | 0 | 7 | stays | leads too little |
| Южную | >;ye. | 13, 14 | 2.3 | 3 | 7 | stays | other keys: a punctuation key at the edge |
| юбку | .,re | 12, 16 | -3.2 | 10 | 7 | stays | other keys: a punctuation key at the edge |
| беру | ,the | 14, 25 | -13.7 | 29,362 | 7 | stays | other keys: a punctuation key at the edge |
| ад | fl | 16, 9 | 9.1 | 0 | 6 | stays | leads too little |
| кв | rd | 16, 11 | 6.8 | 0 | 6 | stays | leads too little |
| Будды | <ells | 12, 6 | 7.3 | 0 | 5 | stays | other keys: a punctuation key at the edge |
| Луны | Keys | 15, 16 | -1.3 | 1 | 5 | stays | leads too little |

## en→uk

gives way: 5 words, 72 tokens, in the pair: 5 words, 4,073 tokens, stays: 38 words, 3,290 tokens.

| Word | As typed | Classes | Lead | Clean | Wins back | Outcome | Why |
|---|---|---|---|---|---|---|---|
| був | ,ed | 21, 16 | 7.9 | 1 | 1,194 | stays | other keys: a punctuation key at the edge |
| ми | vb | 22, 5 | 26.9 | 0 | 1,136 | in the pair | short; leads by itself |
| Ми | Vb | 22, 5 | 26.9 | 0 | 1,043 | in the pair | short; leads by itself |
| Ви | Db | 22, 9 | 20.6 | 0 | 960 | in the pair | short; leads by itself |
| ви | db | 22, 9 | 20.6 | 0 | 900 | in the pair | short; leads by itself |
| будь | ,elm | 20, 11 | 13.1 | 1 | 392 | stays | other keys: a punctuation key at the edge |
| Будь | <elm | 20, 11 | 13.1 | 1 | 331 | stays | other keys: a punctuation key at the edge |
| між | vs; | 20, 11 | 14.9 | 22 | 297 | stays | other keys: a punctuation key at the edge |
| Де | Lt | 21, 17 | 6.1 | 5 | 215 | stays | leads too little |
| дії | ls] | 18, 15 | 6.1 | 1 | 118 | stays | other keys: a punctuation key at the edge |
| Ну | Ye | 21, 14 | 10.0 | 3 | 93 | stays | leads too little |
| всю | dc. | 18, 13 | 8.9 | 0 | 60 | stays | other keys: a punctuation key at the edge |
| руки | herb | 18, 13 | 6.8 | 1 | 54 | stays | leads too little |
| грає | uhf' | 16, 8 | 12.2 | 0 | 46 | stays | other keys: a punctuation key at the edge |
| руку | here | 17, 23 | -7.7 | 395 | 37 | stays | leads too little |
| еге | tut | 14, 11 | 3.3 | 0 | 36 | stays | leads too little |
| башт | ,fin | 9, 13 | -4.0 | 0 | 36 | stays | other keys: a punctuation key at the edge |
| Із | Sp | 22, 11 | 15.6 | 1 | 34 | in the pair | short; leads after its own language |
| рух | he[ | 17, 23 | -7.6 | 2,232 | 34 | stays | other keys: a punctuation key at the edge |
| діє | ls' | 17, 15 | 4.4 | 1 | 30 | stays | other keys: a punctuation key at the edge |
| бій | ,sq | 16, 9 | 11.6 | 0 | 29 | stays | other keys: a punctuation key at the edge |
| базі | ,fps | 17, 8 | 15.1 | 3 | 26 | stays | other keys: a punctuation key at the edge |
| вид | dbl | 17, 2 | 21.7 | 0 | 24 | gives way | leads by itself |
| гра | uhf | 17, 8 | 12.5 | 0 | 23 | gives way | leads after its own language |
| ну | ye | 21, 14 | 10.0 | 3 | 23 | stays | leads too little |
| Між | Vs; | 20, 11 | 14.9 | 1 | 19 | stays | other keys: a punctuation key at the edge |
| Азії | Fps] | 15, 8 | 12.2 | 0 | 19 | stays | other keys: a punctuation key at the edge |
| хліб | [ks, | 16, 9 | 10.6 | 0 | 19 | stays | other keys: a punctuation key at the edge |
| дію | ls. | 16, 15 | 3.1 | 1 | 18 | stays | other keys: a punctuation key at the edge |
| граю | uhf. | 13, 8 | 8.4 | 0 | 17 | stays | other keys: a punctuation key at the edge |
| душ | lei | 15, 12 | 4.8 | 0 | 17 | stays | leads too little |
| Юлії | >ks] | 15, 9 | 9.4 | 0 | 16 | stays | other keys: a punctuation key at the edge |
| судді | cells | 17, 15 | 2.9 | 14 | 15 | stays | leads too little |
| ді | ls | 15, 15 | 0.0 | 1 | 14 | stays | leads too little |
| Євген | "duty | 16, 16 | 0.8 | 23 | 12 | stays | other keys: a punctuation key at the edge |
| рук | her | 17, 22 | -6.8 | 1,065 | 11 | stays | leads too little |
| штаб | inf, | 16, 7 | 12.3 | 0 | 10 | stays | other keys: a punctuation key at the edge |
| душі | leis | 17, 7 | 12.0 | 0 | 10 | gives way | leads after its own language |
| діб | ls, | 15, 15 | 1.8 | 1 | 10 | stays | other keys: a punctuation key at the edge |
| Гра | Uhf | 17, 8 | 12.5 | 0 | 9 | gives way | leads after its own language |
| башті | ,fins | 9, 11 | -1.1 | 2 | 8 | stays | other keys: a punctuation key at the edge |
| Ле | Kt | 15, 10 | 8.7 | 0 | 7 | stays | leads too little |
| руці | hews | 14, 4 | 11.7 | 0 | 6 | gives way | leads after its own language |
| раб | hf, | 13, 7 | 11.0 | 0 | 6 | stays | other keys: a punctuation key at the edge |
| Був | <ed | 21, 16 | 7.9 | 1 | 6 | stays | other keys: a punctuation key at the edge |
| іще | sot | 16, 9 | 8.9 | 1 | 5 | stays | leads too little |
| башту | ,fine | 10, 20 | -12.6 | 77 | 5 | stays | other keys: a punctuation key at the edge |
| беру | ,the | 14, 25 | -13.5 | 29,362 | 5 | stays | other keys: a punctuation key at the edge |

## ru→en

gives way: 19 words, 36,203 tokens, in the pair: 7 words, 15,390 tokens, stays: 24 words, 2,020 tokens.

| Word | As typed | Classes | Lead | Clean | Wins back | Outcome | Why |
|---|---|---|---|---|---|---|---|
| the | еру | 25, 12 | 17.3 | 4 | 29,107 | gives way | leads after its own language |
| in | шт | 24, 14 | 14.9 | 3 | 10,081 | in the pair | short; leads after its own language |
| The | Еру | 25, 12 | 17.3 | 0 | 4,043 | gives way | leads after its own language |
| at | фе | 22, 12 | 15.0 | 0 | 2,516 | in the pair | short; leads after its own language |
| but | иге | 23, 7 | 21.0 | 0 | 1,550 | gives way | leads by itself |
| In | Шт | 24, 14 | 14.9 | 0 | 1,152 | in the pair | short; leads after its own language |
| her | рук | 22, 17 | 6.8 | 28 | 1,065 | stays | leads too little |
| if | ша | 22, 12 | 14.1 | 0 | 842 | in the pair | short; leads after its own language |
| new | туц | 20, 0 | 27.4 | 0 | 538 | gives way | leads by itself |
| If | Ша | 22, 12 | 14.1 | 0 | 426 | in the pair | short; leads after its own language |
| here | руку | 23, 17 | 7.4 | 82 | 392 | stays | leads too little |
| next | туче | 19, 7 | 16.2 | 0 | 268 | gives way | leads after its own language |
| New | Туц | 20, 0 | 27.4 | 0 | 242 | gives way | leads by itself |
| At | Фе | 22, 13 | 13.6 | 0 | 236 | in the pair | short; leads after its own language |
| But | Иге | 23, 7 | 21.0 | 0 | 181 | gives way | leads by itself |
| By | Ин | 21, 13 | 12.0 | 0 | 137 | in the pair | short; leads after its own language |
| led | дув | 16, 10 | 8.7 | 0 | 131 | stays | leads too little |
| kept | лузе | 17, 7 | 13.2 | 0 | 80 | gives way | leads after its own language |
| Let | Дуе | 22, 6 | 21.4 | 0 | 68 | gives way | leads by itself |
| key | лун | 17, 11 | 8.2 | 0 | 64 | stays | leads too little |
| Here | Руку | 23, 17 | 7.4 | 0 | 46 | stays | leads too little |
| leg | дуп | 16, 9 | 9.2 | 0 | 43 | stays | leads too little |
| Her | Рук | 22, 17 | 6.8 | 0 | 43 | stays | leads too little |
| Tim | Ешь | 16, 14 | 2.5 | 2 | 43 | stays | leads too little |
| die | вшу | 19, 5 | 19.6 | 0 | 33 | gives way | leads by itself |
| Bob | Ищи | 17, 13 | 5.3 | 0 | 31 | stays | leads too little |
| Ken | Лут | 15, 7 | 11.4 | 0 | 23 | stays | leads too little |
| vs | мы | 11, 22 | -16.6 | 357 | 22 | stays | leads too little |
| Hey | Рун | 21, 8 | 17.2 | 0 | 18 | gives way | leads after its own language |
| net | туе | 14, 6 | 12.1 | 0 | 15 | gives way | leads after its own language |
| gene | путу | 14, 4 | 12.7 | 0 | 14 | gives way | leads after its own language |
| rent | куте | 16, 0 | 18.8 | 0 | 13 | gives way | leads by itself |
| entity | утешен | 12, 5 | 8.1 | 0 | 13 | stays | leads too little |
| Ed | Ув | 16, 11 | 7.7 | 0 | 13 | stays | leads too little |
| Jr | Ок | 13, 17 | -6.1 | 2 | 13 | stays | leads too little |
| Dec | Вус | 9, 10 | -1.4 | 0 | 11 | stays | leads too little |
| pub | зги | 14, 8 | 8.7 | 0 | 10 | stays | leads too little |
| belt | иуде | 15, 8 | 8.5 | 0 | 9 | stays | leads too little |
| re | ку | 16, 14 | 3.6 | 0 | 9 | stays | leads too little |
| keys | луны | 16, 15 | 1.3 | 4 | 9 | stays | leads too little |
| Next | Туче | 19, 7 | 16.2 | 0 | 8 | gives way | leads after its own language |
| Net | Туе | 14, 6 | 12.1 | 0 | 8 | gives way | leads after its own language |
| Del | Вуд | 14, 11 | 4.2 | 1 | 7 | stays | leads too little |
| hey | рун | 21, 8 | 17.2 | 0 | 6 | gives way | leads after its own language |
| lent | дуте | 13, 0 | 15.7 | 0 | 6 | gives way | leads after its own language |
| neat | туфе | 14, 5 | 10.1 | 0 | 6 | stays | leads too little |
| aft | фае | 11, 6 | 8.2 | 0 | 6 | stays | leads too little |
| Re | Ку | 16, 14 | 3.6 | 0 | 6 | stays | leads too little |
| Die | Вшу | 19, 5 | 19.6 | 0 | 5 | gives way | leads by itself |
| Gen | Пут | 11, 11 | 1.0 | 0 | 5 | stays | leads too little |

## uk→en

gives way: 23 words, 36,787 tokens, in the pair: 9 words, 18,944 tokens, stays: 29 words, 2,206 tokens.

| Word | As typed | Classes | Lead | Clean | Wins back | Outcome | Why |
|---|---|---|---|---|---|---|---|
| the | еру | 25, 12 | 17.3 | 4 | 29,107 | gives way | leads after its own language |
| in | шт | 24, 14 | 14.9 | 3 | 10,081 | in the pair | short; leads after its own language |
| The | Еру | 25, 12 | 17.3 | 0 | 4,043 | gives way | leads after its own language |
| as | фі | 22, 11 | 16.4 | 0 | 3,278 | in the pair | short; leads after its own language |
| at | фе | 22, 12 | 15.0 | 0 | 2,516 | in the pair | short; leads after its own language |
| but | иге | 23, 7 | 21.0 | 0 | 1,550 | gives way | leads by itself |
| In | Шт | 24, 14 | 14.9 | 0 | 1,152 | in the pair | short; leads after its own language |
| her | рук | 22, 17 | 6.8 | 28 | 1,065 | stays | leads too little |
| if | ша | 22, 12 | 14.1 | 0 | 842 | in the pair | short; leads after its own language |
| new | туц | 20, 0 | 27.4 | 0 | 538 | gives way | leads by itself |
| She | Іру | 22, 6 | 20.6 | 0 | 485 | gives way | leads by itself |
| If | Ша | 22, 12 | 14.1 | 0 | 426 | in the pair | short; leads after its own language |
| here | руку | 23, 17 | 7.4 | 82 | 392 | stays | leads too little |
| As | Фі | 22, 11 | 16.4 | 0 | 276 | in the pair | short; leads after its own language |
| next | туче | 19, 7 | 16.2 | 0 | 268 | gives way | leads after its own language |
| New | Туц | 20, 0 | 27.4 | 0 | 242 | gives way | leads by itself |
| At | Фе | 22, 13 | 13.6 | 0 | 236 | in the pair | short; leads after its own language |
| But | Иге | 23, 7 | 21.0 | 0 | 181 | gives way | leads by itself |
| By | Ин | 21, 13 | 12.0 | 0 | 137 | in the pair | short; leads after its own language |
| led | дув | 16, 10 | 8.7 | 0 | 131 | stays | leads too little |
| ask | філ | 19, 13 | 7.9 | 0 | 112 | stays | leads too little |
| News | Туці | 18, 0 | 23.0 | 0 | 82 | gives way | leads by itself |
| kept | лузе | 17, 7 | 13.2 | 0 | 80 | gives way | leads after its own language |
| Let | Дуе | 22, 6 | 21.4 | 0 | 68 | gives way | leads by itself |
| key | лун | 17, 11 | 8.2 | 0 | 64 | stays | leads too little |
| Here | Руку | 23, 17 | 7.4 | 0 | 46 | stays | leads too little |
| leg | дуп | 16, 9 | 9.2 | 0 | 43 | stays | leads too little |
| Her | Рук | 22, 17 | 6.8 | 0 | 43 | stays | leads too little |
| Tim | Ешь | 16, 14 | 2.5 | 2 | 43 | stays | leads too little |
| die | вшу | 19, 5 | 19.6 | 0 | 33 | gives way | leads by itself |
| Bob | Ищи | 17, 13 | 5.3 | 0 | 31 | stays | leads too little |
| legs | дупі | 16, 13 | 3.7 | 2 | 30 | stays | leads too little |
| Ken | Лут | 15, 7 | 11.4 | 0 | 23 | stays | leads too little |
| vs | мі | 11, 14 | -5.1 | 0 | 22 | stays | leads too little |
| Hey | Рун | 21, 8 | 17.2 | 0 | 18 | gives way | leads after its own language |
| net | туе | 14, 6 | 12.1 | 0 | 15 | gives way | leads after its own language |
| self | іуда | 15, 10 | 6.9 | 0 | 15 | stays | leads too little |
| gene | путу | 14, 4 | 12.7 | 0 | 14 | gives way | leads after its own language |
| cells | судді | 15, 17 | -2.9 | 15 | 14 | stays | leads too little |
| rent | куте | 16, 0 | 18.8 | 0 | 13 | gives way | leads by itself |
| entity | утешен | 12, 5 | 8.1 | 0 | 13 | stays | leads too little |
| Ask | Філ | 19, 13 | 7.9 | 0 | 13 | stays | leads too little |
| Ed | Ув | 16, 11 | 7.7 | 0 | 13 | stays | leads too little |
| Jr | Ок | 13, 17 | -6.1 | 2 | 13 | stays | leads too little |
| asks | філі | 15, 11 | 4.4 | 0 | 11 | stays | leads too little |
| Dec | Вус | 9, 10 | -1.4 | 0 | 11 | stays | leads too little |
| pub | зги | 14, 8 | 8.7 | 0 | 10 | stays | leads too little |
| keys | луні | 16, 6 | 11.7 | 0 | 9 | gives way | leads after its own language |
| belt | иуде | 15, 8 | 8.5 | 0 | 9 | stays | leads too little |
| re | ку | 16, 14 | 3.6 | 0 | 9 | stays | leads too little |
| Next | Туче | 19, 7 | 16.2 | 0 | 8 | gives way | leads after its own language |
| Sue | Ігу | 15, 4 | 13.5 | 0 | 8 | gives way | leads after its own language |
| Net | Туе | 14, 6 | 12.1 | 0 | 8 | gives way | leads after its own language |
| Del | Вуд | 14, 11 | 4.2 | 1 | 7 | stays | leads too little |
| hey | рун | 21, 8 | 17.2 | 0 | 6 | gives way | leads after its own language |
| lent | дуте | 13, 0 | 15.7 | 0 | 6 | gives way | leads after its own language |
| neat | туфе | 14, 5 | 10.1 | 0 | 6 | stays | leads too little |
| aft | фае | 11, 6 | 8.2 | 0 | 6 | stays | leads too little |
| Re | Ку | 16, 14 | 3.6 | 0 | 6 | stays | leads too little |
| Die | Вшу | 19, 5 | 19.6 | 0 | 5 | gives way | leads by itself |
| Gen | Пут | 11, 11 | 1.0 | 0 | 5 | stays | leads too little |
