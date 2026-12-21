# 039 — Safe short words converted on their own [cloud]

| Field | Value |
|---|---|
| Milestone | M7 — App, UI, onboarding |
| Environment | `cloud` |
| Size | M |
| Status | Todo |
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
- [ ] The ADR, accepted by the user.
- [ ] Each listed word converts on its own in its direction (golden cases); an unlisted short word does not.
- [ ] A listed word in a field that cannot be read, or joined to other text, stays as typed.
- [ ] The gate holds on the gate split; the other gates unchanged.

## Test plan
Core and golden tests on the fake platform; pack builder tests; EvalHarness gate split.

## Definition of Done (CLAUDE.md)
- [ ] Acceptance criteria restated, tests listed, task list created
- [ ] Tests written first and observed failing for the right reason
- [ ] Smallest change that makes them pass
- [ ] `dotnet build -warnaserror` and `dotnet test` fully green
- [ ] EvalHarness gates
- [ ] Self-review against this ticket, ARCHITECTURE and CLAUDE.md; no dead code or untracked TODOs
- [ ] Docs updated; commit message references `#039`
- [ ] Report: what was done, test counts, deferred items, open questions
