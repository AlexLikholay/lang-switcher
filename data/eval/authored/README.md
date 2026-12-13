# Authored evaluation sets

Adversarial clean text written for this project (ticket 051; ADR-0023), Apache-2.0 like the code: `<language>/<category>.txt`,
one document per line, normalised as `eval fetch` normalises the downloaded corpora, at least 200 distinct lines each.
The lines are combinations of hand-written fragments. Categories and why: `docs/eval/CORPORA.md`.

| Category | Languages | What |
|---|---|---|
| `code` | en | statements and commands of several languages |
| `logs` | en | log lines: timestamps, levels, components, ids, addresses |
| `web` | en | URLs, e-mail addresses, Windows and Unix paths |
| `names` | en, ru, uk | people, organisations and abbreviations |
| `chat` | en, ru, uk | chat lines with abbreviations and words of another language (typed after the user's own switch) |
| `caps` | en, ru, uk | notices in ALL CAPS |
| `shared` | ru, uk | sentences of words Russian and Ukrainian share |
| `oov-words` | en, ru, uk | valid words the lexicons lack (surnames in lower case, slang, brands, terms, neologisms), which typo correction must leave alone (ticket 080) |

Run them as a corpus of their own: `dotnet run --project tools/EvalHarness -c Release -- run --corpus data/eval/authored …`.
Their forbidden cases are `data/eval/regression/authored.tsv`.
