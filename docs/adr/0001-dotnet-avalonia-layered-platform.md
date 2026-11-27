# ADR-0001: .NET 10 + Avalonia with an OS-neutral platform abstraction

Status: Accepted · 2026-11-26

## Context
We need a robust Windows background app, quick to develop, with a path to macOS later. Options: C#/.NET, C++/Win32, Rust core + other UI.

## Decision
- C# on **.NET 10 (LTS)**.
- UI (tray + settings) on **Avalonia** (cross-platform, XAML/MVVM).
- Layering: `Platform.Abstractions` ← `Core` ← (`LanguagePacks`, `UserData`); `Platform.Windows` → `Platform.Abstractions`; `App` is the composition root.
- No Windows types (HWND, HKL, VK) in any port signature; use `LayoutId`, `FocusContextId`, `Keystroke`.

## Consequences
- Core is testable on Linux CI.
- macOS is not blocked: a `Platform.MacOS` adapter plus Avalonia would be enough.
- Managed code in a low-level hook requires discipline (see ADR-0016): the callback must do almost nothing.

## Alternatives rejected
- WPF/WinUI 3: Windows-only UI, blocks macOS.
- C++: slower development for no decisive benefit.
- Rust core: two stacks and FFI overhead.
