# ADR-0015: Quality gate and performance budgets

Status: Accepted · 2026-11-26

## Decision
- `tools/EvalHarness` replays corpora through the real engine with a fake platform:
  - clean en/ru/uk text incl. code, logs, mixed text, names, abbreviations → expected 0 actions;
  - synthetically broken text (true-layout key sequences rendered in other layouts) → expected conversion back;
  - regression set from user reports; golden pairs as unit tests (`ghbdtn→привет`, `руддщ→hello`, uk cases, forbidden cases).
- **FP** = any unwanted change *or* conversion to the wrong language.
- **CI gate:** FP ≤ 1 per 10,000 clean words; recall ≥ 90 % on broken text; performance regression > 20 % fails.
- Thresholds are calibrated automatically under the FP constraint and committed (`data/thresholds/thresholds.json`).
- Budgets: hook < 0.5 ms; decision < 5 ms p99; UIA verification ≤ 30 ms; layout confirmation ≤ 50 ms; memory < 150 MB with UI, < 80 MB tray-only (UI unloaded); cold start < 1.5 s (memory-mapped packs).
- Evaluation corpora are downloaded in CI and not redistributed.
