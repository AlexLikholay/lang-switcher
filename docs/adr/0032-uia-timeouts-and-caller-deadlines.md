# ADR-0032: UIA timeouts of 50 ms; shorter budgets are the caller's deadlines

Status: Accepted · 2026-11-30 (spike 016, user decision) · Amends ARCHITECTURE §4.1 (platform worker)

## Context
ARCHITECTURE §4.1 gives every UIA call on the platform worker a timeout of 30 ms, the verification budget (§11.2, ADR-0008). UI Automation's only timeouts are `IUIAutomation2.ConnectionTimeout` and `TransactionTimeout`. Spike 016 measured them on Windows 11 26H2 ([report](../spikes/016-uia-verification.md)):
- **Settable values:** both refuse every value from 0 to 49 ms with `E_INVALIDARG`, keeping their defaults of 2000 and 20000 ms. They take 50 ms and more.
- **Scope:** the values apply to the whole process; a second `CUIAutomation8` reads the values set on the first.
- **A hung window with 50 ms:** a call into a window whose UI thread is blocked fails with `UIA_E_TIMEOUT` after 51–53 ms at the median, 65–67 ms at p95 and 116 ms at most, through UIA's Win32 proxy and through a provider in the hung process alike.
- **The same window with the defaults:** the read blocks for 2 s with the element taken from the window, and with an element kept from before until the window answers again (the transaction timeout is 20 s).
- **Responsive applications:** a whole verification read took under 6 ms at p95 (Word 19 ms).

## Decision
- The platform worker's UI Automation client sets `ConnectionTimeout` and `TransactionTimeout` to 50 ms, the smallest values UIA accepts, once for the process.
- **Shorter budgets are deadlines:** a budget shorter than a UIA call can take is the caller's deadline. These are the verification's 30 ms (ADR-0008) and the focus provider's 50 ms for a snapshot of a focus it cannot classify (ticket 070). At the deadline the caller stops waiting and takes `Unavailable`, or the `Unknown` snapshot; the late result is dropped.
- **A busy worker answers at once:** while the worker is still inside a call, a verification is `Unavailable` at once rather than waiting behind it. A focus change meanwhile publishes the `Unknown` snapshot and is classified when the worker is free.

## Consequences
- **No waiting:** no caller waits on UIA beyond its budget. A hung application costs the worker one call of at most about 120 ms per request, not seconds; the engine never waits on the worker beyond its budget (ADR-0016).
- **Where the tickets' deadlines come from:** ticket 070's snapshot within 50 ms and ticket 071's `Unavailable` within 30 ms come from those deadlines, not from UIA's timeouts.
- **ARCHITECTURE §4.1** reads: "UIA's timeouts are 50 ms, the minimum it accepts (ADR-0032); a caller's shorter budget is its own deadline."
