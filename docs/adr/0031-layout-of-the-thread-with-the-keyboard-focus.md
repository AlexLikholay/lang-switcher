# ADR-0031: The layout of the thread with the keyboard focus

Status: Accepted · 2026-11-29 (ticket 015, user decision) · Amends ADR-0009 and ARCHITECTURE §5.5 step 4

## Context
ADR-0009 switches "the foreground window" with `WM_INPUTLANGCHANGEREQUEST` and waits for the confirmation on `GetKeyboardLayout` of "the foreground thread"; ticket 013 implemented `ILayoutService.Current` and `SwitchToAsync` on the thread of the foreground window. Ticket 015's manual check in Notepad (Windows 11 26H2, build 10.0.26300.9974) corrected nothing: the tracer host held 34 boundaries and decided no action on every one. Measured by sampling every 100 ms the foreground window, `GetGUIThreadInfo` of its thread and the keyboard layout of each thread: Notepad's top-level window (class `Notepad`) belongs to one thread, its text control (`RichEditD2DPT`), which has the keyboard focus, to another thread of the same process. The user's switch hotkey (Alt+Shift) changed only the layout of the focus thread (`F0A80422` → `04192000` → `04090409`); the top-level window's thread kept Ukrainian (Enhanced) throughout ("Let me use a different input method for each app window" on). `Current` therefore named a layout the user was not typing in (here one whose language has no pack, so no action), and a switch confirmed on that thread says nothing about the thread the user types in.

## Decision
- The layout the user types in is that of the thread that owns the window with the keyboard focus in the foreground: `GetGUIThreadInfo` of the foreground window's thread gives the focus window (`hwndFocus`), `GetWindowThreadProcessId` its thread. When no window has the focus, the foreground window and its thread stand in.
- `ILayoutService.Current` is that thread's layout. `SwitchToAsync` posts `WM_INPUTLANGCHANGEREQUEST` to the focus window, as Windows itself does for the user's switch hotkey, and confirms on that thread's layout.
- The injector's check that the foreground window is still the one the closing key was typed in (ticket 013) stays on the foreground window: focus moving between the threads of one top-level window does not change it.

## Consequences
- Applications whose text control runs on a thread of its own (Notepad on Windows 11; possibly other XAML-island and WinUI applications) report and switch the layout the user types in.
- Tests reproduce it with a test window whose Edit control runs on a thread of its own. Spike 017 measures it across real applications.
- In a window whose focus is on its own thread nothing changes: the focus window's thread is the foreground window's.
