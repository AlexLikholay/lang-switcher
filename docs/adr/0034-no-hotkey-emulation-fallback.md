# ADR-0034: No hotkey-emulation fallback for layout switching

Status: Accepted · 2026-12-01 (spike 017, user decision) · Amends ADR-0009, ARCHITECTURE §5.5 step 4 and §16; corrects the rationale of ADR-0031

## Context
ADR-0009 switches the layout after a correction with `WM_INPUTLANGCHANGEREQUEST`. For windows that ignore the message it
keeps a fallback: emulate the user's configured system switch hotkey. ARCHITECTURE §16 left keeping or dropping it to
spike 017, and dropping it needs an ADR.

Spike 017 ([report](../spikes/017-layout-switching.md); Windows 11 26H2, build 10.0.26300.10075) measured the product's
`SwitchToAsync`: the request posted to the window with the keyboard focus and confirmed on its thread (ADR-0031). It
also measured an emulated switch hotkey. Both ran in 15 applications, 30 times each with each value of "Let me use a
different input method for each app window". The applications: Notepad, Word, Chrome, Edge, Firefox, Telegram, VS Code,
Slack, Discord, Windows Terminal, a classic console, a Swing window, KeePassXC, Calculator and Settings.

- **No application refused the request.** It switched the thread with the keyboard focus 900 of 900 times.
  - `SwitchToAsync` confirmed 840 of them within 50 ms, at medians of 1.4–3.2 ms per application; the slowest took
    28.7 ms.
  - The other 60 were in a classic console window. For it, `GetWindowThreadProcessId` names a thread of the console's
    client, which has no layout, while the window belongs to conhost. `SwitchToAsync` watches that thread and returns
    `false`, although the console switched (ticket 073).
- **The emulated hotkey** (Left Alt+Shift, Windows' default here) switched every application too, with no side effect.
  It cannot help where the request fails. An elevated window drops both: `PostMessage` fails, and UIPI drops the
  injected keys. In a console window the confirmation watches the wrong thread whichever way the switch is made.
- **Windows' own switch hotkey does not go through the request on this build.** In a test window that refuses
  `WM_INPUTLANGCHANGEREQUEST`, the user's Alt+Shift and Win+Space switched the layout, physical and emulated alike. The
  window received no request, only `WM_INPUTLANGCHANGE` afterwards. So the fallback could switch such a window; none of
  the 15 applications is one.
  - ADR-0031 posts the request to the focus window "as Windows itself does for the user's switch hotkey". That rationale
    does not hold here.
  - Its decision does: the focus window's thread is the one the user's switch changes, and the request posted there
    switches it.
- **Keeping the fallback would cost:**
  - key presses the user did not make, which reach the application and any tool that watches the keyboard;
  - dependence on the user's hotkey setting, which may be none, Ctrl+Shift or the grave accent; Win+Space, always
    available, shows a flyout;
  - up to N − 1 confirmed presses through the languages in Windows' order;
  - the code and desktop tests of ticket 077.

  The spike found no window that needs it.

## Decision
- The layout is switched only by `WM_INPUTLANGCHANGEREQUEST` to the window with the keyboard focus, confirmed on its
  thread within 50 ms (ADR-0009, ADR-0031). There is no hotkey emulation and no other fallback.
- A switch that is not confirmed degrades as ADR-0009 already says: the text stays corrected, the held keys are replayed
  after the timeout, and the user switches by themselves.
- Ticket 077 is not needed.

## Consequences
- **A window that refuses the request** keeps its layout after a correction. The next word may then be typed in the old
  layout again; if so, it is corrected again at its boundary. None of the 15 applications measured is such a window.
- **No extra keys:** a layout switch never sends the application keys the user did not type.
- **Console and elevated windows:** classic console windows need their real thread, which is ticket 073's, not a
  fallback. Elevated windows stay `Unsupported` (ADR-0010), and the fallback would not have reached them either.
- **ARCHITECTURE:** §5.5 step 4 drops the fallback and records how Windows' own hotkey switches; §16 closes the item.
