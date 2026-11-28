# Layout-map snapshots

Layout maps of Windows keyboards, captured by `tools/LayoutMapDump` (ADR-0020, ticket 010). Tests and tools load them with `LangSwitcher.Platform.Fake.LayoutMapSnapshot` to render key sequences through real Windows layouts on any OS. The product never reads them: it builds its maps from the installed layouts at runtime (ADR-0003).

## Snapshots

| File | Keyboard | Language | Entries |
|---|---|---|---|
| `00000409.json` | US | en | 192 |
| `00000419.json` | Russian | ru | 194 |
| `00000422.json` | Ukrainian | uk | 196 |
| `00020422.json` | Ukrainian (Enhanced) | uk | 196 |
| `00010419.json` | Russian (Typewriter) | ru | 194 |

Captured on 2026-11-29 on Windows 11 26H2, build **10.0.26300.9974**; each file also records its build in `windowsBuild`. None of these keyboards has dead keys.

## Format (version 1)

```json
{
  "format": 1,
  "klid": "00020422",
  "language": "uk",
  "name": "Ukrainian (Enhanced)",
  "windowsBuild": "10.0.26300.9974",
  "entries": [
    {
      "scanCode": "0x0016",
      "modifiers": "AltGr",
      "text": "ґ"
    }
  ]
}
```

- `klid`: the keyboard's KLID, eight uppercase hexadecimal digits. It is also the file name and the `LayoutId` of the layout a snapshot stands for (`ToLayoutInfo`).
- `language`: the primary language subtag of the keyboard's own language (`uk` for `uk-UA`), as `ILayoutService.Installed` reports layouts.
- `name`: the keyboard's English name ("Layout Text" in the registry).
- `windowsBuild`: major.minor.build.update build revision (UBR).
- `entries`: one per key and modifier state that types something, ordered by scan code and then by modifier state:
  - `scanCode`: the set-1 make code as `0x` and four hexadecimal digits, `0xE0…` for an extended key (`ScanCode.ToString`).
  - `modifiers`: `ModifierState` names, `None` or a combination such as `Shift, AltGr, CapsLock`.
  - `text`: what the key types, one or more UTF-16 code units. For a dead key, the character it shows by itself.
  - `deadKey`: `true` for a dead key, omitted otherwise. US-International, for example, has `{ "scanCode": "0x0028", "modifiers": "None", "text": "'", "deadKey": true }`.
- Coverage: the 48 keys of the ISO alphanumeric block (ANSI's 47 and OEM_102, `0x0056`) × {none, Shift, AltGr, Shift+AltGr} × Caps Lock {off, on}. With Ctrl, Alt or Win held a key renders nothing, so those states have no entries. Control characters are left out too.
- Files are UTF-8 without a byte order mark, indented by two spaces, with LF line ends and a final line end.
- The reader is strict. It rejects an unknown format version, unknown or missing properties, a scan code or modifier state not written as above, duplicate entries, and a file whose `klid` differs from its name.

## Regenerating

On Windows, from the repository root:

```
dotnet run --project tools/LayoutMapDump -- --klid 00000409 00000419 00000422 00020422 00010419 --out data/layouts
```

- A keyboard that is not installed is loaded for the capture (`LoadKeyboardLayout` with `KLF_NOTELLSHELL`) and unloaded afterwards. It is never activated, and the user's keyboard settings are not changed. The tool fails if the installed layout list is not the same afterwards.
- The tool also fails if a dead key is pending, that is, pressed in some window and not completed yet: the pending dead key would combine with the captured keys. Complete it (for example with Space) and run again.
- Exit codes: 0 written, 1 capture or write failed, 2 usage.
- Re-capture when Windows changes a layout (rare), and update the build line above. To add a keyboard, add its KLID to the command and to the table. `CommittedSnapshotTests` (Platform.Fake.Tests) checks on every OS that the files load and hold the map facts of ticket 010.
