# The golden suite

Every golden pair (a token the engine must convert) and forbidden case (one it must leave alone) as data, run through the full engine on the fake platform by `GoldenSuiteTests` in `LangSwitcher.Core.Tests` (ticket 032; ARCHITECTURE §11.1, §11.3). EvalHarness takes the same cases as its regression set (ticket 050).

- `golden-pairs.tsv` — the cases, one per row.
- `lexicon.tsv` — the fixture lexicon every case decides with: authored for the tests, Apache-2.0 like the code, no pack data.

Both files are copied next to the tests (`golden/`). The layouts are the layout-map snapshots of `data/layouts/` and the layouts built in `TestSupport/Layouts.cs`; the thresholds are the fixture thresholds (`tests/golden/thresholds.json`, also copied to `golden/`) unless a case says otherwise: the conservative values of ticket 024, which the expectations were written for. Ticket 052 committed calibrated values to `data/thresholds/thresholds.json` and kept these for the suite, so that its hand-computed cases stay as they were; EvalHarness runs the suite on the real packs with the thresholds of its run and lists the differences. The suite runs on any OS in well under a second.

## `golden-pairs.tsv`

UTF-8, tab-separated. Lines starting with `#` and empty lines are comments. The header row is required:

```
id	typed	layout	setup	action	expected	expected_layout	reason
```

Every column is non-empty; `-` stands for none, in `expected` for an empty text. In `typed` and `expected`, `␣` is a Space, `⏎` an Enter, `⇥` a Tab; in `typed`, `⌫` is a Backspace, pressed and released.

| Column | Meaning |
|---|---|
| `id` | Unique: `<area>/<name>`, e.g. `en-ru/ghbdtn`, `forbidden/hello`. Areas: the conversion direction (`en-ru`, `ru-en`, `en-uk`, `uk-en`, `ru-uk`, `uk-ru`), `pair`, `learning`, `undo`, `manual`, `selection`, `typo`, `forbidden`. |
| `typed` | What the user does before the action, typed with the keys of `layout` (see below). For a `selection` action: the surface's text, selected whole. |
| `layout` | The layout current at the start: a KLID (`00000409` US, `00000419` Russian, `00000422` Ukrainian, `00020422` Ukrainian (Enhanced), `00010419` Russian (Typewriter)), the id of a layout built in the tests (`test:ru-latin`, `test:en-dead-apostrophe`, …), or an id no layout has, for a layout that is not installed. |
| `setup` | `key=value` entries separated by `;`, or `-` (below). |
| `action` | `space`, `enter`, `tab`: that boundary is typed after `typed`. `undo`: Space, then Backspace twice (ADR-0050). `accept`: Space, then the accept typo fix hotkey (ticket 085; the runner assigns it Ctrl+H). `manual`: double Right Ctrl; `manual×N`: N of them. `selection`, `selection×N`: double Right Ctrl, once or N times, on the selected text. `none`: `typed` is everything. |
| `expected` | The surface's whole text at the end. |
| `expected_layout` | The current layout at the end. |
| `reason` | The last outcome the engine counted (content-free diagnostics): `Applied`, `Undone`, `UndoneTextDeleted`, `ManuallyConverted`, `NotInserted`, `Partial`, or `NoAction(<NoActionReason>)`; `-` when it counted none, e.g. a boundary the gate did not hold. A switch that was not confirmed is no outcome of its own. |

### `typed`

Characters are typed as the keys that type them in the *typing layout*: at first `layout`'s, so that `ghbdtn` on US is the keys g h b d t n whatever the layout is when they arrive (after a correction to Russian they type Russian). Tokens in braces:

| Token | What the user does |
|---|---|
| `{switch <layout>}` | Switches the layout by themselves (a buffer reset trigger; the last manual layout of its script); the typing layout follows. |
| `{keys <layout>}` | Types what follows with that layout's keys, without switching: `{keys 00000422}СЖґеуьз` on US types `C:\temp` with the ISO key left of Z. |
| `{manual}` | Double Right Ctrl. |
| `{click}` | A mouse button goes down. |
| `{foreign}` | Another program injects input. |
| `{focus other}` | The focus moves to another field like the first. |
| `{wait <ms>}` | Fake time runs on. |

