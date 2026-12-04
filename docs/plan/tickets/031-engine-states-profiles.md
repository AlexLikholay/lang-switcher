# 031 — Engine states, app profiles, password policy [cloud]

| Field | Value |
|---|---|
| Milestone | M2 — Core on the fake platform + golden pairs |
| Environment | `cloud` |
| Size | M |
| Status | Done |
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
- [x] State-transition table fully tested (every state × every event). `EngineStateMachineTests.EachState_OnEachEvent_GoesToTheStateOfTheTable` (6 states × 8 events: pause, resume, a field, a password field, an excluded app, an elevated window, an unknown field, a focus not classified; `TheTable_CoversEveryStateAndEveryEvent`), with the precedence, resume, `Degrade` and per-state capability tests of the class (87).
- [x] `keepassxc.exe`, `1password.exe`, `mstsc.exe`, `vmconnect.exe` → `Excluded`; elevated foreground → `Unsupported`. `EngineStatesTests.AnExcludedApplication_IsNeitherArmed_NorBuffered_NorConvertedManually` (the four), `AnElevatedWindow_IsUnsupported_NeitherArmed_NorConvertedManually`; `AppProfilesTests.PasswordManagers_AndRemoteAndVirtualMachineClients_AreDisabled_ByDefault` (case-insensitive).
- [x] Missing pack for a language → `Degraded` for that language: no automatic correction to/from it, manual conversion still works. `EngineStatesTests.AnEnabledLanguageWithoutAPack_IsDegraded_AndTheOthersStillCorrect`, `ManualConversion_ReachesALanguageWithoutAPack_AfterTheTextsThatScore`, `ManualConversion_FromALanguageWithoutAPack_StillWorks`; to and from it the policy already answers no candidate and `NoPack` (023, 024).
- [x] `Unknown` password status → no conversion and reason `PasswordUnknown`; with a profile `passwordUnknown: allow` → converts. `DecisionPolicyProfileTests` (9); `EngineStatesTests.AnUnknownPasswordStatus_IsNotArmed_AndConvertsNothing_UnderTheDefaultProfile`, `ABoundaryHeldInAnUnknownField_IsNoAction_PasswordUnknown`, `AnUnknownPasswordStatus_IsArmed_AndConverts_WhereTheUsersProfileAllowsIt`.
- [x] Invalid profiles file → built-in defaults used and a diagnostic raised; no crash. `AppProfilesTests.InvalidUserOverrides_AreDropped_TheBuiltInsUsed_AndADiagnosticCounted` (the built-in file is embedded and checked by the built-in tests; `AnInvalidDocument_IsRejected`, 24 documents).
- [x] `IDiagnosticsSink` receives no strings derived from tokens (compile-time: API has none). `DiagnosticsSinkTests` (ticket 004) holds the API to enums and durations; the new counters are `EngineState`, `ProfileDiagnostic` and two `NoActionReason`s.

## Test plan
Unit tests (state machine, profile parsing/resolution) and fake-platform streams per state. Golden forbidden cases: password field, `Unknown` field, excluded app.

## Definition of Done (CLAUDE.md)
- [x] Acceptance criteria restated, tests listed, task list created
- [x] Tests written first and observed failing for the right reason (against stubs that compiled: a machine always `Active`, no profiles, no `PasswordUnknown` rule, no pause)
- [x] Smallest change that makes them pass
- [x] `dotnet build -warnaserror` and `dotnet test` fully green (no skipped tests): 1736 tests on Linux in 8 projects
- [x] EvalHarness gates: n/a (EvalHarness arrives in 050)
- [x] Self-review against this ticket, ARCHITECTURE and CLAUDE.md; no dead code or untracked TODOs
- [x] Docs updated (ARCHITECTURE §3, §4.2, §5.1, §5.4, §6; CONTEXT: engine state, app profile, gate arming, engine settings, engine input; data/profiles/README.md; tickets 032, 061, 070, 090, 095; ROADMAP board); commit message references `#031`
- [x] Report: what was done, test counts, deferred items, open questions

