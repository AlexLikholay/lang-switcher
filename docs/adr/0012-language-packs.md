# ADR-0012: Language packs as separate versioned data artifacts

Status: Accepted · 2026-11-26

## Context
Adding a language must not require engine changes. Russian and Ukrainian are highly inflected. Source data carry various licenses.

## Decision
- One immutable, memory-mapped file per language: `<bcp47>.lspack` with header (`formatVersion`, `packVersion`, language, SHA-256) and typed sections: Manifest (JSON), Lexicon (DAFSA/FST of **all expanded word forms** → quantized frequency), CharModel (char 5-gram), reserved WordModel (phase 2).
- No runtime morphology engine (no Hunspell at runtime); all expansion happens in `tools/LangPackBuilder`.
- Unknown sections ignored; unknown `formatVersion` major → pack rejected, language degraded.
- Packs ship with the app and are updated only with the app in v1. `formatVersion` exists from day one so independent updates can be added later.
- Keyboard layouts are **not** part of packs (built at runtime, ADR-0003).
- Sources are pinned by download scripts with checksums in `data/sources/`; raw data are not committed; built packs are release artifacts.
- Sources: en — SCOWL; ru — OpenCorpora + Lebedev; uk — Hunspell uk_UA under MPL 1.1 (VESUM if authors permit); frequencies — OpenSubtitles lists.
- Every pack's manifest records its sources and licenses; CI rejects NC/ND sources.

## Consequences
- Pack licenses (CC BY-SA / MPL) apply to pack files only; Apache-2.0 code is unaffected.
- Packs are a few MB per language and load in milliseconds.