### `setup`

| Key | Value | Default |
|---|---|---|
| `installed` | Layouts, comma-separated, in order. | `00000409,00000419` |
| `focus` | `text` (no password field, text readable), `unreadable` (its text cannot be read: the unverified path), `password`, `unknown` (password status unknown), `elevated`. | `text` |
| `process` | The focus's process name, which picks the app profile (`keepassxc.exe`, `cmd.exe`, …). | `editor.exe` |
| `profile` | A user override of that process's profile, `<field>:<value>`, e.g. `passwordUnknown:allow`. | none |
| `paused` | The user paused the engine before the start. | |
| `armed` | `always`: the gate holds boundaries whatever the engine publishes, as the hook can before it learns of a new state. | the engine's arming |
| `thresholds` | `committed` (the suite's thresholds: the fixture thresholds in Core.Tests, the run's in EvalHarness) or `lowest`. | `committed` |
| `enabled` | Languages enabled in the settings. | `en,ru,uk` |
| `packs` | Languages of the fixture lexicon that have a pack. | `en,ru,uk` |
| `word` | More lexicon words, `<language>:<word>,…`, class 15 and −2 per character and word end. | none |
| `userword` | User-lexicon words, `<language>:<word>,…`. | none |
| `exception` | Exceptions, `<layout>:<text>:<from>><to>,…`: the keys of the text in that layout. | none |
| `short` | Listed short words (ADR-0049), `<language>:<word>:<from>+<from>,…`: ru `на` typed from en is `ru:на:en`. EvalHarness's real packs carry their own lists and ignore it. | none |
| `start` | Sentence-start words (ADR-0056), in the form of `short`: ru `мы` typed from en is `ru:мы:en`. EvalHarness ignores it too. | none |
| `retro` | The retroactive pair correction: `on` or `off`. | `on`, the engine's default (ADR-0061) |
| `undos` | The rule of undos (ADR-0043): how many undos of one correction record its exceptions. | off: an undo records nothing |
| `undone` | `correct`: a token an undo put back may be corrected again (ADR-0050). | off: it stays as typed |
| `third` | `deletes`: a third Backspace, right after an undo, deletes the undone text (ADR-0051). | off: it deletes a letter |
| `typo` | The typo mode (ticket 082): `off`, `hotkey`, `hint` or `auto`. A hint leaves the text as typed; the reason is then §5.4's no action. | `hint`, the engine's default |
| `surface` | The surface's text at the start, in the notation of `expected`. | empty |
| `autocorrect` | `<from>><to>`: where the text ends with `<from>`, the application replaces that end by `<to>`. | none |
| `verifier` | `unavailable`: the verifier cannot read the text, though the focus says it can. | |
| `slow` | The first lexicon look-up takes 150 ms of fake time: the watchdog opens the gate. | |
| `fault` | `scoring`: the first character-model call throws. | |

## `lexicon.tsv`

`language	word	class	perSymbol`: a word of a language's lexicon, its frequency class (0–255) and its character model's natural-log probability per character and word end (≤ 0). Every string a language does not list scores −4.5 per character and word end; every pack's minimum veto frequency is 1, so every listed word vetoes. A case changes the lexicon with `word=` and `packs=` only.

## Adding a case

1. Pick an id in the right area and write the row: what the user types, where, the setup it needs, the action, and the outcome you expect — from the ticket or ADR that decides it, not from a run.
2. Need a word? Add it to the case with `word=` if only that case needs it; add it to `lexicon.tsv` only if no other case changes (run the whole suite).
3. Run `dotnet test --filter FullyQualifiedName~GoldenSuiteTests`. A case that fails names its id and line with the expected and actual outcome. If the engine is wrong, the case stays and the engine is fixed in its own ticket; never weaken an expectation to make a case pass.
4. A new `NoActionReason` needs a case: `GoldenSuiteTests` fails until every reason is one case's reason, and until every conversion direction has a correction.
