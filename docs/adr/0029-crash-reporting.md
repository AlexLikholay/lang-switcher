# ADR-0029: Opt out of Windows Error Reporting; content-free crash log

Status: Accepted · 2026-11-27 · Amends ADR-0011 · Amended by ADR-0054

## Context
When a process crashes, Windows Error Reporting (WER) may store a memory dump of it and, depending on system settings, upload it to Microsoft. Our process memory can contain recently typed content: the token buffer, the correction journal (20 entries) and, briefly, clipboard text during selection conversion. A dump would therefore put typed text on disk, breaking the promise of ADR-0011/ADR-0027 even though the OS, not our code, writes it. The installer is a separate process holding no typed content and is not affected.

## Decision
- The app process excludes itself from WER at startup (`WerAddExcludedApplication` for its executable, per user) and does not enable .NET runtime dump creation.
- Unhandled exceptions are recorded in the diagnostics log as content-free data only: exception type, stack trace, app version, OS version, engine state. Exception messages are not logged, because they may contain data.
- After a crash the hook is gone (the OS removes it with the process); the next start proceeds normally.

## Consequences
- No memory dumps of the app exist locally or at Microsoft; debugging crashes relies on stack traces and reproduction.
- An automated test verifies the exclusion is registered and that a forced crash leaves no dump and no typed text on disk.
