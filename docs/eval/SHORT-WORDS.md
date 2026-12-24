# Short words measured for conversion on their own

The data for the user's decision of 2026-12-21 (ticket 038): which words of 1–2 letters could convert on their own
(`щл` → `ok`, `рш` → `hi`), as ticket 039 decides. Each word of each pack is rendered in each other installed layout
(CONTEXT: *short-word rendering*) and measured on the **calibration split**, so that 039's gate on the held-out split stays
a fair check. Regenerate the report below (everything after its heading: the command's `short-words.md` without its title) with the packs of `docs/packs/README.md` and the
fetched corpora (`tools/EvalHarness/README.md`):

```
dotnet run --project tools/EvalHarness -c Release -- short-words \
  --corpus eval/corpora --authored data/eval/authored --packs artifacts/packs \
  --split calibration --out artifacts/short-words
```

Its `short-words.tsv` has every rendering, those that win nothing back too. Nothing here changes the engine: ticket 039
chose its list from these candidates (ADR-0049: 2 letters, at least 50 won back, no punctuation key, the reviewer's
exclusions, `ok` and `hi`), per direction.

## The pairs named in the ticket

| Pair | Direction | Word (class) | Word of | Clean text, calibration / gate | Wins back, calibration / gate | Candidate |
|---|---|---|---|---|---|---|
| `vs` → `мы` | en→ru | `мы` (22) | en | en 4 / en 20 | 412 / 421 | no |
| `lf` → `да` | en→ru | `да` (21) | — | 0 / 0 | 111 / 90 | **yes** |
| `yt` → `не` | en→ru | `не` (25) | en | 0 / 0 | 4,077 / 3,667 | no |
| `jr` → `ок` | en→uk | `ок` (17, uk only) | en | en 6, uk 1 / en 8, ru 2 | 1 / 1 | no |
| `щл` → `OK` | ru→en, uk→en | `OK` (20) | — | 0 / 0 | 36 / 49 | **yes** |
| `рш` → `hi` | ru→en, uk→en | `hi` (19) | — | 0 / 0 | 20 / 18 | **yes** |
| `jy` → `он` | en→ru | `он` (23) | — | 0 / 0 | 1,408 / 1,310 | **yes** |

- **`lf` passes both tests**, against the ticket's expectation: no pack holds it and no corpus or authored set, in either
  split, has the token (`lf` and `LF` were searched for in every file). The corpora hold little technical text, where
  `LF` (line feed) is common: whether that is reason enough to keep it off the list is the reviewer's call.
- **`yt` fails only on the lexicon:** the en pack holds `YT` (Hunspell en_US); no clean text has it either.
- **`ок` is no word of the ru pack** (OpenCorpora lacks it), so en→ru has no `jr` row; en→uk's fails on both tests.
- **`ok` is `OK` in the en pack** (Hunspell en_US lists only `OK`); the report lists a word in the lowest case its lexicon
  holds. The chat words win back little here (`OK` 36, `hi` 20): the corpora are encyclopaedia, treebank and Tatoeba text,
  and the authored chat sets are clean text only.

## Blocked by position and case (ticket 112)

The short words typed on US whose rendering is a word of the en pack, so that the veto keeps it. The command above writes the full table as
`blocked-short-words.md`; here are both splits added up, the 28 words that win back most. Each count is lower case / capitalised. *First*: the
document's first token. *After an end*: after a token that ends in `.`, `!`, `?` or `…`. ALL CAPS is left out: the token filter keeps it.

| Direction | Word | Rendering | Blocked in | Clean, first | Clean, after an end | Clean, elsewhere | Wins back, first | Wins back, after an end | Wins back, elsewhere |
|---|---|---|---|---|---|---|---|---|---|
| en→uk | не | yt | YT | 0 / 0 | 0 / 0 | 0 / 0 | 0 / 522 | 2 / 80 | 7,687 / 3 |
| en→ru | не | yt | YT | 0 / 0 | 0 / 0 | 0 / 0 | 2 / 420 | 6 / 109 | 7,156 / 48 |
| en→uk | що | oj | OJ | 0 / 0 | 0 / 0 | 0 / 0 | 1 / 425 | 4 / 40 | 6,257 / 2 |
| en→uk | та | nf | NF | 0 / 0 | 0 / 0 | 0 / 0 | 0 / 9 | 0 / 9 | 4,358 / 0 |
| en→uk | це | wt | wt, Wt, WT | 0 / 0 | 0 / 0 | 0 / 0 | 0 / 925 | 1 / 289 | 2,865 / 2 |
| en→uk | ти | nb | Nb, NB | 0 / 0 | 0 / 0 | 0 / 1 | 0 / 1,595 | 0 / 0 | 1,302 / 0 |
| en→uk | за | pf | pf, Pf, PF | 0 / 0 | 0 / 0 | 0 / 0 | 0 / 142 | 2 / 226 | 2,333 / 35 |
| en→ru | из | bp | BP | 0 / 0 | 0 / 0 | 0 / 0 | 0 / 44 | 2 / 57 | 2,411 / 7 |
| en→uk | ми | vb | vb, Vb, VB | 0 / 0 | 0 / 0 | 0 / 0 | 0 / 860 | 2 / 177 | 1,134 / 6 |
| en→uk | як | zr | Zr | 0 / 0 | 0 / 0 | 0 / 0 | 0 / 276 | 0 / 95 | 1,704 / 3 |
| en→uk | ви | db | db, Db, DB | 0 / 0 | 0 / 0 | 0 / 0 | 0 / 902 | 1 / 38 | 899 / 20 |
| en→ru | за | pf | pf, Pf, PF | 0 / 0 | 0 / 0 | 0 / 0 | 0 / 65 | 3 / 51 | 1,467 / 2 |
| en→ru | ты | ns | NS | 0 / 0 | 0 / 0 | 0 / 0 | 0 / 764 | 1 / 16 | 767 / 24 |
| en→uk | ще | ot | OT | 0 / 0 | 0 / 0 | 1 / 0 | 1 / 39 | 0 / 27 | 938 / 20 |
| en→uk | із | sp | Sp | 0 / 0 | 0 / 1 | 1 / 0 | 0 / 17 | 0 / 16 | 964 / 1 |
| en→ru | то | nj | NJ | 0 / 0 | 0 / 0 | 0 / 0 | 0 / 18 | 3 / 18 | 929 / 4 |
| en→ru | мы | vs | vs, Vs, VS | 0 / 0 | 0 / 0 | 22 / 1 | 0 / 434 | 2 / 24 | 355 / 17 |
| en→ru | во | dj | DJ | 0 / 0 | 0 / 0 | 0 / 0 | 0 / 87 | 1 / 68 | 666 / 4 |
| en→uk | де | lt | Lt | 0 / 0 | 0 / 0 | 0 / 5 | 4 / 207 | 0 / 6 | 448 / 2 |
| en→uk | те | nt | NT | 0 / 0 | 0 / 0 | 0 / 0 | 0 / 19 | 0 / 9 | 490 / 0 |
| en→uk | зі | ps | PS | 0 / 0 | 1 / 0 | 2 / 0 | 0 / 9 | 0 / 7 | 422 / 0 |
| en→ru | ли | kb | Kb, KB | 0 / 0 | 0 / 0 | 0 / 0 | 0 / 1 | 0 / 0 | 351 / 12 |
| en→ru | ни | yb | Yb | 0 / 0 | 0 / 0 | 0 / 0 | 0 / 19 | 4 / 14 | 295 / 3 |
| en→uk | то | nj | NJ | 0 / 0 | 0 / 0 | 0 / 0 | 0 / 18 | 0 / 9 | 247 / 0 |
| en→uk | ті | ns | NS | 0 / 0 | 0 / 0 | 0 / 0 | 0 / 6 | 0 / 8 | 134 / 0 |
| en→uk | ну | ye | ye, Ye, YE | 0 / 1 | 0 / 0 | 3 / 2 | 0 / 43 | 0 / 49 | 23 / 1 |
| en→ru | ну | ye | ye, Ye, YE | 0 / 1 | 0 / 0 | 3 / 2 | 0 / 45 | 8 / 17 | 33 / 13 |
| en→ru | км | rv | RV | 0 / 0 | 0 / 0 | 0 / 0 | 0 / 0 | 2 / 0 | 107 / 0 |

- **`vs`** stands in clean text only in the middle of a sentence. `wt`, `pf`, `zr`, `kb`, `yb`, `vb` and `db` do not stand in it, ALL CAPS aside;
  `Nb` does once.
- **Blocked in ALL CAPS only** (`yt`, `oj`, `nf`, `bp`, `ns`, `nj`, `dj`, `nt`, `ps`): the lexicon does not stop the pair on their other cases.
- Most documents are one sentence, so the first token weighs more here than in long texts.
- **`де`** (`lt`) is listed from en since ticket 120 (ADR-0063), though `Lt` is a word of the en pack: its keys in lower case are none, and its clean tokens are
  all `Lt.`. The corpora have no shell text; right after a hyphen (`-lt`) no listed word converts.

## What the measurement cannot tell

- **No occurrence is bounded evidence.** Each split has about 250,000 clean words per language (`docs/eval/CORPORA.md`).
  Of the 261 candidates of the calibration split that win something back, 19 stand in the gate split's clean text, among
  them `we` → `цу` (ru 1, uk 1), `і` → `ы` (ru 1), `со` → `cj` (en 1) and `Al` → `фд` (ru 1). 039's gate measures the list on
  the gate split; the rule there must keep each word's false positives within its target, not only the sum.
- **Renderings with punctuation keys** (`;t` for `же`, `,s` for `бы`, `b[` for `их`, `` t` `` for `её`, `]]` for `її`):
  segmentation splits a punctuation key off at the token's edge (ARCHITECTURE §5.4 step 1), so the engine's as-typed core
  is not the rendering (`b[` has the core `b`). Counted here as the whole rendering; how 039 judges them is its decision.
- **Wins back is per direction:** ru→en and uk→en count the same English tokens, so the totals of the two overlap.
- **The 1–2 letter forms are the packs' own:** many are abbreviations or rare forms (`АО`, `Гц`, `ар`); of 664 candidates,
  403 win nothing back and are only in the TSV.

## Report (calibration split)

Each word of 1–2 letters of each pack, typed with its own layout's keys while another installed layout is current (ticket 038).
*Word of*: the installed languages whose lexicon holds the rendering. *Clean text*: the rendering's tokens in each clean corpus, each a false positive of a conversion. *Wins back*: the word's tokens in its own corpus, each typed in the wrong layout in broken mode. A candidate is no word of any installed language and stands in no clean text.

Split: calibration; 42,043 corpus and 2,200 authored documents. Packs: en `9642b3e6b65b1e4122cf8ecbd9ebb7f15dd984ac3e8774087b63bac3a7f2784b`, ru `433bcc5ecff09f131c1b542e9d8a567f203480249b928e1be5f4c2cb603a3d76`, uk `b9844deceb648cab801fd385fc78c47752a7f1103450611c09a9fb621fdbd09d`.

## Summary

| Direction | Words | Words of a language | In clean text | Candidates | Wins back (candidates) |
|---|---|---|---|---|---|
| en→ru | 176 | 61 | 51 | 88 | 10,157 |
| en→uk | 378 | 152 | 120 | 175 | 6,370 |
| ru→en | 350 | 155 | 82 | 184 | 29,452 |
| ru→uk | 55 | 5 | 4 | 49 | 5,252 |
| uk→en | 350 | 174 | 89 | 164 | 24,726 |
| uk→ru | 9 | 5 | 1 | 4 | 1,058 |

## Candidates

By what they win back; 403 more that win nothing back are in `short-words.tsv`.

| Direction | Word | Class | Rendering | Wins back |
|---|---|---|---|---|
| ru→en | to | 25 | ещ | 7,787 |
| uk→en | to | 25 | ещ | 7,787 |
| ru→en | of | 24 | ща | 6,332 |
| uk→en | of | 24 | ща | 6,332 |
| en→uk | на | 25 | yf | 4,117 |
| en→ru | на | 25 | yf | 3,994 |
| ru→uk | і | 25 | ы | 3,429 |
| ru→en | is | 24 | шы | 2,683 |
| ru→en | on | 23 | щт | 2,095 |
| uk→en | on | 23 | щт | 2,095 |
| ru→en | as | 22 | фы | 1,709 |
| en→ru | он | 23 | jy | 1,408 |
| ru→en | be | 23 | иу | 1,256 |
| uk→en | be | 23 | иу | 1,256 |
| en→ru | от | 23 | jn | 987 |
| ru→en | do | 23 | вщ | 951 |
| uk→en | do | 23 | вщ | 951 |
| ru→en | an | 22 | фт | 897 |
| uk→en | an | 22 | фт | 897 |
| en→ru | но | 23 | yj | 885 |
| ru→en | my | 23 | ьн | 831 |
| uk→en | my | 23 | ьн | 831 |
| ru→en | we | 24 | цу | 774 |
| uk→en | we | 24 | цу | 774 |
| ru→en | me | 24 | ьу | 722 |
| uk→en | me | 24 | ьу | 722 |
| ru→en | or | 21 | щк | 676 |
| uk→en | or | 21 | щк | 676 |
| uk→ru | вы | 21 | ві | 587 |
| en→ru | их | 21 | b[ | 517 |
| en→ru | её | 21 | t` | 487 |
| en→ru | же | 22 | ;t | 487 |
| ru→uk | із | 22 | ыз | 480 |
| en→ru | бы | 21 | ,s | 469 |
| uk→ru | бы | 21 | бі | 469 |
| ru→en | so | 23 | ыщ | 462 |
| uk→en | so | 23 | іщ | 462 |
| ru→en | up | 22 | гз | 425 |
| uk→en | up | 22 | гз | 425 |
| ru→en | no | 23 | тщ | 410 |
| uk→en | no | 23 | тщ | 410 |
| en→uk | її | 21 | ]] | 404 |
| ru→uk | її | 21 | ъъ | 404 |
| en→uk | чи | 21 | xb | 369 |
| ru→en | go | 22 | пщ | 328 |
| uk→en | go | 22 | пщ | 328 |
| ru→en | us | 21 | гы | 308 |
| en→ru | со | 21 | cj | 304 |
| en→uk | би | 20 | ,b | 273 |
| en→uk | їх | 21 | ][ | 254 |
| ru→uk | їх | 21 | ъх | 254 |
| ru→en | am | 21 | фь | 229 |
| uk→en | am | 21 | фь | 229 |
| ru→uk | зі | 21 | зы | 228 |
| en→uk | ці | 20 | ws | 182 |
| ru→uk | ці | 20 | цы | 182 |
| en→ru | ей | 19 | tq | 159 |
| en→uk | ця | 19 | wz | 159 |
| en→ru | им | 20 | bv | 147 |
| en→ru | да | 21 | lf | 111 |
| en→uk | ні | 21 | ys | 94 |
| ru→uk | ні | 21 | ны | 94 |
| en→uk | мм | 17 | vv | 85 |
| en→uk | їм | 19 | ]v | 84 |
| ru→uk | їм | 19 | ъм | 84 |
| en→uk | бо | 21 | ,j | 83 |
| ru→en | ii | 14 | шш | 71 |
| uk→en | ii | 14 | шш | 71 |
| en→uk | же | 20 | ;t | 69 |
| ru→en | pm | 14 | зь | 69 |
| uk→en | pm | 14 | зь | 69 |
| en→uk | їй | 18 | ]q | 62 |
| ru→uk | їй | 18 | ъй | 62 |
| ru→en | Mr | 18 | ьк | 58 |
| uk→en | Mr | 18 | ьк | 58 |
| ru→en | DE | 17 | ву | 53 |
| uk→en | DE | 17 | ву | 53 |
| ru→en | Al | 16 | фд | 44 |
| uk→en | Al | 16 | фд | 44 |
| ru→en | OK | 20 | щл | 36 |
| uk→en | OK | 20 | щл | 36 |
| en→uk | аж | 18 | f; | 35 |
| en→ru | ко | 18 | rj | 33 |
| en→ru | др | 17 | lh | 23 |
| ru→en | st | 15 | ые | 23 |
| uk→en | st | 15 | іе | 23 |
| ru→en | BC | 12 | ис | 22 |
| ru→en | la | 17 | дф | 22 |
| uk→en | BC | 12 | ис | 22 |
| uk→en | la | 17 | дф | 22 |
| en→ru | уж | 18 | e; | 21 |
| ru→en | hi | 19 | рш | 20 |
| uk→en | hi | 19 | рш | 20 |
| ru→en | oh | 22 | щр | 18 |
| uk→en | oh | 22 | щр | 18 |
| en→ru | Дж | 14 | l; | 15 |
| en→ru | мм | 17 | vv | 15 |
| en→uk | ДА | 18 | lf | 14 |
| en→uk | от | 20 | jn | 12 |
| en→ru | мл | 15 | vk | 11 |
| en→uk | їв | 14 | ]d | 10 |
| ru→uk | їв | 14 | ъв | 10 |
| ru→en | iv | 13 | шм | 9 |
| uk→en | iv | 13 | шм | 9 |
| en→uk | СТ | 19 | cn | 8 |
| en→uk | он | 18 | jy | 8 |
| ru→en | SS | 13 | ыы | 8 |
| ru→uk | ді | 15 | ды | 8 |
| en→ru | ум | 16 | ev | 7 |
| en→ru | яд | 14 | zl | 7 |
| en→uk | їж | 12 | ]; | 7 |
| ru→uk | їж | 12 | ъж | 7 |
| en→ru | ах | 16 | f[ | 6 |
| en→ru | ой | 17 | jq | 6 |
| en→ru | ст | 17 | cn | 6 |
| en→uk | ян | 15 | zy | 6 |
| ru→en | PS | 11 | зы | 6 |
| ru→en | ca | 12 | сф | 6 |
| ru→en | co | 13 | сщ | 6 |
| ru→en | vi | 12 | мш | 6 |
| uk→en | ca | 12 | сф | 6 |
| uk→en | co | 13 | сщ | 6 |
| uk→en | vi | 12 | мш | 6 |
| en→ru | эй | 15 | 'q | 5 |
| en→ru | яр | 12 | zh | 5 |
| ru→en | DA | 16 | вф | 5 |
| ru→en | WA | 13 | цф | 5 |
| ru→en | ms | 14 | ьы | 5 |
| uk→en | DA | 16 | вф | 5 |
| uk→en | WA | 13 | цф | 5 |
| uk→en | ms | 14 | ьі | 5 |
| en→ru | мг | 14 | vu | 4 |
| en→ru | ох | 16 | j[ | 4 |
| en→ru | рт | 14 | hn | 4 |
| en→ru | юг | 15 | .u | 4 |
| en→uk | ой | 18 | jq | 4 |
| ru→en | AI | 13 | фш | 4 |
| ru→en | NY | 11 | тн | 4 |
| uk→en | AI | 13 | фш | 4 |
| uk→en | NY | 11 | тн | 4 |
| en→ru | Ян | 15 | zy | 3 |
| en→ru | пр | 16 | gh | 3 |
| en→ru | ул | 16 | ek | 3 |
| en→ru | фу | 15 | ae | 3 |
| en→uk | Дж | 14 | l; | 3 |
| en→uk | ЖК | 13 | ;r | 3 |
| ru→en | BS | 11 | иы | 3 |
| ru→en | ET | 14 | уе | 3 |
| ru→en | NZ | 7 | тя | 3 |
| ru→en | Os | 11 | щы | 3 |
| ru→en | Ra | 13 | кф | 3 |
| ru→en | ad | 14 | фв | 3 |
| ru→en | cm | 12 | сь | 3 |
| ru→en | em | 18 | уь | 3 |
| ru→en | es | 13 | уы | 3 |
| ru→en | ma | 18 | ьф | 3 |
| ru→en | mi | 14 | ьш | 3 |
| ru→en | mm | 17 | ьь | 3 |
| ru→en | sf | 8 | ыа | 3 |
| ru→uk | Лі | 15 | лы | 3 |
| ru→uk | пі | 14 | пы | 3 |
| uk→en | BS | 11 | иі | 3 |
| uk→en | ET | 14 | уе | 3 |
| uk→en | NZ | 7 | тя | 3 |
| uk→en | Ra | 13 | кф | 3 |
| uk→en | ad | 14 | фв | 3 |
| uk→en | cm | 12 | сь | 3 |
| uk→en | em | 18 | уь | 3 |
| uk→en | es | 13 | уі | 3 |
| uk→en | ma | 18 | ьф | 3 |
| uk→en | mi | 14 | ьш | 3 |
| uk→en | mm | 17 | ьь | 3 |
| en→ru | ЦК | 16 | wr | 2 |
| en→ru | аж | 14 | f; | 2 |
| en→ru | эх | 14 | '[ | 2 |
| en→uk | РН | 14 | hy | 2 |
| en→uk | ЦК | 15 | wr | 2 |
| en→uk | аг | 12 | fu | 2 |
| en→uk | га | 17 | uf | 2 |
| en→uk | но | 18 | yj | 2 |
| en→uk | хв | 16 | [d | 2 |
| en→uk | єн | 9 | 'y | 2 |
| ru→en | AA | 12 | фф | 2 |
| ru→en | IL | 13 | шд | 2 |
| ru→en | SJ | 8 | ыо | 2 |
| ru→en | Tu | 13 | ег | 2 |
| ru→en | gm | 11 | пь | 2 |
| ru→en | lo | 14 | дщ | 2 |
| ru→en | ls | 15 | ды | 2 |
| ru→en | yo | 17 | нщ | 2 |
| ru→uk | єн | 9 | эн | 2 |
| uk→en | AA | 12 | фф | 2 |
| uk→en | IL | 13 | шд | 2 |
| uk→en | Tu | 13 | ег | 2 |
| uk→en | gm | 11 | пь | 2 |
| uk→en | lo | 14 | дщ | 2 |
| uk→en | yo | 17 | нщ | 2 |
| uk→ru | эх | 14 | єх | 2 |
| en→ru | ВЧ | 11 | dx | 1 |
| en→ru | НЧ | 9 | yx | 1 |
| en→ru | га | 16 | uf | 1 |
| en→ru | го | 18 | uj | 1 |
| en→ru | ля | 14 | kz | 1 |
| en→ru | ха | 16 | [f | 1 |
| en→ru | юл | 11 | .k | 1 |
| en→ru | юн | 14 | .y | 1 |
| en→uk | АБ | 12 | f, | 1 |
| en→uk | Лу | 13 | ke | 1 |
| en→uk | ПД | 12 | gl | 1 |
| en→uk | ЦР | 9 | wh | 1 |
| en→uk | ба | 14 | ,f | 1 |
| en→uk | ля | 14 | kz | 1 |
| en→uk | мг | 14 | vu | 1 |
| en→uk | нм | 14 | yv | 1 |
| en→uk | пм | 11 | gv | 1 |
| en→uk | ух | 13 | e[ | 1 |
| en→uk | хо | 14 | [j | 1 |
| ru→en | Du | 13 | вг | 1 |
| ru→en | MC | 12 | ьс | 1 |
| ru→en | Mb | 8 | ьи | 1 |
| ru→en | Md | 11 | ьв | 1 |
| ru→en | PX | 8 | зч | 1 |
| ru→en | Po | 13 | зщ | 1 |
| ru→en | RI | 12 | кш | 1 |
| ru→en | SW | 8 | ыц | 1 |
| ru→en | Sc | 9 | ыс | 1 |
| ru→en | Si | 14 | ыш | 1 |
| ru→en | Sm | 11 | ыь | 1 |
| ru→en | ac | 12 | фс | 1 |
| ru→en | bf | 9 | иа | 1 |
| ru→en | ft | 10 | ае | 1 |
| ru→en | kc | 10 | лс | 1 |
| ru→en | kg | 12 | лп | 1 |
| ru→en | mp | 12 | ьз | 1 |
| ru→en | mt | 12 | ье | 1 |
| ru→en | pa | 15 | зф | 1 |
| ru→en | pp | 10 | зз | 1 |
| ru→en | qt | 9 | йе | 1 |
| ru→en | rs | 13 | кы | 1 |
| ru→uk | Ів | 14 | ыв | 1 |
| ru→uk | Іо | 12 | ыо | 1 |
| uk→en | Du | 13 | вг | 1 |
| uk→en | MC | 12 | ьс | 1 |
| uk→en | Mb | 8 | ьи | 1 |
| uk→en | Md | 11 | ьв | 1 |
| uk→en | PX | 8 | зч | 1 |
| uk→en | Po | 13 | зщ | 1 |
| uk→en | RI | 12 | кш | 1 |
| uk→en | SW | 8 | іц | 1 |
| uk→en | Si | 14 | іш | 1 |
| uk→en | Sm | 11 | іь | 1 |
| uk→en | ac | 12 | фс | 1 |
| uk→en | bf | 9 | иа | 1 |
| uk→en | ft | 10 | ае | 1 |
| uk→en | kc | 10 | лс | 1 |
| uk→en | kg | 12 | лп | 1 |
| uk→en | mp | 12 | ьз | 1 |
| uk→en | mt | 12 | ье | 1 |
| uk→en | pa | 15 | зф | 1 |
| uk→en | pp | 10 | зз | 1 |
| uk→en | qt | 9 | йе | 1 |

## Not candidates

By what they would win back; 394 more that win nothing back are in `short-words.tsv`.

| Direction | Word | Class | Rendering | Word of | Clean text | Wins back |
|---|---|---|---|---|---|---|
| en→ru | в | 26 | d |  | en 18, uk 2 | 11,554 |
| en→ru | и | 25 | b |  | en 23, ru 2, uk 2 | 8,585 |
| ru→en | a | 25 | ф |  | ru 50, uk 5 | 5,795 |
| uk→en | a | 25 | ф |  | ru 50, uk 5 | 5,795 |
| ru→en | in | 24 | шт | ru | ru 1 | 5,520 |
| uk→en | in | 24 | шт | ru | ru 1 | 5,520 |
| en→uk | я | 24 | z |  | en 3 | 4,229 |
| en→uk | не | 25 | yt | en |  | 4,116 |
| en→ru | не | 25 | yt | en |  | 4,077 |
| en→uk | у | 25 | e |  | en 15, ru 9, uk 3 | 3,824 |
| en→uk | в | 25 | d |  | en 18, uk 2 | 3,626 |
| en→uk | і | 25 | s |  | en 26, ru 4, uk 1 | 3,429 |
| en→uk | що | 24 | oj | en |  | 3,316 |
| ru→en | i | 26 | ш |  | ru 5 | 3,254 |
| uk→en | i | 26 | ш |  | ru 5 | 3,254 |
| en→ru | с | 24 | c |  | en 8, ru 18, uk 20 | 3,173 |
| en→uk | з | 25 | p |  | authored en 1, en 23, ru 3, uk 29 | 3,047 |
| uk→en | is | 24 | ші | uk |  | 2,683 |
| en→ru | я | 24 | z |  | en 3 | 2,376 |
| en→uk | до | 24 | lj |  | en 1 | 2,320 |
| en→uk | та | 24 | nf | en |  | 2,186 |
| en→uk | це | 24 | wt | en | en 1 | 2,042 |
| ru→en | it | 25 | ше |  | uk 1 | 1,868 |
| uk→en | it | 25 | ше |  | uk 1 | 1,868 |
| uk→en | as | 22 | фі | uk |  | 1,709 |
| ru→en | he | 23 | ру | uk | ru 2 | 1,629 |
| uk→en | he | 23 | ру | uk | ru 2 | 1,629 |
| en→ru | по | 23 | gj |  | ru 2 | 1,535 |
| en→ru | к | 23 | r |  | en 13, ru 3, uk 4 | 1,469 |
| en→uk | ти | 21 | nb | en |  | 1,451 |
| en→ru | а | 23 | f |  | en 5, ru 5, uk 5 | 1,446 |
| ru→en | at | 22 | фе | ru, uk |  | 1,359 |
| uk→en | at | 22 | фе | ru, uk |  | 1,359 |
| en→ru | из | 23 | bp | en | en 2 | 1,349 |
| ru→en | by | 21 | ин | uk |  | 1,341 |
| uk→en | by | 21 | ин | uk |  | 1,341 |
| en→uk | за | 24 | pf | en |  | 1,330 |
| en→uk | ми | 22 | vb | en |  | 1,101 |
| en→uk | як | 23 | zr | en |  | 1,062 |
| en→ru | у | 23 | e |  | en 15, ru 9, uk 3 | 1,018 |
| en→uk | ви | 22 | db | en |  | 935 |
| en→ru | о | 23 | j |  | en 13, ru 4, uk 1 | 884 |
| en→uk | а | 24 | f |  | en 5, ru 5, uk 5 | 867 |
| en→ru | за | 23 | pf | en |  | 854 |
| en→uk | є | 22 | ' |  | en 5, ru 1 | 758 |
| ru→uk | є | 22 | э |  | ru 111 | 758 |
| en→ru | ты | 22 | ns | en |  | 744 |
| uk→ru | ты | 22 | ті | uk | uk 79 | 744 |
| en→ru | до | 22 | lj |  | en 1 | 688 |
| ru→en | if | 22 | ша | ru, uk |  | 594 |
| uk→en | if | 22 | ша | ru, uk |  | 594 |
| en→ru | вы | 21 | ds |  | en 4, ru 13 | 587 |
| en→uk | ще | 22 | ot | en | en 1 | 518 |
| en→ru | то | 23 | nj | en | en 4 | 492 |
| en→uk | із | 22 | sp | en | ru 2 | 480 |
| en→uk | й | 22 | q |  | en 2, ru 1, uk 7 | 465 |
| en→ru | во | 21 | dj | en | en 1, ru 1 | 419 |
| en→ru | мы | 22 | vs | en | en 4 | 412 |
| uk→ru | мы | 22 | мі | uk |  | 412 |
| en→uk | по | 22 | gj |  | ru 2 | 357 |
| en→uk | де | 21 | lt | en | en 1 | 349 |
| uk→en | us | 21 | гі | uk |  | 308 |
| en→uk | ж | 21 | ; |  | authored en 14, en 8, ru 22, uk 1 | 266 |
| en→uk | те | 21 | nt | en |  | 262 |
| en→uk | зі | 21 | ps | en | en 6, ru 1 | 228 |
| en→uk | б | 21 | , |  | en 38, ru 90, uk 32 | 215 |
| en→ru | об | 20 | j, |  | ru 2 | 192 |
| en→ru | ли | 20 | kb | en |  | 174 |
| en→ru | ни | 20 | yb | en |  | 174 |
| en→uk | цю | 19 | w. |  | en 13 | 161 |
| en→uk | то | 22 | nj | en | en 4 | 134 |
| en→uk | о | 20 | j |  | en 13, ru 4, uk 1 | 99 |
| en→ru | ее | 21 | tt |  | en 3 | 88 |
| en→uk | ті | 19 | ns | en |  | 79 |
| ru→uk | ті | 19 | ты | ru | authored ru 21, ru 744 | 79 |
| en→ru | ну | 20 | ye | en | en 2 | 62 |
| en→uk | км | 18 | rv | en |  | 61 |
| en→ru | см | 19 | cv | en | en 2 | 57 |
| en→uk | ну | 21 | ye | en | en 2 | 56 |
| en→ru | км | 17 | rv | en |  | 55 |
| en→ru | те | 19 | nt | en |  | 53 |
| ru→en | Dr | 16 | вк | uk | ru 1 | 43 |
| uk→en | Dr | 16 | вк | uk | ru 1 | 43 |
| en→uk | ту | 18 | ne | en |  | 26 |
| en→ru | де | 17 | lt | en | en 1 | 24 |
| ru→en | UK | 13 | гл | ru |  | 24 |
| uk→en | UK | 13 | гл | ru |  | 24 |
| ru→en | TV | 17 | ем | ru, uk | ru 6, uk 1 | 23 |
| uk→en | TV | 17 | ем | ru, uk | ru 6, uk 1 | 23 |
| en→ru | та | 18 | nf | en |  | 19 |
| en→ru | ту | 17 | ne | en |  | 17 |
| ru→en | Le | 15 | ду | uk |  | 17 |
| uk→en | Le | 15 | ду | uk |  | 17 |
| en→ru | РФ | 19 | ha | en | en 1 | 13 |
| en→uk | см | 17 | cv | en | en 2 | 13 |
| ru→en | Cd | 13 | св | ru, uk | ru 9, uk 6 | 11 |
| uk→en | Cd | 13 | св | ru, uk | ru 9, uk 6 | 11 |
| en→uk | ВВ | 14 | dd | en | en 1 | 10 |
| en→ru | ел | 14 | tk |  | en 1 | 9 |
| en→ru | ею | 15 | t. |  | en 4, uk 1 | 9 |
| en→ru | ка | 16 | rf | en |  | 9 |
| en→ru | св | 16 | cd | en | en 11, ru 3 | 9 |
| ru→en | UN | 14 | гт | uk |  | 9 |
| uk→en | UN | 14 | гт | uk |  | 9 |
| en→uk | ді | 15 | ls | en | en 2 | 8 |
| ru→en | ed | 16 | ув | uk | uk 1 | 8 |
| ru→en | re | 16 | ку | ru, uk |  | 8 |
| uk→en | SS | 13 | іі |  | uk 1 | 8 |
| uk→en | ed | 16 | ув | uk | uk 1 | 8 |
| uk→en | re | 16 | ку | ru, uk |  | 8 |
| en→ru | кг | 17 | ru | en |  | 7 |
| en→uk | КЗ | 10 | rp | en | en 1 | 7 |
| en→ru | ем | 14 | tv | en | en 23, uk 2 | 6 |
| en→ru | ер | 13 | th | en | en 1, uk 1 | 6 |
| en→ru | кв | 16 | rd | en |  | 6 |
| en→uk | СВ | 16 | cd | en | en 11, ru 3 | 6 |
| en→uk | об | 17 | j, |  | ru 2 | 6 |
| ru→en | dc | 13 | вс | uk | ru 6 | 6 |
| ru→en | fa | 13 | аф | uk |  | 6 |
| ru→en | jr | 13 | ок | uk | authored en 13, authored ru 9, authored uk 8, ru 14, uk 1 | 6 |
| uk→en | PS | 11 | зі | uk | uk 228 | 6 |
| uk→en | dc | 13 | вс | uk | ru 6 | 6 |
| uk→en | fa | 13 | аф | uk |  | 6 |
| uk→en | jr | 13 | ок | uk | authored en 13, authored ru 9, authored uk 8, ru 14, uk 1 | 6 |
| en→ru | ад | 16 | fl | en |  | 5 |
| en→ru | гр | 14 | uh | en |  | 5 |
| en→uk | кг | 17 | ru | en |  | 5 |
| ru→en | hr | 11 | рк | uk |  | 5 |
| ru→en | id | 15 | шв |  | ru 1 | 5 |
| uk→en | hr | 11 | рк | uk |  | 5 |
| uk→en | id | 15 | шв |  | ru 1 | 5 |
| uk→ru | эй | 15 | єй | uk |  | 5 |
| ru→en | NJ | 8 | то | ru, uk | ru 492, uk 134 | 4 |
| ru→en | NW | 8 | тц | uk | ru 5 | 4 |
| ru→en | TX | 6 | еч | uk |  | 4 |
| ru→en | cc | 12 | сс | uk | ru 3, uk 1 | 4 |
| ru→en | vs | 11 | мы | ru | ru 412 | 4 |
| uk→en | NJ | 8 | то | ru, uk | ru 492, uk 134 | 4 |
| uk→en | NW | 8 | тц | uk | ru 5 | 4 |
| uk→en | TX | 6 | еч | uk |  | 4 |
| uk→en | cc | 12 | сс | uk | ru 3, uk 1 | 4 |
| uk→en | vs | 11 | мі | uk |  | 4 |
| en→ru | ан | 17 | fy | en |  | 3 |
| en→ru | пи | 14 | gb | en |  | 3 |
| en→ru | фр | 14 | ah | en | en 2 | 3 |
| en→uk | ГК | 12 | ur | en | en 3 | 3 |
| en→uk | Лі | 15 | ks | en |  | 3 |
| en→uk | во | 17 | dj | en | en 1, ru 1 | 3 |
| en→uk | кт | 12 | rn | en |  | 3 |
| en→uk | пі | 14 | gs | en |  | 3 |
| ru→en | AP | 11 | фз | uk |  | 3 |
| ru→en | UV | 10 | гм | ru, uk |  | 3 |
| ru→en | Ur | 10 | гк | uk | uk 3 | 3 |
| ru→en | pr | 13 | зк | uk |  | 3 |
| uk→en | AP | 11 | фз | uk |  | 3 |
| uk→en | Os | 11 | щі | uk |  | 3 |
| uk→en | UV | 10 | гм | ru, uk |  | 3 |
| uk→en | Ur | 10 | гк | uk | uk 3 | 3 |
| uk→en | pr | 13 | зк | uk |  | 3 |
| uk→en | sf | 8 | іа | uk |  | 3 |
| en→ru | КБ | 13 | r, |  | ru 2 | 2 |
| en→ru | ив | 14 | bd |  | uk 2 | 2 |
| en→ru | па | 14 | gf |  | ru 1 | 2 |
| en→uk | РФ | 19 | ha | en | en 1 | 2 |
| en→uk | СП | 14 | cg | en |  | 2 |
| en→uk | ле | 15 | kt | en |  | 2 |
| ru→en | BP | 13 | из | ru | authored ru 16, ru 1351 | 2 |
| ru→en | CV | 11 | см | ru, uk | ru 57, uk 13 | 2 |
| ru→en | DP | 9 | вз | uk |  | 2 |
| ru→en | Di | 14 | вш | uk |  | 2 |
| ru→en | Eu | 12 | уг | uk |  | 2 |
| ru→en | PC | 12 | зс | uk |  | 2 |
| ru→en | ah | 19 | фр | ru | ru 3 | 2 |
| ru→en | en | 14 | ут | uk |  | 2 |
| ru→en | er | 17 | ук |  | ru 5 | 2 |
| ru→en | fr | 11 | ак | uk | uk 1 | 2 |
| ru→en | ya | 17 | нф | uk |  | 2 |
| ru→en | ye | 14 | ну | ru, uk | authored ru 8, authored uk 9, ru 62, uk 56 | 2 |
| uk→en | BP | 13 | из | ru | authored ru 16, ru 1351 | 2 |
| uk→en | CV | 11 | см | ru, uk | ru 57, uk 13 | 2 |
| uk→en | DP | 9 | вз | uk |  | 2 |
| uk→en | Di | 14 | вш | uk |  | 2 |
| uk→en | Eu | 12 | уг | uk |  | 2 |
| uk→en | PC | 12 | зс | uk |  | 2 |
| uk→en | SJ | 8 | іо | uk | uk 1 | 2 |
| uk→en | ah | 19 | фр | ru | ru 3 | 2 |
| uk→en | en | 14 | ут | uk |  | 2 |
| uk→en | er | 17 | ук |  | ru 5 | 2 |
| uk→en | fr | 11 | ак | uk | uk 1 | 2 |
| uk→en | ls | 15 | ді | uk | uk 8 | 2 |
| uk→en | ya | 17 | нф | uk |  | 2 |
| uk→en | ye | 14 | ну | ru, uk | authored ru 8, authored uk 9, ru 62, uk 56 | 2 |
| en→ru | дм | 12 | lv |  | en 1 | 1 |
| en→ru | ед | 13 | tl | en |  | 1 |
| en→ru | ил | 16 | bk | en |  | 1 |
| en→ru | ль | 13 | km | en |  | 1 |
| en→ru | мс | 13 | vc |  | en 3 | 1 |
| en→ru | ом | 14 | jv | en |  | 1 |
| en→ru | оп | 15 | jg | en |  | 1 |
| en→ru | ос | 14 | jc |  | en 1 | 1 |
| en→ru | си | 15 | cb | en |  | 1 |
| en→ru | уф | 13 | ea | en | en 1, ru 1 | 1 |
| en→ru | шт | 14 | in | en | authored en 58, en 5520, ru 10, uk 4 | 1 |
| en→uk | Ів | 14 | sd | en |  | 1 |
| en→uk | Іо | 12 | sj | en | en 2 | 1 |
| en→uk | АК | 14 | fr | en | en 2 | 1 |
| en→uk | АН | 16 | fy | en |  | 1 |
| en→uk | Гр | 14 | uh | en |  | 1 |
| en→uk | Лю | 13 | k. |  | en 5 | 1 |
| en→uk | СС | 14 | cc | en | en 4 | 1 |
| en→uk | ТЗ | 12 | np | en | authored en 8 | 1 |
| en→uk | ем | 13 | tv | en | en 23, uk 2 | 1 |
| en→uk | ер | 12 | th | en | en 1, uk 1 | 1 |
| en→uk | ок | 17 | jr | en | en 6, uk 1 | 1 |
| en→uk | ув | 11 | ed | en | en 8 | 1 |
| en→uk | фа | 12 | af | en |  | 1 |
| ru→en | Ag | 11 | фп | uk |  | 1 |
| ru→en | Br | 12 | ик | ru |  | 1 |
| ru→en | DJ | 13 | во | ru, uk | ru 420, uk 3 | 1 |
| ru→en | Fe | 12 | ау | ru, uk |  | 1 |
| ru→en | Ge | 11 | пу | uk | ru 1 | 1 |
| ru→en | Lt | 17 | де | ru, uk | ru 24, uk 349 | 1 |
| ru→en | NR | 10 | тк | uk | ru 3 | 1 |
| ru→en | OT | 11 | ще | uk | uk 518 | 1 |
| ru→en | RP | 8 | кз | uk | uk 7 | 1 |
| ru→en | Th | 14 | ер | ru, uk | ru 6, uk 1 | 1 |
| ru→en | Ut | 10 | ге | uk | ru 7 | 1 |
| ru→en | VP | 11 | мз |  | uk 1 | 1 |
| ru→en | Va | 12 | мф | uk |  | 1 |
| ru→en | dd | 13 | вв | uk | ru 26, uk 10 | 1 |
| ru→en | ea | 10 | уф | ru, uk | ru 1 | 1 |
| ru→en | gt | 12 | пе | ru, uk |  | 1 |
| ru→en | ha | 18 | рф | ru, uk | authored ru 9, ru 13, uk 2 | 1 |
| ru→en | lb | 9 | ди |  | ru 18 | 1 |
| ru→en | pd | 12 | зв |  | uk 2 | 1 |
| ru→en | ti | 12 | еш | uk |  | 1 |
| ru→en | wt | 8 | це | uk | uk 2042 | 1 |
| uk→en | Ag | 11 | фп | uk |  | 1 |
| uk→en | Br | 12 | ик | ru |  | 1 |
| uk→en | DJ | 13 | во | ru, uk | ru 420, uk 3 | 1 |
| uk→en | Fe | 12 | ау | ru, uk |  | 1 |
| uk→en | Ge | 11 | пу | uk | ru 1 | 1 |
| uk→en | Lt | 17 | де | ru, uk | ru 24, uk 349 | 1 |
| uk→en | NR | 10 | тк | uk | ru 3 | 1 |
| uk→en | OT | 11 | ще | uk | uk 518 | 1 |
| uk→en | RP | 8 | кз | uk | uk 7 | 1 |
| uk→en | Sc | 9 | іс | uk |  | 1 |
| uk→en | Th | 14 | ер | ru, uk | ru 6, uk 1 | 1 |
| uk→en | Ut | 10 | ге | uk | ru 7 | 1 |
| uk→en | VP | 11 | мз |  | uk 1 | 1 |
| uk→en | Va | 12 | мф | uk |  | 1 |
| uk→en | dd | 13 | вв | uk | ru 26, uk 10 | 1 |
| uk→en | ea | 10 | уф | ru, uk | ru 1 | 1 |
| uk→en | gt | 12 | пе | ru, uk |  | 1 |
| uk→en | ha | 18 | рф | ru, uk | authored ru 9, ru 13, uk 2 | 1 |
| uk→en | lb | 9 | ди |  | ru 18 | 1 |
| uk→en | pd | 12 | зв |  | uk 2 | 1 |
| uk→en | rs | 13 | кі | uk |  | 1 |
| uk→en | ti | 12 | еш | uk |  | 1 |
| uk→en | wt | 8 | це | uk | uk 2042 | 1 |
