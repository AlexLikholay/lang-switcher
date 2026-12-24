# ADR-0067: A comma or semicolon key right before a word may be its first letter

Status: Accepted · 2026-12-24 (ticket 119; decisions of the user on the measurement below: variant C, then the guard of decision 3) · Amends ADR-0005, ADR-0006, ADR-0036;
ARCHITECTURE §5.4 steps 1, 2, 4, 5

## Context
On US the key of `б` types `,`, with Shift `<`; the key of `ж` types `;`, with Shift `:`. Segmentation splits it off, and the rules on the as-typed text judge the rest: `,elm` (`будь`) is
kept for the English word `elm`, `,sk` (`был`) and `,ed` (`був`) for their 2 characters. Words whose rest is long and no word (`,skj`, `было`) convert already.

A token starts after white space, so a comma that is its first key stands where English has none: about 13 such tokens in 556,548 clean English words, most of them slips
(`,they`, `,i`). That says little of a chat where people type `word ,the`, so the rule was also tried on every English word of the corpora with the key before it, on every pair of letters, on
HTML's tags and on vim's commands.

## Decision
1. **The rule.** Where the length rule, the veto or ADR-0036 keeps a token whose first key types `,`, `<`, `;` or `:` right before the as-typed core (the *leading letter key*), a candidate of another
   script that types a letter with it is judged by its own keys, that one included: `,elm` is no English word and has 4 characters.
2. **The rest still weighs.** The as-typed text scores as the best of its readings, with the key (`,the`) and without it (`the`, in every enabled language that has it), the context
   prior included. So `,the` stays and never becomes `беру`, and `,ed` becomes `був` after Ukrainian, not after English nor first in a message.
3. **The set** is `normal.verified`. After a key typed with Shift a rest of 1–2 characters needs a blocked word's (ADR-0066: act 17.5, `normal.verified`'s margin): `<br` (`Бик`, 14.1) and `<th` (`Бер`, 13.5)
   are HTML tags and stay, `<sk` (`Был`) has 26.
4. **The case:** `,The` stays. `бЕру` is no word anyone types.
5. **The conditions of ADR-0066:** normal profile, the text can be read, not in ALL CAPS, the rest no word of a user lexicon, no user-lexicon boost for the text. Exceptions, tie-break,
   twins and verification hold as for any token; the short words before it join the pair. A token that stays keeps its reason and label.

The quote (`'nj` for `это`), brackets, a second punctuation key before the word and punctuation after it stay as they are. No weight, threshold or limit of a gate changes.

## Measurement before acceptance
Prototypes, set `pair`, committed thresholds, gate split, only the documents that have one of the words concerned. "More" is broken tokens corrected beyond today's; false positives do not change.

| Variant | en→ru more | en→uk more | What it changes in English text |
|---|---|---|---|
| M: `,` only, 17.5 where the rest is a word | 57 | 249 | rare abbreviations |
| A: `,` only, `normal.verified` | 76 | 774 | 11 rare rests first in a field, 4 after an English word (below) |
| S: `,` and `<`, a short rest after `<` with 17.5 | 87 | 956 | A, and `<elm` and 4 abbreviations |
| B: `<` with `normal.verified` too | 88 | 960 | S, and the tags `<br`, `<th` |
| C: B, and `;`, `:` (chosen by the user) | 141 | 966 | B, and vim's `:bd`, `:le`, `:ty`, `:th` |
| N0: A, but the rest does not weigh | 94 | 1,018 | **`,the`, `,then`, `,her`, `,here`, `,fire`, `,fine`, `,eye`** … |

- A's 11: `elm`, `ty`, `th`, `el`, `ev`, `bn`, `bd`, `bc`, `fp`, `fi`, `hh`; after an English word `ev`, `bn`, `bd`, `fp`. `;` adds `bd`, `le`, `ty`, `th`, `lb`, `ez`, after an English word `bd`, `le`.
- **`<br` was found after the choice of C,** by a regression case: the English corpora do not have it in lower case. The user then added the guard (decision 3).
- A bracket or quote before the key (`(,sk`) would add 2 and 3 tokens: left out.

**As implemented** (C with the guard), the whole gate split: `pair` en→ru 143 more, en→uk 962 (raw recall 91.49 → 91.54 %, 94.77 → 95.18 %); `normal.verified` 1,184 and 1,048 (75.84 → 76.31 %,
76.50 → 76.94 %). False positives en 5, ru 5, uk 9 as before (4, 5, 9 with `normal.verified`), none in the authored sets. Wrong conversions en→uk 16 → 17, the other directions as before.

## Consequences
- `,elm kfcrf␣` → `будь ласка␣`, `<elm kfcrf␣` → `Будь ласка␣`, `,sk␣` → `был␣`, `,tp␣` → `без␣`, `;bd␣` → `жив␣`.
- **`,ed␣` first in a field, or after English, stays `,ed␣`;** after a Ukrainian word it is `був␣`. `ed` is a frequent form of the English lexicon.
- **One wrong conversion more:** the Ukrainian name `Біл` (`<sk`) first in a message becomes the far more frequent `Был`.
- **Known cost:** vim's `:bd␣` first in a line becomes `Жив␣` wherever the text can be read; a stray comma before `elm` or an abbreviation of the list changes it. The way out is an undo.
- `,fps` (`базы`, `базі`) stays while both languages are enabled.
- EvalHarness's correctable tokens (ADR-0023) leave these words out, as those of ADR-0049 and ADR-0066: only raw recall shows the gain.

## Alternatives
- **N0,** the ticket's first wording ("judged by its own keys" alone): wins `був` everywhere, turns `word ,the` into `word беру`.
- **M:** ADR-0066's act for `elm` and `ed`; `був` never reaches it.
- **A not-word or a list** (`elm`, `ed` out of the pack, `был` as a listed word): by hand again, and `elm`, `ed` are used.
