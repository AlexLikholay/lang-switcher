# Spike 017 — Layout switching across applications

| | |
|---|---|
| Ticket | [017](../plan/tickets/017-spike-layout-switching.md) (M1) |
| Date | 2026-12-01 |
| Machine | Dev machine: Windows 11 26H2, build 10.0.26300.10075, x64. Layouts: Ukrainian (Enhanced) `F0A80422`, US `04090409`, Russian under Russian (Ukraine) `04192000`, one per language. No switch hotkey in `HKCU\Keyboard Layout\Toggle`, so Windows' defaults apply (Left Alt+Shift between languages). "Let me use a different input method for each app window" on; measured off as well |
| Tool | [`spikes/layout-switch/`](../../spikes/layout-switch/README.md): throwaway, outside the solution; calls the product's `WindowsLayoutService.SwitchToAsync` |
| Consumed by | [073](../plan/tickets/073-layout-service-complete.md) (layout service complete), [070](../plan/tickets/070-focus-provider.md) (focus provider: console windows); [077](../plan/tickets/077-layout-switch-fallback.md) is not needed |
| Decision | [ADR-0034](../adr/0034-no-hotkey-emulation-fallback.md): no hotkey-emulation fallback; accepted on 2026-12-01 |

## Answers

1. **Drop the fallback (ADR-0034).** `SwitchToAsync` posts `WM_INPUTLANGCHANGEREQUEST` to the window with the keyboard
   focus. In all 15 applications measured, the request switched the layout of that window's thread, 30 of 30 times with
   each value of the per-app setting: 900 requests in total.
   - `SwitchToAsync` confirmed 840 of them within its 50 ms. The median per application was 1.4–3.2 ms; the slowest
     switch took 28.7 ms (Windows Terminal, setting off).
   - The other 60 were in a classic console window. They switched, but `SwitchToAsync` watched the wrong thread and
     returned `false` (answer 3).
   - No application refused the request, so the hotkey fallback of ARCHITECTURE §5.5 step 4 would never have run.
