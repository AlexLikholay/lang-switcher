# Lang Switcher — Delivery Roadmap

Status: **Planned** · 2026-11-27. Source of truth for *what* to build: [ARCHITECTURE](../ARCHITECTURE.md), [ADRs](../adr/), [CONTEXT](../../CONTEXT.md). This file defines *order*. Risks: [RISKS.md](RISKS.md). Tickets: [`tickets/`](tickets/).

## How to use this plan

- **One ticket per agent session.** Read CLAUDE.md, ARCHITECTURE, CONTEXT, the ADRs named in the ticket, then the ticket.
- **Environment** (also in every ticket title): `[cloud]` runs anywhere (Linux is fine); `[win]` = `windows-local`: the ticket touches `Platform.Windows`, `App` (UI, tray, onboarding), packaging/installer, or needs manual checks in real applications.
- **Size:** S ≈ half a session, M ≈ one session. There are no L tickets; anything larger was split.
- **Status** lives in each ticket (`Todo → In progress → Done`, or `Blocked` with a reason) and in the board below; update both in the ticket's commit.
- **Definition of Done** = the CLAUDE.md workflow; every ticket repeats it as a checklist. `RequiresDesktop` tests are mandatory for `[win]` tickets (ADR-0020).
- A ticket may start only when everything in its *Blocked by* is `Done`.

## Planning decisions (2026-11-27)

Questions raised while reading the baseline and the answers given; recorded as ADRs and already applied to ARCHITECTURE and CONTEXT.

| # | Topic | Decision | Record |
|---|---|---|---|
| 1 | Token filter vs punctuation keys that are letters in ru/uk | Filter after segmentation; character rules per candidate | ADR-0022 |
| 2 | Recall definition | Over correctable tokens, per direction; raw recall reported only | ADR-0023 |
| 3 | Password status unknown | No automatic correction unless the profile allows it | ADR-0024 |
| 4 | Enter/Tab and undo | Undo only after Space, 3 s window, modifier-only keys do not close it | ADR-0025 |
| 5 | Threshold sets and FP targets | `normal`/`strict` × `verified`/`unverified` + `pair`; 1/10k, 1/30k, 1/100k | ADR-0023 |
| 6 | Evaluation corpora | No NC/ND even for evaluation; ≥ 300k words/language; calibration vs gate split | ADR-0023 |
| 7 | ru↔uk and identical renderings | In scope; convert identical text, switch layout only if resolved | ADR-0026 |
| 8 | Persisting typed content | Only user-data records; learning counters in memory; no debug-content mode in v1 | ADR-0027 |
| 9 | Manual conversion details | Switches layout; OOV allowed; selection per-word source by script | ADR-0025 |
| 10 | Layout-switch fallback | Decided by spike 017 (an ADR if dropped): dropped on 2026-12-01, 077 not needed | §16, ticket 017, ADR-0034 |
| 11 | Projects/data outside §3 | Platform.Fake, Updates, LayoutMapDump, snapshots, extra test projects | ADR-0020 |
| 12 | Tests needing an interactive desktop | `RequiresDesktop` trait; always run locally on Windows; in CI only if the runner supports it | ADR-0020 |
| 13 | Milestone order | Proposed order kept, with the adjustments below | this file |
| 14 | Undo from the correction journal | Only when verification confirms the text is still before the caret | ADR-0028 |
| 15 | Crash dumps may contain typed text | Exclude the app from WER; content-free crash log | ADR-0029 |
| A | Keystroke model, gate arming, atomic injection | Accepted | ADR-0021 |
| A | Same-script tie-break, context-history rules, margin = ∞ | Accepted | ADR-0026 |
| 16 | Typo correction (2026-12-08 interview) | In v1.0: one-edit misspellings, in the current layout and combined with a layout conversion; modes off / hotkey / hint (default, tray) / auto; ≥ 5 letters, first letter kept; own threshold sets, stricter for combined; typo exceptions persisted; spelling variants as pack data | ADR-0035; M9, 058 |

## Milestones (dependency order)

| M | Name | Tickets | Env | Exit criteria |
|---|---|---|---|---|
| M0 | Skeleton & guardrails | 001–004 | 1 win, 3 cloud | Solution builds `-warnaserror` and tests green on Linux + Windows CI; architecture rules enforced; ports and primitives defined |
| M1 | Tracer bullet & technical spikes | 010–017 | 7 win, 1 cloud | `ghbdtn␣` → `привет␣` in Notepad via the real hook, gate, engine, injector and layout switch; UIA and layout-switch spikes measured; CI desktop capability known |
| M2 | Core on the fake platform + golden pairs | 020–032 | cloud | Full decision pipeline, correction flow, undo, manual conversion, states and profiles; golden suite green on Linux |
| M3 | Language packs | 040–046 | cloud | en/ru/uk packs built reproducibly in CI from pinned sources with a clean licence ledger |
| M4 | EvalHarness, calibration, CI gates | 050–054 | cloud | Calibrated `thresholds.json`; CI fails on FP / wrong-language / recall / perf regressions |
| M5 | UserData | 060–062 | cloud | SQLite user store, settings store, import/export, delete-all |
| M6 | Full Platform.Windows | 070–075 (077 not needed, ADR-0034) | win | Focus/password/elevation, verification, selection/clipboard, layout service, hotkeys, hook resilience — each with integration tests |
| M7 | App, UI, onboarding | 033–039, 090–099, 105–107, 109 | win | Composed tray app with settings, journal, onboarding; privacy and memory budgets verified; real-app matrix passed |
| M8 | Packaging, signing, release | 100–104 | win | Velopack installer, release pipeline, opt-in update check, release readiness; signing after the first release |
| M9 | Typo correction (ADR-0035) | 080–089, 116, 117, 129–131 (and 058 in M4) | 14 cloud, 1 win | Typo and combined corrections decided under calibrated `typo.*`/`combined.*` sets with CI gates; modes, tray hint, hotkey, undo, typo exceptions; runs after M4/M5 and before the M7 tickets that show it, so it ships in v1.0 |

