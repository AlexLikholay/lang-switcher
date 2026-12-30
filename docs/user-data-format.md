# User-data file format

Lang Switcher exports the user's own data — the **user lexicon**, the **exceptions** and the **typo exceptions**
(CONTEXT) — as a text file the user can read, edit, keep and import again (ADR-0013, ticket 062; typo exceptions,
ADR-0035, ticket 086). This page is the format's contract. `UserDataTransfer`
(UserData) writes and reads it; the settings UI (ticket 096) offers it.

## The file

- UTF-8 text. A byte-order mark is accepted at the start and ignored; the export writes none.
- One record per line. Lines end with LF or CRLF; the export writes LF.
- A line whose first non-blank character is `#` is a comment. A line that is empty or white space only is skipped.
- Fields are separated by one tab (U+0009). The **first field is the record's kind**; the fields after it depend on the
  kind. After a record's last field, one more field may follow if it starts with `#`: a comment for the reader, ignored.
- The export starts with a comment line naming the format: `# Lang Switcher user data, format 1 (docs/user-data-format.md)`.
  It is informational; an import does not need it.
- Creation times are not part of the format: an imported record is created at the time of the import.

## Record kinds

### `lexicon` — a user-lexicon entry

```
lexicon<TAB>language<TAB>word<TAB>source
```

| Field | Value |
|---|---|
| language | BCP-47 primary subtag, 2–3 lower-case ASCII letters (`en`, `ru`, `uk`). |
| word | The word as added (any case; it matches in any case, ticket 041). Not empty; no white space, no control character. The app also takes only what it takes from the user (ticket 096): from a letter to a letter, no digit, and only characters the language has in a word (not checked for a language without a pack). |
| source | `manual` (added by the user) or `learned` (implicit learning). |

### `exception` — never convert a key sequence in one direction

```
exception<TAB>from<TAB>to<TAB>keys<TAB>source[<TAB># hint]
```

| Field | Value |
|---|---|
| from, to | The conversion direction: two different BCP-47 primary subtags, as above. |
| keys | The key sequence, keys separated by one space. Each key is its scan code in hexadecimal (`22`; an extended key with its `E0` prefix, `E038`; upper or lower case), then its modifiers other than Shift and Caps Lock, each as `+Ctrl`, `+Alt`, `+AltGr` or `+Win`, at most once each, in any order. Shift and Caps Lock are never part of an exception (ADR-0025), so they are not allowed here. |
| source | `manual` (created by the user) or `undo` (implicit learning after an undo). |
| hint | Optional comment: the keys as the user would read them, e.g. what they type in the source layout. The export writes it when the app can render the keys; an import ignores it. |

### `typo` — never correct a word as a typo (ticket 086)

```
typo<TAB>language<TAB>word<TAB>source
```

| Field | Value |
|---|---|
| language | BCP-47 primary subtag, as above. |
| word | The as-typed word. Not empty; no white space, no control character. It matches in any case: the store keeps its lower-cased lookup form (apostrophes unified), and the export writes that form. |
| source | `manual` (created by the user), `undo` (an undo of a typo correction) or `ignored` (three ignored typo hints). |

A typo exception blocks typo correction of the word, never layout conversion; it is no user-lexicon entry.

### Kinds added later

The kind field leaves the format open. A version that does not know a kind reports its lines as errors (`UnknownKind`)
and imports the others: a version before ticket 086 does so with `typo` lines.

## Example

```
# Lang Switcher user data, format 1 (docs/user-data-format.md)
lexicon	ru	Привет	learned
lexicon	uk	п’ять	manual
exception	en	ru	22 23 30 20 14 31	undo	# ghbdtn
exception	uk	en	E038 1E+AltGr 30+AltGr	manual
typo	ru	пирвет	undo
```

## Import

- The valid records are **added** to the user's data; nothing is removed or replaced. A record the store already has (a
  word that matches an entry in any case; an exception with the same keys and direction) is left as it is, whatever its
  source, and so is a repeat of an earlier line; likewise a typo exception for a word that matches one in any case, in its
  language. These are counted as *already present*.
- A **malformed line** is not imported and is reported with its line number (counting every line of the file, from 1) and
  what is wrong with it: `UnknownKind`, `WrongFieldCount`, `InvalidLanguage`, `InvalidWord`, `OtherLetters`, `InvalidKeys`,
  `InvalidSource`. The valid lines are imported.
- A file that cannot be read whole, is not valid UTF-8, or is larger than 16 MiB is a **fatal error**: nothing is
  imported (`Unreadable`, `NotUtf8`, `TooLarge`).
- The report holds counts, line numbers and error kinds only, never a word or a key (ADR-0011).

## "Delete all my data"

Not part of the file format, but of the same user data (ARCHITECTURE §8): `UserDataEraser.DeleteAll` deletes from the
data directory `user.db` with its journal and the databases set aside (`user.db.corrupt-*`, `user.db.newer-*`),
`settings.json` with its temporary file and the files set aside (`settings.json.corrupt-*`, `settings.json.newer-*`), and
the `logs` folder. Other files in the data directory are left as they are. The app goes on with an empty user lexicon, no
exceptions, no typo exceptions and the default settings. Export first to keep a copy.
