# Spike 016: UIA verification and password detection (throwaway)

Throwaway prototype of [ticket 016](../../docs/plan/tickets/016-spike-uia-verification.md); the findings are in
[docs/spikes/016-uia-verification.md](../../docs/spikes/016-uia-verification.md). It is not part of
`LangSwitcher.slnx`, nothing references it and it is never shipped: tickets 070 and 071 write the product code from the
report, not from this code.

It is a UI Automation client as the platform worker will have one (ARCHITECTURE §4.1): an MTA thread and
`CUIAutomation8`, with `ConnectionTimeout` and `TransactionTimeout` set to 50 ms, the smallest value UIA accepts. It
calls COM through the vtable slots of the `UIAutomationClient` type library in `UIAutomationCore.dll`. It prints and
records flags, counts, lengths and durations, never text it reads (ADR-0011): what UIA returns is compared with the
probe in memory and dropped.

## Build and run (Windows)

```powershell
dotnet build spikes/uia -c Release
spikes/uia/bin/Release/net10.0-windows/UiaSpike.exe <mode>
```

| Mode | What it does | Input |
|---|---|---|
| `selftest` | Measures an Edit and a RichEdit control of a hidden child window (`ElementFromHandle`): classification, 50 reads before the caret, selection set through UIA and read 50 times. | none |
| `hang` | Blocks the child's UI thread for 3 s and reads back to back: how long a call into a hung window takes with 50 ms timeouts, with the element taken from the window each time and with one kept from before; then one read during a 5 s hang with UIA's default timeouts. | none |
| `measure [--minutes N] [--reads N] [--echo N]` | Waits for Ctrl+Shift+F9 or Ctrl+Shift+Y and measures the focused field (below); a beep follows each measurement. | typing |

Raw results go to `spikes/uia/results/` as JSON lines (git-ignored).

## The measurement of a focused field (`measure`)

1. Classify the focused element (`GetFocusedElement`): control type, framework, class, `IsPassword`, keyboard focus,
   runtime id, the text, value and LegacyIAccessible patterns, `ValuePattern.IsReadOnly`, MSAA role and state; the
   focus window's class and `ES_PASSWORD` from Win32. Then ask again every 50 ms for 1 s and record whether and when
   the answer changes (a first contact may answer with a container). The password status is derived from the last
   answer with the spike's first criterion of a resolved element (`ElementFacts.Resolved`); ADR-0033 tightened it.
2. In a password field nothing is typed or read. Without a text pattern verification is unavailable; done.
3. One read of the probe's length + 1 characters before the caret (`TextPattern2.GetCaretRange`, else the first range
   of `TextPattern.GetSelection`). If the field does not end with the probe yet, the probe (`ghbdtnруддщ`, 11
   characters) is typed as Unicode characters (`SendInput`, `KEYEVENTF_UNICODE`; never Enter) and the reads wait for it.
4. 50 timed reads, 20 ms apart: finding the element, the pattern, the caret range, the text; whether it ends with the probe.
5. The last key (`--echo`, 10 by default): `x` typed after the probe and read back to back until UIA shows it, then a
   Backspace read until it is gone.
6. The probe is selected through UIA (`IUIAutomationTextRange::Select`) and the selection is read 50 times. Not in
   consoles, whose selection is the buffer's.
7. The probe is removed: one Backspace when it is selected, otherwise as many as its length. When the reads never saw
   the probe (VS Code's editor, Firefox's page document), nothing is removed: delete it by hand.

Use an empty field (a new Notepad tab, a new Word document, an untitled VS Code file, a chat's empty message box):
the spike types into whatever has the focus.

## Test fields

- `fields.html`: a text input, a textarea, a contenteditable element and a password input, for the browsers.
- `SwingProbe.java`: a Swing window with a text field, a password field and a text area (`java spikes/uia/SwingProbe.java`).
