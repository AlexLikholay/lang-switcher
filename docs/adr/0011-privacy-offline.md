# ADR-0011: Privacy — offline core, no text persistence

Status: Accepted · 2026-11-26 · Amended by ADR-0054

## Decision
- Core performs **no network I/O**. No telemetry.
- The only networked component is an isolated, optional update checker (ADR-0017).
- Typed text is never written to disk or logs. Token buffer, context history (language labels only) and correction journal (20 entries) are in memory only.
- Persisted user data is limited to what the user explicitly adds or what implicit learning creates (ADR-0013).
- Diagnostics: content-free events only. Debug mode with content is explicit, writes to a separate file, auto-disables after 15 minutes and deletes the file.
- Phase 2 personal n-grams: aggregated counts only, DPAPI-encrypted, "delete all" button. Raw text never stored.
