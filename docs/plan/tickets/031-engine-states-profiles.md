# 031 — Engine states, app profiles, password policy [cloud]

| Field | Value |
|---|---|
| Milestone | M2 — Core on the fake platform + golden pairs |
| Environment | `cloud` |
| Size | M |
| Status | Todo |
| Blocked by | 026 |
| Blocks | 032, 061, 070, 090, 095 |

## Goal
The engine state machine and the per-app policy that decides whether the engine may act at all, including the `Unknown` password rule.

## Scope
**In**
- States `Active`, `Paused`, `Excluded`, `PasswordField`, `Unsupported`, `Degraded`; transitions from focus snapshots, profiles, elevation, pack load failures and user pause; state-change events (for the tray).
- `data/profiles/app-profiles.json`: schema, parser, validation; built-in entries: password managers and remote/VM clients `disabled` (ARCHITECTURE §6), Word quirk; recommendations from spike 016 applied.
- Profile fields `mode`, `verification`, `passwordUnknown` (default `block`), quirks; resolution by process name (case-insensitive); user overrides merge on top.
- `PasswordStatus.Unknown` → `NoAction(PasswordUnknown)` unless `passwordUnknown: allow`.
- Arming published per state (only `Active` arms).
- Content-free diagnostics counters (enums/numbers only).
- **From 016** ([report](../../spikes/016-uia-verification.md#for-031-profile-defaults)):
  - **Default profile:** unknown applications, browsers, Notepad, Word, Telegram, Slack and Discord keep `normal`, `verification: preferred`, `passwordUnknown: block`.
  - **Terminals** (Windows Terminal, conhost, OpenConsole) get `verification: required`: UIA cannot see a no-echo password prompt, but what is typed there never reaches the buffer, so a verified correction aborts on the mismatch.
  - **Java** stays blocked by `Unknown`: a Swing window answers with its frame.
  - **VS Code**'s editor always mismatches. Open question: accept that, or a quirk that treats its verification as unavailable.
  - **Console process names:** a conhost window's foreground process is the program in it (`cmd.exe`), while its UIA element's process is `conhost.exe`. Profiles match whichever 070 names.
- **From 020:** `FakeFocusContextProvider.Publish(snapshot)` sets `Current` and raises `Changed`; it starts with the default (unclassified) snapshot.
- **From 021:** the engine follows `IFocusContextProvider` (focus snapshots are engine inputs, `FocusInput`), and the token buffer already keeps nothing while the focus is not classified or is a password field (`TokenBuffer.Apply(FocusSnapshot)`); a snapshot of another focus context resets it, and a focus change in the middle of a token leaves the rest of the token incomplete. The state machine can take the same inputs.
- **From 024:** `AppProfile(ProfileMode Mode, VerificationRequirement Verification)` (Core, internal) is what the decision policy reads of a profile: `ThresholdSetFor(canReadText, isAllCaps)` gives the set, or none where verification is required and the text cannot be read (`NoAction(VerificationRequired)`); an unknown mode decides with the strict sets, an unknown requirement requires verification. `ProfileMode` has no `disabled`: such an application should not reach the policy (`Excluded`). The engine decides with `AppProfile.Default` (`normal`, `preferred`): pass the profile resolved for the focus the token was typed in.
- **From 026:** the engine arms the gate (`Engine.PublishArming`) for a classified focus whose password status is `NotPassword`; an `Unknown` status is not armed (decision of 2026-12-04, ADR-0024), so the profiles that allow it, and the engine states (`Paused`, `Off`, `Learning`), must be added to that one rule. Arming is published from each followed focus snapshot, on change, and disarmed when `Run` ends. `Decision.Convert.ThresholdSet` names the set that decided; `NeedsVerification` is true for the verified sets.

**Out:** platform detection of these facts (070); profile editor (095).

## References
ARCHITECTURE §4.2, §6, §9; ADR-0008, ADR-0010, ADR-0011, ADR-0024; CONTEXT: app profile, focus context, password status.

## Projects and interfaces
`Core` (state machine, profile model and resolver), `data/profiles/app-profiles.json`, `Core.Tests`.

## Acceptance criteria
- [ ] State-transition table fully tested (every state × every event).
- [ ] `keepassxc.exe`, `1password.exe`, `mstsc.exe`, `vmconnect.exe` → `Excluded`; elevated foreground → `Unsupported`.
- [ ] Missing pack for a language → `Degraded` for that language: no automatic correction to/from it, manual conversion still works.
- [ ] `Unknown` password status → no conversion and reason `PasswordUnknown`; with a profile `passwordUnknown: allow` → converts.
- [ ] Invalid profiles file → built-in defaults used and a diagnostic raised; no crash.
- [ ] `IDiagnosticsSink` receives no strings derived from tokens (compile-time: API has none).

## Test plan
Unit tests (state machine, profile parsing/resolution) and fake-platform streams per state. Golden forbidden cases: password field, `Unknown` field, excluded app.

## Definition of Done (CLAUDE.md)
- [ ] Acceptance criteria restated, tests listed, task list created
- [ ] Tests written first and observed failing for the right reason
- [ ] Smallest change that makes them pass
- [ ] `dotnet build -warnaserror` and `dotnet test` fully green (no skipped tests)
- [ ] EvalHarness gates: n/a (EvalHarness arrives in 050)
- [ ] Self-review against this ticket, ARCHITECTURE and CLAUDE.md; no dead code or untracked TODOs
- [ ] Docs updated (ticket status, ROADMAP board); commit message references `#031`
- [ ] Report: what was done, test counts, deferred items, open questions
