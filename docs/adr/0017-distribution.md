# ADR-0017: Distribution, signing, updates

Status: Accepted · 2026-11-26

## Decision
- Windows 10 22H2+ / 11, x64 (ARM64 not blocked).
- **Velopack** per-user installer, no admin rights; autostart via `HKCU\...\Run`.
- Channels: GitHub Releases + winget.
- **Code signing** via SignPath Foundation's free OSS program (certificate issued to SignPath Foundation; requires OSI license, automated GitHub build, MFA, and a prior release). The very first release may be unsigned or temporarily signed. Signing is mandatory before broad promotion (keylogger-like heuristics in AV).
- **Updates:** off by default; optional isolated checker only notifies about new versions. Delta updates via Velopack when the user enables them.