2. **Windows' own switch hotkey does not go through the request.**
   - **In the applications:** an emulated Alt+Shift switched all 15 too, 30 of 30 per setting, at medians of
     2.9–5.1 ms (Windows Terminal 26–28 ms). Nothing came of it: no modifier left down, no menu, no focus or foreground
     change, in 900 presses.
   - **In a window that refuses the request** (the spike's own): an emulated Alt+Shift or Win+Space switched the layout
     every time, and so did the user's physical Alt+Shift and Win+Space. The window received no `WM_INPUTLANGCHANGEREQUEST`,
     only `WM_INPUTLANGCHANGE` afterwards.
   - **So** the fallback could switch a window that refuses the request, but no measured application is such a window.
   - **ADR-0031's rationale** says the request goes to the focus window "as Windows itself does for the user's switch
     hotkey". That is not so on this build; ADR-0034 corrects the rationale, and ADR-0031's decision stands.
   - **Ctrl+Shift** switched nothing: it changes the layout within one language, and each language here has one.
3. **Classic console windows: the product confirms on the wrong thread.**
   - **The wrong thread:** for a conhost window, `GetWindowThreadProcessId` names the console's client (cmd.exe) and one
     of its threads, which has no keyboard layout (`GetKeyboardLayout` returns 0).
   - **The real thread:** the window belongs to a thread of conhost.exe, found with `EnumThreadWindows`. That thread's
     layout is what the user's Alt+Shift changes.
   - **In the product:** `Current` has no layout there, so the engine stays silent, which is safe. `SwitchToAsync`
     returns `false` after its 50 ms, although its request switched conhost's thread 60 of 60 times.
   - **Confirmed on conhost's thread,** the same request takes 1.5–1.6 ms at the median.
   - **No help from the hotkey:** an emulated hotkey would switch the console too, but the product would still confirm
     on cmd's thread. Finding conhost's thread is ticket 073's (user decision, 2026-12-01).
4. **Elevated windows refuse both ways.** In Notepad run as administrator:
   - `PostMessage` failed at once (UIPI), so `SwitchToAsync` returned `false` after 0.2 ms;
   - an emulated Alt+Shift changed nothing, although `SendInput` reported its events inserted (UIPI drops them);
   - the user's own Alt+Shift worked.

   The product leaves elevated windows alone anyway: they are `Unsupported` (ADR-0010).
5. **The per-app setting makes no difference to the switch itself.** Every application switched 30 of 30 with either
   value, at the same speed. The one exception is Windows Terminal's tail with the setting off: p95 25.6 ms instead of
   3.0 ms. What the setting changes for the other applications was measured in ticket 013.
6. **Which threads take the layout.**
   - **The focus window's thread:**
     - the foreground window's own thread in 11 applications;
     - another thread in Notepad (`RichEditD2DPT`);
     - a thread of another process in Calculator and Settings: the app's `Windows.UI.Core.CoreWindow` inside
       ApplicationFrameHost's `ApplicationFrameWindow`;
     - none in conhost (answer 3).
   - **The user's switch** changes the focus thread only. The foreground window's thread keeps its layout in Notepad,
     Calculator and Settings.
   - **The request** changes the focus thread and, 20 ms later, every other thread of the same process that has a layout
     too, in 14 of 15 applications (Notepad's top-level thread included). Two exceptions: in Word only the focus thread
     changed (1 of its 69 threads with a layout), and ApplicationFrameHost, another process, kept its layout.
   - **An emulated hotkey**, like the user's, left the other threads of the process as they were.

## Method

- **The tool** builds the product's `WindowsLayoutService` once and takes the layout ids from its `Installed`. A run
  starts when the user presses Ctrl+Shift+F9 with the caret in a field of the application (README of the tool). A run
  has four steps:
  1. **30 requests:** `SwitchToAsync(target, 50 ms)`, each to the layout after the current one in the installed list,
     so that each is a change, 70 ms apart. After a `false` the tool watches 250 ms longer for a late switch. 20 ms after
     each switch it reads the foreground window's thread and every thread of the focus thread's process.
  2. **Console windows only: 30 more requests,** posted as `SwitchToAsync` posts them but confirmed on conhost's real
     thread (second version of the tool).
  3. **30 presses of the switch hotkey:** Left Alt down, Left Shift down, both up, by virtual key and scan code in one
     `SendInput` call, with the spike's marker. Each press is watched until the focus thread's layout changes (300 ms at
     most). Then the tool checks the modifier keys (`GetAsyncKeyState`), the menu mode (`GetGUIThreadInfo` flags), the
     focus and the foreground.
  4. **The other setting value:** the per-app setting is turned the other way for this session only
     (`SPI_SETTHREADLOCALINPUTSETTINGS` with `SPIF_SENDCHANGE`, no registry write), steps 1–3 run again, and the setting
     is restored at once (user decision). Then the layout is restored.
- **The user's own switch:** before each run the user pressed Alt+Shift twice. A sampler, running every 20 ms between
  runs and paused during them, recorded which threads' layouts changed. Switches the user made while looking for the
  next application were recorded the same way, outside the runs.
- **Self-test:** three windows of the tool's own process.
  - **Windows:** an Edit control with the focus; a window with the focus that returns without `DefWindowProc` for
    `WM_INPUTLANGCHANGEREQUEST`; and such a refusing window as the parent of an Edit with the focus.
  - **Chords:** Alt+Shift (12 presses), Ctrl+Shift (12) and Win+Space (6).
  - **Message counts:** each window counts the requests and `WM_INPUTLANGCHANGE` its top-level window receives.
  - **The user's own keys:** in a `hold` run the user pressed Alt+Shift three times and Win+Space once in the refusing
    window.
- **Rounds:**
  - **Round 1:** every application plus an elevated cmd.
  - **Round 2:** conhost again, with its real thread, and Notepad as administrator.
  - **Round 3:** VS Code, missing from round 1.
  - **In total:** 18 runs, 1,131 requests and 1,050 emulated presses, plus the self-test's 90 requests and 90 presses.
  - **Discarded:** round 1's conhost and elevated cmd runs, which watched cmd's thread (finding 3). The elevated cmd's
    second half also stopped after 21 requests, when the foreground changed.
- **Applications:**
  - **Versions read during the runs:** Edge 158.0.4370.45, Telegram 7.4.7, Slack 4.53.292, Discord 1.0.9270,
    Settings 10.0.26100.8875.
  - **The others** are the installations spike 016 measured a day earlier, not read again: Notepad, Word (not
    activated), Chrome, Firefox, VS Code, Windows Terminal (PowerShell), conhost (cmd, started as `conhost.exe cmd.exe`),
    a Swing window (`spikes/uia/SwingProbe.java` on Corretto 21.0.13) and KeePassXC.
  - **Calculator and Settings** are the inbox UWP applications.
- **Content-free:** the tool types nothing and reads no text. It records window classes, process names, threads, layout
  ids and durations.
- **Statistics:** percentiles are nearest-rank, as in 015 and 016. Times run from the call: from `SwitchToAsync` to its
  result, its thread-pool hop included, as the engine awaits it; for a hotkey, from the `SendInput` call until the poll
  saw the change. Raw results are content-free JSON lines in `spikes/layout-switch/results/`, which is not committed.

## Results per application

30 switches per cell, times in ms from the call: p50 / p95 / max. "On" and "off" are the values of "Let me use a
different input method for each app window".

| Application | Request (`SwitchToAsync`), on | Request, off | Emulated Alt+Shift, on | Emulated Alt+Shift, off |
|---|---|---|---|---|
| Notepad | 30/30 · 2.9 / 4.5 / 8.0 | 30/30 · 3.0 / 4.4 / 4.4 | 30/30 · 3.3 / 3.4 / 3.6 | 30/30 · 3.2 / 3.4 / 3.9 |
| Word (not activated) | 30/30 · 1.4 / 2.9 / 2.9 | 30/30 · 1.4 / 2.9 / 3.0 | 30/30 · 3.2 / 3.3 / 3.4 | 30/30 · 3.2 / 3.4 / 3.7 |
| Chrome | 30/30 · 1.6 / 3.0 / 3.1 | 30/30 · 1.5 / 3.0 / 3.1 | 30/30 · 3.2 / 3.5 / 3.5 | 30/30 · 3.2 / 3.9 / 3.9 |
| Edge | 30/30 · 1.5 / 2.8 / 3.0 | 30/30 · 1.5 / 2.9 / 3.0 | 30/30 · 3.3 / 4.2 / 5.2 | 30/30 · 3.2 / 3.9 / 4.8 |
| Firefox | 30/30 · 1.6 / 2.1 / 2.1 | 30/30 · 1.6 / 1.9 / 2.0 | 30/30 · 3.6 / 4.0 / 4.3 | 30/30 · 3.6 / 3.9 / 3.9 |
| Telegram Desktop | 30/30 · 1.7 / 1.8 / 1.9 | 30/30 · 1.6 / 1.9 / 1.9 | 30/30 · 3.0 / 3.3 / 3.6 | 30/30 · 2.9 / 3.4 / 3.5 |
| VS Code | 30/30 · 3.2 / 5.2 / 19.9 | 30/30 · 3.1 / 3.4 / 3.6 | 30/30 · 5.1 / 5.9 / 6.4 | 30/30 · 5.1 / 6.1 / 6.8 |
| Slack | 30/30 · 1.5 / 2.5 / 2.9 | 30/30 · 1.7 / 1.8 / 1.8 | 30/30 · 3.2 / 3.6 / 3.8 | 30/30 · 3.0 / 3.6 / 3.8 |
| Discord | 30/30 · 1.6 / 3.0 / 3.5 | 30/30 · 1.8 / 3.2 / 3.3 | 30/30 · 3.5 / 3.9 / 4.0 | 30/30 · 3.6 / 4.1 / 4.3 |
| Windows Terminal | 30/30 · 2.9 / 3.0 / 3.0 | 30/30 · 1.6 / 25.6 / 28.7 | 30/30 · 26.0 / 30.4 / 31.1 | 30/30 · 27.6 / 30.6 / 30.6 |
| conhost (cmd) | 0/30: `false` after 50.5; switched 30/30 | 0/30: `false` after 50.4; switched 30/30 | 30/30 · 3.1 / 3.7 / 3.7 | 30/30 · 3.3 / 3.6 / 3.6 |
| conhost, confirmed on conhost's thread | 30/30 · 1.6 / 2.9 / 2.9 | 30/30 · 1.5 / 3.0 / 3.1 | — | — |
| Java Swing | 30/30 · 1.6 / 3.0 / 3.0 | 30/30 · 1.7 / 3.1 / 3.2 | 30/30 · 3.3 / 3.8 / 3.8 | 30/30 · 3.4 / 3.6 / 3.8 |
| KeePassXC | 30/30 · 1.8 / 2.9 / 3.0 | 30/30 · 1.7 / 2.9 / 2.9 | 30/30 · 3.5 / 4.0 / 4.0 | 30/30 · 3.4 / 4.0 / 4.1 |
| Calculator (UWP) | 30/30 · 2.8 / 3.0 / 3.1 | 30/30 · 2.5 / 3.0 / 3.1 | 30/30 · 3.5 / 6.5 / 6.7 | 30/30 · 3.4 / 3.7 / 5.9 |
| Settings (UWP) | 30/30 · 1.7 / 3.1 / 3.2 | 30/30 · 1.7 / 3.0 / 3.0 | 30/30 · 3.4 / 4.4 / 4.8 | 30/30 · 3.4 / 4.3 / 4.9 |
| Notepad as administrator | 0/30: `PostMessage` refused (UIPI), `false` after 0.2 | 0/30, the same | 0/30 | 0/30 |

**Side effects:** none in any run. No modifier was left down, no menu opened, and neither the focus nor the foreground
changed, after a request or after a press. The user saw nothing besides the language indicator. A round-1 run in a
console took about 45 s: every request timed out at 50 ms and was followed by 250 ms of watching, and every press by
300 ms.

**Hotkey order:** the emulated Alt+Shift moved through the languages in the order of the language list, uk → ru → en →
uk. Each target was one press away.

## Threads

| Application | Foreground window / focus window | Focus window's thread | The user's Alt+Shift changed | The request changed (20 ms later) |
|---|---|---|---|---|
| Notepad (also as administrator) | `Notepad` / `RichEditD2DPT` | another thread of the process | the focus thread; the top-level thread kept its layout | every thread of the process (13), the top-level thread included |
| Word | `OpusApp` / `_WwG` | the same | that thread | that thread only: 1 of 69 threads with a layout |
| Chrome, Edge, Slack, Discord, VS Code | `Chrome_WidgetWin_1` / the same window | the same | that thread | every thread of the process (17, 24, 13, 14, 12) |
| Firefox | `MozillaWindowClass` / the same window | the same | that thread | every thread (56) |
| Telegram, KeePassXC | `Qt…QWindowIcon` / the same window | the same | that thread | every thread (29, 11) |
| Windows Terminal | `CASCADIA_HOSTING_WINDOW_CLASS` / `Windows.UI.Input.InputSite.WindowClass` | the same | that thread | every thread (10) |
| Java Swing | `SunAwtFrame` / the same window | the same | that thread | every thread (6) |
| Calculator, Settings | `ApplicationFrameWindow` (ApplicationFrameHost) / `Windows.UI.Core.CoreWindow` (CalculatorApp, SystemSettings) | a thread of the app's process; Calculator's runs at low integrity | the app's thread; ApplicationFrameHost's kept its layout | every thread of the app's process (14, 35), not ApplicationFrameHost's |
| conhost | `ConsoleWindowClass` / none | none. `GetWindowThreadProcessId` names a cmd.exe thread without a layout; the window is conhost's | conhost's thread | every thread of conhost (4) |

- **How it was read:** "Every thread" counts the threads of the process whose `GetKeyboardLayout` is not 0. After an
  emulated press all of them had the new layout only when it happened to be theirs already: at most 10 of 30 presses,
  none in Windows Terminal.
- **Windows Terminal oddity:** the first of the user's two presses switched the layout and switched it back 32 ms later;
  the second press switched it normally. Seen once.

## Self-test: what goes through the request

| Window (per-app setting on) | Request (`SwitchToAsync`) | Requests its top-level window received | Emulated Alt+Shift | Emulated Win+Space | Ctrl+Shift |
|---|---|---|---|---|---|
| An Edit control has the focus | 30/30 · 1.7 / 3.1 / 7.0 | 0: the Edit's `DefWindowProc` switched | 12/12 · 2.1 / 3.2 / 3.2 | 6/6 · 3.1 / 3.6 / 3.6 | 0/12 |
| The window has the focus and refuses | 0/30: `false` after 50.3, never later | 30, all refused | 12/12 · 2.0 / 3.6 / 3.6; 0 requests, 12 `WM_INPUTLANGCHANGE` | 6/6 · 2.9 / 3.7 / 3.7; 0 requests, 6 changes | 0/12 |
| A refusing parent of an Edit with the focus | 30/30 · 1.6 / 2.1 / 3.1 | 0: the Edit switched without asking its parent | 12/12 · 2.1 / 3.3 / 3.3 | 6/6 · 1.8 / 2.0 / 2.0 | 0/12 |
| The refusing window, the user's physical keys | — | — | 3 presses: 3 switches, 0 requests, 3 changes | 1 press: 1 switch, 0 requests, 1 change | — |

A window refuses a switch only when it is itself the focus window. A request posted to a child control is handled by
that control's `DefWindowProc`, whatever its parent does.

## What the fallback would have needed

Recorded for the ADR; ticket 077 implements none of it.

- **The hotkey from the registry:** `HKCU\Keyboard Layout\Toggle`. "Language Hotkey" (or the older "Hotkey") "1" is Left
  Alt+Shift, "2" Ctrl+Shift, "3" none and "4" the grave accent. "Layout Hotkey" switches layouts within one language.
  Nothing is set on this machine, and Windows' default Left Alt+Shift applied.
- **A user without a hotkey** leaves only Win+Space, which shows a flyout.
- **Several presses:** each press moves to the next language in the list. A target can need N − 1 presses, each
  confirmed: 3–5 ms each here, about 30 ms in Windows Terminal.
- **Keys others can see:** the presses are keys. They reach the application and any tool that watches the keyboard,
  this product's own hook included, which would have to recognise them by the correction marker.
- **No help where the request fails:** an elevated window drops both (UIPI), and in a console the confirmation watches
  the wrong thread either way.

## Recommendations

### For 073: layout service complete

1. **Console windows:** find the real thread of a `ConsoleWindowClass` foreground window and use it for `Current` and
   `SwitchToAsync`.
   - **How the spike did it:** `EnumThreadWindows` over the threads of conhost.exe, cached per window.
   - **Until then:** a console has no current layout, the engine stays silent there, and a switch is never confirmed.
   - **The request itself** needs no change: posted to the console window, it switches conhost's thread.
2. **User switches:** the user's own switch reaches no window as a request and changes only the focus thread's layout.
   It does not reach Notepad's top-level thread or ApplicationFrameHost's. Detect it on the focus thread (as "From 015"
   says), since nothing can be read from `WM_INPUTLANGCHANGEREQUEST`.
3. **Confirmation stays on the focus thread.** The request moved every thread of the target's process in 14 of 15
   applications, but not in Word.
4. **Keep the 50 ms budget.** The slowest confirmed switch was 28.7 ms (Windows Terminal, setting off); Windows
   Terminal also showed a p95 of 25.6 ms.
5. **Either value of the per-app setting** switches the same way. 013's measurements of what each value does to other
   applications stand.
6. **Elevated windows:** `SwitchToAsync` returns `false` at once there, since `PostMessage` fails. Its remarks already
   say so; now it is measured.

### For 070: focus provider

- **Console windows:** `GetWindowThreadProcessId` names the client (cmd.exe here) and one of its threads, which has no
  layout. The window, its thread and, per 016, its UI Automation element are conhost's. Choose which process name a
  profile matches (016's open point 10).
- **UWP applications:** the focus window is the app's `CoreWindow` in its own process (CalculatorApp, SystemSettings),
  inside ApplicationFrameHost's frame. The foreground process is ApplicationFrameHost, the focus window's process is the
  app's. Calculator runs at low integrity, which is below ours and therefore not elevated.

## Not measured

- **Windows 10.**
- **Other hotkey setups:**
  - several layouts for one language (here Ctrl+Shift had nothing to switch);
  - a user without a switch hotkey, or with Ctrl+Shift or the grave accent as the language hotkey;
  - Win+Space in real applications (only in the self-test windows).
- **An elevated console window:** round 1's run watched cmd's thread and stopped early. Elevated Notepad stands for
  elevated windows.
- **Remote desktop, virtual machine and game windows:** excluded by default (ADR-0010).
- **IME layouts (CJK).**
- **Word's other threads:** whether they take the new layout later. The spike read them 20 ms after the switch.

## Open questions

1. **073:** how should a console window's real thread be found, both reliably and cheaply on every foreground change?
   The spike's way is `EnumThreadWindows` over conhost's threads, cached per window. A cheaper source may exist.