### Why this order (deviations from the proposed one)

1. **Ports in M0 (004).** Defining the OS-neutral contract up front lets the Windows lane (M1) and the cloud lane (M2, M3) proceed in parallel without guessing interfaces.
2. **Spikes inside M1 (016, 017) and a CI desktop probe (011).** UIA verification latency, password detection and layout switching are the riskiest unknowns; measuring them before M2 hardens Core policies (031) and before M6 implements them avoids rework.
3. **Layout-map snapshots first in M1 (010).** M2 runs on Linux but must render key sequences through *real* Windows layouts; 010 captures them.
4. **M3 may start right after 004.** Packs do not depend on the engine; running M3 in parallel with M1/M2 shortens the critical path.
5. **M5 starts after 027/028**, in parallel with M3/M4: the store's semantics (exceptions, learning) are fixed by Core first.
6. **M6 focus/password (070) waits for 031.** Core owns policy (what to do with `Unknown`); the platform only reports facts.
7. **M9 after M4, numbered 08x (2026-12-08).** Typo correction was added after the plan (ADR-0035). Its Core and data tickets need the calibrated engine and gates of M4 (052, 054, 055, 058); its UI lives in the M7 tickets (092–096), which wait for 085/086, and its tray hint (087) for 091. Data and metrics come first (080), so every later ticket shows its effect in numbers.

### Critical path

`001 → 002 → 004 → 010 → 014 → 020 → 021 → 022 → 023 → 024 → 025 → 026 → 031 → 032 → 050 → 051 → 052 → 055 → 056 → 059 → 054 → 084 → 098 → 104`, with M9's chain beside it: `052 → 055 → 081 → 082 → 083 → 084` (ADR-0035).

```mermaid
graph LR
  M0[M0 Skeleton] --> M1[M1 Tracer + spikes]
  M0 --> M3[M3 Packs]
  M1 --> M2[M2 Core]
  M2 --> M4[M4 Eval + gates]
  M3 --> M4
  M2 --> M5[M5 UserData]
  M1 --> M6[M6 Platform.Windows]
  M2 --> M6
  M4 --> M7[M7 App/UI]
  M5 --> M7
  M6 --> M7
  M7 --> M8[M8 Release]
  M4 --> M8
  M4 --> M9[M9 Typo correction]
  M5 --> M9
  M9 --> M7
  M9 --> M8
```

### Parallel lanes

- **Cloud lane:** 002, 003 (→ 005 → 006 → 007 → 008 → 009), 054 → 018 → 110 → 111, 090 → 019, 004 → 014 → 020…032 → 050…054; 040…046 (from 004); 060…062 (from 027/028); 058, 080…086, 088 (from 052); 037 → 039, 108 and 038 (from 052), 105 (from 034) → 109.
- **Windows lane:** 001 → 010…013, 015…017 → 070…075 → 090…098 → 100…104; 087 (from 085, 091); 036 → 099, 106 (from 109), 107 (from 093).

The real-app matrix (098) sits in M7 because it needs the composed app (090) with real packs and calibrated thresholds (052).

## Ticket board

