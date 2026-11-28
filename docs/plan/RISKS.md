# Lang Switcher — Technical Risks

Status: **Open** · 2026-11-27. Each risk names the ticket(s) that retire it and how retirement is verified. Tickets update the *Status* and *Evidence* columns when they finish. Impact and likelihood: H / M / L.

## Top risks

| ID | Risk | Impact | Likelihood | Retired in | Verified by | Status |
|---|---|---|---|---|---|---|
| R1 | **LL hook removed or too slow.** Windows silently removes `WH_KEYBOARD_LL` hooks that exceed `LowLevelHooksTimeout`; managed callbacks risk GC pauses. | H | M | 011, 075 | Callback p99 < 0.5 ms over 10k events (011); forced-removal test restores the hook within 2 s; 30-min soak with zero lost keys; allocation-free callback (075) | Open (011 part done: p99 ≈ 0.1 ms, measurements log) |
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
| R16 | **CI runner has no interactive desktop** for `RequiresDesktop` tests. | M | M | 011 | Probe outcome recorded; local runs mandatory for `[win]` tickets (ADR-0020) | Retired (011): `windows-latest` has one; the hook tests ran and passed in [run 46203522498](https://github.com/AlexLikholay/lang-switcher/actions/runs/46203522498), so CI runs `RequiresDesktop` unfiltered (`ci.yml`) |
| R17 | **Avalonia memory** above 80 MB tray-only. | M | M | 091, 100 | Measured per ADR-0023 (091); publish-mode comparison (100) | Open |
| R18 | **Privacy leakage** — typed text in logs, exception messages, clipboard handling, crash dumps. | H | L | 002, 031, 072, 090, 104 | Diagnostics API without strings (004/031); clipboard never logged (072); sentinel scan of all app-written files (090, 104); WER exclusion and content-free crash log, forced-crash test leaves no dump (ADR-0029, 090) | Open |
| R19 | **No Right Ctrl** on Copilot-key laptops → manual conversion unusable. | M | H | 074, 094, 097 | Raw-capture detection and alternatives offered (097) | Open |
| R20 | **Undo surprises** — Backspace meant to fix punctuation undoes a correction. | M | M | 027, 098 | Space-only, 3 s window (027); observation in the matrix (098) | Open |
| R21 | **Current layout without a pack** (IME, Dvorak, other languages) → engine must stay silent. | M | L | 023, 031, 032 | Golden case: current layout with no pack → no action | Open |
| R22 | **Noisy perf gate** on shared CI runners tempts loosening the gate. | M | M | 053, 054 | Variance of repeated clean runs below the 20 % threshold (053) | Open |
| R23 | **Cloud sessions cannot reach the SDK or data hosts.** | M | M | H3, 043, 051 | Hosts listed (043, 051); first cloud ticket builds; first pack build succeeds (046) | Open |
| R25 | **The hook relies on measured, undocumented Windows behaviour** (found in 011): `GetKeyState` brings the hook thread's keyboard state up to date (`GetKeyboardState` alone does not), AltGr's synthetic Left Ctrl reports scan code `0x21D`, Right Shift is flagged extended. A Windows change would report wrong modifiers (case, AltGr) and so wrong renderings. | H | L | 011 | `RequiresDesktop` tests check Shift, Caps Lock and AltGr through the real hook on every run, locally and in CI (011) | Open (watched by tests) |
| R24 | **A pending dead key corrupts layout maps** (found in 010). Windows keeps a dead key that was pressed but not completed for the whole session, and `ToUnicodeEx` reads it even with flag `0x4`; a map built at that moment has it combined into its entries (`é` for `e`), which breaks the veto and could convert correct text. | H | L | 010 | Space must type a space in a layout before and after its map is built, else the layout gets an empty map (engine silent for it) and LayoutMapDump fails; `RequiresDesktop` test with a real pending dead key (010). Rebuilding such a map later: 073 | Retired (010) |

## Measurements log

Tickets append measured values here (date, ticket, metric, value, machine).

| Date | Ticket | Metric | Value | Machine |
|---|---|---|---|---|
| 2026-11-29 | 010 | Building `WindowsLayoutService.Installed` (4 installed layouts, 894 map entries) | first 46 ms (JIT, registry); then median 6.7 ms, max 8.0 ms over 30 builds | Dev machine, Windows 11 26H2 build 10.0.26300.9974, x64 |
| 2026-11-29 | 010 | Entries per layout map | US 192, Russian 194, Ukrainian 196, Ukrainian (Enhanced) 196, Russian (Typewriter) 194 | Same |
| 2026-11-29 | 011 | Hook callback (key-state read, classification, queueing), 10,000 injected events in one `SendInput` burst | p50 37 µs, p99 95–105 µs, p99.9 166–195 µs (3 runs each in Debug and Release); max 2.3–3.0 ms in a fresh process (the first callback, JIT), 0.55 ms once warm | Same |
| 2026-11-29 | 011 | Parts of the callback (spike) | the first user32 call of a callback (`GetKeyState`, which brings the key state up to date): p50 ≈ 20 µs in a burst, ≈ 4 µs at typing pace, p99 36–55 µs, max 70–200 µs; later key-state calls ≈ 0.5–2 µs; `CallNextHookEx` 0.1–0.2 µs | Same |
| 2026-11-29 | 011 | `RequiresDesktop` on the CI runner | interactive desktop: hook installed, test window in the foreground, `SendInput` delivered; 216 of 216 `Platform.Windows.Tests` passed | GitHub-hosted `windows-latest` |
