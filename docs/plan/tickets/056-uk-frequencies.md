# 056 — Ukrainian frequency data [cloud]

| Field | Value |
|---|---|
| Milestone | M4 — EvalHarness, calibration, CI gates |
| Environment | `cloud` |
| Size | M |
| Status | Done — targets open (below) |
| Blocked by | 052 |
| Blocks | 054 |

## Goal
Give Ukrainian word forms frequency classes that weigh them fairly against their Russian twins, so that a Ukrainian word typed in the wrong layout is not converted to the Russian word of the same keys (`гонці` → `гонцы`, `новій` → `новый`, `сестрі` → `сестры`).

## Scope
**In**
- A frequency source for uk without NC/ND terms (licence policy of ticket 043), pinned like the others; the evaluation corpora are not one (ADR-0023: no evaluation corpus as a frequency source, and the frequency source never as an evaluation corpus).
- Or a change of the join (`RelativeFrequencyJoin`, ticket 045) if the data cannot be had: measured, never by guess.
- Rebuild the packs (CI's `language-packs`, `docs/packs/README.md`), re-run `eval calibrate` and the gate split for every set; commit the new thresholds.
- **From 052:** the uk pack has a count for about 4 % of its forms (uk OpenSubtitles list: 5.2M tokens, much of it Russian); ru frequent forms are in classes 19–22, so a Russian twin of a Ukrainian word wins by a wide Margin. On the calibration split at the calibrated thresholds, wrong-language en→uk 24 and en→ru 24 (caps 24 and 28), mostly such twins; on the gate split en→uk 1.41 per 10k (target ≤ 1) and recall en→uk 88.7 % (target ≥ 90 %).

- **From 055 (2026-12-08):** ADR-0036 is in (a word of another enabled language stays as typed) and the thresholds are
  recalibrated (`charModel` 1.5, `act` 12.5, `pair` 12.75, `margin` 9.25). On the gate split: recall uk→ru 72.9 %,
  ru→uk 79.2 %, en→uk 89.6 %; wrong-language en→uk 1.62 per 10k (the binding constraint of the calibration now:
  24 of a cap of 24.13 on the calibration split), uk→ru 0, ru→uk 0.08; FP of the stricter sets uk 0.45 per 10k. What
  is left is this ticket's case: Ukrainian forms whose Russian twin has a far higher class.

**Out:** the same-script word rule (055).

## References
ARCHITECTURE §7.2, §7.3; ADR-0012, ADR-0018, ADR-0023; RISKS R10, R14.

## Projects and interfaces
`data/sources/uk.json`, `tools/LangPackBuilder`, `docs/packs/README.md`, `data/thresholds/thresholds.json`.

## Acceptance criteria
- [x] The uk source pinned, licence policy green; the share of uk forms with a count reported before and after.
  wordfreq's large lists for uk and ru (ADR-0037); uk forms with a count 4.0 % → 10.1 % (below).
- [x] Calibration re-run; gate-split metrics per set and direction reported against ADR-0023's targets (below; not all
  met).

## Test plan
Builder tests for any adapter change; pack report; EvalHarness calibration and gate runs.

## Definition of Done (CLAUDE.md)
- [x] Acceptance criteria restated, tests listed, task list created
- [x] Tests written first and observed failing for the right reason (13 cases of `WordfreqAdapterTests` on a stub that
  threw `NotImplementedException`, and the registry case on the missing `wordfreq` name)
- [x] Smallest change that makes them pass
- [x] `dotnet build -warnaserror` and `dotnet test` fully green (no skipped tests): 2524 tests on Linux
  (LangPackBuilder.Tests 241; 2511 before)
- [x] EvalHarness gates: run on the gate split (below; targets still open)
- [x] Self-review against this ticket, ARCHITECTURE and CLAUDE.md; no dead code or untracked TODOs
- [x] Docs updated (ADR-0037, ARCHITECTURE §7.2, §7.3, §11.1, §17, CONTEXT, RISKS R10, `data/sources/README.md`,
  `docs/packs/README.md`, `docs/eval/CALIBRATION.md`, `docs/eval/CORPORA.md`, tickets 054 and 058, ticket status,
  ROADMAP board); commit message references `#056`
- [x] Report: coverage, metrics per set and direction, test counts, deferred items, open questions

## Implementation notes (2026-12-08)
- **Decided here** (with the user, ADR-0037): ru and uk take their frequencies from wordfreq's large lists (v3.2,
  pinned by commit and SHA-256, CC BY-SA 4.0), en keeps OpenSubtitles. ru moves too, so that a ru/uk twin's classes come
  from comparable mixes of text. wordfreq includes the whole of Wikipedia, which overlaps the evaluation corpora's
  Wikipedia articles: the overlap is recorded and accepted (ADR-0037 amends ADR-0023). Other uk sources looked at and
  set aside: Leipzig (ADR-0018), VESUM and the UberText 2.0 derivatives (non-commercial layers), Brown-UK (about 1M tokens).
- **Design:** `WordfreqAdapter` (`wordfreq` in `SourceAdapters`) reads a wordfreq data file, gzip of MessagePack format
  `cB` version 1, with a reader of its own of the few MessagePack types such a file holds (no dependency); a word of
  bin `i` counts `10^(9 − i/100)`, rounded: its frequency per 10⁹ tokens, so the join (`RelativeFrequencyJoin`) is
  unchanged and the rarest listed word (Zipf 1) counts 10, above the character-model weight 1 of a form without a count.
  `data/sources/ru.json` and `uk.json` pin `large_ru.msgpack.gz` and `large_uk.msgpack.gz`; the host is still
  `raw.githubusercontent.com`. The tracer's comment on its class 16 follows the new thresholds (16 − 4 = 12 ≥ 11).
