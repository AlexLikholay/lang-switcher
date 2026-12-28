# ADR-0035: Typo correction

Status: Accepted · 2026-12-08 (planning interview, user decisions) · Amended by ADR-0077 · Amends ADR-0012, ADR-0014, ADR-0023, ADR-0025,
ADR-0027; ARCHITECTURE §1.2, §5.7 (new), §6, §7, §8, §9, §10, §11

## Context
v1 fixes words typed in the wrong layout, and only into dictionary words (ADR-0005). A word that is also misspelt
stays as typed: `gbhdtn` renders `пирвет` in Russian, which no lexicon has, so nothing converts. A misspelling in the
right layout (`пирвет` typed in Russian) is not considered at all. The user wants both fixed in v1.0, on the governing
principle: a false positive is far worse than a missed correction, and when unsure the engine does nothing.

The risks:
- **Ambiguity.** A misspelling can be one edit away from several word forms. Inflected ru/uk forms are dense.
- **Real-word errors.** A misspelling can itself be a word (`кот`/`кит`). It must never be touched.
- **Valid words the lexicon lacks** (names, slang, terms, neologisms) look like misspellings. This is the main source
  of false positives.
- **Combined uncertainty** when both the layout and a letter are wrong.
- **Latency:** the decision stays under 5 ms p99.

Inflection itself is not the problem: the lexicons are full lists of word forms expanded at build time (ADR-0012).

## Decision

### Scope
- **Two cases, both in v1:**
  - a *typo correction* in the current layout (`пирвет` typed in Russian → `привет`);
  - a *combined correction*: another layout's rendering plus one edit (`gbhdtn` on US → `привет`).
- **Every language with a pack** (en, ru, uk now). Nothing in the engine is language-specific: what a language needs
  comes from its pack (alphabet, spelling variants) and from the layout maps (key positions). A new language gets the
  feature with its pack.
- **One edit** (Damerau–Levenshtein distance 1, Unicode scalars): one letter substituted, one left out, one extra, or
  two neighbouring letters swapped. Two edits are out of v1.
- **Dictionary-only targets** (ADR-0005 unchanged): a *typo candidate* is a word form of the lexicon or the user lexicon.

### Hard rules (no typo candidate when any holds)
- The as-typed core has fewer than **5** letters.
- The as-typed core is a word of **any** enabled language (lexicon at any frequency or user lexicon). This extends the
  veto of ADR-0005: a Ukrainian word typed on a Russian layout must not be "corrected" into a Russian word.
- A candidate layout types an eligible word without edits. An exact conversion is never replaced by a typo candidate.
- The first letter would change. A swap of the first two letters counts as changing it.
- The core starts with a capital letter and is not at a known sentence start. A known sentence start is a previous
  token ending in `.`, `!`, `?` or `…`, or one ended by Enter. Elsewhere it is probably a name.
- The edit only exchanges *spelling variants* of the language: `е`/`ё` (ru), `г`/`ґ` (uk), the apostrophe forms. A
  variant is never a typo, and the engine never adds `ё` or `ґ` the user did not type.
- The token filter, the length rule, dead keys, incomplete tokens and the engine states apply as for any conversion.
- **Privacy rule:** a typo hint or a typo correction only where the focus has positive evidence of no password field
  (`NotPassword`), even where the app profile allows an unknown status. A hint shows text on screen.
- A *typo exception* for the as-typed word (below).

### Case
The case pattern of the as-typed core is kept (lower, Title, UPPER): `ПИРВЕТ` → `ПРИВЕТ`. ALL CAPS decides with the
unverified sets, as it does for layout conversion.

### Modes (a setting; default *hint*)
| Mode | At the word boundary | By hotkey |
|---|---|---|
| `off` | nothing | the cycle has no typo candidates |
| `hotkey` | nothing shown | the cycle starts with typo candidates |
| `hint` (default) | a *typo hint* when the `typo.hint` set is met | the hint's text first in the cycle |
| `auto` | a correction when the `typo.auto` set is met, else a hint when `typo.hint` is met | as `hint` |

- An **app profile** may limit the mode per application: `typo: hint` or `typo: off`. A profile in `strict` mode
  allows hints only.
- `Paused` shows no hints and corrects nothing automatically. The hotkey works as manual conversion does.

### The typo hint
- Shown in the **tray**: the icon changes, and its tooltip shows `as-typed → suggestion`. A setting, *hide hint text*,
  keeps the text out of the tooltip (for screen sharing). No overlay near the caret: that stays phase 2 (ADR-0019).
- A hint belongs to the *last word* while it can still be replaced: the current token, or the previous token ended by
  Space (ADR-0025). After Enter or Tab there is no hint.
- It ends when the next token's first key is typed, on any buffer reset trigger (a mouse click, a focus change), when
  accepted, or when its word is changed by Backspace.
- An **ignored hint** ended with its word still on screen as typed, because the next token began. Three ignored hints
  for the same word (language, lower-cased form) record a typo exception (source `ignored`). The counters live in
  memory only (ADR-0027), so they start again after a restart. Nothing is added to the user lexicon automatically: a
  user-lexicon word also blocks layout conversion of its keys. The user adds it with one button.

