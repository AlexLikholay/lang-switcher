# 114 — Ukrainian greetings at the start, and chat phrases in evaluation [win]

| Field | Value |
|---|---|
| Milestone | M7 — App, UI, onboarding |
| Environment | `windows-local` |
| Size | M |
| Status | Todo |
| Blocked by | 039, 071, 108 |
| Blocks | — |

## Goal
Common phrases convert at the start of a message, in Ukrainian first: `lj,hbq ltym␣` → `добрий день␣`, `zr cghfdb␣` → `як справи␣`.
In the manual round of 2026-12-23 the user got `lj,hbq день` and an unconverted `zr`, and asked whether the dictionaries need a sample
of spoken or chat phrases.

## Found so far (2026-12-23, replayed by EvalHarness on the real packs)
- **The dictionary has the words.** In a field that can be read both phrases convert (`zr` with the pair on): at the start, after English,
  Russian or Ukrainian words, after Enter and after a click. So do `привіт`, `дякую`, `доброго ранку`, `до побачення`, `що робиш`,
  `все добре`.
- **The first word of a field that cannot be read stays as typed** (ADR-0045 §3) and gives exactly the user's result:
  `lj,hbq день␣`, `zr справи␣`, and `ghbdsn␣`, `ghbdtn␣` alone stay too. It is no matter of Ukrainian. After a word, a Space or Enter
  it converts.
- `Zr cghfdb␣` with a capital keeps `Zr` in any field (112); `zr` keeps where the pair is off (its default).
- **Not known:** in which application the user typed, and whether its field could be read. The round's log up to 13:13 UTC has no
  `NoActionReason.VerifyUnavailable`, but `VerificationDiagnostic.DeadlinePassed` 42 times in its last three periods, so the cause is a
  hypothesis until reproduced.
- Phrases that do fail elsewhere: `,elm kfcrf␣` → `,elm ласка␣` (`будь`), `djyf d itwtyne␣` → `вона d itwtyne␣` (a mistyped form, no
  dictionary word: check the phrase before using it).

## Scope
**In**
- Reproduce with the user: the application, the setting of the pair, and the content-free counters after it. Then name the cause.
- If the field could not be read or was read too late: which applications, how often at a first word, and whether an empty field can
  prove that the word stands alone. Changing ADR-0045 needs a new ADR and the user's decision.
- `xb␣` → `чи␣` failed once and then worked in the round (point 1.3): check a cold first reading as its cause.
- **Chat phrases in evaluation:** a set of everyday phrases per language (greetings, thanks, questions, short replies) typed in each wrong
  layout, first words included, whose recall the report shows. The corpora are encyclopaedia, treebank and Tatoeba text; 038 already
  noted that chat words win back little there. Authored phrases, or a source without NC or ND terms (ADR-0018, ADR-0023).
- From its misses decide on data: words or frequencies the packs lack (`data/sources`), or rules.

**Out:** capitals and English abbreviations (112), several short words (113).

## References
ADR-0018, 0023, 0032, 0037, 0045, 0049; ARCHITECTURE §5.5, §11.1; `docs/eval/CORPORA.md`; tickets 035, 051, 056, 071, 098.

## Projects and interfaces
`EvalHarness`, `data/eval/`, possibly `Core`, `Platform.Windows` (`WindowsTextVerifier`) and the packs.

## Acceptance criteria
- [ ] The cause of the user's two cases is named with its reproduction, or the notes say what was tried.
- [ ] The phrase set exists for en, ru and uk with its licence, and the report shows recall per direction, first words apart.
- [ ] Every miss of the set has a cause; those fixed here have a regression case, the others a ticket or a reason.
- [ ] The gates pass; no threshold is loosened.

## Test plan
EvalHarness tests of the new set; regression cases on the real packs; a manual round in the application found; Windows tests, with
repeated runs per `docs/TEST-STABILITY.md` §2, if the verifier changes.

## Definition of Done (CLAUDE.md)
- [ ] Acceptance criteria restated, tests listed, task list created
- [ ] Tests written first and observed failing for the right reason
- [ ] Smallest change that makes them pass
- [ ] `dotnet build -warnaserror` and `dotnet test` fully green on Windows incl. `RequiresDesktop`
- [ ] EvalHarness gates
- [ ] Self-review against this ticket, ARCHITECTURE and CLAUDE.md; no dead code or untracked TODOs
- [ ] Docs updated; commit message references `#114`
- [ ] Report: what was done, test counts, deferred items, open questions
