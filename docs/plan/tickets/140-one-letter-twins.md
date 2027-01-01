# 140 — One letter that is a word of the other Cyrillic language: `ы` → `і`, `э` → `є` [win]

| Field | Value |
|---|---|
| Milestone | M7 — App, UI, onboarding |
| Environment | `win` |
| Size | S |
| Status | Done |
| Blocked by | 137 |
| Blocks | 104 |

## Goal
`ы␣` typed on the Russian layout becomes `і␣`, and `э␣` becomes `є␣`. Wish of the user, 2026-12-30, on what 137 left. It blocks the release (104) by the user's decision: v1 offers all three languages at once.

## Found (2026-12-30, after 137)
- Uk on ru, the documents typed whole on the Russian layout (138): `ы` for `і` stays 362 times and `э` for `є` 324 times, 686 of the 4,042 words left. Ru on uk: `є` for `э` 34 times.
- `ы` and `э` are no words of the ru pack (ADR-0047's list). `є` is one of the uk pack, a common Ukrainian word.
- **Why they stay:** a token of one key is never decided. The gate holds a boundary from 2 printable keys on (`HeldTokenLength`, ADR-0021 as ADR-0049 amends it), and the length rule keeps one letter (ADR-0006). Today such a letter converts only
  with the converted word after it (ADR-0047, ADR-0048).

## Scope
**In:** measure, then an ADR accepted by the user before the code (amends ADR-0006, ADR-0021, ADR-0049):
1. `і` and `є` from ru as listed words of one letter: clean Russian text with `ы`, `э` alone (letters named, `э...` in speech, lists), first in a message and after Russian.
2. The gate holding the boundary after one key: only where the current layout has such a word listed, or for every single letter; what the delay costs (ARCHITECTURE §11.2) and what the watchdog does.
3. Or without the gate: one letter goes with the word after it once that tells the language (139). Compare the two before choosing.

**Out:** `є` → `э`: a common Ukrainian word.

## References
ADR-0006, 0021, 0045, 0047, 0048, 0049, 0078, 0080, 0081; ARCHITECTURE §4, §5.4 steps 2, 9, §11.2; tickets 037, 039, 137, 138, 139.

## Projects and interfaces
`Platform.Windows` (`InputGate`), `Platform.Fake` (`FakeKeyboardSource`), `Core` (`DecisionPolicy`), `data/sources/uk.json`, `LangPackBuilder` and `LanguagePacks` (a listed word of one letter), `EvalHarness`.

## Acceptance criteria
- [x] The measurement: letters won back, changes in clean Russian text, the boundary's delay after one key.
- [x] As the ADR decides: `ы␣` → `і␣`, `э␣` → `є␣`; Russian text with the letters named stays (regression cases on the real packs): once a word that Russian alone has stands before the letter. `буква ы`, `э нет` change, the cost the user accepted.
- [x] If the gate changes: its tests on Windows and the fake gate alike, 50 `flake-rate` runs (`docs/TEST-STABILITY.md` §2).
- [x] The gates pass; no threshold target is loosened.

## Test plan
Core and gate tests first; regression cases; both splits of EvalHarness; `[win]` tests for the gate.

## Definition of Done (CLAUDE.md)
- [x] Acceptance criteria restated, tests listed, task list created
- [x] Tests written first and observed failing for the right reason
- [x] Smallest change that makes them pass
- [x] `dotnet build -warnaserror` and `dotnet test` fully green
- [x] EvalHarness gates
- [x] Self-review against this ticket, ARCHITECTURE and CLAUDE.md; no dead code or untracked TODOs
- [x] Docs updated; commit message references `#140`
- [x] Report: what was done, test counts, deferred items, open questions

## Implementation notes (2027-01-01)
- **ADR-0081, variant R, decided by the user before the code:** at once, unless a word of Russian alone is in the message. The measurement recommended N (nothing): ADR-0080 had won most of it since "Found" was written, 686 letters left → 181. The user was told which Russian text changes.
- **What changed:** uk's `shortWords` hold `і` and `є` from ru, one letter since now. `DecisionPolicy.ListFor` takes one only as a whole token of one key, a capital too; `ScoredToken.IsOneLetter` lets any label of another language than the word's own keep it, inside the scored type, so that the replay
  decides as the engine; a token of one key gets no leading key, typo or moved Space. `OneKeyWords.Of` names the keys, the engine publishes them (`GateArming.OneKeyWords`) with the arming, made anew only for another layout or other settings, and both gates hold a boundary after one such key
  (`PrintableKeyCounter.First`). EvalHarness: `Evaluation.Decided` names the tokens the gate holds, in place of four copies of "2 keys or more". No threshold or weight.
- **The gate holds for the two keys only,** not after every single letter: those are 10.3 % of the Russian words and would be delayed and injected again for nothing.
- **Changed expectations (ADR-0081):** `SourceManifestTests` and `PackRejectionTests`: a listed short word may have one letter (an empty one, a capital, a letter of another alphabet fail as before). Regression `earlier-word/ye-before-shchos`: the same text and layout, but `э` converts by itself
  now, so `щось` ends as `NoAction(Veto)`, not `Applied`; `usi-before-duzhe` still shows ADR-0080 on that layout.

### Measured, before → after (acceptance criterion 1: the table of variants is in the ADR)
| | Gate split | Calibration split |
|---|---|---|
| Left on screen, uk on ru | 1,409 → 1,319 | 1,470 → 1,350 |
| Left on screen, ru on uk | 1,029, unchanged | 1,117, unchanged |
| Raw recall ru→uk, `pair` | 92.07 → 92.70 % | 91.86 → 92.53 % |
| False positives en, ru, uk | 12, 9, 13, unchanged | 17, 9, 9, unchanged |

- The same 2,669 words left as the prototype. Wrong conversions are unchanged; listed short words in clean text 0, the authored sets no false positive. **Regression set** 495 → 512 cases (`one-letter-twins.tsv`, 17 new), 0 failures with both sets. **Golden suite on the real packs:** 20 differences of 285, as before.
- **The delay:** not measured anew. A boundary held without a correction waits 0.3 to 0.5 ms at p50, with one some 5 ms, 24 ms where the text is read (RISKS, 015 and 090); the path after one key is the same.
- `eval calibrate-short`: the replay decides every token of the calibration split as the engine; the act it finds is 20.25, the tie of ADR-0079. The committed 17.5 stays.

### Found on the way
- **English text:** the prototype kept the letter after a Russian word only and never typed English on the Russian layout. There `s` and `"` became `і` and `Є`: 3 → 14 wrong conversions ru→en, inside the gate's limit. The rule now asks for a label of any other language: 3 again, at no cost in the table above.
- **A fault while the keys are looked up** stopped the engine before it armed the gate (`AppHostTests.WhenADecisionFaults_…`, the first full run). It now costs the keys alone and is counted (ADR-0016), with a test in Core.

### Checks
- **Tests:** 6353 on Windows in 11 projects (6299 before), none failed or skipped. 37 cases failed before the code changed.
- **Checked by mutation:** 31 places in two rounds. Eight survived the first: five were code that changed nothing and is gone, the others got tests. One is left: new installed layouts refresh the keys, which the fake platform cannot change.
- **Stability self-check** (`docs/TEST-STABILITY.md` §1): Core, fake platform, packs and EvalHarness: keystrokes on fake time, memory and files, no check applies. `InputGateTests` use the gate harness, no hook. `WindowsInputGateTests.AnArmedBoundaryAfterAOneKeyWord_…`: waits for each event it needs (published is not idle), sends
  its keys through the test window, checks that no key stays down (leave the session as found). **Repeated runs** (§2): Core `OneLetterTwinTests`, `ListedShortWordTests`; Platform.Fake `FakeKeyboardSourceTests`, `PrintableKeyCounterTests`; LangPackBuilder `SourceManifestTests`, `RepositorySourcesTests`; LanguagePacks
  `PackRejectionTests`; EvalHarness `ListedShortWordMetricsTests`: 10 of 10 each, beside each other.
- **Repeated runs on Windows** (§2): [flake-rate run 53153359622](https://github.com/AlexLikholay/lang-switcher/actions/runs/53153359622), `tests/LangSwitcher.Platform.Windows.Tests` with `InputGate` and `PrintableKeyCounter`: 50 `windows-latest` runs, 172 tests each, 0 failures.
- **CI:** [run 53153346271](https://github.com/AlexLikholay/lang-switcher/actions/runs/53153346271) (push) on `25070a7`: all 9 jobs green (both test jobs, packs, the five quality gates, perf gate); 6353 tests in 11 projects on `windows-latest`, 5058 in 8 on `ubuntu-latest`, none failed or skipped.
  Its uk pack is the one in `docs/packs/README.md`; en and ru have the bytes they had.
- **Not checked:** no manual round in a real application.