- **Tests:** `WordfreqAdapterTests` (bins to counts, the rarest bin of a large list, every MessagePack width a writer
  may choose, another format or version, malformed data, a file that is no gzip, a source of two files, the registry).
- **Coverage** (the builder's stats report, before → after):

  | Pack | Forms with a count | Top 50,000 entries in the lexicon | Corpus tokens in the lexicon | File |
  |---|---|---|---|---|
  | uk | 139,523 (4.0 %) → 355,835 (10.1 %) | 59.8 % → 91.7 % | 70.7 % → 93.3 % | 10.34 → 12.05 MB |
  | ru | 459,369 (32.0 %) → 441,644 (30.7 %) | 85.9 % → 92.0 % | 94.0 % → 92.2 % | 7.86 → 7.68 MB |

  Classes of the ticket's examples (uk / ru twin): `новій` 13 → 16 / `новый` 18 → 19, `сестрі` 13 / `сестры` 16
  (unchanged); `Київ` 0 → 19; `п'ять` 0 → 18 (wordfreq does not split words at apostrophes). `гонці` is no form of the
  uk Hunspell dictionary at all: a lexicon gap, not a frequency one.
- **Calibration** (`docs/eval/CALIBRATION.md`; same corpora; 4 recordings, 16 minutes on 4 vCPUs): `charModel`
  1.5 → 0.5, `contextPrior` 2 → 4, every set `act` 12.5 → 11 and `margin` 9.25 → 4.5, `pair` 12.75 / 9.25 → 11.25 / 5;
  every target met on the calibration split; the lowest recall is uk→ru (74.96 %), wrong-language en→uk 21 of a cap of
  24.13.
- **Gate split** (`eval run --set …`; every set measured the same, as their thresholds are equal; per 10k words):

  | Set | FP en | FP ru | FP uk | Target |
  |---|---|---|---|---|
  | `normal.verified` | 0.14 (4) | 0 | 0.41 (10) | ≤ 1 ✅ |
  | `normal.unverified`, `strict.*` | 0.14 | 0 | 0.41 | ≤ 0.33 ❌ uk (055: 0.45) |
  | `pair` (pair conversions in clean text) | 0 | 0 | 0 | ≤ 0.1 ✅ |

  | Direction | Recall % (055) | Wrong / 10k (055) |
  |---|---|---|
  | ru→en | 97.32 (97.59) | 0.07 (0.04) |
  | uk→en | 97.29 (97.64) | 0 (0) |
  | en→ru | 99.00 (97.66) | 0.31 (0.35) |
  | uk→ru | **75.96** (72.85) | 0 (0) |
  | en→uk | 96.75 (89.60) ✅ | **1.29** (1.62) |
  | ru→uk | **86.04** (79.25) | 0 (0.08) |

  Authored sets: no FP in any language, every set. Regression set: 36 cases, 0 failures. Golden suite on the real packs:
  1 of 106 differs from the fixture's outcomes (055: 5), `pair/ds-with-ukrainian-vi` as before; the four `ghbdsn` cases
  of 055 end as the fixture expects again.
- **Targets still open** (ADR-0023, gate split): recall uk→ru 76.0 % and ru→uk 86.0 %; wrong-language en→uk 1.29 per
  10k (31 of 241k words; the calibration split meets it); FP of the stricter sets in uk 0.41 per 10k (10 FP). An offline
  estimate from the word lists (not the engine's own list) puts what is left of en→uk in two kinds: Ukrainian dative or
  locative forms in `-і` whose Russian twin in `-ы` is a genitive or plural form, more frequent by nature, four or more
  classes higher (`годі` → `годы`, `стороні` → `стороны`, `біла` → `была`, `силі` → `силы`); and rare Ukrainian forms
  still without a count (`дредноуті`, `торпедоносці`). More frequency data does not remove the first kind.
- **CI:** [run 48172083801](https://github.com/AlexLikholay/lang-switcher/actions/runs/48172083801) (push) on `6c30918`:
  both jobs green (Linux 7.0 min, Windows 3.1 min); on `ubuntu-latest` 2524 tests, on `windows-latest` 2959 (with the
  tracer's E2E tests at the new thresholds), none failed or skipped; the second pack build gave the same SHA-256.
- **Performance** (not gated until 054): `perf-check` in that run would fail on one metric, `lexiconLookup.mean` +28.9 %
  (146.9 → 189.4 ns); decision p50 +8.4 %, p99 +17.1 % (47.2 µs), character model +12.8 %, uk pack open +18.1 %,
  memory of the three packs +7.3 % (20.0 → 21.5 MB). The uk lexicon section grew from 5.75 to 7.45 MB (more distinct
  classes share fewer states). Measured on one machine (the cloud container, two runs of 5 rounds each, old and new
  packs on the same inputs), the lookup is 5–7 % slower and the decision's p99 1–4 %, within the rounds' spread (8–18 %),
  so most of CI's +28.9 % is the runner, not the packs. The baseline (`data/perf/baseline.json`) is left as it is: it
  changes only by a deliberate commit.
- **Open for later tickets:** 054 (the thresholds and metrics above; still blocked by 058), 058 (the wordfreq lists keep
  `ё`/`ґ` spellings as entries of their own: `ещё` and `еще`, `ґанок` and `ганок`; the join key sums what it folds).
- **Open questions:** whether to re-measure the perf baseline on the new packs before 054 makes `perf-check` a gate
  (CI's runners vary more than 20 % on the lookup); and how to treat the remaining targets: whether a later ticket should work on the `-і`/`-ы` twins (for
  example a rule or a context signal), or whether ADR-0023's targets for uk→ru, ru→uk and the stricter sets in uk should
  be revisited by an ADR.
