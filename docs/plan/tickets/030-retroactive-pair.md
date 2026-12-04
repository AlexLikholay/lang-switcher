# 030 — Retroactive pair correction [cloud]

| Field | Value |
|---|---|
| Milestone | M2 — Core on the fake platform + golden pairs |
| Environment | `cloud` |
| Size | S |
| Status | Done |
| Blocked by | 024, 026 |
| Blocks | 032 |

## Goal
The optional (off by default) pair rule of ADR-0006: when a long word is corrected, the immediately preceding short word may be corrected in the same direction.

## Scope
**In** — conditions (a)–(e) of ADR-0006; the dedicated `pair` threshold set; one replacement plan covering the short token, its boundary and the long token; the setting is read from engine settings (default off).

- **From 021:** `TokenBuffer.Previous` is the token the last word boundary ended, with that boundary's kind, kept only while keys of the current token follow it: a reset trigger, another boundary, or a Backspace with no key of the current token to take back (it deletes the boundary) drop or replace it, which covers "a single boundary, no edits or resets in between" between the tokens (ADR-0006). The engine ends the token at the held boundary before it decides, so read the previous token before that. An incomplete previous token (`Token.IsIncomplete`) is no candidate for the pair.
- **From 023:** the length rule judges both cores, so a three-letter word with an ambiguous edge key is a short word too (`'nj` for `это`, `,sk` for `был`; ARCHITECTURE §5.4 step 2, decision of 2026-12-02): recall this rule may win back.
- **From 024:** `Thresholds.Pair` (Core) holds the committed `pair` set, required, positive and finite, but not ordered against the other sets (the validation rules of 024 do not name it); nothing reads it yet. `Scorer` scores a word in a language as the text candidates are scored.
- **From 026:** only an applied correction updates the context history and the journal; a `Partial` injection makes the buffer forget its previous token, so a retroactive pair never reaches across it. `Decision.Convert` names the threshold set that decided (`ThresholdSet`); `Unavailable` verification aborts a conversion only where a verified set decided.
- **From 027:** after an undo the buffer keeps the as-typed token as its previous token, with its Space (decision of 2026-12-04); the exceptions the undo recorded (every language of the text's layouts) make the policy refuse converting it again, so a retroactive step must go through the policy's exception check for it.
- **From 028:** a token converted manually carries `Token.IsManual` (also once it is the previous token): the pair rule must leave it alone, as the policy does (`NoAction(ManuallyConverted)`). `Token.IsLabelled` says whether its language is already the newest label of the context history.

**Out:** settings UI (093).

## References
ARCHITECTURE §5.4 step 9; ADR-0006, ADR-0023; CONTEXT: short word, retroactive pair correction.

## Projects and interfaces
`Core` (pair rule), `Core.Tests` on `Platform.Fake`.

## Acceptance criteria
- [x] Setting off (default): `yt ,ele␣` → only `,ele` → `буду` is corrected; `yt` stays.
- [x] Setting on: `yt ,ele␣` → `не буду␣` with one plan.
- [x] Not applied when: an edit or reset happened between the tokens; the short word's as-typed form is a valid source word (`on`); its target rendering is not a lexicon word; the `pair` threshold is not met.
- [x] Never applied to a short token separated by Enter or Tab.

## Test plan
Replayed streams on the fake platform with fixture lexicons; golden pairs above.

## Definition of Done (CLAUDE.md)
- [x] Acceptance criteria restated, tests listed, task list created
- [x] Tests written first and observed failing for the right reason (9 of the 29 first `RetroactivePairTests` failed against stubs that compiled: the setting and the policy's parameters existed, the rule did not; 8 expected a pair and got only the long word converted, the undo test expected two exceptions and got one; the ninth, a long previous word, failed on its own fixture, which was fixed; the 20 that expect nothing of the pair passed, as they should)
- [x] Smallest change that makes them pass
- [x] `dotnet build -warnaserror` and `dotnet test` fully green (no skipped tests): 1555 tests on Linux in 8 projects
- [x] EvalHarness gates: n/a (EvalHarness arrives in 050)
- [x] Self-review against this ticket, ARCHITECTURE and CLAUDE.md; no dead code or untracked TODOs
- [x] Docs updated (ARCHITECTURE §5.4 step 9; CONTEXT: retroactive pair correction, engine settings; tickets 032, 090, 093; ROADMAP board); commit message references `#030`
- [x] Report: what was done, test counts, deferred items, open questions

## Implementation notes (2026-12-04)
- **Read from the docs, not decided anew** (the safer reading where they say less):
  - *The short word* is the buffer's previous token before the held boundary ends the converted token (From 021): complete, not converted manually, ended at a Space, its as-typed core at most 2 characters (so `,sk` → `был` qualifies, From 023), and no word of the current language by the veto's test (lexicon at `minVetoFreq` or more, or user lexicon; ADR-0023's "valid word").
  - *(c) "a lexicon word"* is read as eligibility (CONTEXT: eligible candidate): the target language's pack lexicon at any frequency, or its user lexicon, which "boosts conversion to that language". The short word's rendering must also pass the token filter, no exception may forbid its core keys to the target language (From 027), and its core keys rendered in the current layout must be no word of the current language, as for a token.
  - *Same direction:* the conversion must name its target language; where it names none (`nfr` → `так` with ru and uk at session start) the pair is not applied. The short word must render as one text in every layout the conversion left (its target layout, else its text's layouts of the target language).
  - *(e):* Evidence = the short text's score in the target language less the as-typed text's (scored as a token's, step 6); Margin = its score less every other eligible text's of the short word (another language's, +∞ with none). Both against the `pair` set; a score that is not a number fails them.
  - *One plan:* `Backspaces` = short as-typed + 1 + the token's, `Text` = `<short text> <token text>`, `ExpectedText` = `<short as-typed> <token as-typed>`, the token's boundary and target layout. The conversion keeps the token's threshold set (verification as before), records one context-history label and one journal entry (its as-typed and text are both words with the Space); the last word is the token.
  - *Undo* (From 027): the journal entry's texts make the undo restore both words; the short word's exceptions (its core keys to each language of its text's layouts) are recorded with the token's.
- **Design** (Core): `EngineSettings` (public record, `RetroactivePairCorrection`, `Default`), an optional last parameter of the 13-argument `Engine` constructor (the other two use the defaults); internal `RetroactivePair` (`TokenText`, `UndoExceptions`) on `Decision.Convert.Pair`, with `Decision.Convert.TokenText`; `DecisionPolicy` takes the setting and `Decide` an optional `previous` token; private `DecisionPolicy.WithPair`. The engine copies the previous token only while the setting is on.
- **Tests:** Core.Tests 820 (31 more: `RetroactivePairTests`). The solution has 1555 tests on Linux.
- **Checked:** 15 mutations, each reverted: removing the Space-boundary, manual, short-word, veto, token-filter, `T_act`, `T_margin`, target-language, dead-key/incomplete and undo-exception guards each fails the test meant for it; the veto and short-word mutations survived at first and got tests of their own (`it.`, a long word left as typed). An explicit `IsIncomplete` guard was dropped as dead: `Token.IsAutoConvertibleIn` already refuses an incomplete token.
- **Known limitations** (each owned by the ticket named): the toggle in the settings UI and applying it live (093); passing the stored settings (090); real-pack and calibrated `pair` thresholds (050, 052).
- **CI:** [run 47362267654](https://github.com/AlexLikholay/lang-switcher/actions/runs/47362267654) (push) on `183e4d6`: both jobs green (Linux 76 s, Windows 123 s); on `ubuntu-latest` 1555 tests in 8 projects, on `windows-latest` 1987 in 11 (Core.Tests 820 on both), none failed or skipped.
- **Open for later tickets** (also noted in those tickets): 032, 090, 093.