| ID | Title | M | Env | Size | Blocked by | Status |
|---|---|---|---|---|---|---|
| [001](tickets/001-solution-skeleton.md) | Solution skeleton | M0 | win | M | — | Done |
| [002](tickets/002-architecture-tests.md) | Architecture tests | M0 | cloud | S | 001 | Done |
| [003](tickets/003-ci-pipeline.md) | CI on Linux and Windows | M0 | cloud | S | 001 | Done |
| [004](tickets/004-abstractions-contract.md) | OS-neutral primitives and ports | M0 | cloud | M | 001, 002 | Done |
| [005](tickets/005-flaky-ci-tests.md) | Intermittent CI failures: timing budgets and desktop tests | M0 | cloud | M | 003 | Done |
| [006](tickets/006-flaky-e2e-tracer-tests.md) | Intermittent E2E tracer and other failures on `windows-latest` | M0 | cloud | M | 005 | Done |
| [007](tickets/007-flaky-windows-desktop-tests-after-074.md) | Intermittent Platform.Windows desktop failures since 074 | M0 | cloud | M | 006 | Done |
| [008](tickets/008-intermittent-windows-tests-after-007.md) | Intermittent test failures left after 007 | M0 | cloud | M | 007 | Done |
| [009](tickets/009-intermittent-tests-after-008.md) | Intermittent test failures left after 008 | M0 | cloud | M | 008 | Done (UIA lateness open, R22) |
| [010](tickets/010-layout-maps.md) | Runtime layout maps + snapshots | M1 | win | M | 004 | Done |
| [011](tickets/011-keyboard-hook.md) | Low-level keyboard hook | M1 | win | M | 003, 004 | Done |
| [012](tickets/012-input-gate.md) | Input gate: arming, hold, replay, watchdog | M1 | win | M | 011 | Done |
| [013](tickets/013-injector-basic-switch.md) | SendInput injector + basic layout switch | M1 | win | M | 004 | Done |
| [014](tickets/014-tracer-core-slice.md) | Tracer Core slice | M1 | cloud | M | 004, 010 | Done |
| [015](tickets/015-tracer-end-to-end.md) | Tracer bullet end-to-end in Notepad | M1 | win | M | 010, 011, 012, 013, 014 | Done |
| [016](tickets/016-spike-uia-verification.md) | Spike: UIA verification & password detection | M1 | win | M | 001 | Done |
| [017](tickets/017-spike-layout-switching.md) | Spike: layout switching across apps | M1 | win | S | 013 | Done |
| [018](tickets/018-stable-perf-gate.md) | Intermittent Perf gate failures on unchanged code | M0 | cloud | M | 054 | Done |
| [110](tickets/110-perf-gate-without-single-sample-maxima.md) | Perf gate failures on single-sample maxima | M0 | cloud | S | 018 | Done |
| [111](tickets/111-perf-typo-timing-without-background-gc.md) | No background collection in the typo-candidate timing | M0 | cloud | S | 110 | Done |
| [128](tickets/128-ci-survives-a-failing-download.md) | CI survives a server that fails for a while | M0 | cloud | S | 046 | Done |
| [019](tickets/019-forced-crash-dump.md) | A forced crash sometimes leaves a dump in `CrashDumps` | M0 | cloud | M | 090 | Done |
| [020](tickets/020-fake-platform.md) | Fake platform | M2 | cloud | M | 004, 010, 014 | Done |
| [021](tickets/021-token-buffer-segmentation.md) | Token buffer, resets, segmentation | M2 | cloud | M | 014, 020 | Done |
| [022](tickets/022-token-filter.md) | Per-candidate token filter | M2 | cloud | S | 021 | Done |
| [023](tickets/023-veto-eligibility.md) | Length, veto, candidates, exceptions, eligibility | M2 | cloud | M | 021, 022 | Done |
| [024](tickets/024-scoring-thresholds.md) | Scoring and threshold sets | M2 | cloud | M | 023 | Done |
| [025](tickets/025-context-tiebreak.md) | Context history and same-script tie-break | M2 | cloud | M | 024 | Done |
| [026](tickets/026-correction-flow.md) | Correction flow | M2 | cloud | M | 020, 024, 025 | Done |
| [027](tickets/027-undo-window.md) | Undo window | M2 | cloud | S | 026 | Done |
| [028](tickets/028-manual-conversion.md) | Manual conversion + learning | M2 | cloud | M | 023, 026 | Done |
| [029](tickets/029-selection-conversion.md) | Selection conversion (Core) | M2 | cloud | S | 028 | Done |
| [030](tickets/030-retroactive-pair.md) | Retroactive pair correction | M2 | cloud | S | 024, 026 | Done |
| [031](tickets/031-engine-states-profiles.md) | Engine states, app profiles, password policy | M2 | cloud | M | 026 | Done |
| [032](tickets/032-golden-suite.md) | Golden-pair regression suite | M2 | cloud | S | 025, 026, 027, 028, 030, 031 | Done |
| [040](tickets/040-pack-format.md) | Pack format and reader | M3 | cloud | M | 004 | Done |
| [041](tickets/041-lexicon-fst.md) | Lexicon FST | M3 | cloud | M | 040 | Done |
| [042](tickets/042-char-model.md) | Character n-gram model | M3 | cloud | M | 040 | Done |
| [043](tickets/043-builder-pipeline.md) | LangPackBuilder pipeline + licence ledger | M3 | cloud | M | 040 | Done |
| [044](tickets/044-affix-expansion.md) | Hunspell affix expansion | M3 | cloud | M | 043 | Done |
| [045](tickets/045-source-adapters.md) | Source adapters + frequency join | M3 | cloud | M | 043, 044 | Done |
| [046](tickets/046-build-packs.md) | Build en/ru/uk packs in CI | M3 | cloud | M | 003, 041, 042, 045 | Done |
| [050](tickets/050-evalharness-core.md) | EvalHarness core | M4 | cloud | M | 020, 032, 046 | Done |
| [051](tickets/051-eval-corpora.md) | Evaluation corpora | M4 | cloud | M | 050 | Done |
| [052](tickets/052-calibration.md) | Threshold calibration | M4 | cloud | M | 024, 050, 051 | Done (targets open: 055, 056) |
| [053](tickets/053-perf-baseline.md) | Performance benchmarks + baseline | M4 | cloud | S | 050 | Done |
| [054](tickets/054-ci-quality-gates.md) | CI quality gates | M4 | cloud | S | 003, 046, 052, 053, 055, 056, 058, 059 | Done |
| [055](tickets/055-same-script-word-rule.md) | A word of a same-script language stays as typed | M4 | cloud | M | 052 | Done (targets open: 056) |
| [056](tickets/056-uk-frequencies.md) | Ukrainian frequency data | M4 | cloud | M | 052 | Done (targets open) |
| [057](tickets/057-layout-after-switched-token.md) | Layout state after converting a switched token | M4 | cloud | S | 052 | Done |
| [058](tickets/058-spelling-variants.md) | Spelling variants in the packs (`ё→е`, `ґ→г`) | M4 | cloud | S | 052 | Done |
| [059](tickets/059-remaining-quality-targets.md) | The remaining quality targets of the gate split | M4 | cloud | M | 056 | Done |
| [060](tickets/060-user-store.md) | SQLite user store | M5 | cloud | M | 027, 028 | Done |
| [061](tickets/061-settings-store.md) | Settings store | M5 | cloud | S | 031 | Done |
| [062](tickets/062-import-export-delete.md) | Import/export, delete all my data | M5 | cloud | S | 060 | Done |
| [070](tickets/070-focus-provider.md) | Focus context provider | M6 | win | M | 011, 016, 031 | Done |
| [071](tickets/071-text-verifier.md) | UIA text verifier | M6 | win | M | 016, 070 | Done |
| [072](tickets/072-selection-clipboard.md) | Selection reader + clipboard bridge | M6 | win | M | 029, 070 | Done |
| [073](tickets/073-layout-service-complete.md) | Layout service complete + mouse reset | M6 | win | M | 010, 011, 013, 017 | Done |
| [074](tickets/074-hotkeys-platform.md) | Hotkeys and swallowing | M6 | win | S | 012, 027, 028 | Done |
| [075](tickets/075-hook-resilience.md) | Hook resilience and latency | M6 | win | M | 011, 012 | Done |
| [077](tickets/077-layout-switch-fallback.md) | Layout-switch fallback (conditional) | M6 | win | S | 017, 073 | Not needed (ADR-0034) |
| [080](tickets/080-typo-corpora-metrics.md) | Typo corpora and metrics in EvalHarness | M9 | cloud | M | 052 | Done |
| [081](tickets/081-typo-candidates.md) | Typo candidates and their hard rules | M9 | cloud | M | 055, 058 | Done |
| [082](tickets/082-typo-scoring-sets.md) | Typo scoring, threshold sets, automatic typo correction | M9 | cloud | M | 080, 081 | Done |
| [083](tickets/083-combined-correction.md) | Combined correction: layout plus one edit | M9 | cloud | M | 082 | Done |
| [084](tickets/084-typo-calibration-gates.md) | Typo calibration and CI gates | M9 | cloud | M | 054, 080, 082, 083 | Done (typo recall reported: 089) |
| [085](tickets/085-typo-modes-hints-hotkey.md) | Typo modes, hints, hotkey, undo, learning | M9 | cloud | M | 028, 031, 083 | Done |
| [086](tickets/086-typo-exceptions-store.md) | Typo exceptions in the user store | M9 | cloud | S | 060, 062, 081 | Done |
| [087](tickets/087-tray-typo-hint.md) | Typo hint in the tray | M9 | win | S | 085, 091 | Done |
| [088](tickets/088-real-typo-corpora.md) | Real-typo corpora in EvalHarness | M9 | cloud | M | 080 | Done |
| [089](tickets/089-english-typo-gaps.md) | English gaps of typo correction: British spellings, contractions | M9 | cloud | M | 084 | Done (typo recall 32–41 %, reported) |
| [116](tickets/116-neighbouring-words-with-a-typo.md) | A typo in one word keeps its neighbour from converting | M9 | cloud | M | 083, 085, 113 | Done |
| [117](tickets/117-smarter-typo-decision.md) | A smarter choice between typo fixes | M9 | cloud | M | 084, 088, 089 | Done |
| [129](tickets/129-key-timing-of-a-slip.md) | The timing of the keys as a sign of a slip | M9 | cloud | M | 117 | Done |
| [130](tickets/130-typo-recall-gate.md) | Typo recall is a gate again | M9 | cloud | S | 117 | Done |
| [131](tickets/131-a-space-in-the-wrong-place.md) | A Space missed, doubled or typed one key early | M9 | cloud | M | 117 | Done |
| [090](tickets/090-composition-root.md) | Composition root and lifecycle | M7 | win | M | 015, 026, 031, 046, 060, 061, 070–075 | Done |
| [091](tickets/091-tray.md) | Tray icon, states, menu, localisation | M7 | win | M | 090 | Done |
| [033](tickets/033-user-words-and-undo-rules.md) | User words, undo without an exception, typing a word again | M7 | win | M | 027, 028, 061, 071, 085, 091 | Done |
| [034](tickets/034-exceptions-after-deletion.md) | Exceptions after a corrected word is deleted | M7 | win | M | 033, 070, 072, 073 | Done |
| [035](tickets/035-token-after-a-reset.md) | A token is converted only where it stands alone | M7 | win | S | 021, 033, 071 | Done |
| [092](tickets/092-journal-ui.md) | Correction journal window | M7 | win | S | 085, 091 | Done |
| [093](tickets/093-settings-general.md) | Settings: shell, languages, feedback | M7 | win | M | 033, 034, 061, 085, 091 | Done |
| [094](tickets/094-settings-hotkeys.md) | Settings: hotkeys | M7 | win | S | 074, 085, 093 | Done |
| [095](tickets/095-settings-profiles.md) | Settings: app profiles and exclusions | M7 | win | S | 031, 085, 093 | Done |
| [096](tickets/096-settings-lexicon-about.md) | Settings: lexicon, data, about/licences | M7 | win | M | 046, 060, 062, 086, 093 | Done |
| [097](tickets/097-onboarding.md) | Onboarding wizard | M7 | win | M | 091, 094 | Todo |
| [098](tickets/098-app-matrix.md) | Injection hardening + real-app matrix | M7 | win | M | 035, 052, 084, 087, 090 | Todo |
| [036](tickets/036-journal-window-is-the-users.md) | The journal window freezes the tray icon's layout | M7 | win | S | 092, 093 | Done |
| [037](tickets/037-single-letter-words-in-the-pair.md) | One-letter words in the retroactive pair | M7 | cloud | M | 030, 035, 052 | Done |
| [038](tickets/038-short-word-candidates.md) | Short words measured for conversion on their own | M7 | cloud | S | 052 | Done |
| [039](tickets/039-safe-short-words.md) | Safe short words converted on their own | M7 | cloud | M | 037, 038 | Done |
| [108](tickets/108-pair-with-russian-and-ukrainian.md) | The retroactive pair with Russian and Ukrainian both installed | M7 | cloud | M | 037 | Done |
| [099](tickets/099-typo-hint-popup.md) | The typo hint shown by the tray without hovering | M7 | win | M | 036, 087, 093 | Done |
| [105](tickets/105-undo-on-the-second-backspace.md) | Undo on the second Backspace | M7 | cloud | M | 027, 033, 034 | Done |
| [109](tickets/109-third-backspace-deletes-the-undone-word.md) | A third Backspace deletes the undone word | M7 | cloud | M | 105 | Done |
| [106](tickets/106-undo-window-setting.md) | The undo window's settings: its length, undone words corrected again | M7 | win | S | 093, 105, 109 | Done |
| [107](tickets/107-longer-journal.md) | A longer correction journal, its size and Clear | M7 | win | M | 092, 093 | Done |
| [112](tickets/112-short-words-the-english-lexicon-blocks.md) | Short words an English abbreviation blocks, at a sentence start | M7 | cloud | M | 037, 039, 108 | Done |
| [113](tickets/113-several-short-words-before-a-long-one.md) | Several short words before the corrected word | M7 | cloud | M | 108, 112 | Done |
| [114](tickets/114-ukrainian-greetings-and-chat-phrases.md) | Ukrainian greetings at the start, and chat phrases in evaluation | M7 | win | M | 039, 071, 108 | Done |
| [118](tickets/118-english-words-with-an-apostrophe.md) | English words with an apostrophe typed on a Cyrillic layout | M7 | cloud | M | 114 | Done |
| [119](tickets/119-words-that-start-with-the-comma-key.md) | Words that start with the comma key | M7 | cloud | M | 114 | Done |
| [120](tickets/120-dobryi-and-de.md) | Russian `добрый` against Ukrainian `добрій`, and Ukrainian `де` | M7 | cloud | M | 114 | Done |
| [121](tickets/121-history-ends-with-the-message.md) | The context history ends with the message | M7 | cloud | M | 114 | Done |
| [122](tickets/122-the-pair-on-by-default.md) | Short words convert with the next word by default | M7 | cloud | S | 114 | Done |
| [123](tickets/123-english-words-that-outweigh-cyrillic-ones.md) | English abbreviations and rare words that outweigh common Cyrillic ones | M7 | cloud | M | 120 | Done |
| [124](tickets/124-messages-sent-with-the-mouse-in-slack.md) | The end of a message sent with the mouse, where the field shows a line break | M7 | win | S | 120, 121 | Done |
| [125](tickets/125-the-and-buv-first-in-a-message.md) | `The` and `був` as the first word of a message | M7 | cloud | S | 118, 119, 123 | Done |
| [126](tickets/126-undo-where-the-application-changed-the-word.md) | Undo where the application changed the corrected word | M7 | win | S | 105, 118 | Done |
| [127](tickets/127-a-twin-word-gives-way-in-the-other-language.md) | A word gives way to its twin in a message of the other language | M7 | cloud | M | 120, 123 | Done |
| [115](tickets/115-add-the-selection-to-the-dictionary.md) | Add the selected word to the dictionary | M7 | win | S | 033, 072, 093 | Done |
| [132](tickets/132-the-users-word-over-a-word-of-a-pack.md) | The user's word may outweigh a word of a pack | M7 | win | M | 096 | Todo |
| [133](tickets/133-an-exception-stops-typo-fixes-of-the-same-keys.md) | An exception also stops the typo fixes of the same keys | M7 | cloud | S | 096 | Todo |
| [134](tickets/134-undo-of-an-accepted-typo-hint.md) | Two Backspaces undo an accepted typo hint | M7 | win | S | 096 | Todo |
| [135](tickets/135-implicit-learning-is-an-option.md) | Learning words from manual conversions is an option, off by default | M7 | win | S | 096 | Todo |
| [136](tickets/136-clashes-of-the-users-data.md) | Look for more clashes of the user's words and exceptions | M7 | cloud | M | 132, 133, 135 | Todo |
| [137](tickets/137-russian-and-ukrainian-twins-that-stay.md) | Common Russian and Ukrainian words that stay as their rare twins | M7 | cloud | M | – | Done |
| [138](tickets/138-words-both-layouts-type-alike-tell-the-language.md) | Words both layouts type alike tell the language of a message | M7 | cloud | M | 137 | Done |
| [139](tickets/139-an-earlier-word-corrected-by-the-next-one.md) | An earlier word corrected once the next one tells the language | M7 | cloud | M | 138 | Done |
| [140](tickets/140-one-letter-twins.md) | One letter that is a word of the other Cyrillic language: `ы` → `і`, `э` → `є` | M7 | win | S | 137 | In progress |
| [100](tickets/100-installer.md) | Publish mode + Velopack installer | M8 | win | M | 090, 091, 097 | Todo |
| [101](tickets/101-release-pipeline.md) | Release pipeline | M8 | win | M | 054, 100 | Todo |
| [102](tickets/102-update-checker.md) | Opt-in update checker | M8 | win | S | 100 | Todo |
| [104](tickets/104-release-readiness.md) | v1 release readiness | M8 | win | S | 019, 036, 037, 038, 039, 054, 084, 087, 092, 095, 096, 098, 099, 101, 102, 105, 106, 107, 108, 109, 112, 113, 114, 115, 116, 117, 124, 126, 132, 133, 134, 135, 136, 137, 138, 139, 140 | Todo |
| [103](tickets/103-signing-winget.md) | Code signing and winget | M8 | win | S | 101, 104 | Todo |

