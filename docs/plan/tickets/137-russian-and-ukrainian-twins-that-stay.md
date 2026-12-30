# 137 — Common Russian and Ukrainian words that stay as their rare twins [cloud]

| Field | Value |
|---|---|
| Milestone | M7 — App, UI, onboarding |
| Environment | `cloud` |
| Size | M |
| Status | In progress: ADR-0078 waits for the user's decision |
| Blocked by | – |
| Blocks | 104 |

## Goal
A common word of one Cyrillic language typed on the other's layout converts where its twin there is rare: `мі␣` → `мы␣` (wish of the user, 2026-12-30, found in the manual round of 096: "really bad").

## Found (2026-12-30)
`мі` is a word of the uk pack (class 14), so the veto keeps it; `мы` is listed for US only (`sentenceStartWords`, ADR-0056), and a word of two letters gives way to no twin even in a Russian message (ADR-0070 takes longer words only).

**How many there are.** A throwaway run (not committed): the 5,000 most frequent words of each language (wordfreq, ADR-0037) whose keys type something else on the other's layout, each typed once on the real packs and thresholds, first in a
field and after five or six words of its own language and the user's switch. Fake platform, layouts 00000409, 00000419, 00020422, typo mode `hint`.

| | ru typed on uk | uk typed on ru |
|---|---|---|
| Words that differ | 648 | 1,979 |
| Stay, the text typed being a real word: first in a field | 146 | 106 |
| … also in a message of their language | 83 | 58 |
| Their share of all uses of the words that differ, first in a field / in a message | 26.8 % / 14.7 % | 4.7 % / 1.6 % |
| Of the 146 and 106: the word meant is at least 10 times as frequent as the one typed | 41 | 30 |
| … also in a message | 11 | 2 |

- **At least 10 times, ru on uk,** * stays in a message too: `мі`→`мы`* (186 times), `біло`→`было`, `біли`→`были`, `біла`→`была`, `проблемі`→`проблемы`, `бістро`→`быстро`, `сін`→`сын`, `самім`→`самым`, `мужчині`→`мужчины`, `сіна`→`сына`, `війти`→`выйти`,
  `границі`→`границы`, `новім`→`новым`, `члені`→`члены`, `причині`→`причины`, `депутаті`→`депутаты`, `силі`→`силы`, `главі`→`главы`, `волосі`→`волосы`, `факті`→`факты`, `свободі`→`свободы`*, `думі`→`думы`, `красній`→`красный`, `культурі`→`культуры`*, `методі`→`методы`,
  `авторі`→`авторы`, `органі`→`органы`*, `продукті`→`продукты`, `годі`→`годы`, `старій`→`старый`*, `основнім`→`основным`, `забіл`→`забыл`, `обороні`→`обороны`*, `новій`→`новый`*, `милій`→`милый`, `сильній`→`сильный`, `виді`→`виды`*, `стороні`→`стороны`*, `картині`→`картины`*,
  `реформі`→`реформы`*, `моменті`→`моменты`.
- **uk on ru:** `мены`→`мені`, `рык`→`рік`, `повинны`→`повинні`, `новы`→`нові`, `хлопцы`→`хлопці`, `разы`→`разі`, `сходы`→`сході`, `усы`→`усі`, `друзы`→`друзі`, `даны`→`дані`, `молоды`→`молоді`, `станы`→`стані`, `волы`→`волі`, `провыв`→`провів`, `паны`→`пані`, `ходы`→`ході`,
  `бык`→`бік`*, `роботы`→`роботі`, `склады`→`складі`, `тыла`→`тіла`, `сайты`→`сайті`, `заходы`→`заході`, `майданы`→`майдані`, `посады`→`посаді`, `стары`→`старі`, `быль`→`біль`, `народны`→`народні`, `гривны`→`гривні`*, `кожный`→`кожній`, `фронты`→`фронті`.
- **Short words that stay:** `мі`→`мы`, `ті`→`ты` (6 times only: `ті` is a common Ukrainian word), `єй`→`эй`, `е'`→`её`, `є`→`э`; `ты`→`ті`.
- **Words the pack has only with a capital** (names: `украіні`, `москві`, `украъни`, `росыъ`, 9 and 104 of the lists) stay when typed small. Another matter: they are no words of the pack in that form.

**The number is an upper bound of what may convert.** `біла`, `годі`, `силі`, `даны`, `новы` are real words, often a case of the same noun; first in a field nothing tells them apart but frequency, and ticket 120 found no threshold that does (ADR-0063: `Милій мамі`, `біло`).

- **Measured (2026-12-30, prototypes on both splits):** ADR-0078, proposed. The rerun of the table above has the same 146 and 83 words ru on uk, 104 and 56 uk on ru (621 and 1,903 words that differ; the filter of the throwaway run is
  not known). Most of `біло` stands after words of both languages, not first, so a preferred twin at a sentence start reaches few.

## Scope
**In:** measure, on the calibration split and with the quotations and slips of ADR-0070, then an ADR accepted by the user before the code:
1. `мы` from the Ukrainian layout: a sentence-start word as from US, or a listed short word; `ты` only by the message's language.
2. Words of two letters give way to their twin in a message of the other language, as longer ones do (ADR-0070).
3. A reviewed list of preferred twins (ADR-0063) of the pairs above whose typed form a reviewer finds rare in use (`біло`, `біли`, `бістро`, `сін`, `рык`, `повинны` …): each measured in clean text; no rule from frequency alone.

**Out:** pairs of two common words; names typed small.

## References
ADR-0005, 0026, 0038, 0049, 0056, 0063, 0070; `docs/eval/SHORT-WORDS.md`; tickets 039, 056, 112, 120, 127.

## Projects and interfaces
`data/sources/{ru,uk}.json` (the packs change), `Core` (`DecisionPolicy`) for 2, `EvalHarness`, `data/eval/regression/`.

## Acceptance criteria
- [ ] `мі␣` → `мы␣` as the ADR has it; Ukrainian text with `мі`, `ті`, `біла`, `годі` stays.
- [ ] The table above again after the change, recorded here; FP gates hold.

## Test plan
Core tests, regression cases, both splits of EvalHarness.

## Definition of Done (CLAUDE.md)
- [ ] Acceptance criteria restated, tests listed, task list created
- [ ] Tests written first and observed failing for the right reason
- [ ] Smallest change that makes them pass
- [ ] `dotnet build -warnaserror` and `dotnet test` fully green
- [ ] EvalHarness gates
- [ ] Self-review against this ticket, ARCHITECTURE and CLAUDE.md; no dead code or untracked TODOs
- [ ] Docs updated; commit message references `#137`
- [ ] Report: what was done, test counts, deferred items, open questions
