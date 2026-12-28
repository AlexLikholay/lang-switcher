# App profiles

The built-in app profiles (ARCHITECTURE §6, ADR-0008, ADR-0010, ADR-0024, ticket 031). `app-profiles.json` is embedded in `LangSwitcher.Core`'s assembly (decision of 2026-12-04), so the exclusions of ADR-0010 cannot be lost or edited away with a file next to the app; `AppProfiles.BuiltIn` reads it. The user's overrides (settings, tickets 061 and 095) are a document of the same format, merged on top by `AppProfiles.WithUserOverrides`.

## Format (version 1)

```json
{
  "format": 1,
  "profiles": [
    { "processes": ["KeePassXC.exe", "1Password.exe"], "mode": "disabled" },
    { "processes": ["WindowsTerminal.exe"], "verification": "required" },
    { "processes": ["WINWORD.EXE"], "quirks": ["word.autocorrect"] }
  ]
}
```

- `format`: `1`.
- `profiles`: the profiles; each gives its fields to every process it names.
  - `processes` (required): one or more process names, compared without regard to case. A process may be named once in a document.
  - `mode`: `normal` (the normal threshold sets), `strict` (the strict ones) or `disabled` (the engine is `Excluded` there: nothing is buffered, corrected or converted).
  - `verification`: `preferred` (where the text before the caret cannot be read, the mode's unverified set decides) or `required` (nothing converts there, `NoAction(VerificationRequired)`).
  - `passwordUnknown`: `block` (where the focus has no positive evidence of no password field, nothing is corrected automatically, `NoAction(PasswordUnknown)`) or `allow`.
  - `typo`: `hint` or `off` (ADR-0035, ticket 085): a cap on the user's typo-correction mode there, in the order `off` < `hotkey` < `hint` < `auto`. `hint` allows hints at most, never an automatic typo correction; `off` turns typo correction off there, the conversion cycle's typo texts included. Omitted, the user's mode holds; a `strict` profile caps it at `hint` too.
  - `quirks`: what the application does that the engine must allow for: `word.autocorrect` (Word corrects text on Space itself; for ticket 098).
- Unknown members, values or quirks, a repeated member and an empty process name make the document invalid.

A field a profile omits takes the default: `normal`, `preferred`, `block`, no `typo` limit, no quirks. An application no profile names gets the default profile.

## User overrides

For each process an override names, each field it gives replaces the built-in profile's and the fields it omits keep it (`{ "processes": ["WINWORD.EXE"], "passwordUnknown": "allow" }` keeps Word's quirk). An override may enable a built-in exclusion again (`"mode": "normal"`) or disable another application. The settings window's applications page (ticket 095) writes a profile for each process with only the fields the user changed. Overrides that are not a valid document are dropped whole: the built-in profiles are used alone and `ProfileDiagnostic.InvalidUserProfiles` is counted, content-free.

## The built-in profiles

| Profile | Processes | Why |
|---|---|---|
| `disabled` | password managers: KeePass, KeePassXC, 1Password, Bitwarden, Enpass | ADR-0010 |
| `disabled` | remote and virtual machine clients: mstsc, msrdc, vmconnect, vmware, vmrc, VirtualBoxVM, parsecd, AnyDesk, TeamViewer, rustdesk | ADR-0010: keys typed there belong to another machine |
| `verification: required` | terminals: WindowsTerminal, conhost, OpenConsole, and the shells cmd, powershell, pwsh | spike 016: a no-echo password prompt is invisible to UIA, but its keys never reach the text, so a verified correction aborts on the mismatch; `required` keeps the unverified path from applying. The shells are listed too, since a classic console's foreground process is the program in it. Ticket 070 chose the process of the focus window: for a classic console the program in it (`cmd.exe`, `powershell.exe`, `pwsh.exe`; spike 017), for Windows Terminal `WindowsTerminal.exe` |
| quirk `word.autocorrect` | WINWORD | Word's AutoCorrect (ADR-0008) |

Every other application keeps the default (spike 016): browsers, Notepad, Telegram, Slack and Discord fit it; Java (`java.exe`, `javaw.exe`) stays blocked by an unknown password status, since a Swing window answers with its frame; VS Code's editor mismatches every verification, which is safe. The process names of the remote and virtual machine clients are checked in real applications by ticket 098.
