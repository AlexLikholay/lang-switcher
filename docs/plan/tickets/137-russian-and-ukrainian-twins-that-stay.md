# 137 — Common Russian and Ukrainian words that stay as their rare twins [cloud]

| Field | Value |
|---|---|
| Milestone | M7 — App, UI, onboarding |
| Environment | `cloud` |
| Size | M |
| Status | Done |
| Blocked by | – |
| Blocks | 104, 138, 140 |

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
- [x] `мі␣` → `мы␣` as the ADR has it; Ukrainian text with `мі`, `ті`, `біла`, `годі` stays.
- [x] The table above again after the change, recorded here; FP gates hold.

## Test plan
Core tests, regression cases, both splits of EvalHarness.

## Definition of Done (CLAUDE.md)
- [x] Acceptance criteria restated, tests listed, task list created
- [x] Tests written first and observed failing for the right reason
- [x] Smallest change that makes them pass
- [x] `dotnet build -warnaserror` and `dotnet test` fully green
- [x] EvalHarness gates
- [x] Self-review against this ticket, ARCHITECTURE and CLAUDE.md; no dead code or untracked TODOs
- [x] Docs updated; commit message references `#137`
- [x] Report: what was done, test counts, deferred items, open questions

## Implementation notes (2026-12-30)
- **ADR-0078, variant A, accepted by the user before the code.** The first two points of the scope and the list are in it; a sentence start alone (B) reaches half as much, `мы` anywhere (C) breaks `нота мі`.
- **What changed:** a new list of the packs, `dominantTwins`, read by `DecisionPolicy.DecideVetoed`; `ScoredToken.Analyse` keeps a preferred or dominant twin out where the history has a label of the current language; `DecideShortWord` lets two letters
  take `DecideTwin`; `ScoredPair.IsTwin` lets them join the word after them by `Thresholds.TwinPairOf`. All of it decides inside the scored types, so the replay decides as the engine. No threshold or weight.
- **Found by a regression case:** right after the user's switch `мі` may be a sentence start, and where the text showed none it stayed, whatever the message said. It takes the twin's rule then.
- **Changed expectations (ADR-0078):** `TwinWordTests`: a word of two letters that a list lets the rules judge gives way in a Russian message (decision 4). `ListedShortWordMetricsTests`: `добрій` after one Ukrainian label stays at any lead (decision 2).
- **Stays by design:** `біла`, `годі`, `ті` with no converted word after it; the known cost is in the ADR (`біло на дворі`, `рык льва`).

### The table again, on the real packs
Words of the 5,000 most frequent that stay, the text typed being a real word, and their share of all uses of the words that differ; before → after, by one tool (621 and 1,903 words that differ).

| | ru typed on uk | uk typed on ru |
|---|---|---|
| First in a field | 146 → 137; 27.8 → 17.5 % | 104 → 97; 4.7 → 3.2 % |
| After one shared word | 147 → 140; 27.9 → 21.8 % | 104 → 97; 4.7 → 3.2 % |
| In a message of their language | 83 → 81; 15.2 → 11.3 % | 56 → 56; 1.6 % |
| Left on screen, both splits, switches honoured | 7,017 → 5,664 words | 5,475 → 4,042 words |

### Measured on the gate split, before → after
- **`pair`:** uk→ru 24,850 → 25,776 words right (raw recall 74.04 → 76.79 %), ru→uk 67,391 → 68,230 (87.24 → 88.33 %); the other directions unchanged. False positives en 12, ru 9, uk 13 and wrong conversions (3, 0, 16, 0, 17, 2) unchanged.
  **`normal.verified`:** 24,849 → 25,689 and 66,139 → 66,970; false positives and wrong conversions unchanged. Calibration split: one more changed word, `Договором мены` → `мені`.
- `eval gate` passed with both sets; the authored sets have no false positive. **Regression set** 426 → 451 cases (`dominant-twin.tsv`, 25 new), 0 failures. **Golden suite on the real packs:** 20 differences of 285, as before.
- `eval calibrate-short`: the replay decides every token as the engine; the act it finds is 19.5 instead of 17.5, a tie (ADR-0078). The committed value stays.
- **Tests:** 4879 on Linux in 8 projects (4803 before), none skipped. 24 cases of the behaviour failed before the engine changed.
- **Checked by mutation:** 21 places. Seven survived at first: one condition changed nothing and is gone, six got tests; one more survived the second round and got its test.
- **Stability self-check** (`docs/TEST-STABILITY.md` §1): keystrokes on fake time, memory and files; no thread, timer or wall clock of their own: no check applies. **Repeated runs** (§2), the four projects beside each other: Core.Tests `DominantTwinTests`,
  `TwinWordTests`, `PreferredTwinTests`; EvalHarness.Tests `CalibrationTests`, `ListedShortWordMetricsTests`; LangPackBuilder.Tests `SourceManifestTests`, `PackPipelineTests`, `RepositorySourcesTests`; LanguagePacks.Tests `PackRejectionTests`,
  `PackRoundTripTests`, `PackLexiconProviderTests`: 10 of 10 each.
- **Not checked:** no manual round in a real application on Windows.
- **CI:** [run 52821940281](https://github.com/AlexLikholay/lang-switcher/actions/runs/52821940281) (push) on `1057691`: all 9 jobs green (both test jobs, packs, the five quality gates, perf gate); 6169 tests in 11
  projects on `windows-latest`, 4879 in 8 on `ubuntu-latest`, none failed or skipped.
- **Left over, wishes of the user (2026-12-30):** 138 (words both layouts type alike tell the language), 139 (an earlier word corrected by the next one), 140 (one letter: `ы` → `і`, `э` → `є`).
