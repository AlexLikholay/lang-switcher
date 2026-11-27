# Lang Switcher — Technical Risks

Status: **Open** · 2026-11-27. Each risk names the ticket(s) that retire it and how retirement is verified. Tickets update the *Status* and *Evidence* columns when they finish. Impact and likelihood: H / M / L.

## Top risks

| ID | Risk | Impact | Likelihood | Retired in | Verified by | Status |
|---|---|---|---|---|---|---|
| R1 | **LL hook removed or too slow.** Windows silently removes `WH_KEYBOARD_LL` hooks that exceed `LowLevelHooksTimeout`; managed callbacks risk GC pauses. | H | M | 011, 075 | Callback p99 < 0.5 ms over 10k events (011); forced-removal test restores the hook within 2 s; 30-min soak with zero lost keys; allocation-free callback (075) | Open |
| R2 | **Gate hold/replay corrupts input** — reordering, lost key-ups, auto-repeat, stuck modifiers. | H | M | 012, 015, 075 | `RequiresDesktop` tests typing during a hold, watchdog replay, `GetAsyncKeyState` after replay; soak (075) | Open |
| R3 | **Re-injected boundary keys** (flagged injected) mishandled by some apps, games or anti-cheat. | M | M | 012, 098 | Unarmed boundaries are never re-injected (012 test); real-app matrix (098) | Open |
| R4 | **Unicode injection misbehaves** in some apps (autocomplete, Word AutoCorrect, Java, games). | H | M | 013, 098 | Test windows incl. `ʼ`, `ї`, non-BMP (013); 15-min protocol per app (098) | Open |
| R5 | **UIA verification too slow or unavailable** in key apps (Chromium/Electron, Word). | H | M | 016, 071 | Spike p50/p95 per app vs 30 ms (016); `Unavailable` within 30 ms (071) | Open |
| R6 | **UIA calls hang** (cross-process COM) and block threads. | H | M | 016, 070 | Hung test provider → snapshot within 50 ms, no input/engine thread blocked (070) | Open |
| R7 | **Password field not recognised** → a password is silently changed (`gfhjkm` → «пароль»). | H | M | 031, 070, 098 | `Unknown` ⇒ no auto-correction (ADR-0024; 031 tests); `ES_PASSWORD`/UIA tests and browser checks (070); matrix (098) | Open |
| R8 | **Layout switching unreliable** — apps ignore `WM_INPUTLANGCHANGEREQUEST`; per-app input setting. | M | M | 017, 073, 077 | Success-rate table per app (017); integration tests (073); fallback or ADR (077/017) | Open |
| R9 | **Race between correction and watchdog/user typing** (force-open during injection). | H | L | 012, 013, 026 | Atomic single `SendInput` (013); gate epoch → `GateTimeout` on the fake platform (026); fast typing during hold (012) | Open |
| R10 | **uk/ru data quality** — lexicon gaps and noise, ru/uk overlap causing wrong-language conversions, OpenSubtitles frequency noise, `ё`/`е`, apostrophe variants. | H | H | 045, 046, 050, 051, 052 | Per-language stats and spot lists (045); wrong-language ≤ 1/10k and correctable recall ≥ 90 % per direction on the gate split (052) | Open |
| R11 | **Hunspell expansion wrong** (uk_UA affix complexity) → missing or bogus forms. | H | M | 044 | Feature fixtures; 1,000-entry comparison with `unmunch` | Open |
| R12 | **Pack size, memory or cold start over budget** (millions of ru forms). | M | M | 041, 046, 053, 100 | Section sizes (041), mapped memory and load time (046), benchmarks (053), measured budgets on the chosen publish mode (100) | Open |
| R13 | **Calibration overfits, or corpora too small** to support FP ≤ 1/10k. | H | M | 051, 052 | ≥ 300k clean words per language; held-out gate split; 95 % upper bound reported | Open |
| R14 | **Licensing** — mixing CC BY-SA and MPL in a pack; Lebedev wording; accidental NC source. | M | M | 043, 046, H5 | CI licence policy (043); ledger in every manifest (046); legal check before release (104) | Open |
| R15 | **AV/SmartScreen flags the app** as a keylogger. | M | H | 101, 103 | First release documented as unsigned; signed builds verified and observed on a clean VM (103) | Open |
| R16 | **CI runner has no interactive desktop** for `RequiresDesktop` tests. | M | M | 011 | Probe outcome recorded; local runs mandatory for `[win]` tickets (ADR-0020) | Open |
| R17 | **Avalonia memory** above 80 MB tray-only. | M | M | 091, 100 | Measured per ADR-0023 (091); publish-mode comparison (100) | Open |
| R18 | **Privacy leakage** — typed text in logs, exception messages, clipboard handling, crash dumps. | H | L | 002, 031, 072, 090, 104 | Diagnostics API without strings (004/031); clipboard never logged (072); sentinel scan of all app-written files (090, 104). Whether to opt out of Windows Error Reporting dumps (which can contain memory) is decided in 090 — an ADR if it changes a decision | Open |
| R19 | **No Right Ctrl** on Copilot-key laptops → manual conversion unusable. | M | H | 074, 094, 097 | Raw-capture detection and alternatives offered (097) | Open |
| R20 | **Undo surprises** — Backspace meant to fix punctuation undoes a correction. | M | M | 027, 098 | Space-only, 3 s window (027); observation in the matrix (098) | Open |
| R21 | **Current layout without a pack** (IME, Dvorak, other languages) → engine must stay silent. | M | L | 023, 031, 032 | Golden case: current layout with no pack → no action | Open |
| R22 | **Noisy perf gate** on shared CI runners tempts loosening the gate. | M | M | 053, 054 | Variance of repeated clean runs below the 20 % threshold (053) | Open |
| R23 | **Cloud sessions cannot reach the SDK or data hosts.** | M | M | H3, 043, 051 | Hosts listed (043, 051); first cloud ticket builds; first pack build succeeds (046) | Open |

## Measurements log

Tickets append measured values here (date, ticket, metric, value, machine).

| Date | Ticket | Metric | Value | Machine |
|---|---|---|---|---|
| — | — | — | — | — |