## Implementation notes (2026-12-04)
- **Decisions (user, 2026-12-04)**, asked before the tests were written, where the ticket read two ways:
  - *Degraded arms the gate as `Active` does:* an enabled language without a pack degrades the engine (the tray shows it), but the languages with packs are corrected as before; only automatic correction to or from that language stops, which the policy did already (no candidate, `NoPack`). "Only `Active` arms" reads "only `Active` and `Degraded`".
  - *Manual conversion to a language without a pack:* its texts join the cycle after every text that scores, in installed order (from it worked already).
  - *Manual conversion in the states:* `Paused` stops automatic correction only; `Excluded` and `Unsupported` buffer nothing and convert nothing, like `PasswordField`.
  - *The built-in profiles are embedded in Core*, so the exclusions cannot be lost with a file; "an invalid profiles file" is the user's overrides, which are then dropped whole with a diagnostic.
- **Decided while implementing, from the docs:** where states apply together the first of `Paused`, `Unsupported`, `Excluded`, `PasswordField`, `Degraded`, `Active` wins; overrides merge field by field; a focus that is not classified or has an unknown password status leaves the state `Active` (the arming and the policy keep it safe); `Off` and `Learning` (named in 026's note) are not states of ARCHITECTURE §4.2 and were not added; VS Code keeps the default (no quirk: its mismatches are safe); the shells `cmd`, `powershell`, `pwsh` get `verification: required` beside conhost, so either name 070 picks is covered.
- **Design** (Core):
  - `EngineState` (public), `EngineStateMachine` (internal: `Follow`, `Pause`, `Resume`, `Degrade`; `CorrectsAutomatically`, `FocusMayBuffer`, `FocusAllowsManualConversion`).
  - `AppProfile` gains `PasswordUnknown` (`PasswordUnknownPolicy`), `IsDisabled` and `Quirks` (`AppQuirks.WordAutoCorrect`) and `AllowsAutomaticCorrection(status)`; `ProfileMode` keeps no `disabled` (the 024 tests keep an unknown mode strict).
  - `AppProfiles` (public): `BuiltIn` from the embedded `data/profiles/app-profiles.json` (read with source-generated System.Text.Json from the resource stream: Core uses no file APIs, rule 6), `WithUserOverrides(json, sink)`, `For(processName)`; `EngineSettings.Profiles`. `ProfileDiagnostic.InvalidUserProfiles`.
  - `NoActionReason.NotActive` and `PasswordUnknown`, first in the enum (preconditions); `DecisionPolicy.Decide` checks them first.
  - `Engine`: `Pause()`, `Resume()` (engine inputs), `State` (any thread), `StateChanged` (engine thread; handler faults counted as `InternalError`); the profile of each followed snapshot; arming from the state and the profile; `NotActive` for a boundary held in another state; `TokenBuffer.Apply(snapshot, mayBuffer)`; a pause closes the undo window.
  - *Degraded is found when the engine starts, on its thread:* an enabled language whose pack facts or character model are missing. The lexicon is not looked up then: the engine's tests count lexicon look-ups as decisions (`WhileLookingUp`, `LookupThreads`), and a pack that failed to load gives none of its parts. So `State` reads `Active` until `Run` starts, then `Degraded` is raised. A fault while looking (a provider that throws, as the E2E fault test's) is counted as `InternalError` and leaves the engine `Degraded`: it runs on (ADR-0016). Found by the first Windows CI run, where that E2E test timed out waiting for the arming.
- **Tests:** Core.Tests 1001 (+181: `EngineStateMachineTests` 87, `AppProfilesTests` 66, `EngineStatesTests` 18, `DecisionPolicyProfileTests` 9, `TokenBufferTests` +1); App tracer classes run on Linux with the in-process runner (46, green).
- **Checked:** 9 mutations, each failing the tests meant for it, then reverted: arming ignoring the state (7 failures) or the profile's allow (1), the policy ignoring `Unknown` (3), deciding while not active (1), manual conversion in an excluded app (2), buffering where forbidden (`TokenBufferTests`), case-sensitive names (13), no field merge (23), no state counter (1).
- **CI:** [run 47368785813](https://github.com/AlexLikholay/lang-switcher/actions/runs/47368785813) (push) on `a2dc33d`: both jobs green (Linux 95 s, Windows 173 s); on `ubuntu-latest` 1736 tests in 8 projects, on `windows-latest` 2168 in 11, none failed or skipped. The first run, on `412d286`, failed on Windows (the fault at the start, above).
- **Known limitations** (each owned by the ticket named): a selection converts only to languages with packs (029's source detection needs their alphabets); the process names of remote and VM clients are not yet checked in real applications (098); the profile editor writes the overrides (095, stored by 061).
