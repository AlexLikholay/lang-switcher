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
- **`zr`, reproduced: a short word typed right after a deletion takes no part in the pair.** One Backspace past the start of the token
  before it is enough: `⌫zr cghfdb␣`, a corrected text deleted and typed again, or `hello world␣` deleted first all give
  `zr справи␣`; on a new line it is `як справи␣`. Trying phrases on one line does this every time. Probably ADR-0043's stricter rule
  for a token after a Backspace; confirm it in the code. It is no matter of Ukrainian.
- `Zr cghfdb␣` with a capital keeps `Zr` in any field (112); `zr` keeps where the pair is off (its default).
- **`lj,hbq день␣`, not reproduced in a field that can be read,** deletions before it included. It comes out where the word is the first
  one of a field that cannot be read (ADR-0045 §3), or joins other text. The round's log speaks against the first: no
  `NoActionReason.VerifyUnavailable` in the whole round. It has `NoActionReason.Incomplete` in most periods.
- **Not known:** the application, what stood before the word, and whether the pair was on.
- Phrases that do fail elsewhere: `,elm kfcrf␣` → `,elm ласка␣` (`будь`), `djyf d itwtyne␣` → `вона d itwtyne␣` (a mistyped form, no
  dictionary word: check the phrase before using it).

## Scope
**In**
- Reproduce `lj,hbq` with the user: the application, what stood before the word, and the content-free counters after it.
- A short word typed after a deletion: ask the user whether the verifier's `Ok` for the pair as a whole is proof enough for it, as it is for
  a long word; this amends ADR-0043 or ADR-0045 with a new ADR.
- If the field could not be read or was read too late: which applications, how often at a first word, and whether an empty field can
  prove that the word stands alone. Changing ADR-0045 needs a new ADR and the user's decision.
- `xb␣` → `чи␣` failed once and then worked in the round (point 1.3): check a cold first reading as its cause.
- **Chat phrases in evaluation:** a set of everyday phrases per language (greetings, thanks, questions, short replies) typed in each wrong
  layout, first words included, whose recall the report shows. The corpora are encyclopaedia, treebank and Tatoeba text; 038 already
  noted that chat words win back little there. Authored phrases, or a source without NC or ND terms (ADR-0018, ADR-0023).
- From its misses decide on data: words or frequencies the packs lack (`data/sources`), or rules.

**Out:** capitals and English abbreviations (112), several short words (113).

## References
ADR-0018, 0023, 0032, 0037, 0043, 0045, 0049; ARCHITECTURE §5.5, §11.1; `docs/eval/CORPORA.md`; tickets 035, 051, 056, 071, 098.

## Projects and interfaces
`EvalHarness`, `data/eval/`, possibly `Core`, `Platform.Windows` (`WindowsTextVerifier`) and the packs.

## Acceptance criteria
- [ ] The cause of `lj,hbq` is named with its reproduction, or the notes say what was tried.
- [ ] `zr cghfdb␣` typed again after a deletion converts as the user decides, and stays where the keys may join other text.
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
