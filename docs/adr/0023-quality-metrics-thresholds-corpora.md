# ADR-0023: Quality metrics, threshold sets and evaluation corpora

Status: Accepted · 2026-11-27 (planning session) · Amends ADR-0015

## Context
ADR-0015 sets recall ≥ 90 %, but several policies make many wrong-layout words uncorrectable by design (short words, OOV targets, ambiguous ru/uk at session start, words valid in both layouts). Threshold sets, their calibration targets, the corpora and the performance-gate method were not defined.

## Decision
- **Correctable token:** rendered length ≥ 3; its true-layout rendering is in the target lexicon; its as-typed rendering is not a valid word of the source language (lexicon ≥ `minVetoFreq`); it passes the token filter; it contains no dead keys.
- **Recall** = corrected correctable tokens / correctable tokens, per direction (en→ru, en→uk, ru→en, uk→en, ru↔uk). Gate: ≥ 90 %. Raw recall over all broken words is reported, not gated.
- **FP** = any change on clean corpora. **Wrong-language rate** = conversions to the wrong language on broken corpora. Both are gated at ≤ 1 / 10,000 words.
- **Threshold sets** in `data/thresholds/thresholds.json`: weights + `normal.{verified,unverified}`, `strict.{verified,unverified}`, `pair`. ALL CAPS ≥ 5 uses `<profile>.unverified`. Calibration targets (FP per clean word): `normal.verified` ≤ 1/10,000 (CI gate); `normal.unverified` and `strict.*` ≤ 1/30,000; `pair` ≤ 1/100,000.
- **Corpora:** only sources without NC/ND terms, even for evaluation (e.g. Wikipedia, Tatoeba, UD treebanks with non-NC licences), plus authored adversarial sets committed under `data/eval/` (code, logs, names, abbreviations, mixed-language text, chats). ≥ 300,000 clean words per language. A deterministic split into a **calibration** part and a held-out **gate** part. The frequency source (OpenSubtitles) is never used as an evaluation corpus. Downloads are pinned with checksums into `eval/corpora/` (git-ignored) and never redistributed.
- **Performance gate:** the absolute budgets of ADR-0015 are hard gates; a relative regression > 20 % is measured against the committed `data/perf/baseline.json` as the median of N runs on the same runner class; the baseline changes only by a deliberate commit.
- **Measurement definitions:** memory = private working set after 30 s idle and a full GC, 3 packs loaded; cold start = process start → hook installed.

## Consequences
- Zero FP over 30,000 words bounds the FP rate at ≈ 1/10,000 (95 % confidence); 300k words gives headroom for the stricter sets.
- Corpus and calibration changes are reviewable commits.
