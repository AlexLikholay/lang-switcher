# Spike 017: layout switching across applications (throwaway)

Throwaway prototype of [ticket 017](../../docs/plan/tickets/017-spike-layout-switching.md); the findings are in
[docs/spikes/017-layout-switching.md](../../docs/spikes/017-layout-switching.md), the decision in
[ADR-0034](../../docs/adr/0034-no-hotkey-emulation-fallback.md). It is not part of `LangSwitcher.slnx`, nothing
references it and it is never shipped: ticket 073 writes the product code from the report, not from this code.

It measures the product's `WindowsLayoutService.SwitchToAsync` (ticket 013, ADR-0031) as it is, through its public
surface (it references `LangSwitcher.Platform.Windows`), and an emulated switch hotkey, as the fallback of ARCHITECTURE
§5.5 step 4 would have pressed it. It types no text and reads none: it records window classes, process names, threads,
layout ids and durations only (ADR-0011).

## Build and run (Windows)

```powershell
dotnet build spikes/layout-switch -c Release
spikes/layout-switch/bin/Release/net10.0-windows/LayoutSwitchSpike.exe <mode>
```

| Mode | What it does | Input |
|---|---|---|
| `measure [--toggle-setting] [--requests N] [--presses N] [--hotkey configured\|alt-shift\|ctrl-shift\|win-space\|all\|none] [--minutes N]` | Waits for Ctrl+Shift+F9 or Ctrl+Shift+Y and measures the foreground application (below); a beep follows each run. Between runs a sampler reports every layout change it did not make: the user's own switches. | the user's hotkey presses |
| `selftest [--toggle-setting] [--window accepting\|refusing\|refusingparent]` | The same measurement in three windows of the tool's own process: an Edit control with the focus; a window with the focus that refuses `WM_INPUTLANGCHANGEREQUEST`; a refusing parent of an Edit with the focus. Each counts the requests and `WM_INPUTLANGCHANGE` its top-level window receives. Chords: Alt+Shift, Ctrl+Shift and Win+Space. | none |
| `hold [accepting\|refusing\|refusingparent] [--seconds N]` | Keeps one of those windows in the foreground and prints its layout and the messages it received as they change, for the user's own physical switches. | the user's switches |
| `watch [--minutes N]` | Only the sampler. | the user's switches |
| `hotkeys` | The switch hotkeys in `HKCU\Keyboard Layout\Toggle`, the per-app setting, the layouts and their ids. | none |
| `setting show\|on\|off` | "Let me use a different input method for each app window", changed for this session only. | none |

Raw results go to `spikes/layout-switch/results/` as JSON lines (git-ignored).

## One run of `measure`

1. Read the foreground window, the focus window (`GetGUIThreadInfo` of the foreground window's thread) and their
   threads, as `WindowsLayoutService` does. For a classic console window (`ConsoleWindowClass`) the tool also finds the
   window's real thread: `GetWindowThreadProcessId` names a thread of the console's client (cmd.exe), which has no
   layout, while the window belongs to conhost.exe (`EnumThreadWindows` over conhost's threads). The tool watches that
   thread; `SwitchToAsync` cannot.
2. 30 requests: `SwitchToAsync(next layout, 50 ms)`, each to the layout after the watched thread's in the installed
   list, so that each is a change. After a `false` the tool watches 250 ms longer for the layout arriving late. 20 ms
   after each switch it reads the foreground window's thread and every thread of the watched thread's process.
3. In a console window, 30 more requests posted as `SwitchToAsync` posts them but confirmed on conhost's thread: what
   the product would get once it knows that thread.
4. 30 presses of the user's switch hotkey (the language hotkey in the registry; Windows' default Left Alt+Shift when
   none is set): one `SendInput` call each, by virtual key and scan code, with the spike's marker; the watched thread's
   layout is polled about every millisecond until it changes (300 ms at most). Then the modifier keys
   (`GetAsyncKeyState`; any left down is released), the menu mode, the focus and the foreground are checked.
5. With `--toggle-setting`, steps 2–4 again with the per-app setting the other way
   (`SPI_SETTHREADLOCALINPUTSETTINGS`, `SPIF_SENDCHANGE`, no registry write), which is restored at once afterwards.
6. The watched thread's layout is restored: a request, else the hotkey.

Click into the field where you type first; nothing is typed. Keep hands off the keyboard and mouse until the beep: a
run takes 15–20 s (up to a minute where requests time out).