127 tickets: 82 cloud, 45 win (138, 139, 140 on 2026-12-30, left over from 137, wishes of the user, who made them block the release; 132–137 on 2026-12-30, from the manual round of 096, decisions of the user; 129, 130, 131 on 2026-12-26, left over from 117; 128 on 2026-12-25, `503` of the dictionaries' server in 118's CI, decision of the user; 125, 126, 127 on 2026-12-25, from the manual round of 118, 119 and 123, wishes of the user and undo in Word; 124 on 2026-12-24, found in the manual check of 120; 123 on 2026-12-24, found in 120 with `Lt`, wish of the user; 121, 122 on 2026-12-24, wishes of the user after the same round; 120 on 2026-12-24, from the manual round of 114, wishes of the user; 118, 119 on 2026-12-23, found by the chat phrases of 114; 116, 117 on 2026-12-23, typos in the same round; 112–115 on 2026-12-23, from the manual round after 108, wishes of the user; 111 on 2026-12-22, a background collection in the perf timing, found in 110, decision of the user; 110 on 2026-12-22, `Perf gate` failing on a maximum of one sample, seen in 109, decision of the user; 109 on 2026-12-22, deleting the undone word with a third Backspace, wish of the user; 108 on 2026-12-21, found in 037: the pair with Russian and Ukrainian both installed, decision of the user; 036–039, 099, 105–107 on 2026-12-21, from 093's manual round, decisions of the user; 035 on 2026-12-20, the join after a click that ADR-0043 left open, decision of the user; 033 and 034 on 2026-12-20, from 091's manual round, decision of the user; 019 on 2026-12-19, a dump left by the forced-crash test at 090's merge, decision of the user; 018 on 2026-12-16, intermittent Perf gate failures on unchanged code, seen at 088's merge, decision of the user; 089 on 2026-12-15, the English gaps of typo correction 084 found, decision of the user; 088 on 2026-12-13, split from 080: real-typo data found, decision of the user; 009 on 2026-12-13, the intermittent failures left after 008, seen in 075's and the merges' flake-rate runs; 008 on 2026-12-12, the intermittent failures 007 found but did not cause; 007 on 2026-12-11, intermittent desktop failures after 074's merge; 058 and M9 added on 2026-12-08, ADR-0035; 059 on 2026-12-08 after 056; 005 on 2026-12-09, intermittent CI failures found in 058's session; 006 split from 005 on 2026-12-09, decision of the user). 077 was conditional on the outcome of 017; spike 017 dropped the fallback, so it is closed as not needed (ADR-0034).

