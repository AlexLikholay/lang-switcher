# 039 — Safe short words converted on their own [cloud]

| Field | Value |
|---|---|
| Milestone | M7 — App, UI, onboarding |
| Environment | `cloud` |
| Size | M |
| Status | Done |
| Blocked by | 037, 038 |
| Blocks | 104 |

## Goal
A short word on a reviewed list converts on its own (`щл␣` → `ok␣`, `рш␣` → `hi␣`), as the user decided on 2026-12-21:
"at least try the safe variant first". Every other short word stays as ADR-0006 has it.

## Scope
**In**
- A new ADR amending ADR-0006, written first and accepted by the user before code: which words, from what data, under
  what checks.
- The list as pack data (per language, built by `LangPackBuilder` from a reviewed source file), starting from 038's
  candidates as the user approves them.
- The rule: a listed word converts only where the field can be read and the word stands alone (ADR-0045), under a
  threshold set of its own, at least as strict as `normal.verified`; never where the as-typed form is a word of any
  enabled language (ADR-0036).
- Its own FP target and CI gate (proposed: ≤ 1 per 100,000 clean words per language, as for the stricter targets of
  ADR-0023), and recall reported per direction.

**Out:** two-letter words not on the list; one-letter words on their own.

- **From 037 (ADR-0047):** a pack's lexicon keeps only its manifest's `oneLetterWords` (en `a`, `i`; ru `а в и к о с у я`;
  uk `а б в є ж з і й о у я`). ADR-0048: EvalHarness's report lists each short word the pair changed, right or wrong,
  per direction: data for the list.

- **From 038:** `eval short-words` measures each short-word rendering (CONTEXT); `docs/eval/SHORT-WORDS.md` has the
  calibration split's candidates (no word of any pack, no clean occurrence) by what they win back, and the pairs the
  ticket named. `щл` → `OK` (the en pack holds only `OK`) and `рш` → `hi` are candidates but win back little in these
  corpora (36, 20); `lf` → `да` is a candidate too, against the expectation of 038 (no occurrence anywhere). 19 of the 261
  candidates that win something back stand in the gate split's clean text: the gate must hold per word, on the gate
  split. Renderings with a punctuation key (`;t`, `,s`, `b[`) have another as-typed core after segmentation (§5.4 step 1).

## References
ADR-0006, 0012, 0023, 0036, 0045; ARCHITECTURE §5.4 step 2, §7; `docs/eval/SHORT-WORDS.md` (038).

## Projects and interfaces
`Core` (length rule), `LanguagePacks` (a pack section), `LangPackBuilder`, packs, `EvalHarness` (gate), golden suite.