### The hotkey
- **Default:** the manual-conversion hotkey (double Right Ctrl, ADR-0014). The *conversion cycle* (ADR-0025) gets the
  typo texts:
  - with a hint, the hint's text comes first;
  - then the layout texts and the typo texts by score, at most 3 typo texts;
  - then the original.

  Example: `gbhdtn` → `привет` → `пирвет` → `gbhdtn`.
- **Optional:** a separate *accept typo fix* hotkey (unassigned by default). It types the hint's text and does nothing
  without a hint.
- Manual rules apply: no thresholds, the user's intent is explicit. The hard rules still apply to the typo texts,
  except the case rule: dictionary targets, one edit, the first letter, spelling variants, and `NotPassword`.

### Scoring and thresholds
- The score of a typo candidate is the score of ARCHITECTURE §5.4 step 6 plus an **edit term**: how plausible this
  edit is. Neighbouring keys in the layout map count as likelier, from the key positions (scan codes), with no
  language data. Its weight is calibrated with the others.
- **Evidence** is measured against the as-typed text, as now. **Margin** is measured against the second-best text,
  typo or not: two plausible fixes are `Ambiguous`.
- New *threshold sets* in `thresholds.json`, each with a calibration target per ADR-0023's method:

  | Set | Use | Target |
  |---|---|---|
  | `typo.hint` | showing a hint | ≤ 1 hint per 1,000 clean words |
  | `typo.auto.verified`, `typo.auto.unverified` | automatic typo correction | FP ≤ 1 / 30,000 clean words |
  | `combined.hint` | showing a hint for a combined correction | ≤ 1 hint per 1,000 clean words |
  | `combined.auto.verified`, `combined.auto.unverified` | automatic combined correction | FP ≤ 1 / 100,000 clean words |

  Each `auto` set is at least its `hint` set. Each `unverified` set is at least its `verified` set. Each `combined`
  set is at least the `typo` set of the same use.
- **Typo corpora** (EvalHarness): clean documents with *synthetic typos*, one edit of a kind above, never in the
  first letter, applied to tokens of 5 letters or more whose result is no word of an enabled language. A *correctable
  typo token* is such a token whose original is in the lexicon and passes the token filter. Typed in their own layout
  (typo), and in each other layout (combined).
- **Metrics:**
  - *typo recall*: correctable typo tokens corrected automatically, per language and per combined direction;
  - *wrong-fix rate*: typo tokens corrected into another word, per 1,000 typo tokens;
  - the FP and hint rates on the clean corpora and authored sets.
- **Gates** (CI, with ADR-0023's): every FP target above; wrong-fix ≤ 1 per 1,000 typo tokens for the `auto` sets;
  typo recall of `typo.auto` ≥ **60 %** per language. The recall target is raised as the data allow, never lowered.
  Combined recall is reported and not gated.
- If the combined `auto` sets cannot meet their targets, combined corrections stay hints. That needs no new ADR: it is
  what an unmet target means.

### Undo, journal, learning
- An automatic typo or combined correction opens the undo window like any correction (Space only, ADR-0025).
- Undo of a **typo correction** records a typo exception for the as-typed word (source `undo`).
- Undo of a **combined correction** records the exceptions an undo records today: the core keys, from the current
  language to the target. Which part was wrong is unknown, so the key sequence is not converted automatically again.
  A later manual choice teaches the rest.
- The **correction journal** keeps a *kind* per entry: layout or typo (a combined correction is typo). The journal
  window shows them in two tabs. **Never like this** on a typo entry records a typo exception (source `manual`).
- **Typo exception:** a user-data record "never correct the word W of language L as a typo": the lower-cased lookup
  form, its language, source (`manual`, `undo`, `ignored`) and time. It blocks typo candidates for that word, never
  layout conversion. The settings show three lists: layout exceptions, typo exceptions and the user lexicon. Each can
  be edited, imported, exported, and wiped by "delete all my data".

### Spelling variants (pack data)
A language's spelling variants are pack data, not code. The source manifest and the pack manifest name pairs folded
into a base letter: ru `ё→е`; uk `ґ→г`. The builder adds the folded spelling of every form that has one, as it does
for `ё` today. The frequency join key folds them. Core reads the pairs for the variant rule. This adds the
`г` spellings the uk lexicon lacks today: `uelpbr` → `гудзик` currently has no eligible candidate.

## Consequences
- v1 gains a feature larger than any milestone so far: a new milestone (M9, tickets 080–087) and the data ticket 058,
  before the M7 UI uses it. The UI tickets 092–096 and the matrix 098 grow.
- **ADR-0027 amended:** typo exceptions are a new kind of user-data record that may hold typed content. Ignored-hint
  counters stay in memory.
- **ADR-0023 amended:** new threshold sets, typo corpora and gates.
- **ADR-0014/0025 amended:** the conversion cycle includes typo texts; a second, optional hotkey.
- **ADR-0012 amended:** the manifest names spelling variants.
- **Tray only:** a hint where the caret is not visible (Electron, Java, games) costs nothing. A user who never looks at
  the tray still has the hotkey.
- **Real-word errors are never fixed.** Words of 3–4 letters are never fixed. Neither are two-edit misspellings, nor
  misspelt names.
- Candidates are generated at run time against the lexicon automaton, about 70 lookups per letter. If that misses the
  5 ms p99 budget, a precomputed index in the pack needs a new ADR (RISKS R29).
- **Synthetic typos model real ones only roughly.** Real-typo data without NC/ND terms is used where it can be had
  (RISKS R28).