## Traceability: ADR → tickets

| ADR | Tickets |
|---|---|
| 0001 .NET + Avalonia, layering | 001, 002, 004, 091 |
| 0002 Hook + SendInput + UIA | 011, 013, 016, 070, 071 |
| 0003 Key-sequence buffer, runtime layout maps | 010, 021, 073 |
| 0004 Decide only at boundaries | 012, 014, 026 |
| 0005 Layered scoring, veto, dictionary targets | 022, 023, 024 |
| 0006 Short words | 021, 023, 030, 037, 038, 039, 108, 112, 113, 116, 119, 122 |
| 0007 Candidates, tie-break, focus context | 023, 025, 070, 121 |
| 0008 Gate, verification, profiles | 012, 026, 031, 071, 095 |
| 0009 Layout switching | 013, 017, 073, 077 |
| 0010 Security exclusions | 031, 070, 098 |
| 0011 Privacy, offline | 002, 031, 090, 104, 099, 107 |
| 0012 Language packs | 040–046 |
| 0013 User data, learning | 028, 060, 061, 062, 115 |
| 0014 Manual controls, undo | 027, 028, 074, 094, 097, 115 |
| 0028 Journal undo only when verified | 092 |
| 0029 WER opt-out, content-free crash log | 090, 019, 104, 107 |
| 0015 Quality gate, performance | 050–054, 075, 091, 100 |
| 0016 Threading, fail-open | 012, 026, 075, 090 |
| 0017 Distribution | 100, 101, 102, 103 |
| 0018 Licensing | 043, 046, 051, 096 |
| 0019 Phase-2 seams | 004, 040, 074 |
| 0020 Solution additions, test categories | 001, 002, 003, 010, 011, 020 |
| 0021 Input model, arming, atomic injection | 004, 011, 012, 013, 026, 039 |
| 0022 Per-candidate filter | 022 |
| 0023 Metrics, thresholds, corpora | 024, 050–054 |
| 0024 Unknown password status | 031, 070 |
| 0025 Undo window, manual conversion | 027, 028, 029, 105, 106 |
| 0026 Same-script candidates | 023, 025, 108, 121 |
| 0027 Persistence boundaries | 028, 060, 090, 104 |
| 0030 Replay by scan code only for text | 012 |
| 0031 Layout of the thread with the keyboard focus | 015, 017, 070, 073 |
| 0032 UIA timeouts of 50 ms, caller deadlines | 016, 070, 071 |
| 0033 Resolved element (positive evidence of no password field) | 016, 031, 070 |
| 0034 No hotkey-emulation fallback for layout switching | 017, 073, 077 |
| 0035 Typo correction | 058, 080–089, 061, 074, 092–098, 104, 116, 117 |
| 0036 Word of another enabled language | 055 |
| 0037 wordfreq frequencies for ru and uk | 056, 118 |
| 0038 Shared words, unseen twins, calibration headroom | 059, 054, 127 |
| 0039 Perf gate against a reference measured in the same job | 054, 018, 110, 111 |
| 0040 Hotkeys in the input event stream | 074, 085, 090, 094, 097 |
| 0041 Corpus typo list; typo recall reported until the data allow a gate | 084, 088, 089, 130 |
| 0042 No typo candidate for a word whose apostrophe was left out | 089 |
| 0043 User words override Evidence; undo without an exception; optional exception rules | 033, 034, 093, 114 |
| 0044 The deletion rule ignores the case of the word's first letter | 034, 126 |
| 0045 A token is converted only where it is known to stand alone | 035, 098, 114 |
| 0046 Typed text in the tray tooltip only where Windows does not keep it | 087, 104, 099 |
| 0047 One-letter words: a list per pack, and none converted into Latin text by the pair | 037, 039, 108 |
| 0048 One-letter words pair into Latin text too; EvalHarness lists the pair's short words | 037, 039, 108 |
| 0049 Listed short words convert on their own; the gate holds from 2 printable keys | 039, 104, 112, 114 |
| 0050 The second Backspace undoes a correction | 105, 106, 109, 126 |
| 0051 A third Backspace deletes the undone text | 109, 106 |
| 0052 The perf gate compares a maximum by its lowest process | 110, 111 |
| 0053 The user sets the length of the undo window | 106 |
| 0054 The journal keeps up to 500 corrections, and the user clears it | 107 |
| 0055 The pair where the long word's language is open; the short word may tell it | 108, 113 |
| 0056 Symbols leave the en lexicon; real words give way at a sentence start; the pair's rivals | 112, 113, 114 |
| 0057 The retroactive pair takes up to four short words | 113, 114, 116 |
| 0058 A short word after a deletion joins the pair where the text read proves its place | 114 |
| 0059 A listed short word takes the short words before it | 114 |
| 0060 `ult` leaves the en lexicon; not-words of three letters | 114 |
| 0061 The retroactive pair is on by default, and CI gates it | 122 |
| 0062 The context history ends with the message | 121, 120 |
| 0063 A preferred twin; `де` as a listed short word; none after a hyphen | 120, 123 |
| 0064 The start of a line is a sentence start | 120, 124 |
| 0065 A line break before the field is not the field's | 124 |
| 0066 A word gives way to one of another script that leads it far enough | 123, 125, 127 |
| 0067 A comma or semicolon key right before a word may be its first letter | 119, 125 |
| 0068 Counts for English words with an apostrophe from wordfreq | 118 |
| 0069 `The` first in a message; `був` wherever English does not come before it | 125 |
| 0070 A word gives way to its twin in a message of the other language | 127 |
| 0071 A capital first letter and a typographic apostrophe are still the same text | 126, 098 |
| 0072 A word with a typo and its neighbours convert together | 116, 098, 117 |
| 0073 The selected word joins the user lexicon; its language asked where several fit | 115, 094, 096, 098, 099 |
| 0074 What counts as evidence for a typo | 117, 098, 129, 130, 131 |
| 0075 Two keys pressed together are evidence of an extra letter | 129, 098 |
| 0076 A Space typed one key early or late | 131, 098 |
| 0077 A typo hint in a window by the tray | 099, 098 |
| 0078 A common word over its rare twin | 137, 138, 140 |
| 0079 A word both layouts type alike tells the language | 138, 139 |
| 0080 A word that tells the language corrects the ones before it | 139 |
| 0081 One letter that is a word of the other Cyrillic language | 140 |