## Acceptance criteria
- [x] The ADR, accepted by the user. ADR-0049 (decisions of the user, 2026-12-21: the measured list, `lf` → `да` kept,
      `ok` added in lower case by the builder, the normal profile and readable fields only; then the gate from 2 keys and
      unproved tokens on the verifier's `Ok`).
- [x] Each listed word converts on its own in its direction (golden cases); an unlisted short word does not. Golden
      `en-ru/yf-listed`, `ru-en/shch-l-listed`, `en-ru/yf-listed-after-a-word`, `en-ru/yf-listed-alone-after-a-click`,
      `forbidden/yf-unlisted`, `forbidden/eshch-listed-for-russian-typed-on-ukrainian`; `ListedShortWordTests` (19).
- [x] A listed word in a field that cannot be read, or joined to other text, stays as typed. Golden
      `forbidden/yf-listed-unreadable` (`ShortWord`), `forbidden/yf-listed-joined-after-a-click` (`VerifyMismatch`),
      `forbidden/yf-listed-strict`.
- [x] The gate holds on the gate split; the other gates unchanged. `eval gate` passed (below): listed short words in clean
      text 0 in every language, corpora and authored sets; FP, wrong-language, recall, typo and regression rows pass.

## Test plan
Core and golden tests on the fake platform; pack builder tests; EvalHarness gate split.

## Definition of Done (CLAUDE.md)
- [x] Acceptance criteria restated, tests listed, task list created
- [x] Tests written first and observed failing for the right reason (each new rule checked by mutation, below; the pair fix
      by `AListedShortWordConvertedOnItsOwn_IsNotTakenAgain_ByTheNextWordsPair` failing first, `на ,ele␣`)
- [x] Smallest change that makes them pass
- [x] `dotnet build -warnaserror` and `dotnet test` fully green: 3,693 tests on Linux in 8 projects (3,614 before)
- [x] EvalHarness gates
- [x] Self-review against this ticket, ARCHITECTURE and CLAUDE.md; no dead code or untracked TODOs
- [x] Docs updated; commit message references `#039`
- [x] Report: what was done, test counts, deferred items, open questions

## Implementation notes (2026-12-21)
- **ADR-0049** (accepted, decisions of the user above). Two things the first draft missed, each the user's decision:
  the gate held a boundary only after 3 printable keys (ADR-0021), so the engine never saw a 2-key token (`HeldTokenLength`
  3 → 2 in `InputGate` and `FakeKeyboardSource`); and an unproved token (first word of a field, after a click) converts on
  the verifier's `Ok` as a long word does, not never.
- **Packs:** `shortWords` in `data/sources/<lang>.json` (`SourceManifest.ShortWords`, checked as the other fields) →
  `PackManifest.ShortWords` (optional when read, `ManifestInvalid` when malformed) → `ILanguageInfo.ShortWords`.
  `PackPipeline.AddShortWords`: a listed word must be a form in some case; one held only in another case is added in lower
  case (en `OK` → `ok`, 129,379 → 129,380 forms), with that form's class (one join key). New SHA-256s in
  `docs/packs/README.md`.
- **Core:** `DecisionPolicy.HasListedCandidate` (normal profile, readable field, not ALL CAPS, a candidate whose lower-cased
  core rendering its pack lists for the current layout's language), `IsListed` in `Judge`, `ThresholdSetId.ShortVerified`
  (`NeedsVerification`), no pair judged after a listed conversion. Thresholds format 4 with `short.verified` (≥
  `normal.verified`). An unlisted short word ends at the length rule as before, without veto or label.
- **Found by the calibration's replay check, fixed:** ADR-0006's pair condition (a), "unconverted", was never checked in
  code: before ADR-0049 a converted token was never short. A converted listed word was taken again by the next word's pair
  where the layout was kept (`yf ,ele␣` with ru and uk both listing `на`: the plan expected `yf ,ele`, found `на ,ele`
  and converted nothing). `Token.IsConverted`, set by `TokenBuffer.MarkPreviousConverted` on `Applied`; `WithPair` refuses it.
- **EvalHarness:** every token of 2 keys or more is decided (`Evaluation.HeldKeys`); `TokenChange.ShortWord`;
  `CleanMetrics.ShortWordConversions`, `BrokenMetrics.ListedShortWords`/`ListedShortWordsCorrected` in `report.json`;
  `eval gate` row *Short-word FP per 100k* (≤ 1 / 100,000, corpora and authored sets) and *Short-word recall %*
  (reported). `Replay` decides `short.verified` tokens with `ReplayParams.Short` (none: nothing, so the main search is
  unchanged); `Calibrator.SearchShort` (`ShortProbe`, `BestPair`'s rule, floor `normal.verified`), run by `calibrate` after
  `pair` and by the new `calibrate-short` alone. Counter expectations of `EvaluationTests` and the reasons of golden
  `forbidden/ns`, `forbidden/yf`, `forbidden/pair-i-am` and regression `one-letter-words/i-am` now count `ShortWord` for
  the 2-key tokens the gate holds (text unchanged).
- **Calibrated** (`calibrate-short`, calibration split, the new packs, the committed thresholds): `short.verified` act
  17.5, margin 30 (the most corrected, then the highest cell): listed words in clean text 0 per language; corrected ru→en
  27,255, uk→en 22,807, en→ru 7,529, uk→ru 1,055, en→uk 4,756, ru→uk 1,788; wrong 3. Other values unchanged (their
  provenance still names the packs they were calibrated on).
- **Gate split** (`eval run --set normal.verified`, the new packs and thresholds; `eval gate` passed): listed short words in
  clean text 0 (en, ru, uk, and authored); FP en 4, ru 5, uk 9 (as in 037); wrong-language ru→en 3 (2), en→ru 14 (15),
  en→uk 16 (15), ru→uk 2; the one wrong listed word is ru→en `ps` typed as `зы` → uk `зі`. Listed words corrected / typed
  wrong: ru→en 28,259 / 28,510, uk→en 23,520 / 23,641, en→ru 6,890 / 6,894, uk→ru 884 / 884, en→uk 4,671 / 4,671, ru→uk
  1,699 / 1,699. Most: `to` 7,750, `of` 6,729, `на` 3,484 (en→ru) and 3,738 (en→uk). Golden suite on the real packs: 25
  differences (22 in 037; the 3 new are fixture cases whose word the real lists hold: `forbidden/yf`, `forbidden/yf-unlisted`,
  `forbidden/eshch-listed-…`). Regression set 0 failures.
- **Checked by mutation** (each failing its test, then reverted): no listed path; no profile, readable-field or ALL CAPS
  condition; no source-language check; the pair after a listed conversion; the normal set for listed words; any candidate
  past the length rule; LanguagePacks `shortWords` not read (15 tests); the builder's validation, `AddShortWords` and the
  manifest's list (12); EvalHarness's clean count, listed count, replay set and gate row.
- **Stability self-check** (`docs/TEST-STABILITY.md` §1): the new tests read in-memory lexicons and packs, replay keystrokes
  on fake time or write temporary files; no thread, timer, wall clock or session state of their own: no check applies.
  `InputGateTests` (Windows) use the gate harness, no hook. **Repeated runs** (§2): Core `ListedShortWordTests`,
  `RetroactivePairTests`, `GoldenSuiteTests`, `ThresholdsTests`; LanguagePacks `PackRejectionTests`, `PackRoundTripTests`,
  `PackLexiconProviderTests`; LangPackBuilder `SourceManifestTests`, `PackPipelineTests`, `RepositorySourcesTests`;
  EvalHarness `ListedShortWordMetricsTests`, `QualityGateTests`, `CliTests`, `EvaluationTests`; Platform.Fake
  `FakeKeyboardSourceTests`: 10 of 10 each with the xUnit v3 in-process runner, another test project running beside them.
  `InputGateTests`, `InputGateHotkeyTests` and `InputGateResetTests` 118 of 118 on Linux with the in-process runner. The
  first CI run (`899be83`) found two more Windows tests written for 3 keys (`InputGateResetTests.TheUsersLayoutSwitch_…`,
  `WindowsInputGateTests.AnArmedBoundaryAfterTwoPrintableKeys_…`): each now types one key fewer, keeping what it checks
  (a boundary under the threshold passes).
- **Repeated runs on Windows** (§2): [flake-rate run 50912199816](https://github.com/AlexLikholay/lang-switcher/actions/runs/50912199816)
  on `c0cd870`, `tests/LangSwitcher.Platform.Windows.Tests` with `FullyQualifiedName~InputGate`: 50 `windows-latest` runs,
  127 tests each, 0 failures.
- **CI:** [run 50912187007](https://github.com/AlexLikholay/lang-switcher/actions/runs/50912187007) (push) on `c0cd870`: all 9
  jobs green (both test jobs, packs, the five quality gates, perf gate); on `windows-latest` 4706 tests in 11 projects, on
  `ubuntu-latest` 3693 in 8, none failed or skipped.
- **Open for later tickets:** 104 (`From 039`).
