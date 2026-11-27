# ADR-0005: Layered scoring with veto and dictionary-only targets

Status: Accepted · 2026-11-26

## Context
Options: pure dictionary lookup, layered probabilistic scoring, or an ML classifier. The governing rule is "FP is far worse than a miss".

## Decision
- **Layered pipeline:** token filter → length rule → **veto** → candidate eligibility → scoring → thresholds → RU/UK tie-break.
- **Score** = lexicon log-frequency + length-normalised char n-gram log-prob + context prior + user-lexicon boost, with calibrated weights.
- **Veto (hard):** if the as-typed text is a valid word of the current language (lexicon freq ≥ `minVetoFreq`, or user lexicon) it is never converted.
- **Dictionary-only targets (v1):** a candidate is eligible only if its rendering is in the target language's lexicon or user lexicon. The char model is a supporting signal and veto aid, never the sole basis.
- Action requires `Evidence ≥ T_act` **and** `Margin ≥ T_margin`. Two threshold sets per profile: `verified` and `unverified` (stricter).
- Token filter rejects: digits, `@`, `://`, `\`, `/`, `_`, inner `.`, camelCase/PascalCase, unexplainable mixed scripts, ALL CAPS of length 2–4.
- Case pattern of the as-typed token is preserved; Caps Lock words are corrected keeping case; ALL CAPS ≥ 5 chars use the strict set.
- Thresholds are calibrated by EvalHarness under the FP constraint (ADR-0015).

## Consequences
- Deterministic, explainable decisions (each `NoAction` has a reason).
- Names, slang and neologisms typed in the wrong layout are not auto-corrected in v1 (manual hotkey still works).
- OOV conversion can be enabled later as an option with its own threshold once EvalHarness proves acceptable FP.

## Alternatives rejected
- Dictionary-only without scoring: no margin, no context.
- ML classifier: harder to explain and to bound FP; left as a future extension point.