## Traceability: ARCHITECTURE section → tickets

| § | Topic | Tickets |
|---|---|---|
| 1.2–1.4 | Scope, platform targets | all; 100 (Win10 22H2+/11, x64, per-user) |
| 2 | Quality attributes | 052, 054 (safety, recall), 002, 090, 104 (privacy), 012, 075 (stability), 053, 075 (latency) |
| 3 | Structure and dependency rules | 001, 002 |
| 4.1 | Threads, watchdogs | 012 (gate watchdog), 015 (tracer host), 075 (hook watchdog), 090 (threads, single instance) |
| 4.2 | Engine states | 031, 091 |
| 5.1 | Capture, buffering, markers, arming | 011, 012, 021 |
| 5.2 | Layout maps | 010, 073 |
| 5.3 | Decision trigger | 012, 014, 026 |
| 5.4 | Decision algorithm | 021, 022, 023, 024, 025, 030, 031, 037, 039, 108, 113, 119, 125 |
| 5.5 | Applying a correction | 013, 015, 017, 026, 071, 073, 098 |
| 5.6 | Undo, manual conversion, hotkeys, onboarding | 027, 028, 029, 072, 074, 094, 097, 105, 106, 109, 115 |
| 5.7 | Typo correction | 080–087 |
| 6 | Focus context, exclusions, profiles | 031, 070, 095, 121 |
| 7 | Language packs, sources, builder | 040–046, 058 |
| 8 | User data | 060, 061, 062, 086, 096 |
| 9 | Privacy and diagnostics | 002, 031, 090, 104 |
| 10 | Feedback and UI | 087, 091–096, 036, 099, 106, 107, 115 |
| 11 | EvalHarness, budgets, test layers | 020, 032, 050–054, 075, 080, 084, 088 |
| 12 | Phase-2 seams | 004 (ports), 040 (section 0x10), 074 (conditional swallow) |
| 13 | macOS readiness | 002, 004 |
| 14 | Distribution | 100–103 |
| 15 | Port interfaces | 004 |
| 16 | Open items | 041 (FST: own DAFSA), 017 (fallback: dropped, ADR-0034), human tasks H5–H7 |

