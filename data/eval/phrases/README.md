# Chat phrases

Everyday phrases written for this project (ticket 114), Apache-2.0 like the code: `<language>/<kind>.txt`, one phrase per line, in lower case as
in a chat, normalised as `eval fetch` normalises the corpora, none twice in a language, each typed by its language's own layout.

| Kind | What |
|---|---|
| `greetings` | greetings, goodbyes, wishes |
| `thanks` | thanks, apologies and the replies to them |
| `questions` | short questions |
| `replies` | short replies and statements |

`dotnet run --project tools/EvalHarness -c Release -- run … --phrases data/eval/phrases` reports their recall per direction, first words apart
(`tools/EvalHarness/README.md`). They measure; they are not tuned to: a phrase that fails stays, with its cause in the report.
