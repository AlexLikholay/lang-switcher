# ADR-0010: Security exclusions and elevated windows

Status: Accepted · 2026-11-26

## Decision
- **Password fields** (UIA `IsPassword` or `ES_PASSWORD`): nothing is buffered, analysed or converted — including manual conversion. Until the focused element is classified, keystrokes are not buffered.
- **Default-excluded apps:** password managers (KeePass, KeePassXC, 1Password, Bitwarden, …) and remote/VM clients (mstsc, VMware, VirtualBox, vmconnect, Parsec, AnyDesk, …). Terminals and IDEs are *not* excluded by default; the token filter handles code-like tokens, and users may exclude them.
- **Elevated target windows:** unsupported. The app runs without elevation; UIPI would block our input anyway. Tray shows `Unsupported` state. No elevated helper service.

## Alternatives rejected
- Running elevated / elevated helper: larger attack surface for a keyboard-reading app.