## Human tasks (not agent work)

| ID | Task | Needed before |
|---|---|---|
| H1 | Install the .NET 10 SDK on the dev machine (`winget install Microsoft.DotNet.SDK.10`) | 001 |
| H2 | Push `master` to GitHub; keep Actions enabled | 003 |
| H3 | Cloud environment for `[cloud]` sessions: a setup script that installs the .NET 10 SDK; network access to NuGet and to the data-source hosts pinned in `data/sources/` and `data/eval/corpora/` (hosts listed in `data/sources/README.md` and `docs/eval/CORPORA.md`) | 002 (SDK); 046, 051 (data hosts) |
| H4 | Keyboard layouts on the dev machine: English (US), Russian, Ukrainian; Ukrainian (Enhanced) and Russian (Typewriter) optional | 010, 015 |
| H5 | Legal check of the Lebedev dictionary licence wording (ARCHITECTURE §16) | shipping the ru pack (104) |
| H6 | Optional: ask the dict_uk authors about VESUM | never blocking |
| H7 | SignPath Foundation application after the first release | 103 |
| H8 | Make the CI quality-gate job required for merges (branch protection); since 122 `Quality gate (pair)` too | after 054, after 122 |
| H9 | Apps for manual matrices (Word, Chrome, Firefox, Telegram, VS Code, KeePassXC, a Java app) installed where possible | 016, 098 |

## Ticket template

```markdown
# NNN — Title [cloud|win]

| Field | Value |
|---|---|
| Milestone | Mx — name |
| Environment | `cloud` \| `windows-local` |
| Size | S \| M |
| Status | Todo |
| Blocked by | … |
| Blocks | … |

## Goal
## Scope (In / Out)
## References
## Projects and interfaces
## Acceptance criteria
## Test plan
## Definition of Done (CLAUDE.md)
```
