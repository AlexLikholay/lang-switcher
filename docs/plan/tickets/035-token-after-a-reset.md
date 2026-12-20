# 035 — A token is converted only where it stands alone [win]

| Field | Value |
|---|---|
| Milestone | M7 — App, UI, onboarding |
| Environment | `windows-local` |
| Size | S |
| Status | Done |
| Blocked by | 021, 033, 071 |
| Blocks | 098 |

## Goal
A word typed right against other text after a click, a caret key, Delete, a shortcut or a focus change is never converted
(`config`, click, `ghbdtn␣` gives `configпривет␣` today).

## Scope
**In**
- ADR-0045: every automatic conversion in a readable field asks that the text stands alone; an unproved token converts on
  `Ok` only.
- The token buffer tells whether a token is proved.

**Out:** undo, manual conversion, accepted hints, selection conversion; punctuation as a proof.

## References
ADR-0045; ADR-0008, 0024, 0043; ARCHITECTURE §5.1, §5.4, §5.5 step 2; CONTEXT: incomplete token, buffer reset trigger.

## Projects and interfaces
`Core` (`TokenBuffer`, `Token`, `Engine`, `DecisionPolicy`'s pair), `Core.Tests`, golden suite; an E2E test. No port changes.

## Acceptance criteria
- [x] After each reset trigger and after a focus change, keys joined to other text stay as typed; the same word standing alone converts. `CaretPlacedTests.KeysJoinedToTextTheBufferNeverSaw_StayAsTyped` (11), `AWordThatStandsAlone_IsConverted` (11), `ATokenAtTheStartOfTheText_IsConverted`; golden `forbidden/ghbdtn-joined-after-a-click`, `en-ru/ghbdtn-alone-after-a-click`.
- [x] Text the application completed itself on Tab or Enter: keys joined to it stay as typed. `KeysJoinedToAWordTheApplicationCompleted_StayAsTyped` (2).
- [x] After a bracket already there the word stays as typed; `(ghbdtn␣` typed whole converts. `ABracket_IsNoProof_UnlessItWasTypedWithTheWord` (2); 2 golden cases.
- [x] Where the text cannot be read, or verification gives no answer, the first word after a trigger stays as typed and the next one converts. `WhereTheTextCannotBeRead_TheFirstWordStaysAsTyped_AndTheNextIsConverted` (11), `WhereVerificationGivesNoAnswer_TheUnverifiedSetConvertsAProvedTokenOnly` (2). A word typed in place of an unproved one stays as typed too: `…_AWordTypedInPlaceOfAnUnprovedOne_IsUnprovedToo`.
- [x] The user's layout switch between tokens costs no correction. `…_ButTheUsersLayoutSwitchDoesNot` (2), `…_TheLayoutSwitchAfterAClick_ProvesNothing`.
- [x] An unproved token can still be converted manually and still gives hints and labels. `AnUnprovedToken_CanBeConvertedManually`, `…_GivesHintsAndLabels`.
- [x] A retroactive pair whose short word joins other text changes neither that text nor the short word. `APairWhoseShortWordJoinsOtherText_ChangesNothing` and 3 more.
- [x] On Windows, in a real control: the join after a click stays as typed, a word standing alone converts. `AppHostTests.AWordTypedAfterAClick_IsCorrected_OnlyWhereItStandsAlone`.
- [x] EvalHarness gates green, thresholds unchanged. CI below; `data/thresholds/thresholds.json` untouched.

## Test plan
Core tests on the fake platform, golden and forbidden cases, `RequiresDesktop` E2E tests; repeated runs per
`docs/TEST-STABILITY.md` §2.

## Definition of Done (CLAUDE.md)
- [x] Acceptance criteria restated, tests listed, task list created
- [x] Tests written first and observed failing for the right reason
- [x] Smallest change that makes them pass
- [x] `dotnet build -warnaserror` and `dotnet test` fully green on Windows incl. `RequiresDesktop`
- [x] EvalHarness gates
- [x] Self-review against this ticket, ARCHITECTURE and CLAUDE.md; no dead code or untracked TODOs
- [x] Docs updated; commit message references `#035`
- [x] Report: what was done, test counts, deferred items, open questions

## Implementation notes (2026-12-20)
- **Decisions of the user (2026-12-20):** ADR-0045: every token is asked about where the text can be read, not only the first; punctuation is no proof; in a field that cannot be read an unproved token stays as typed.
- **Reproduced first:** `configпривет` after all 11 triggers on the fake platform, a focus change included, which ADR-0043 had not named.
- **Design:** `Token.IsUnproved`, kept by `TokenBuffer` (set by a reset and at the start, cleared by a boundary, inherited by a token typed in place of a deleted one); `Engine.ConvertAsync` always asks `WordBeforeCaretIsAsync`; `DecisionPolicy.WithPair` leaves an unproved short word alone where the text cannot be read. No port changed.
- **Changed expectations of older tests,** each by ADR-0045: 13 tests of Core, 5 golden cases and the regression case `user-words/asdfjkl-unreadable` converted the first word of a field that cannot be read. They now type a Space first, which proves the word's place, and assert what they did. Five more that expect no action got the Space too, so that they still pass for their own reason.
- **Measured** (gate split, CI's reports against `master`'s of [50626708061](https://github.com/AlexLikholay/lang-switcher/actions/runs/50626708061)): `normal.verified`, `strict.verified` and `pair` unchanged; the `unverified` sets, reported only, as in ADR-0045's consequences.
- **Tests:** Core.Tests 1746 (+59), E2E.Tests 37 (+1), the others as before; 4412 in 11 projects, none failed or skipped, on the dev machine.
- **Checked by mutations:** 15 in Core, each reverted. Three survived at first: two got better tests, one showed a copy nothing read, which is removed.
- **Stability self-check** (`docs/TEST-STABILITY.md` §1): *leave the session as found*: the E2E test uses the session's own window and layouts; *failures name their cause*: it fails with the session's state; *cold first paths*: the session's warm-up. The others do not apply: the Core tests run on fake time.
- **Repeated runs** (§2): Core.Tests 10 of 10 locally beside LangPackBuilder.Tests; `AppHostTests` 50 of 50 on `windows-latest` at `b6c1e8f` ([50631197192](https://github.com/AlexLikholay/lang-switcher/actions/runs/50631197192)).
- **CI:** [run 50633076431](https://github.com/AlexLikholay/lang-switcher/actions/runs/50633076431) (push) on `407a56e`: all 9 jobs green (both test jobs, packs, five quality gates, perf gate); on `windows-latest` 4412 tests in 11 projects, on `ubuntu-latest` 3506 in 8, none failed or skipped. The first run, [50631197941](https://github.com/AlexLikholay/lang-switcher/actions/runs/50631197941) on `b6c1e8f`, failed on the regression case above alone.
- **Open:** text an application puts before the caret without white space (an emoji, a mention, a zero-width character) keeps the next word as typed: 098 checks how often.
