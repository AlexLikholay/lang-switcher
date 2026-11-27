# ADR-0026: Same-script candidates and generalised tie-break

Status: Accepted · 2026-11-27 (planning session) · Amends ADR-0007

## Context
The pipeline already allows ru↔uk conversion (`привыт` typed in the ru layout → `привіт`), and many keys render identically in ru and uk (`nfr` → «так» in both). The tie-break was written for "ru/uk" only, which conflicts with "new language = new pack, no engine change".

## Decision
- Conversions between layouts of the **same script** (v1: ru↔uk) are in scope, through the same pipeline; EvalHarness reports their wrong-language rate per direction.
- **Identical renderings** across candidate layouts are deduplicated into one text candidate with a set of layouts. The text is converted; the layout is switched only if the tie-break resolves which layout, otherwise it is not switched.
- The tie-break applies to the top two candidates that share a script (pack manifest `script`): context history of the focus context → **last manual layout of that script** → session start ⇒ `NoAction(Ambiguous)` when their texts differ.
- **Context history** records the target language of a correction and the current language of a token vetoed as a valid word; nothing for filtered, short or other no-action tokens.
- **Margin** is +∞ when there is a single eligible (deduplicated) candidate.

## Consequences
- A future Cyrillic pack (e.g. be) works without engine changes.
