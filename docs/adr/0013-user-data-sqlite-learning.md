# ADR-0013: User lexicon, exceptions and implicit learning in SQLite

Status: Accepted · 2026-11-26

## Decision
- Two record models:
  - **User lexicon entry** `(lang, word, source manual|learned)`: boosts conversion *to* `lang`, vetoes conversion *away* from it.
  - **Exception** `(key sequence, from_lang, to_lang, source manual|undo)`: never convert that key sequence in that direction.
- Sources: tray/journal UI, "add last word" action, implicit learning.
- **Implicit learning:** one undo → exception; two manual conversions of the same key sequence to the same language → learned lexicon entry.
- Storage: **SQLite** (`%LOCALAPPDATA%\LangSwitcher\user.db`, Microsoft.Data.Sqlite) with schema versioning and migrations. Settings in human-readable `settings.json`.
- Learned entries are listed separately and can be reviewed/deleted. Import/export as UTF-8 text. "Delete all my data".

## Consequences
- The same store will host phase 2 data (encrypted personal n-grams in a separate file).
