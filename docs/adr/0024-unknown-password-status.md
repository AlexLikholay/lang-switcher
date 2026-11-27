# ADR-0024: Unknown password status disables automatic correction

Status: Accepted · 2026-11-27 (planning session) · Amends ADR-0008, ADR-0010

## Context
When UI Automation cannot classify the focused element (Java, games, custom-drawn controls, timeouts), ADR-0008 would still auto-correct with the stricter unverified thresholds. Classic passwords are wrong-layout words (`gfhjkm` = «пароль»): auto-correcting an undetected password field silently changes the user's password.

## Decision
- `FocusSnapshot` carries `PasswordStatus = Password | NotPassword | Unknown`. `NotPassword` requires positive evidence (UIA `IsPassword == false` on a resolved element, or a standard edit control without `ES_PASSWORD`).
- `Unknown` ⇒ **no automatic correction** (`NoAction(PasswordUnknown)`), unless the app profile explicitly allows it (`passwordUnknown: allow`; default `block`). Manual conversion is unaffected.
- A profile with `verification: required` and verification unavailable ⇒ `NoAction(VerificationRequired)`.

## Consequences
- Lower coverage in apps without UIA, accepted under the governing principle; users or built-in profiles can opt in per app.
