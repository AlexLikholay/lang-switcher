# Lang Switcher — Architecture

Status: **Accepted baseline** (2026-11-26). Changes to anything here go through a new ADR in [`docs/adr`](adr/). Terms in *italics* are defined in [`CONTEXT.md`](../CONTEXT.md). Amended by ADR-0020 – ADR-0027 (2026-11-27), ADR-0030 and ADR-0031 (2026-11-29), ADR-0032 and ADR-0033 (2026-11-30), ADR-0034 (2026-12-01), ADR-0035 (2026-12-08), ADR-0036 (2026-12-08), ADR-0037 (2026-12-08), ADR-0038 (2026-12-09), ADR-0039 (2026-12-09), ADR-0040 (2026-12-11); the delivery plan is in [`docs/plan`](plan/ROADMAP.md).

---

## 1. Purpose and scope

Lang Switcher is a background Windows application that detects words typed in the wrong keyboard layout and converts them to the intended language, switching the active layout when appropriate. Initial languages: **English, Russian, Ukrainian**. New languages are added by shipping a *language pack*, without engine code changes.

Examples:

| Typed keys (as-typed) | Current layout | Result |
|---|---|---|
| `ghbdtn` | en | `привет` (ru) |
| `руддщ` | ru | `hello` (en) |
| `ghbdsn` / similar | en | uk word when the uk rendering is a valid Ukrainian word and context resolves ru/uk |
| `hello` | en | unchanged |

### 1.1 The governing principle

> **A false positive is far worse than a missed correction. When unsure, do nothing.**

Every design choice below is subordinate to this rule. Where a trade-off exists between recall and safety, safety wins and the trade-off is recorded.

### 1.2 In scope (v1)

- Automatic correction at word boundaries for EN/RU/UK.
- Typo correction: one-edit misspellings fixed into dictionary words, in the current layout and combined with a layout conversion; as a tray hint accepted by hotkey (default), automatically (option) or by hotkey only (ADR-0035, §5.7).
- Manual conversion of last word / selection by hotkey, with cycling through candidates.
- Undo by Backspace; correction journal.
- User lexicon and exceptions, with implicit learning.
- Exclusions (password fields, password managers, RDP/VMs, per-app profiles).
- Tray app + settings UI (EN/RU/UK UI).
- Language pack tooling and evaluation harness.

### 1.3 Out of scope (v1), seams reserved

- Next-word **suggestions** (phase 2) — see §12.
- macOS — architecture must not block it (§13), not implemented.
- ARM64 builds — not blocked, not shipped.
- Elevated (admin) target windows — explicitly unsupported (ADR-0010).
- Conversion to out-of-vocabulary words (ADR-0005).

### 1.4 Platform targets

Windows 10 22H2+ and Windows 11, x64. Per-user install, no admin rights.

---

## 2. Quality attributes (in priority order)

1. **Safety of text** — no unwanted change. Target FP rate ≤ 1 per 10,000 words of clean text (ADR-0015).
2. **Privacy** — fully offline core; typed text is never persisted or logged (ADR-0011).
3. **System stability** — the app must never block or lose user input. Fail-open everywhere (ADR-0016).
4. **Latency** — imperceptible: hook < 0.5 ms, decision < 5 ms p99.
5. **Recall** — ≥ 90 % on synthetically broken text.
6. **Extensibility** — new language = new pack; new OS = new platform adapter.

---

## 3. Solution structure and dependency rules

```
src/
  LangSwitcher.Platform.Abstractions   OS ports + OS-neutral primitives (no dependencies)
  LangSwitcher.Core                    engine: tokenization, filters, scoring, decision policy,
                                       context, manual conversion, undo, journal; data ports
  LangSwitcher.LanguagePacks           pack format, memory-mapped loader, FST, char model
  LangSwitcher.UserData                SQLite store: user lexicon, exceptions; settings.json
  LangSwitcher.Platform.Windows        hook, input gate, SendInput injector, UIA, HKL, WinEvents
  LangSwitcher.Platform.Fake           fake ports, in-memory text surface, keystroke scripts,
                                       layout-map snapshot format (tests/tools only, ADR-0020)
  LangSwitcher.Updates                 isolated update checker; the only networked assembly
  LangSwitcher.App                     Avalonia tray + settings, composition root, onboarding
tools/
  LangPackBuilder                      builds packs from pinned upstream sources; license ledger
  EvalHarness                          FP/recall/perf evaluation; threshold calibration; CI gate
  LayoutMapDump                        Windows-only: captures layout-map snapshots (ADR-0020)
tests/
  LangSwitcher.Core.Tests              unit + golden pairs + replayed keystroke streams
  LangSwitcher.LanguagePacks.Tests
  LangSwitcher.UserData.Tests
  LangSwitcher.Platform.Fake.Tests
  LangSwitcher.Architecture.Tests      dependency and API rules of this section
  LangSwitcher.Updates.Tests
  LangPackBuilder.Tests, EvalHarness.Tests
  LangSwitcher.Platform.Windows.Tests  integration tests (Windows)
  LangSwitcher.App.Tests               composition, resources (Windows)
  LangSwitcher.E2E.Tests               real hook + real engine against a test window (Windows)
  Shared/                              test sources linked into several test projects: the printable-key
                                       count spec table of the hook, the token buffer and the fake gate
                                       (tickets 012, 020); the test run lock, linked into every test project,
                                       which on Windows keeps the projects that type into the session from
                                       running at the same time (Platform.Windows.Tests, E2E.Tests; ticket 015,
                                       and LanguagePacks.Tests, whose lexicon benchmark loads the CPU; ticket
                                       041) and runs E2E.Tests and Platform.Windows.Tests with no other project
                                       beside them (tickets 006, 071); in Desktop/ the test window and test input;
                                       in Golden/ the golden runner and the
                                       test support it needs, linked into Core.Tests and EvalHarness (ticket 050)
data/
  sources/                             download scripts with pinned versions + SHA-256 (no raw data)
  profiles/app-profiles.json           built-in app profiles, embedded in Core (format: profiles/README.md; ticket 031)
  thresholds/thresholds.json           scoring weights and threshold sets (format: thresholds/README.md);
                                       calibrated by EvalHarness (ticket 052; format 2, with its provenance)
  layouts/                             layout-map snapshots for tests and tools (ADR-0020)
  eval/                                authored evaluation sets (ADR-0023)
  perf/reference.json                  the perf reference: the commit the perf gate measures against (ADR-0039)
docs/
  ARCHITECTURE.md, adr/, plan/
CONTEXT.md
```

```mermaid
graph TD
  PA[Platform.Abstractions]
  Core --> PA
  LP[LanguagePacks] --> Core
  UD[UserData] --> Core
  PW[Platform.Windows] --> PA
  App --> Core
  App --> LP
  App --> UD
  App --> PW
  App --> Updates
  Fake[Platform.Fake] --> PA
  Tools[LangPackBuilder, EvalHarness] --> Core
  Tools --> LP
  Tools --> Fake
  Eval[EvalHarness] --> Builder[LangPackBuilder]
  Dump[LayoutMapDump] --> PW
  Dump --> Fake
```

Rules (enforced by architecture tests):

- `Platform.Abstractions` references nothing. It contains only OS-neutral types (`LayoutId`, `FocusContextId`, `Keystroke`, `ScanCode`, `ModifierState`) and port interfaces. **No Windows types (HWND, HKL, VK) in any signature.**
- `Core` references only `Platform.Abstractions`. No I/O, no OS calls, no threads of its own except the engine actor loop it is given. Fully testable on Linux.
- `Core` defines data ports (`ILexiconProvider`, `ICharModel`, `IUserStore`); `LanguagePacks` and `UserData` implement them.
- `Platform.Windows` never references `Core`.
- `App` is the only composition root.
- Tools never reference `Platform.Windows` (Rule 9); they may reference each other: `EvalHarness` references `LangPackBuilder` (ticket 051), so that its corpus manifests pass the packs' licence policy and download through the same source cache.
- `App` never references `Platform.Fake`. `Updates` is the only assembly that uses network APIs and is referenced only by `App` (ADR-0020).
- Test categories (ADR-0020): Windows-only test projects are not run on non-Windows hosts; `RequiresDesktop` tests (global hooks, injected input) always run locally on Windows and in CI only where the runner has an interactive desktop.

---

## 4. Runtime model

### 4.1 Process and threads (ADR-0016)

Single process, single instance (named mutex). Threads:

| Thread | Owns | Rules |
|---|---|---|
| **Hook thread** | `WH_KEYBOARD_LL`, `WH_MOUSE_LL` (button-down only), message loop, *input gate* | Callback does only: classify, gate, enqueue. Budget < 0.5 ms. Catches all exceptions; on any error returns `CallNextHookEx` (key passes through). |
| **Engine thread** | All engine state (token buffer, context histories, undo window, journal) | Single-threaded actor consuming a `Channel<EngineInput>`. No locks in Core. |
| **Platform worker** | UI Automation client (MTA), `SetWinEventHook` (focus, foreground), layout-change notifications | Every UIA call is time-boxed: UIA's connection and transaction timeouts are 50 ms, the smallest it accepts, for the whole process; a caller's shorter budget (verification's 30 ms) is its own deadline, and a worker still inside a call answers at once (ADR-0032, measured in spike 016). Timeout ⇒ "capability unavailable", never blocks the engine. |
| **UI thread** | Avalonia tray + windows | Settings window is unloaded when closed (memory target). |

Hook watchdog (ticket 075): at each tick of the hook thread (250 ms, below) compare `GetLastInputInfo` with the tick count at which a hook last saw an event. Input the hooks have not seen is suspected first, since its hook call may still be on its way to the thread; if they still have not seen it at the next tick, both hooks are reinstalled (Windows removes either for the same timeout), `HooksReinstalled` is counted (content-free) and the engine gets foreign input, since its buffer no longer matches the text (decision of 2026-12-13). A hook removed while the user types is back 250–500 ms after the first missed key (measured 480–513 ms). The tick count moves every 15.6 ms: a key missed within the tick of the last key seen is found with the next input. Measured on Windows 11 26H2 (ticket 075): a slow callback does not get the hook removed, on injected or physical keys (20–30 timeouts of 400 ms, a stall of 12 s, `LowLevelHooksTimeout` absent: about 300 ms); Windows only passes the events on without it, and those keys are missed while the hook stays. The watchdog guards against a removal by Windows' other rules; a test removes the hooks itself to check it.

**The callbacks (ticket 075)** allocate nothing (`GC.GetAllocatedBytesForCurrentThread` around each callback; waking the engine sets an event, which a wait of the thread pool's wait thread turns into the engine's wake-up: the hook thread never enters the thread pool, which could create a worker thread on it). Before the hooks are installed, the hook thread runs the callbacks' paths once on an input gate of its own, so the first key does not pay the JIT (first key-down 0.13–0.15 ms instead of 8.9–15.6 ms in a cold Debug process). Every minute while callbacks come, the p99 and maximum of both callbacks since the start go to the diagnostics (`KeyboardHookMetric`). GC: the runtime's defaults are kept (workstation, background GC, latency mode `Interactive`): the hook thread makes no garbage, so only other threads' collections can delay a callback, and `SustainedLowLatency` would only avoid blocking gen2 collections.

Gate watchdog: if the input gate stays closed longer than 150 ms, the hook thread force-opens it and replays held keys unchanged. A stuck engine can never eat keys. The hook thread waits for its messages, work posted to it (opening the gate) and the watchdog's high-resolution waitable timer at once (`MsgWaitForMultipleObjectsEx`): the watchdog fires 150 ms after the closing within about 3 ms, where a USER timer fires on the 15.6 ms tick; replays run on the hook thread outside callbacks, and Windows calls the hook for the replayed keys inside `SendInput` (measured in ticket 012). Corrections are sent there too, as posted work after the openings asked for before, so that the watchdog cannot fire between the gate's check of the closing and the `SendInput` call (ticket 013).

**The mouse hook and the tick (ticket 073).** The hook thread also installs `WH_MOUSE_LL`, whose callback hands only a button going down to the gate and passes every event on (measured: p99 1 µs over 1,020 callbacks), and a 250 ms USER timer, its *tick*. The gate reads the layout of the input with the keyboard focus at each physical key-down and at each tick (§5.1); a source that cannot install the mouse hook or set the tick does not start, since a click would not reset the token.

**The platform worker (ticket 070)** is two threads of the focus context provider (`WindowsFocusContextProvider`), so that a focus change is published while a UIA call is stuck (ADR-0032): the *event thread* receives the WinEvents (`EVENT_SYSTEM_FOREGROUND`, `EVENT_OBJECT_FOCUS`, out of context), reads the focus from Win32 with calls that send no message, runs the provider's 50 ms deadline on a high-resolution waitable timer and re-reads the foreground and focus windows every 100 ms (Windows raises no foreground event when the foreground moves between threads that share their input state); the *UIA thread* (MTA) owns the one `CUIAutomation8` and reads the focused element. Snapshots are published from either thread, in order. The text verifier (ticket 071) and the selection reader (ticket 072) read on the UIA thread too, one request at a time, and their deadline runs on a second high-resolution timer of the event thread. The clipboard bridge (ticket 072) has an STA thread of its own, which reads its messages.

**The engine loop (ticket 014).** The host gives the engine its thread: `Engine.Run` runs on the calling thread until the keyboard source's events end or the host cancels it, under a single-threaded synchronization context of Core's, so the continuation of every port call the engine awaits is posted back to that thread (Core starts no thread, §3). The keyboard source's events are pumped into the channel on the same thread. The engine handles one engine input at a time, a correction's awaits included, so a closing is opened before the next input is handled. **Fail-open per input (ticket 026):** a fault while the engine handles an engine input, its own or a port's, is counted (`NoActionReason.InternalError`, never its message), the gate is opened with what that input closed (its closing key replayed), the token buffer drops what it holds and the token after the fault is incomplete (decision of 2026-12-04), and the engine goes on with the next input. A fault of the keyboard source's events ends the run and `Run` rethrows it; the gate watchdog replays what is held. When the run ends, however it ends, the engine disarms the gate.

**The tracer host (ticket 015, tracer-only; ticket 090 replaces it).** Until the composition root exists, `App` is a console application that composes the M1 implementations: the hook and gate, the engine on a thread of the host's, the injector and the layout service. The host follows the foreground through a WinEvent watcher (`EVENT_SYSTEM_FOREGROUND`, a thread of its own) and reports it to the engine as its focus context (ticket 021): in a process on its allowlist (`notepad.exe`, where the focused document is taken to be no password field) a classified field that is no password field, elsewhere a focus that is not classified, one focus context per process; so the engine arms the gate only there (ticket 026; until then the host armed it itself), and the host checks the allowlist again before each correction, since the WinEvent comes a moment late. It has no text verifier (`TracerVerifier` answers `Unavailable`; its focus never lets the text be read, so the engine never asks). When the engine stops, the engine disarms the gate for good: the watchdog opens what was held, later keys pass at once. It decides with a hard-coded lexicon of at most 20 words, no user data and the languages of that lexicon (en, ru) enabled (ticket 023), and with the committed thresholds, read from `thresholds/thresholds.json` next to the app (ticket 024): its focus never lets the text be read, so the `normal.unverified` set decides; its words have one frequency class (16 since ticket 052, above the calibrated `act`) and a character model that weighs no word against another, so its words alone decide. It prints a content-free latency log (hook callbacks, decisions, injections, switches, boundary delays) when it stops.

### 4.2 Engine states

`Active` · `Paused` (user) · `Excluded` (app profile / RDP / VM / password manager) · `PasswordField` · `Unsupported` (elevated window) · `Degraded` (pack failed to load; manual conversion only if possible). Shown in tray icon.

**Ticket 031** (decisions of 2026-12-04):
- *The state* (`EngineState`, `Engine.State`) follows the user's pause (`Engine.Pause`, `Engine.Resume`: engine inputs, from any thread), the focus snapshot with its app profile (§6), and whether an enabled language has no pack. Where several apply the first wins: `Paused`, `Unsupported` (`IsElevated`), `Excluded` (`mode: disabled`), `PasswordField`, `Degraded`, `Active`. A focus that is not classified, or whose password status is unknown, leaves the state `Active` (or `Degraded`): the arming and the decision policy keep them safe.
- *Degraded:* an enabled language whose pack facts or character model are missing (a pack that failed to load gives neither), looked up on the engine thread when it starts; a fault while looking is counted (`InternalError`) and leaves the engine `Degraded` (fail-open). Its layouts are no candidates and as the current language it decides nothing (`NoPack`), while the languages with packs are corrected as in `Active`, so `Degraded` arms the gate too. Manual conversion still works: from that language, and to it, its texts after every text that scores.
- *What each state does:* only `Active` and `Degraded` arm the gate and decide; a boundary held in another state is `NoAction(NotActive)`. `Paused` stops automatic correction only: manual conversion still works where the focus allows it. `Excluded`, `Unsupported` and `PasswordField` buffer nothing and convert nothing, manually neither. A pause closes the undo window.
- *Changes* are published on the engine thread: `Engine.StateChanged`, for the tray, and a content-free count of the new `EngineState`; a handler's fault is counted (`InternalError`) and goes no further.

---

## 5. Input pipeline (the hot path)

```mermaid
sequenceDiagram
  participant K as Keyboard
  participant H as Hook thread (gate)
  participant E as Engine
  participant P as Platform worker (UIA)
  participant A as Target app
  K->>H: keystroke
  alt not an armed boundary (ADR-0021)
    H->>A: pass through
    H->>E: Keystroke
  else armed boundary (Space/Enter/Tab)
    H->>H: close gate, hold boundary key
    H->>E: Boundary
    E->>E: filters → veto → candidates → score → decision
    alt NoAction
      E->>H: open gate (replay boundary + held keys)
    else Convert
      E->>P: verify text before caret == as-typed
      P-->>E: ok / mismatch / unavailable
      E->>A: backspaces + target text (Unicode) + boundary key
      E->>A: switch layout, wait for confirmation
      E->>H: open gate (replay held keys under new layout)
    end
  end
```

### 5.1 Keystroke capture and buffering (ADR-0003)

- The buffer stores **key sequences** (scan code + modifier state incl. Caps Lock), never characters.
- Printable keys append; Backspace pops; a word boundary ends the token, which the buffer keeps as the *previous token*; *buffer reset triggers* clear both (see CONTEXT).
- Our own injected events are recognised by `LLKHF_INJECTED` + a magic `dwExtraInfo` marker and ignored. Replayed held keys carry a distinct "replay" marker and are ignored too (they were already delivered to the engine when held). Foreign injected input (other tools, text expanders) is a *buffer reset trigger*.
- Nothing is buffered until the *focus context* is classified; if it is a password field, nothing is buffered at all (ADR-0010).
- A *keystroke* carries the scan code with its extended flag, an OS-neutral key kind, modifiers, direction and timestamp — never a virtual key. Modifier-only presses are not reset triggers (ADR-0021).
- **Classification (ticket 011).** The kind comes from the virtual key, which says what a key does now: numpad keys follow Num Lock (navigation and Delete with it off, `Other` for the digits and operators, which are in no layout map). A key of the alphanumeric block without another kind is `Printable`. The modifiers are the keys Windows has down before the event: the callback reads the hook thread's keyboard state (`GetKeyState`, which brings it up to date, then `GetKeyboardState`; measured), so it reflects keys released where the hook could not see them, other programs' input and the "Shift turns Caps Lock off" setting. AltGr's synthetic Left Ctrl (scan code `0x21D`; flagged injected when Right Alt was injected) is folded into `AltGr`. Right Shift is reported without the extended flag Windows gives it. *Test input* counts as physical only for a keyboard source created for tests. A callback that fails passes the key on and reports *foreign input*, because the engine never saw the key (decision of 2026-11-29).
- **The token buffer (ticket 021).** The engine follows the focus context's snapshots as engine inputs, in order with the keyboard events: the snapshot current when it starts, then each one the provider publishes, from whichever thread. A snapshot of another focus context is a buffer reset trigger; a focus that is not classified, or a password field, keeps nothing (ADR-0010); another snapshot of the same focus that is still buffered changes nothing. A word boundary, held or not, ends the token, which the buffer keeps as its *previous token* with the boundary's kind (ADR-0006) until a reset trigger, the next boundary, or a Backspace with no key of the current token to take back. A token the buffer did not see whole is an *incomplete token* and is not converted automatically: keys of it were typed while nothing was buffered; the focus changed while it was typed, so its keys may have reached either focus; or a Backspace had no key of it to take back and deleted text the buffer never saw, so the keys after it join that text (decisions of 2026-12-01). The token after the next boundary or reset trigger is complete again. A token with a key that is a dead key in the layout it was typed in is not auto-convertible either (§5.2). The hook does not see the focus, so its count goes on across a focus change: it may hold a boundary for a token the engine then leaves alone. Ticket 073 (decision of 2026-12-11): the user's layout switch while the token being typed has keys leaves the rest of that token incomplete, as a focus change does: the platform sees the switch only once Windows has made it, which may be after keys typed after the hotkey (measured: 2–11 ms after an injected Alt+Shift).
- **Gate arming (ADR-0021):** the hook holds a boundary only when the engine is armed (`Active`, focus classified, not a password field) and at least 3 printable keys were typed since the last reset; otherwise the boundary passes through untouched. Ticket 026: the engine publishes its arming from each focus snapshot it follows, when it changes: armed only for a classified focus with positive evidence of no password field (`NotPassword`); a password status that is unknown is not armed (decision of 2026-12-04, ADR-0024). Ticket 031: armed only in the states `Active` and `Degraded` (§4.2), and for an unknown password status where the app profile allows it (`passwordUnknown: allow`); a pause or resume publishes it too. The hook counts the printable keys. Ticket 027: the engine also publishes undo pending while its undo window is open (§5.6). When the run ends the engine disarms the gate.
- **The input gate (ticket 012).** The hook's *printable-key count* follows a spec table shared with the token buffer (`tests/Shared/PrintableKeyCountSpec.cs`): printable keys add one, Backspace takes one back (not below 0), a word boundary ends the token, and every other non-modifier key resets it, function keys and the keys no layout map covers included (decision of 2026-11-29), as does foreign input, a mouse button down and the user's layout switch (ticket 073). A *shortcut* (Ctrl, Alt or Win held) resets and is never held, not even Ctrl+Enter or Alt+Tab. *Undo pending* applies to the next non-modifier key-down only: a Backspace that is no shortcut closes the gate as an undo request, any other key or foreign input ends it (decision of 2026-11-29). A closing key (held boundary, undo Backspace) is reported at once with its epoch and swallowed together with every physical key after it, auto-repeat included; the engine sees the held keys at once. A closing key typed while the gate is closed is a closing in turn, with its own epoch: the replay of the earlier closing stops before it, its watchdog starts when it comes first, and a release the engine sends for it early waits for the earlier closings (decision of 2026-11-29). Its key-up goes with the closing key: replayed with it, or dropped when the closing key is not replayed (`ReplayClosingKey: false`), unless the key was pressed again first. Own and foreign input pass while the gate is closed. Keys held are classified with a modelled key state (Windows' state at the first closing plus the held modifier keys and Caps Lock presses), since Windows' state lacks every swallowed key; Windows' "Shift turns Caps Lock off" setting is not modelled. AltGr's physical Left Ctrl is held and dropped with its Right Alt; an injected one belongs to an injected Right Alt and passes. The watchdog's timer cannot start → the boundary passes unheld; any fault → the key passes on as foreign input, or what is held is replayed (fail-open).
- **Mouse and layout changes in the gate (ticket 073; decisions of 2026-12-11).**
  - *A mouse button down* is reported (`MouseDown`), resets the count and ends undo pending; while keys are held it may have moved the caret before them, so no correction is sent under a closing until the gate holds nothing (`InjectionRefusedMouseDown`, as after foreign input).
  - *Layout changes* are read at each physical key-down, before the key is reported, and at each tick: the layout of the thread with the keyboard focus (ADR-0031), told apart by the layout service (§5.5 step 4). A change is reported (`LayoutChanged`) where the hook first saw it; the user's switch resets the count and ends undo pending.
  - *A switch chord* held with the keys after it: a modifier key pressed while another is down (Alt+Shift, Ctrl+Shift), a shortcut (Win+Space, Ctrl+Shift+digit), or the grave accent key where Windows switches with it (`HKCU\Keyboard Layout\Toggle`). The switch happens in the target only once the chord is replayed, so a token typed after it must not be decided in the layout the engine reads before: the gate holds no boundary after a switch chord until it holds nothing, and such a boundary is held and replayed as an ordinary key, ending its token without a decision. Generous on purpose: it costs only those boundaries. Measured: a letter replayed right after Alt+Shift in one `SendInput` call is typed in the new layout (4 of 4).
- **Hotkey chords and the key capture (ticket 074, ADR-0040).**
  - *Chords:* `IKeyboardSource.SetHotkeys` assigns the bindings (any thread; replaced whole, read at each key). The key of an assigned chord pressed with exactly its modifiers (Ctrl, Alt, Shift, Win; AltGr is no Ctrl+Alt) and an active condition is swallowed with its auto-repeat and release, never reported as a keystroke, and leaves the printable-key count and undo pending as they were; `HotkeyPressed` is reported once no chord key is down and Windows has none of Ctrl, Alt, Shift and Win down, after the release that made it so. The modifiers pass. A chord typed while the gate holds keys is not held.
  - *The mask key:* where the chord has Ctrl, Alt or Win, virtual key `E8` (unassigned) is pressed and released, marked as our replay, while they are still down: posted to the hook thread right after the callback (no `SendInput` inside one, ticket 012), or held in its place when the gate holds keys, so that the modifiers' release alone opens no menu or Start menu and switches no layout.
  - *The key capture* (`WindowsKeyboardSource.Capture`, Platform.Windows only): while it is open every physical key-down, and the release of each, is swallowed, reported to no engine and handed to the capture with the modifiers held (Windows' key state plus the modifiers whose press it swallowed, which Windows' state lacks); no chord fires; the release of a key pressed before it opened passes. It ends when disposed, when another opens, when the source is disposed, or after 30 s on the gate's clock (checked at each key and tick). A key still down then has its auto-repeat and release swallowed.
  - *The conflict check* (`HotkeyRegistration.Check`): `RegisterHotKey` with the chord's virtual key in the calling thread's layout (Pause's own, as its scan code maps to Num Lock), then `UnregisterHotKey`: `Free`, `Taken` (another program or Windows has it), `Unavailable`.

### 5.2 Layout maps (ADR-0003)

- Built at startup and on layout-list change, for every installed HKL: for each scan code in the alphanumeric block × {none, Shift, AltGr, Shift+AltGr} × {Caps off/on} call `ToUnicodeEx` with flag `0x4` (do not change kernel keyboard state; avoids dead-key corruption). The block is the 48 keys of the ISO alphanumeric block (ANSI's 47 and OEM_102); a key that types a control character has no entry (ticket 010).
- Dead keys are recorded as such; tokens containing dead-key sequences are not auto-converted in v1.
- **Pending dead keys (ticket 010).** Windows keeps a dead key that was pressed but not completed for the whole session, and every translation reads it, flag `0x4` included (the flag only keeps a translation from changing it). A map is therefore built only if Space types exactly a space in that layout before and after its keys are translated; otherwise the layout gets an empty map, so it renders nothing and the engine stays silent for it, and LayoutMapDump fails.
- HKL → language via LANGID → BCP-47 → matching pack. Variants (e.g. "Ukrainian (Enhanced)", "Russian – Typewriter") work automatically. The language is the HKL's input language (its low word): the primary subtag of its locale name (`ru-UA` → `ru`), `und` when Windows cannot name it.
- **Layout id (ticket 010).** The `LayoutId` of an installed layout is its keyboard's KLID when the keyboard is installed under its own language (the KLID's low word), and Windows' input-profile notation `LANGID:KLID` otherwise (e.g. `2000:00000419`, Russian under Russian (Ukraine)). One keyboard under two languages is two layouts with two ids. `hkl:` and the HKL is used when the KLID of a variant is unknown. The KLID comes from the HKL's high word: the keyboard's language id for a base keyboard, the registry "Layout Id" for a variant (`Fnnn`), the HKL itself for an IME (`E0nn`).
- **List changes (ticket 073).** Windows tells no other process of a layout loaded or unloaded, so `WindowsLayoutService` reads the list every 250 ms (`GetKeyboardLayoutList`, 0.65 µs): a changed list gets a new `Installed` snapshot, keeping the maps already built and building those of new layouts, and raises `InstalledChanged` (on the Windows class only; the engine reads `Installed` at each decision). A map a pending dead key left empty is built again at each read until it can be.
- **Snapshots for tests and tools:** `tools/LayoutMapDump` writes the maps of chosen keyboards to `data/layouts/<KLID>.json` (format and regeneration in `data/layouts/README.md`), loading a keyboard that is not installed only for the capture (ADR-0020).

### 5.3 Decision trigger (ADR-0004)

Decisions happen **only** on Space, Enter or Tab. The boundary key is *held* by the gate until the decision completes, which also prevents the target app's own on-space logic (e.g. Word AutoCorrect) from firing before us. A boundary the gate did not hold (unarmed, or fewer than 3 printable keys) ends the token without a decision (ticket 014).

### 5.4 Decision algorithm (ADR-0005, 0006, 0007)

Input: key sequence `K`, current layout `Lc`, candidate layouts `{Li}`, focus context `C`, app profile `P`.

Preconditions: engine `Active`, focus classified, password status `NotPassword` — or `Unknown` only if the profile sets `passwordUnknown: allow`, else `NoAction(PasswordUnknown)` (ADR-0024). Ticket 031: the engine decides only in `Active` and `Degraded` (§4.2), else `NoAction(NotActive)`; the policy itself answers `NotActive` for a profile that disables the application or a password field, then `PasswordUnknown`, before every other reason.

1. **Segmentation.** Split ambiguous edge keys: produce interpretations where each leading/trailing ambiguous key is either part of the word or punctuation. Inner apostrophe/hyphen are part of the word when the pack's manifest allows them (`uk`: `'`, `ʼ`; `en`: `'`; all: `-`). Ticket 021: a token's *interpretation* in a layout splits off the keys at its start and its end that type punctuation or symbols there, the keys between them are its core (`ghbdtn?` on US: the core `ghbdtn` and `?`; in Russian the core `привет` and `,`; `lzre.` in Ukrainian: `дякую`, the dot key typing ю). Letters of any script and digits are never split off, so a digit at an edge still blocks the token (step 3), and inner keys always stay in the core: an inner apostrophe or hyphen the pack does not allow makes the core no word of that language (decision of 2026-12-01). A token with a key the layout does not render, or a dead key there, has no interpretation in it.
2. **Length.** Rendered length of the core ≤ 2 → `NoAction(ShortWord)` (pair rule may revisit later, step 9). Ticket 023 (decision of 2026-12-02): the rule judges the as-typed core, first and before the token filter, and then, for each candidate the filter passed, its core keys rendered in the current layout; characters are Unicode scalars, as the token filter counts them. `it.` on US is a short word (`it` and `.`), though in Russian the dot key types ю and the Russian core `шею` is a word. The cost is recall: a word of three letters that starts or ends with an ambiguous edge key stays as typed (`'nj` for `это`, `,sk` for `был`; also `без`, `эти`, `всю`, `муж`, uk `був`, `щоб`, `між`).
3. **Token filter** (ADR-0022) on the core of each interpretation, `s_c = Render(K, Lc)`. Shape rules on `s_c`: camelCase/PascalCase, mixed scripts not explainable by a single layout, ALL CAPS of length 2–4. Character rules per candidate `Li`: digits, `@`, `://`, `\`, `/`, `_`, an inner `.` block `Li` only if the producing key is also a non-letter in `Li`. No candidate left → `NoAction(Filtered)`. Ticket 022 (decisions of 2026-12-01):
   - *Shape rules* judge the *as-typed core*, the core of the current layout's own interpretation rendered there, once per token, and block every candidate (`ЖКХ` typed in Russian is `:R{` on US, whose core is `R` alone). camelCase or PascalCase: a lowercase letter right before an uppercase one, or two uppercase letters right before a lowercase one (`getValue`, `iPhone`, `HTTPServer`; `Нью-Йорк` and `O'Brien` are neither). ALL CAPS: 2–4 characters of the core, letters or not, none lowercase, one or more uppercase. Mixed scripts: no one script explains every letter, a letter's scripts being those of the packs whose alphabet has it; a letter no pack knows does not count. No installed layout types letters of two scripts, so this rule guards layouts that do.
   - *Character rules* judge, for each candidate, the as-typed core and the candidate's core keys, both rendered in the current layout, each character with the key that typed it: a digit, `@`, a character of `://`, `\`, `/`, `_`, or a `.` with characters of its core on both sides blocks `Li` where its key types a character outside the pack's alphabet and in-word characters. The as-typed core keeps a digit at the edge (step 1), so it blocks a candidate that types punctuation with that key (Russian (Typewriter): `ghbdtn1` is `привет№` there); a key that types an in-word character is a letter (`rnj2nj` is `кто-то` in Russian (Typewriter)).
   - A rejection carries the reason of the first rule in this order (`TokenFilterReason`). The filter judges the candidates of step 5; `NoAction(Filtered)` only when there was one and the filter blocked every one.
4. **Veto.** If `s_c` is in the current language lexicon with frequency ≥ `minVetoFreq`, or in the user lexicon for that language → `NoAction(Veto)`. Ticket 023 (decision of 2026-12-02): the veto judges the as-typed core, and for each candidate the filter passed its core keys rendered in the current layout, which drops that candidate (`бкот` typed in Russian is `,rjn` on US, whose core keys type `кот` in Russian). A word of the user lexicon vetoes at any frequency. The veto on the as-typed core ends the decision unless the filter blocked every candidate (`Filtered`); with no candidate at all it is `Veto`, not `NoCandidate`.
   - **A word of another enabled language (ADR-0036, ticket 055).** Where a core the veto judges is no word of the current language but a word of another enabled language with a pack (its lexicon at its pack's `minVetoFreq` or more, or its user lexicon), nothing converts either: the as-typed core ends the decision with `NoAction(OtherLanguageWord)` as the veto ends it (unless the filter blocked every candidate), and a candidate whose core keys type such a word in the current layout is dropped with that reason. The current language's veto wins where both apply. Unlike the veto, it records nothing in the context history. A Russian word typed on a Ukrainian layout (`еще`, which both type alike) stays as typed instead of becoming `tot`; conversions between ru and uk are unaffected in practice, as they exist only where the as-typed core has a letter the other alphabet lacks. One predicate in `DecisionPolicy` (the word test of a language, per enabled language), which typo correction reuses (ADR-0035).
   - **A shared word (ADR-0038, ticket 059).** Where the veto keeps a core that is also a word of another enabled language with a pack (by the test above), the reason is `NoAction(SharedWord)` instead of `Veto`, for the as-typed core and for a candidate's core keys alike, and nothing is recorded in the context history: a word of both languages (`так`) is no sign of either. Ticket 059 found such vetoes labelling a Russian text typed on a Ukrainian layout `uk` (48,364 of them against 18,178 conversions on the gate split), so that the prior held its conversions below `T_act`.
5. **Candidates.** For each `Li ≠ Lc` in the candidate set: `s_i = Render(K, Li)`. Drop if an *exception* exists for `(K, lang(Lc)→lang(Li))`. Keep only **eligible** ones: `s_i` in pack lexicon or user lexicon of `lang(Li)` (v1: no OOV targets). Identical renderings are deduplicated into one text candidate with a set of layouts (ADR-0026). Ticket 023 (decisions of 2026-12-02):
   - *The candidate set:* the other installed layouts of a language enabled in the settings and with a pack (lexicon and facts) that interpret the token (step 1) and type other text than the as-typed text. A layout that types the same text (US-International beside US) would change the layout only. The current layout's language need not be enabled. No candidate → `NoAction(NoCandidate)`.
   - *Exceptions* are matched on the candidate's core keys, Shift and Caps Lock ignored, in the direction from the current layout's language to the candidate's: an exception for `ghbdtn` (en→ru) also keeps `Ghbdtn` and `ghbdtn/` from becoming Russian, but does not keep `ghbdtn` from becoming Ukrainian (en→uk).
   - *Eligibility* looks up the rendering of the candidate's core, at any frequency, in its language's lexicon or user lexicon: `ghbdtn/` becomes `привет.`.
   - *Case* (ticket 041): the veto, eligibility and the score's class look a word up in its *lookup forms*, the exact form, then the lower-cased form, so `Ghbdtn` is eligible as `Привет` and `GHBDTN` scores as `привет`, and `Hello` on US is vetoed as `hello`; the user lexicon matches in any case.
   - *Text candidates:* the eligible candidates that type the same whole text, edges included, are one text candidate with their layouts; texts that differ only at an edge are two. The text that converts replaces the whole token, and the layout is switched only when the text candidate has one layout (`nfr` on US with Russian and Ukrainian installed becomes `так` with US kept, as at session start), or when the same-script tie-break tells which (step 8, ticket 025); which text converts, if any, steps 6 and 7 decide (ticket 024).
   - *Reasons* (`NoActionReason`, declared in the order of the steps): before any step, `UnknownLayout`, `Incomplete`, `DeadKey`, `NoPack` (the current language has no pack: the as-typed text can be neither ruled out as a word, RISKS R21, nor scored) and `NotRendered`. `Filtered` when the filter blocked every candidate; otherwise, when every candidate the filter passed is dropped, the latest of their reasons: `ShortWord`, `Veto`, `SharedWord`, `OtherLanguageWord`, `Exception`, `NotEligible`. With text candidates left, step 7's: `VerificationRequired`, `InsufficientEvidence`, `Ambiguous`.
6. **Score** each eligible candidate and the as-typed text:
   `S = lexicon log-frequency + char-model log-prob (length-normalised) + context prior(C) + user-lexicon boost`, combined with calibrated weights. Ticket 024 (decisions of 2026-12-03):
   - *Terms:* `S(w) = w1·class + w2·logP(w)/(n+1) + w3·prior + w4·boost` for a word `w` of `n` characters (Unicode scalars) in a language: its frequency class in the language's lexicon (u8, already a log scale; 0 for a word the lexicon lacks), the character model's natural-log probability of the word with its end, per character and end, the context prior (ticket 025, below), and a boost of 1 for a word of the language's user lexicon. The weights are in `data/thresholds/thresholds.json`. A log-probability outside the model's contract, not a finite number at most 0 (an unsmoothed −∞ included), leaves the word without a score, so nothing converts (step 7): an as-typed text the model finds impossible would otherwise give every candidate an infinite Evidence.
   - *What is scored:* a text candidate scores as the best of its layouts, the rendering of each one's core in its language. The as-typed text scores as the best of its readings in the current language: its own as-typed core, and each eligible candidate's core keys rendered in the current layout, so that a rare word of the current language under the veto's frequency that one of them is weighs against every text (`бкот` typed in Russian scores as `кот` against its US candidate `,rjn`).
   - *Packs:* a language has a pack for the policy when it has a lexicon, pack facts and a character model; one without them is no candidate and, as the current language, `NoAction(NoPack)`. The tracer and the test fixtures give their languages character models that weigh no word against another.
   - *Context prior* (ticket 025, decision of 2026-12-03): the share of the language's labels among the labels of the *context history* of the focus the token was typed in, from 0 to 1; 0 with no history or an expired one (*session start*). Each layout of a text candidate scores with its language's prior, the as-typed text with the current language's, so labels of the current language weigh against every conversion.
7. **Thresholds.** Pick the threshold set: `verified` if focus supports verification, else the profile's `unverified` (stricter) set. Require `Evidence ≥ T_act` and `Margin ≥ T_margin`; `Margin` is +∞ with a single eligible candidate (ADR-0026). A profile with `verification: required` and no verification available → `NoAction(VerificationRequired)` (ADR-0024). Ticket 024 (decisions of 2026-12-03):
   - *The set:* the app profile's mode picks `normal` or `strict`, the path picks `verified` where the focus snapshot the token was typed in can read the text before the caret (`CanReadText`), else `unverified`; an as-typed core in ALL CAPS takes `unverified` (step 10). The profile is that of the focus the token was typed in (ticket 031, §6).
   - *The order:* `VerificationRequired` only when text candidates are left after step 5, before any score; then the Evidence of the best text over the as-typed text (`NoAction(InsufficientEvidence)` below `T_act`), then its Margin over the second text (`NoAction(Ambiguous)` below `T_margin`; equal best scores are a Margin of 0, below every `T_margin`). No tie-break can make up for too little Evidence. The comparisons are written so that a score that is not a number fails them.
   - *The file:* `thresholds.json` (`data/thresholds/README.md`), read by `Thresholds.Parse` with source-generated System.Text.Json (AOT-safe): every weight and every set required, positive and finite; each `unverified` threshold at least its `verified` one, each `strict` threshold at least the `normal` one of its path; unknown or repeated members rejected. Format 1 holds the values; format 2 (ticket 052) adds their `provenance`, required (calibrator version, split, SHA-256 of each pack and corpus). Format 3 (ticket 082), the only one read now, adds the edit weight `w5` and the typo sets (§5.7), every member required, and makes the provenance optional (present for calibrated values, with a `typo` member saying where the typo values come from). The committed values are calibrated (ticket 052); 090 treats an invalid file as `Degraded`.
   - *Steps 6 to 8 as a function (ticket 052):* the policy builds the token's *scored token* (the terms of each reading and text) and decides it with `ScoredToken.Choose` (weights, set, context history, last manual layouts), so that EvalHarness decides recorded tokens again under other thresholds with the same code; an optional observer (`EngineSettings.Observer`, internal) sees each decision with it, content-free.
8. **Same-script tie-break** (ADR-0026; v1: ru/uk). If the top two share a script and `Margin < T_margin`: use *context history* of `C`; else the *last manual layout* of that script; if neither exists (*session start*) → `NoAction(Ambiguous)`. When their texts are identical, the text is converted and the layout is switched only if the tie-break resolves it. Ticket 025 (decisions of 2026-12-03):
   - *When:* the best text has the Evidence (step 7) and its Margin over the second text is below `T_margin`. A Margin that is not a number is no tie to break. The two must be of one script, every layout of both texts; texts of two scripts stay `Ambiguous`.
   - *The context history* picks the text with a layout of the language that has more labels than every other language of the two texts' layouts, where the other text has no layout of it. Equal labels, none, or that language in both texts tell nothing.
   - *The last manual layout* of their script picks the text that has it among its layouts.
   - *The text it picks* may score lower than the best, but must reach `T_act` itself (else `InsufficientEvidence`) and score at least `T_margin` over every text but the one it tied with (else `Ambiguous`): `ghbdsn/` with Russian (Typewriter) installed types a third text, `привытё`, that the tie-break cannot rule out.
   - *An unseen twin (ADR-0038, ticket 059):* the languages of the candidate layouts (step 5), other than the current one, that no text candidate has are the token's *unseen twins*: their renderings are no words of them (Ukrainian `общині`, the twin of Russian `общины`, typed on US). Where the best text's layouts share a script and the context history prefers an unseen twin of that script over the text's languages, with at least 4 of its labels and at least three quarters of them, nothing converts: `NoAction(Ambiguous)`, a Margin of −∞ in the scored token. A twin that is a text candidate is left to the scores and the tie-break; the current layout's language is no twin. Ticket 059: 22 of the 31 wrong conversions en→uk on the gate split were such twins typed after Ukrainian labels only.
   - *Identical text:* a text candidate's layouts are narrowed to those of the language with the most labels among theirs, then, where one of those is the last manual layout of its script, to it; the layout is switched when one layout is left. `Convert` names its target language when the layouts left share one: `nfr` on US at session start becomes `так` with US kept and no target language.
9. **Retroactive pair (optional, off by default).** If a correction is decided and the previous token was a short word, immediately adjacent, unconverted, whose rendering in the same target language is a lexicon word and whose as-typed form is not a valid word in the source language (nor of another enabled language, ADR-0036) — extend the replacement to cover it. Uses a stricter dedicated threshold. Ticket 030 (decisions of 2026-12-04):
   - *The setting:* `EngineSettings.RetroactivePairCorrection`, off by default; the engine reads its settings when it is created (the settings UI, ticket 093, writes them).
   - *The short word* is the token before the converted one, the buffer's previous token before the held boundary ends the converted one: complete, not converted manually, ended at a Space, kept while only keys of the converted token followed it (another boundary, an Enter or a Tab before it, a Backspace across the Space or any buffer reset trigger drop it), whose as-typed core is short (step 2) and no word of the current language (the veto's test, step 4) nor of another enabled language (ADR-0036). Since the length rule judges the as-typed core, a three-letter word with an ambiguous edge key qualifies (`,sk ltkfnm` → `был делать`).
   - *Same direction:* the conversion must name its target language (step 8); the short word must render as one text in each layout the conversion left (its target layout, else those of its text of the target language). That text passes the token filter, is no exception's (its core keys to the target language), its core keys rendered in the current layout are no word of the current language nor of another enabled language (ADR-0036), and its core is a word of the target language's lexicon or user lexicon (eligibility, step 5).
   - *The `pair` set:* Evidence = its score in the target language less the as-typed text's (scored as for a token, step 6), Margin = its score less every other eligible text's of the short word (+∞ with none); both must reach the `pair` set's thresholds.
   - *One plan:* it deletes the short word, its Space and the token and types both texts with the Space, verified against `<short word> <token>` as typed; the journal records it as one correction with one context-history label, and its undo restores both words and records the short word's exceptions too.
10. **Case.** Preserve the case pattern of the as-typed text (lower / Title / UPPER). Caps Lock state is part of the key sequence, so rendering already yields the right case; ALL CAPS words ≥ 5 chars are eligible with the profile's `unverified` threshold set (ADR-0023). Ticket 024: ALL CAPS is judged on the as-typed core as the shape rule judges it (step 3), no lowercase letter and one uppercase letter or more; at 2 to 4 characters the filter blocks it, so the `unverified` set decides on ALL CAPS of 5 characters or more.

Output: `Convert(target, ReplacementPlan)` or `NoAction(reason)`; ticket 082 adds `Hint(reason, as-typed, suggestion)`, a no action with a typo hint (§5.7). Reasons are counted (content-free) for diagnostics and EvalHarness. Where this pipeline leaves no eligible candidate and the as-typed core is no word of any enabled language, typo correction (§5.7) may still give a typo hint or a correction.

### 5.5 Applying a correction (ADR-0008, 0009)

1. Gate is already closed (boundary held). Further physical keys are queued.
2. **Verify** (if capability available): UIA `TextPattern` — text before caret must end with `s_c`. Mismatch → abort, `NoAction(VerifyMismatch)`. Timeout/unavailable → continue only if the unverified threshold set was used in 5.4.
   - **Ticket 071** (`WindowsTextVerifier`, Platform.Windows): read on the focus provider's UIA thread, only while `Current` is a classified snapshot with `CanReadText`, and only while that thread is not at work (else `Unavailable` at once, ADR-0032). Each read finds the focused element anew and checks it is the classified one (same runtime id): UIA's proxy of a Win32 Edit control answers a kept element or pattern with the text it had, not the text the application set since. Through `TextPattern2.GetCaretRange`, else the first range of `TextPattern.GetSelection`, `len(expected) + 1` characters before the caret, compared ordinally. `Ok` when the text ends with the expected text; `Mismatch` when it differs, when the focus moved on during the verification, or when a selection is not empty; `Unavailable` for a failed call, no range, or no read ended by the 30 ms deadline. When the text lacks the token's last keys (one or more, not all), it is read again every 2 ms until the deadline, then `Mismatch` (decision of 2026-12-10). Content-free counts: `VerificationDiagnostic`.
3. **Inject** with `SendInput`: `len(s_c)` × Backspace, target text via `KEYEVENTF_UNICODE`, then re-emit the original boundary key as a real VK (so Enter/Tab keep their semantics) — all in **one** `SendInput` call. If the gate watchdog force-opened the gate before this step, abort with `NoAction(GateTimeout)` (ADR-0021).
   - **Ticket 072:** a plan whose text has a line break (`\r` or `\n`) is refused, nothing sent (`NotInserted`): typed as Unicode, an Edit control makes `\r\n` two line breaks and a RichEdit control drops `\r` (measured), and Enter would send a chat's message (decision of 2026-12-10). Only a selection's conversion types one, so a selection over lines stays as it is.
   - **Ticket 013.** The batch is sent on the hook thread (§4.1), only while its closing is the first one the gate holds, and to the foreground window: Backspace and the boundary by virtual key and scan code (as ADR-0030 replays every key that types no text), the text one press and release per UTF-16 unit (a character outside the BMP is its two surrogates in turn; measured: an Edit control gets it exactly), every event with the correction marker. Once any event reached the target the batch takes the place of the closing key, so no opening replays it, the watchdog's included. Nothing is sent, `NotInserted` (decisions of 2026-11-29): after input the engine did not see (foreign input, a key whose callback failed) passed ahead of held keys, until the gate holds nothing again; when the foreground window is not the one the closing key was typed in; while Windows has Ctrl, Alt or Win down (AltGr included), with or without a held gate, as the keys would become shortcuts; for a closing held behind another. Measured: 26 events in 2–4 ms from the call to its result.
4. **Switch layout** of the window with the keyboard focus in the foreground (ADR-0031): `PostMessage(WM_INPUTLANGCHANGEREQUEST)`, with no fallback: the hotkey emulation ADR-0009 kept for windows that ignore the message was dropped by spike 017 (ADR-0034). Respect the system "per-app window input method" setting. Wait (≤ 50 ms, polling `GetKeyboardLayout` of that window's thread) for confirmation; a switch that is not confirmed leaves the text corrected and the held keys are replayed (ADR-0009).
   - **Ticket 013.** The poll runs about every millisecond on a high-resolution timer (a sleep would follow the 15.6 ms tick); measured in a test window: confirmed after 1–4 ms; a window that refuses the request (does not pass it to `DefWindowProc`) gives `false` when the timeout ends. Either value of the setting switches every thread of the target's process at once when the request reaches a window, so confirmation works the same; with the setting on, other applications keep their own layouts, also once they become active; off (Windows' default), another application takes the new layout when it becomes active.
   - **ADR-0031 (ticket 015).** The layout the user types in, `Current`, is that of the thread with the keyboard focus: the thread of the focus window of the foreground window's thread (`GetGUIThreadInfo`), or the foreground window's thread when nothing has the focus. Notepad on Windows 11 types in a control (`RichEditD2DPT`) on a thread of its own; the user's switch hotkey changes only that thread's layout, while the top-level window's thread keeps another (measured). The request goes to the focus window, whose thread the user's own switch changes; measured in Notepad: confirmed after 3.5 ms at the median.
   - **Spike 017** ([report](spikes/017-layout-switching.md), ADR-0034).
     - **No application refused the request.** In 15 applications (Notepad, Word, three browsers, Telegram, VS Code, Slack, Discord, Windows Terminal, a classic console, Swing, KeePassXC, Calculator, Settings) it switched the focus thread 30 of 30 times with either value of the per-app setting. `SwitchToAsync` confirmed it at medians of 1.4–3.2 ms, at most 28.7 ms (Windows Terminal).
     - **Windows' own switch hotkey does not go through the request.** A window that refuses the request is switched by the user's Alt+Shift and Win+Space and receives only `WM_INPUTLANGCHANGE`. The user's switch changes the focus thread only. The request changed every thread of the focus thread's process with a layout in 14 of 15 applications; in Word only the focus thread.
     - **A classic console window** (`ConsoleWindowClass`): `GetWindowThreadProcessId` names a thread of its client (cmd.exe), which has no layout, while the window and its layout belong to conhost. So `Current` has no layout there, and the engine stays silent. The request switches the console, but `SwitchToAsync` cannot confirm it. Ticket 073 finds conhost's thread.
   - **Ticket 073** (decisions of 2026-12-11):
     - *A classic console window:* conhost's thread is that of the window's default IME window (`ImmGetDefaultIMEWnd`), which Windows names truly, checked to own the console window (`EnumThreadWindows`): about 5 µs, where enumerating the threads of the console hosts took 38–63 ms (measured). `Current` reads it, and `SwitchToAsync` confirms on it: 1.1–2.9 ms in a test console.
     - *Changes of the current layout* (`LayoutChanged`), read by the hook thread (§5.1) and raised through `ILayoutService.Changed` too, off the hook thread: a change of the focus thread's layout is the user's switch (Windows' switch hotkey sends no request and changes only that thread, spike 017), unless `SwitchToAsync` asked for that layout within the last second, or the focus moved to that thread less than 100 ms before (with the per-app setting off, a thread that becomes active takes the session's layout); the focus moving to a thread with another layout is a change that is not the user's (decision of 2026-12-11), as is the engine's switch. The keyboard source made with the layout service reports them (`WindowsKeyboardSource(diagnostics, layouts)`, one source per service).
     - *The per-app setting:* either value switches the same way (013, 017); with it on, a foreground change can bring another layout, which is reported as not the user's.
     - **An elevated window** refuses the request: `PostMessage` fails (UIPI), and `SwitchToAsync` returns `false` at once.
5. **Replay** queued keys: keys that type text (printable keys that are no shortcut) as scan codes (`KEYEVENTF_SCANCODE`) so they are interpreted under the new layout, every other key with the virtual key and scan code the hook reported, so it keeps its meaning (ADR-0030). Open the gate.
6. Record in journal, open the **undo window** (Space boundary only, ADR-0025), update context history (language label only; recording rules in ADR-0026).

**Ticket 014** applies a correction with steps 3–5 only: the plan is injected under the closing's epoch; when it is `Applied`, the layout is switched (50 ms) and the gate opened without the closing key, for the target if the switch was confirmed; no action and every other result open it with the closing key. Verification (step 2) and step 6 come with tickets 026 and 027 (below), except the context history: **ticket 025** records the target language of an `Applied` plan whose decision names one, before the layout switch, and the current language of a token vetoed as a word of it; a plan not applied and every other no action record nothing (ADR-0026). **Ticket 015** runs that path end to end through the tracer host (§4.1): in a test window and in Notepad, `ghbdtn␣` becomes `привет␣` with the layout switched to Russian; the boundary is held 2–3 ms at the median, 6–8 ms at p95 (measured on the dev machine).

**Ticket 026** applies a correction in full (decisions of 2026-12-04):
- *Verification* only where the focus snapshot the token was typed in can read the text (`CanReadText`); elsewhere the result is `Unavailable` without asking. The verifier is asked whether the text before the caret ends with the plan's expected text, the as-typed text, within 30 ms. `Mismatch` aborts every conversion (`NoAction(VerifyMismatch)`); `Unavailable` aborts one a verified set decided (`NoAction(VerifyUnavailable)`, a reason the ticket did not name): `Decision.Convert` names the set that decided. A watchdog that fired during the decision replays the boundary before the verifier reads, so verification mismatches there; on an unreadable focus the injection gives `GateTimeout`.
- *Injection results:* `Applied` is a correction; `GateTimeout` is `NoAction(GateTimeout)`; `NotInserted` opens the gate with the closing key; `Partial` leaves the text unknown: nothing is recorded, the layout is kept, the gate opened with the closing key (which it does not replay, ticket 013), and the token buffer forgets its previous token.
- *After a correction:* the context history records the target language (ticket 025), the layout is switched (an unconfirmed switch is counted, the text stays corrected), the *correction journal* records it (the last 20, in memory only: time, focus context, source layout, target language and layout, whether the switch was confirmed, the as-typed text, the text, the boundary), and the gate is opened. Only an applied correction records anything.
- *Counters* (content-free, `IDiagnosticsSink`): every no action by its `NoActionReason`, the token filter's `TokenFilterReason` of each candidate it blocks, and each correction's `CorrectionOutcome` (`Applied`, `NotInserted`, `Partial`, `SwitchUnconfirmed`); verification is timed (`EngineMetric.Verification`).

### 5.6 Undo and manual conversion (ADR-0014)

- **Undo (ADR-0025):** only after an automatic correction whose boundary was Space. If the next non-modifier key within 3 s is Backspace, swallow it, restore `s_c` + Space, restore the previous layout, create an exception `(K, from→to)` with source `undo` (matched ignoring Shift/Caps Lock). Any other non-modifier key, a reset trigger or the timeout closes the undo window. No undo window after Enter/Tab.
- **Ticket 027** (decisions of 2026-12-04):
  - *The window.* A correction the platform applied whose boundary was Space opens it, before the gate opens, and the engine publishes undo pending (§5.1); 3 s on the engine's clock, any non-modifier key-down (a Backspace the gate let pass included), a buffer reset trigger (a focus snapshot of another or an unbuffered focus among them) or the undo itself close it, and the engine publishes that undo is no longer pending. Modifier-only presses, key-ups, the engine's own layout switch and a forced gate opening do not. An undo request with no window open is released with its Backspace.
  - *The undo.* Its plan deletes the correction's text and Space and types the as-typed text and Space, injected under the undo request's closing in place of the Backspace. Where the focus can read its text it is verified first (the text before the caret must end with the correction's text and Space): `Mismatch` releases the Backspace as typed (`VerifyMismatch` counted); `Unavailable` does not stop it, since nothing came between the correction and the Backspace. Once applied (`CorrectionOutcome.Undone`), the layout the correction switched from is switched back to (an unconfirmed switch is counted), the exceptions are recorded (source `undo`), the correction's label in the context history is replaced by the source language (recorded where the correction recorded none), and the undo is journalled as an entry of its own. A plan not applied releases the Backspace (`NotInserted`), or follows the correction's rules (`GateTimeout`, `Partial`).
  - *The exceptions.* One for each language of the text's layouts, the eligible candidates that type the text converted to, whichever of them the tie-break picked (`так`: en→ru and en→uk): the user rejected the text, not a layout. Each is the candidate's core keys from the current language to its language.
  - *The buffer.* An undo leaves the token buffer as it is: its previous token is the as-typed token with its Space, the text before the caret again, for the manual conversion of the just-finished token (ticket 028).
- **Manual conversion hotkey (default: double Right Ctrl):** two Right Ctrl press/release cycles, no other key in between, ≤ 300 ms apart (configurable). Ctrl is not swallowed. AltGr's synthetic LCtrl does not interfere.
  - If UIA reports a non-empty selection → convert selection (source layout detected per word by script; each press converts the whole selection to the next target language); else convert the last word (current token, or the just-finished token only if its boundary was Space — ADR-0025).
  - Repeated presses cycle: best candidate → next candidates by score → original. Manual conversion switches the layout to the target; returning to the original restores the previous layout (ADR-0025).
  - Manual conversion ignores veto, thresholds and eligibility (OOV targets allowed; user intent is explicit) but never runs in password fields.
  - Two manual conversions of the same `K` (Shift/Caps ignored) to the same language ⇒ learned user-lexicon entry. Counters live in memory only (ADR-0027).
- **Ticket 028** (decisions of 2026-12-04):
  - *The hotkey.* Core detects it on the keys the engine sees (`ManualConversionHotkey`): two taps of Right Ctrl alone, each held at most 300 ms, the second pressed at most 300 ms after the first was released (the interval is the detector's parameter; 094 sets it), with no other key-down (a modifier's included) and no buffer reset trigger between; key-ups of other keys, Right Ctrl's auto-repeat and the engine's own switches do not count. It converts on the second release, as the platform refuses a plan while Ctrl is down (ticket 013); the plan goes under no closing (`heldGate: null`). Ctrl is never held: the gate sees modifiers only.
  - *What converts.* The current token; with it empty, the previous token if its boundary was Space and it is the *last word*, so that its text on screen is known (after a correction that kept the layout, `nfr` stands as `так`). Nothing for an incomplete token, a dead key, or a focus that is not classified or is a password field; an unknown password status is allowed. Every automatic rule is bypassed: length, token filter, veto, exceptions, eligibility and thresholds (`DecisionPolicy.ManualTargetsFor`). The texts are the renderings of the other installed layouts of enabled languages with a pack that type other text than the text on screen, best score first (the core's rendering in each language with its context prior), identical renderings as one text in the layout that scores best, the first installed of equal ones; then the original, in the layout active before the first press. A manual conversion closes the undo window.
  - *The cycle.* Each press types the next text in place of the one on screen (with its Space for the previous token), verified first where the focus can read its text, and switches the layout to the text's. Any non-modifier key-down or buffer reset trigger ends the cycle; only then does its text count, once, unless it is the original: implicit learning (`LearningCounters`, in memory only: the candidate's core keys with Shift and Caps Lock ignored, to its language; at 2 its core's rendering joins the user lexicon as `learned`), a journal entry (`IsManual`) and the context history (in place of the token's own label where it had one). A token converted manually is never decided automatically (`NoAction(ManuallyConverted)`). A verification mismatch, a plan inserted in part or a switch that is not confirmed forgets the token (`TokenBuffer.ForgetCurrent`, `ForgetPrevious`): its keys no longer render as the text on screen.
  - *Add last word.* `Engine.AddLastWordToDictionary()` (any thread; an engine input) adds the core of the *last word* to the user lexicon of its language (`manual`): the last finished token as it stands on screen, kept apart from the token buffer because the tray menu's click is a buffer reset trigger; corrections, undos and manual conversions update it; a Backspace with the current token empty, a fault or a forgotten token drop it. Nothing where its focus had no positive evidence of no password field, or where its language is unknown (a text of ru and uk layouts).
- **Ticket 029** (decisions of 2026-12-04):
  - *When.* Double Right Ctrl reads the selection, within 30 ms, where no token's conversion cycle is open and the focus is classified, no password field (an unknown status is allowed) and can read its selection (`CanReadSelection`); the "convert selection" command (`Engine.ConvertSelection()`, any thread; an engine input, which 074's swallowed chord gives) copies it through the clipboard bridge within 100 ms, ending a token's cycle first. A non-empty selection is never left to the last word's conversion, whose Backspaces would delete it: one that does not convert changes nothing.
  - *Which.* At most 256 UTF-16 units and no character outside the Basic Multilingual Plane (applications delete one with one Backspace or two); a longer selection, or one with such a character, is ignored.
  - *The texts* (`DecisionPolicy.SelectionTargetsFor`). For each enabled language with a pack and an installed layout, the whole selection with its words converted to it; a word is the range of a run of non-white-space characters from its first letter to its last. A word converts where its script is not the target's and its *source layout* is known: the installed layouts of the languages whose alphabet has every letter of it (`і` Ukrainian only, `ы` Russian only), of one script; of these the current layout, else the last manual layout of the script, else any when all type the word with the same keys; else the word stays (`ёлка` with Russian and Russian (Typewriter), which type ё on different keys). Each letter is typed with the source layout's key (the inverse map: fewest modifiers, Shift for capitals, no Caps Lock or dead key) and rendered in the target layout; a character between letters is rendered too where its key types letters there (`k.,jdm` → `любовь`), and stays otherwise (`vbh/vbh` → `мир/мир`); the edges stay (`;tyf` → `;ена`, `ghbdtn,` → `привет,`), as do digits, white space and line breaks. A word with a letter the target layout does not render stays whole; letters no pack knows (`café`) and words of two scripts stay. The target layout is the current layout where it is of that language, else the last manual layout of its script where that is, else the language's first installed layout. A text the same as the selection is none; identical texts are one, in the language that scores best; texts are ordered by the sum of their converted words' scores (with the context prior), equal scores in installed order; then the original, in the layout active before the first press.
  - *The cycle.* The first press types its text over the selection (`ReplacementPlan` with no Backspace and nothing expected), under no closing, and switches the layout to the text's; each later press deletes the text on screen with Backspaces (a line break of `\r\n` one, as in a Windows edit control) and types the next, verified first where the focus can read its text (a mismatch ends the cycle). Any non-modifier key-down or buffer reset trigger ends the cycle; a switch that is not confirmed, a plan inserted in part or not at all end it too. Once a text is typed the token buffer forgets what it holds and the token typed next is incomplete, since it joins text the buffer never saw; the last word is dropped. It closes the undo window. Nothing is learned, journalled or labelled in the context history: the keys are recovered, not typed (counted as `CorrectionOutcome.ManuallyConverted`).
- **Explicit "convert selection" hotkey** (unassigned by default): works everywhere via clipboard (Ctrl+C → convert → type → restore previous clipboard content including formats).
- **Ticket 072** (Platform.Windows; decisions of 2026-12-10):
  - *Selection reader* (`WindowsSelectionReader`): on the focus provider's UIA thread, only while `Current` is classified with `CanReadSelection` (consoles never) and that thread is free (else no selection at once), within the caller's deadline. Each read finds the focused element anew and checks its runtime id; `TextPattern.GetSelection` must give one range that is not empty, at most 1,024 UTF-16 units. The selection is read twice and given only when both reads agree (spike 016). Content-free counts: `SelectionDiagnostic`.
  - *Clipboard bridge* (`WindowsClipboardBridge`): on an STA thread of its own with a message-only window. Nothing where a console has the focus (a classic console, Windows Terminal) or Ctrl, Alt, Shift or Win is down. It saves every format byte for byte, but those Windows synthesizes again (`CF_BITMAP`, `CF_PALETTE` from a DIB, `CF_METAFILEPICT` from `CF_ENHMETAFILE`, which it copies) and OLE's bookkeeping (`DataObject`, `Ole Private Data`, `EnterpriseDataProtectionId`); where another format cannot be saved (owner-displayed, private or GDI handles, no data) it copies nothing. A clipboard another window keeps open is tried again until the deadline. It sends **Ctrl+Insert**, not Ctrl+C, which interrupts the program in a terminal inside an application; waits for the clipboard's sequence number to change by the deadline; reads the text and writes the saved formats back. A copy that comes later is watched for 500 ms more and undone. Content-free counts: `ClipboardDiagnostic`, the copy's duration `ClipboardMetric.Copy` (1.4–15 ms measured, within the engine's 100 ms).
- **Pause**, **add last word to dictionary**: tray menu / journal; hotkeys unassigned by default.
- **Ticket 074** (ADR-0040; decisions of 2026-12-11): the hotkey chords (convert selection, pause, add last word, accept typo fix, and Pause as the manual conversion hotkey) reach the engine as `HotkeyPressed`, in order with the keys, from the keyboard source that swallowed them (§5.1). The engine acts on each as on its command: manual conversion as double Right Ctrl does, convert selection as `ConvertSelection()`, pause pauses or resumes a paused engine, add last word as `AddLastWordToDictionary()`, accept typo fix nothing until ticket 085. The event is no key: it ends no token, conversion cycle or undo window by itself, and resets nothing. Pause as the manual conversion hotkey is a single press (amends ADR-0014). Double Right Ctrl and double Right Shift stay the engine's own detector's, on the keystrokes it sees, which the platform never swallows: the key and the interval are engine settings (`EngineSettings.ManualConversionKey`: Right Ctrl by default, Right Shift, or none where the hotkey is Pause; `DoubleTapInterval`, 300 ms).
- Onboarding wizard asks the user to press Right Ctrl to confirm the key exists (Copilot-key laptops often lack it) and offers alternatives (double Right Shift, Pause).

### 5.7 Typo correction (ADR-0035; milestone M9)

A misspelling one edit away from a dictionary word, in the current layout (`пирвет` typed in Russian → `привет`) or after a layout conversion (`gbhdtn` on US → `привет`). Same governing principle: when unsure, nothing happens.

1. **When.** At a held boundary, after §5.4 found no eligible candidate (no exact conversion) and the as-typed core is no word of any enabled language (lexicon at any frequency, or user lexicon). Its core has 5 letters or more; the focus is `NotPassword` (positive evidence, whatever the profile's `passwordUnknown`); the engine is `Active` or `Degraded`; the token is complete, without dead keys, and passed the token filter.
2. **Typo candidates.** For the current layout's language, the as-typed core; for each candidate layout, its core's rendering in its language. Each is edited once (Damerau–Levenshtein distance 1 on Unicode scalars: substitute, delete, insert, swap two neighbours), never in its first letter, and looked up in the lexicon and user lexicon of that language. An edit that only exchanges *spelling variants* of the pack (`е`/`ё`, `г`/`ґ`, apostrophes) is no typo. A Title-case core not at a known sentence start gets none (the previous token ends in `.`, `!`, `?`, `…`, or was ended by Enter). A *typo exception* for the as-typed word (its language, lower-cased) blocks them. Candidates are generated at run time against the lexicon automaton (no pack index).
   Ticket 081 (the current layout's language; combined candidates are 083's):
   - *Where:* `DecisionPolicy` runs the stage after §5.4 ended in `NoAction` once its preconditions held (an installed layout, a complete token not converted manually, no dead key, a pack, rendered; `NotActive` and `PasswordUnknown` end the decision before). Its rules, in this order, each counted content-free as its `TypoReason` when it rules the candidates out: `NotNotPassword` (a password status other than `NotPassword`, whatever the profile allows), `TooShort` (under 5 Unicode scalars), `Filtered` (the token filter on the current layout, §5.4's filter reused), `WordOfEnabledLanguage` (a word of the current language or of an enabled one with a pack, lexicon at any frequency or user lexicon; §5.4's veto verdict reused), `ExactCandidate` (§5.4 left a text candidate, whatever the thresholds decided), `TitleCaseNotAtSentenceStart`, `TypoException`, `NoTypoCandidate`. The order is EvalHarness's `TypoClassifier`'s. The decision stays §5.4's; the observer (`IDecisionObserver`) sees the stage's `TypoStage`: the reason, or the `TypoCandidate`s (word, edit kind, position in the as-typed core), which 082 scores.
   - *The sentence start* reads the buffer's previous token before the boundary (the engine passes it for every decision): ended by Enter, or complete and its keys rendered in the current layout ending in `.`, `!`, `?` or `…`. No previous token (session start, a reset) is no known sentence start. Title case: the first letter a capital and a small letter among the others; ALL CAPS and lower case are targets.
   - *Generation* (`TypoCandidates`, one per pack): never at the first letter (no substitution or deletion of it, no letter before it, no swap of the first two); in-word characters stay in place (never substituted, left out, swapped or added); letters substituted and added from the alphabet in the core's case (capitals in ALL CAPS, else small letters), never a variant letter; a substitution or swap of a variant and its base letter is none; forms that differ only by variants are one candidate, the one with the variant letters the user typed. Each form is looked up through the lookup forms, case kept (`ПИРВЕТ` → `ПРИВЕТ`). A core with a character outside the basic plane gets none. Order: substitutions, letters left out, extra letters, swaps, each from the start, letters in the alphabet's order; each word once.
   - *Latency* (`eval perf`, `typoCandidates.<language>.p99` and `.max`, real packs, gate slice, cloud container): p99 en 55 µs, ru 240 µs, uk 236 µs, under the stage's 1 ms; maxima 0.15–2.6 ms, noisy between rounds. RISKS R29.
3. **Score.** §5.4 step 6's score plus an edit term (how plausible the edit is: keys that neighbour in the layout map count as likelier), with a calibrated weight. Evidence against the as-typed text, Margin against the second text of any kind.
   Ticket 082 (decisions of 2026-12-15): a typo candidate scores `S(w) + w5·edit` in the current language, with its context prior (`w5` is `weights.edit` of `thresholds.json`). The edit term (`TypoEditTerm`, on the current layout's map and `IsoKeyboard`, moved to Core from EvalHarness) is 0 for a plausible edit and −1 for a substitution whose typed key does not neighbour the word's letter's key, or an extra letter that neither doubles a letter beside it nor neighbours one's key; a letter left out and a swap are plausible, and a letter the layout does not type is far from every key. Evidence is the best typo candidate's score less the as-typed text's (its own core's: §5.4 left no text candidate); Margin its score less every other text's, typo candidate or text candidate (+∞ with none), so two equal fixes are `Ambiguous`. The scored token (§5.4 step 7) carries the typo candidates' terms (`ScoredTypo`) and `ScoredToken.ChooseTypo` decides them, so that calibration can replay them (ticket 084).
4. **Sets.** A typo of the current layout decides with `typo.*`, one after a layout conversion with `combined.*`: `hint`, `auto.verified`, `auto.unverified` (path as §5.4 step 7; ALL CAPS takes `unverified`). Case is kept (`ПИРВЕТ` → `ПРИВЕТ`).
   Ticket 082: the `typo` sets are in `thresholds.json` (format 3: each auto set at least `typo.hint`, the unverified one at least the verified one); their values and `w5` are provisional and conservative until ticket 084 calibrates them, which the file's provenance says. The auto set is `typo.auto.unverified` where the profile's set for the path (§5.4 step 7) is an unverified one, else `typo.auto.verified`; where a profile requires verification the text cannot give, the verified set decides and the engine's verification stops the correction (§5.5 step 2). A best typo candidate under `typo.hint`'s act is counted `TypoReason.InsufficientEvidence`, one under its margin `TypoReason.Ambiguous`.
5. **Mode** (setting, default `hint`; an app profile may limit it to `hint` or `off`, and `strict` to `hint`): `auto` applies the best text as a correction (§5.5) where its `auto` set is met, else shows a hint where `hint` is met; `hint` shows a hint; `hotkey` and `off` show none.
   Ticket 082: `EngineSettings.TypoMode` (`Off`, `Hotkey`, `Hint`, `Auto`; `Hint` by default). In `Hint` and `Auto` the typo candidates are scored; in `Off` and `Hotkey` the decision stays §5.4's. A correction is `Convert` with the kind `Typo` (`CorrectionKind`) and the auto set's id (`TypoAutoVerified` needs verification, as a verified set does): the whole token is replaced, its edges kept, the layout is not switched, the context history records the current language, the undo window opens and the journal records the kind (§5.5). A hint is `Decision.Hint` with §5.4's reason, the as-typed token and the suggestion: the engine counts `TypoDiagnostic.Hint` and goes on as for that no action; the observer sees it. Publishing it, profile limits and the undo's typo exception are ticket 085's.
6. **Typo hint.** The engine publishes it (as-typed text, suggestion; never logged) and the tray shows it (§10). It belongs to the last word while it can be replaced (current token, or previous token ended by Space, ADR-0025) and ends with the next token's first key, any buffer reset trigger, its acceptance, or a Backspace into its word. Ended by the next token with its word unchanged, it is *ignored*: three for one word record a typo exception (`ignored`); the counters live in memory only (ADR-0027).
7. **Hotkey.** The conversion cycle (§5.6) puts the hint's text first, then layout texts and at most 3 typo texts by score, then the original; the rules of steps 1–2 still hold for typo texts except the sentence-start rule, thresholds do not. An optional *accept typo fix* hotkey (unassigned) types the hint's text only.
8. **After.** An automatic correction opens the undo window. Undo of a typo correction records a typo exception (`undo`); undo of a combined one records the layout exceptions (§5.6). The journal marks each entry's kind (layout or typo); "Never like this" on a typo entry records a typo exception (`manual`).

---

## 6. Focus context, exclusions, profiles (ADR-0007, 0010)

`IFocusContextProvider` publishes `FocusSnapshot { Id, ProcessName, PasswordStatus, IsElevated, CanReadText, CanReadSelection }` on focus/foreground change.

- **Password:** UIA `IsPassword` or `ES_PASSWORD`. While true, the engine is in `PasswordField` state: no buffering, no manual conversion.
- **Not a password field** only on positive evidence: `IsPassword` false on a *resolved element* — the focused element when it is an editable text input (keyboard focus; an edit or document control, or the text pattern; not read-only) — or a standard edit control without `ES_PASSWORD` (ADR-0033). Spike 016 found the focused element to be a container in places: a Swing frame, a Chromium window's pane before its field, Firefox's read-only page document after its accessibility starts while a password field has the focus.
- **Password status unknown** (no positive evidence either way, ADR-0024): no automatic correction unless the app profile sets `passwordUnknown: allow`; manual conversion still works.
- **Elevated target:** foreground process integrity level above ours ⇒ `Unsupported` (UIPI would drop our input anyway). Shown in tray.
- **Default-excluded processes:** password managers (KeePass, KeePassXC, 1Password, Bitwarden, …), remote/VM clients (mstsc, VMware, VirtualBox, vmconnect, Parsec, AnyDesk, …).
- **App profiles** (`data/profiles/app-profiles.json`, user overrides in settings): `mode: normal|strict|disabled`, `verification: required|preferred`, `passwordUnknown: block|allow` (default `block`), `typo: hint|off` (limits typo correction there; absent = the user's mode, ADR-0035), quirks (e.g. `word.autocorrect`). Our input gate holds the boundary until our correction is done, so an application's own on-Space autocorrection sees the corrected word; an application found to conflict anyway gets `typo` in the built-in list from the real-app matrix (098). Default for unknown apps: `normal` with `preferred` verification ⇒ the unverified path uses the profile's stricter `normal.unverified` set (§5.4 step 7, ADR-0023).
- **Ticket 031** (decisions of 2026-12-04; format in `data/profiles/README.md`):
  - *Built-in:* the file is embedded in Core's assembly (`AppProfiles.BuiltIn`), so the exclusions cannot be lost with a file next to the app. Password managers and remote/VM clients `disabled`; terminals (Windows Terminal, conhost, OpenConsole, cmd, powershell, pwsh) `verification: required` (spike 016); Word with its quirk; every other application, Java and VS Code included, the default.
  - *Resolution* by the focus snapshot's process name, without regard to case; a name no profile has, or none, gets the default. The engine resolves the profile of each focus snapshot it follows and decides with it.
  - *User overrides* (`AppProfiles.WithUserOverrides`, passed in `EngineSettings.Profiles`): a document of the same format, merged on top field by field. Overrides that are not valid are dropped whole, the built-in profiles used alone, and `ProfileDiagnostic.InvalidUserProfiles` counted; nothing is thrown.
- **Ticket 070** (`WindowsFocusContextProvider`, Platform.Windows; threads in §4.1):
  - *Publication.* On a focus change the default snapshot at once, so keys typed meanwhile are not buffered under the previous focus (ticket 021); the classified snapshot when UIA answers, late or not, unless the focus moved on (the answer is dropped and the latest focus classified once the UIA thread is free); at the provider's 50 ms deadline, if UIA has not answered, the snapshot from Win32 alone: the focus window's id, process and elevation, `Password` for `ES_PASSWORD` on an edit or RichEdit control, `NotPassword` for a standard `Edit` without it, else `Unknown`; no capabilities.
  - *A focus change* is another foreground or focus window (the focus window of the foreground window's thread, ADR-0031), or a focus event for another object than the last, where the event's window is the focus window or inside the foreground window: Chromium raises its focus events on its render widget, a child of the window Win32 names as focused. The foreground and focus events of one activation are one change and a repeated event none, so the id stays while the same input has the focus.
  - *Classification* by ADR-0024 and ADR-0033 (the value pattern's `IsReadOnly`, else the MSAA read-only state, neither readable: not resolved; both read without UIA's default values, as an unsupported `IsReadOnly` defaults to true, ticket 071); `CanReadText` for the text pattern of a resolved element; `CanReadSelection` for a text pattern that supports a selection, except consoles (`ConsoleWindowClass`, Windows Terminal's `TermControl`). A failed read (UIA's first query to an application, 14–72 ms, can pass its 50 ms timeouts) or an element without the keyboard focus is read again every 25 ms for up to 500 ms (spike 016).
  - *Identity:* `w<focus window>/<runtime id>`, or `w<focus window>` without an element (content-free). *Process:* the image name of the focus window's process. *Elevation:* the foreground or focus window's process above our integrity level, or one whose level cannot be read.
- **Context history** is keyed by `FocusContextId` (window + UIA element runtime id; window only if no element). Stores language labels and timestamps, never words. TTL 10 min idle. A shared word records no label (ADR-0038). Ticket 025 (decisions of 2026-12-03): the engine keeps the last 8 labels of each focus context in memory; a history expires 10 minutes after its newest label, so each label keeps the whole history alive, and expired histories are dropped when the next label is recorded. The *last manual layout* of each script follows the `LayoutChanged` events the platform marks user-initiated, the script being that of the layout's language's pack facts; a layout that is not installed, or of a language without pack facts, changes nothing. The engine's own switches and the layout at start are not manual.

---

## 7. Language packs (ADR-0012)

### 7.1 Format

One file per language: `<bcp47>.lspack`, memory-mapped, immutable.

```
Header    magic "LSPK", formatVersion (u16), packVersion (semver), language (BCP-47), SHA-256 of body
Section table (type id, offset, length)
  0x01 Manifest      JSON: language, script, alphabet, inWordChars, minVetoFreq, spellingVariants (ADR-0035, ticket 058), sources[], licenses[]
  0x02 Lexicon       minimal acyclic FST (DAFSA) of all word forms → quantized frequency class (u8)
  0x03 CharModel     character n-gram model (order 5, smoothed, quantized)
  0x10 WordModel     reserved for phase 2 (suggestions)
```

- Unknown section types are ignored (forward compatibility). Unknown `formatVersion` major ⇒ pack rejected, engine `Degraded` for that language.
- **Byte layout (ticket 040),** little-endian: magic, `formatVersion` as one u16 (major in the high byte, minor in the low; 1.0 now; a later minor is accepted), `packVersion` (SemVer 2.0) and language as u8-length-prefixed ASCII, then the SHA-256 of the *body*, which is everything after it: the section table (u16 count; entries u16 type, u32 offset, u32 length, in ascending type order) and the sections, each at an offset that is a multiple of 8. Manifest fields are all required (`sources[]`: name, version, license, attribution; `licenses[]`: SPDX ids) but `spellingVariants` (ticket 058: an object of variant letter → base letter, both lower-case letters of the alphabet, no base letter a variant; a pack without it has none, a malformed one is rejected); unknown fields are ignored; its language must be the header's. `PackWriter` is deterministic. `PackReader` memory-maps the file, checks magic, version, header, checksum, section table (inside the file, aligned, no overlap, no type twice) and manifest, and hands sections out as memory over the mapping, never copied (10 MB pack opened in about 6 ms, the checksum most of it).
- **Lexicon section `0x02` (ticket 041):** an own DAFSA, not a library (§16), built by `LexiconBuilder` from word forms in ascending ordinal order with their classes: each form is followed by an end arc (label U+0000) whose target is its frequency class, so forms with the same rest and class share states (incremental minimisation of sorted input). Little-endian: u32 state count and arc count; u32 first arc of each state (and the arc count after the last); u32 target of each arc, a lower-numbered state or, for an end arc, the class; u16 label of each arc, ascending within a state; the root is the last state. `LexiconSection.Read` checks the structure once (arcs in range and ascending, every target lower than its state, classes ≤ 255) and then looks up over the mapped section without copying or allocating. Lookups use the *lookup forms*: the exact form, then the lower-cased form, apostrophes unified (`LexiconForms` in Core, which every `ILexicon` and the user store follow). 5.04M synthetic Cyrillic forms of a few paradigms: 8.4 MB (1.75 bytes per form), built in 1.9 s, read in 12 ms, lookup p99 2.3 µs on the cloud container.
- **Character-model section `0x03` (ticket 042):** order 5, interpolated Witten–Bell (it takes the fractional counts of a frequency-weighted word list; Kneser–Ney's discounts need counts of counts), built by `CharModelBuilder` from `(word, weight)` pairs, weights scaled to average 1 per word. Symbols are Unicode scalars of the word's lower-cased form with apostrophes unified (`LexiconForms.Lowered`), so case does not change the probability; U+0000 is the boundary; a scalar outside the BMP is one unknown symbol; below the empty context a uniform distribution over the symbols seen and one more, so `LogProb` (natural log with the word's end, unnormalised) is always finite and ≤ 0. Stored as a trie of contexts, most recent symbol first (a context's parent is the one it backs off to), each with its predictions and the share it leaves to its parent, as u16 values `q` of `−q·step` nats. Little-endian: u32 order, context count `N`, arc count `N − 1`, prediction count `P`; f64 step, f64 log-probability of an unseen symbol; u32 first arc and first prediction of each context (and the counts after the last); u32 arc targets (higher-numbered contexts), u16 arc labels, u16 prediction symbols (ascending per context), u16 prediction values, u16 shares. `CharModelSection.Read` checks the structure once and reads over the mapped section without copying or allocating; `PackSectionReaders` composes it with the lexicon's reader. Fixture AUC (real vs shuffled words) 0.95–0.99; quantization error < 0.001 nats per word; query p99 7–9 µs (Release) on 558k synthetic forms, 9.7 MB.
- **Providers (ticket 040):** `PackLexiconProvider` (`ILexiconProvider`) loads the pack of each enabled language and gives all of it or nothing: a pack that cannot be opened or is rejected, is of another language, lacks its lexicon or character model, or whose section its reader (`IPackSectionReaders`, tickets 041, 042) throws on, gives none of its parts, so the engine is `Degraded` for that language (§4.2); the `PackRejection` is recorded and counted, content-free. The facts come from the manifest; the reserved word model and unknown sections are ignored.
- Packs ship with the app and are updated only with the app in v1.
- Pack license = license required by its sources (e.g. CC BY-SA 4.0 / MPL 1.1), shown in About. Packs are separate artifacts from the Apache-2.0 code.

### 7.2 Sources (pinned in `data/sources/`, not committed)

| Lang | Word forms | Frequencies |
|---|---|---|
| en | SCOWL | OpenSubtitles frequency lists |
| ru | OpenCorpora + Lebedev Hunspell dictionary (expanded) | wordfreq large list (ADR-0037) |
| uk | Hunspell uk_UA under MPL 1.1 (expanded). VESUM if authors grant permission compatible with Apache-2.0 distribution | wordfreq large list (ADR-0037) |

Ticket 045 pins: en — the en_US Hunspell dictionary made from SCOWL (size 60; the "size" parameter is the choice of dictionary, en_US-large is size 70), expanded; ru — the Lebedev Hunspell dictionary; uk — Hunspell uk_UA 6.7.5; all three from the LibreOffice dictionaries repository at one commit; frequencies — the OpenSubtitles 2018 lists of hermitdave/FrequencyWords (CC BY-SA 4.0). OpenCorpora is not pinned yet: its site served no dictionary in December 2026; its adapter exists, and it joins the ru sources once it can be had. Ticket 056 (ADR-0037): ru and uk take their frequencies from the wordfreq large lists instead (rspeer/wordfreq v3.2, CC BY-SA 4.0; uk: Wikipedia, OpenSubtitles, OSCAR web text, Twitter, Reddit; ru: Wikipedia, OpenSubtitles, news, Google Books, Twitter); the uk forms with a count rise from 4.0 % to 10.1 %.

### 7.3 LangPackBuilder

Downloads pinned sources (checksum-verified), expands affix dictionaries to word forms, merges, joins frequencies, builds FST and char model, writes manifest with a **license ledger** of every source. CI fails if any source carries NC or ND terms or lacks a recorded license.

- **Ticket 043:** one source manifest per language (`data/sources/<bcp47>.json`, format in `data/sources/README.md`): pack version, language facts and sources pinned by HTTPS URL, version, SHA-256, adapter, SPDX licence, attribution, NC/ND flags. The licence policy (a known SPDX id from the builder's own table, no NC/ND terms, both flags declared false, attribution present) is checked before any download and by a CI step on every push (`LangPackBuilder check`). `build --lang --sources --out [--cache] [--offline]`: the source cache `data/downloads/` keeps files by checksum and re-verifies them; stages adapters → fetch → expand (`IWordFormAdapter`) → merge (canonical forms) → frequency join (`IFrequencyAdapter`, `IFrequencyJoin`) → `LexiconBuilder`, `CharModelBuilder` → `PackWriter`, written atomically; deterministic for the same inputs on the same runtime and OS. The builder's `HttpClient` is outside the "only `Updates` uses the network" rule, which covers `src/`.
- **Ticket 045 (source adapters, frequency join):** a source is one file or several (`files`), each pinned and verified; the `hunspell` adapter also takes a `.aff` and `.dic` as two files, and accepts `COMPOUNDRULE`/`COMPOUNDMIN` (compounds are never made); `opencorpora` reads the OpenCorpora XML (proper names capitalised, abbreviations in capitals). **Merge normalisation:** canonical apostrophes, only forms of the pack's alphabet with in-word characters inside (never at an edge), and the folded spelling of every form with a spelling variant (ticket 058; until then, the `е` spelling of every `ё` form). **Frequency join** (`RelativeFrequencyJoin`): a form shares the summed count of its **join key** (lower case, spelling variants folded); class `1 + ⌊log₂(count · 2³⁰ / corpus tokens)⌋`, 0 without a count, so classes compare across corpora of different sizes; character-model weight = that count, at least 1. `minVetoFreq` 0: every lexicon form vetoes. `build` prints a stats report (forms, coverage of the 50,000 most frequent corpus entries, `--spot` classes); CI (Linux) builds the three packs from the real sources and shows it in the job summary. **Ticket 058** (ADR-0035) replaces the built-in `ё` rule by the manifest's *spelling variants* (`spellingVariants`, ru `ё→е`, uk `ґ→г`, en none; checked by `check`: each letter a lower-case letter of the alphabet): each form with a variant letter also gives its folded spelling, and the join key folds them (so it no longer folds `ё` in uk and en). The ru and en lexicon and character-model sections came out byte-identical; uk gained 5,433 `г` spellings (`гудзик`, `ганок`; 3,630 folded spellings were forms already, as `грати` of `ґрати`), and 1,130 of its forms rose in class (a `ґ` form takes its `г` twin's count: `ґрати` 12 → 17). The pack manifest carries the pairs and `ILanguageInfo.SpellingVariants` gives them to Core, both cases, for typo correction (081).
- **Ticket 046 (packs in CI):** CI's Linux job produces the en, ru and uk packs from the pinned sources: the source cache `data/downloads/` is kept between runs under a key made of the source manifests; the builder runs in Release (the bytes do not depend on the configuration); a second build from the cache must give the same SHA-256; `LangPackBuilder report --packs --spot --out` loads each pack through `PackLexiconProvider` with the real section readers, finds the spot list (`data/packs/spot-words.json`) in it, and writes the validation report (sizes, forms, load time, mapped memory, licences; a lexicon or character-model section over 20 MB is flagged for RISKS R12); the packs, their attribution texts (`<language>.attribution.txt`, for About) and the report are kept as the run's `language-packs` artifact. `docs/packs/README.md` is a committed copy of the report. Real packs (December 2026): en 2.75 MB, ru 7.86 MB, uk 10.34 MB; each loads in 4–17 ms with its file in the OS cache and maps its whole file.
- **Ticket 056 (wordfreq, ADR-0037):** the `wordfreq` frequency adapter reads one wordfreq data file (gzip of MessagePack, format `cB` version 1; its own reader of the few MessagePack types such a file holds, no dependency): a word of bin `i`, frequency `10^(−i/100)`, counts `10^(9 − i/100)` rounded, its frequency per 10⁹ tokens, so the join's classes keep their meaning and the rarest listed word (Zipf 1) counts 10, above the character-model weight 1 of a form without a count.
- **Ticket 044 (affix expansion):** the `hunspell` word-form adapter reads one archive (`.zip`/`.oxt`) holding one Hunspell dictionary (a `.aff` and its `.dic`) and streams every form Hunspell accepts outside compounds: `PFX`/`SFX` with strip strings and conditions, the cross product, a second suffix from continuation classes, flag types char/`long`/`num`/`UTF-8`, `NEEDAFFIX`, `FORBIDDENWORD`, `ONLYINCOMPOUND`, `IGNORE`, `FULLSTRIP`, the `SET` encodings. Directives that only shape suggestions or tokenisation are accepted and listed; any other directive fails the build. `LangPackBuilder expand --aff --dic --out` writes the forms; CI (Linux) expands the pinned LibreOffice uk_UA and ru_RU dictionaries and checks every form with Hunspell itself and a 1,000-entry sample against `unmunch` (`tools/LangPackBuilder/HunspellReference/`).

---

## 8. User data (ADR-0013)

Location: `%LOCALAPPDATA%\LangSwitcher\`.

- `user.db` (SQLite, via Microsoft.Data.Sqlite):
  - `user_lexicon(id, lang, word, source: manual|learned, created_at, last_used_at)`
  - `exceptions(id, key_seq BLOB, from_lang, to_lang, source: manual|undo, created_at)` — key sequence with Shift/Caps Lock normalised (ADR-0025)
  - `typo_exceptions(id, lang, word, source: manual|undo|ignored, created_at)` — the as-typed word's lower-cased lookup form; blocks typo correction of it, never layout conversion (ADR-0035, ticket 086)
  - schema version table + forward migrations
  - Learning counters and ignored-hint counters are kept in memory only, never persisted (ADR-0027, ADR-0035).
- The store caches lexicon and exceptions in memory and writes off the engine thread; Core never waits on SQLite while deciding (ADR-0027).
- **Ticket 060** (`SqliteUserStore`, UserData; Microsoft.Data.Sqlite 10.x):
  - *Opening* (`SqliteUserStore.Open(dataDirectory, diagnostics, timeProvider)`, by the App): creates the directory and `user.db`, migrates it forward (`schema_version` holds one row; version 0 is a database with no table), checks it (`PRAGMA quick_check`) and loads every record into memory. A database that is corrupt (SQLite's `CORRUPT` or `NOTADB`, a failed check, a missing `schema_version`, a record it cannot read) or from a newer version is renamed aside (`user.db.corrupt-<UTC time>`, `user.db.newer-<UTC time>`, with its `-journal`) and the store starts empty; any other failure (a file another process holds locked, waited for at most 1 s; an unwritable directory) leaves the file as it is and the store in memory only. Each is counted, content-free (`UserStoreDiagnostic`); nothing is thrown (fail-open).
  - *Reads* (`ContainsWord`, `HasException`): lock-free and allocation-free, from any thread: `ConcurrentDictionary` lookups by a key built on the stack (the language and the lower-cased lookup form; the direction and the key-sequence form).
  - *Writes* (`AddWord`, `AddException`): the record enters memory at once (one that matches an entry changes nothing), then is queued to a background writer thread that owns the connection and inserts what waits in one transaction (one by one if that fails); a record that cannot be written is counted (`WriteFailed`) and stays in memory. `Dispose` writes what is queued. `last_used_at` is written NULL: nothing records use yet (decision of 2026-12-09).
  - *Encoding:* `source` as text (`manual`, `learned`, `undo`), times as Unix milliseconds, `key_seq` as the key-sequence form (CONTEXT), each character an unsigned 16-bit little-endian integer; `(key_seq, from_lang, to_lang)` is unique.
  - *Listings* for the UI: `Words()`, `Words(source)`, `Exceptions()` (keys as `ExceptionKey`), snapshots in the order added; the records print no content.
- `settings.json` — human-readable settings (enabled languages, hotkeys, profiles overrides, feedback options).
- **Ticket 061** (`SettingsStore`, `UserSettings`, UserData; decisions of 2026-12-09):
  - *Fields* (format 1, `"format": 1`; a file without it is read as format 1): `enabledLanguages` (distinct BCP-47 primary subtags, lower case, in the user's order; default en, ru, uk; empty is valid), `hotkeys` (`manualConversion` `double:RightCtrl` default, `double:RightShift` or `Pause`; `doubleTapIntervalMs` 150–600, default 300; the chords `convertSelection`, `pause`, `addLastWord`, `acceptTypoFix`, null when unassigned, the default), `profileOverrides` (a profiles document, `data/profiles/README.md`, or null), `feedback` (`flash` on, `sound` off), `retroactivePairCorrection` (off), `uiLanguage` (`system`, `en`, `ru`, `uk`; `system`), `autostart` (off), `updateCheck` (off), `typoCorrection` (`off`, `hotkey`, `hint`, `auto`; `hint`), `hideHintText` (off).
  - *Chords* (`HotkeyChord.IsValid`): modifiers in the order `Ctrl`, `Alt`, `Shift`, `Win`, each at most once, then one key (`A`–`Z`, `0`–`9`, `F1`–`F24`, `Space`, `Pause`, `Insert`, `Delete`, `Home`, `End`, `PageUp`, `PageDown`); a key other than F1–F24 and Pause needs Ctrl, Alt or Win, so that no chord swallows what the user types. Syntax only: conflicts are the hotkey editor's (094).
  - *Reading* (`SettingsStore.Open(dataDirectory, diagnostics, timeProvider)`): field by field; a missing field takes its default, an invalid one (wrong type, value or syntax; overrides `AppProfiles.WithUserOverrides` refuses) takes its default and is counted (`SettingsDiagnostic.FieldInvalid`, then its `SettingsField`), the others are kept. A file that is no JSON object (or not UTF-8, or with a repeated member, or a `format` below 1 or not an integer) is renamed `settings.json.corrupt-<UTC time>`, one with a higher `format` `settings.json.newer-<UTC time>`, and the defaults are loaded (`FileCorrupt`, `FileFromNewerVersion`). A file that cannot be read is left as it is and the settings live in memory only (`FileUnavailable`). Nothing is thrown for the file.
  - *Writing* (`Save(settings)`, from any thread; invalid settings throw `ArgumentException` and change nothing): every field in order, then the members the store does not know, as they were (at the top and inside `hotkeys` and `feedback`); a field that was invalid in the file keeps its value there until the user sets it. Indented UTF-8 written to `settings.json.tmp`, flushed, then moved over `settings.json`, so an interrupted write leaves the previous file whole; a leftover temporary file is deleted when the store opens. A failed write is counted (`WriteFailed`) and the settings still apply.
  - *Change notification:* `Changed` (`SettingsChangedEventArgs`: previous, current), raised on the saving thread after the write, when the settings differ. External edits of the file are not watched.
- Import/export of lexicon and exceptions as UTF-8 text. "Delete all my data" action.
- **Ticket 062** (`UserDataTransfer`, `UserDataEraser`, UserData; decisions of 2026-12-09):
  - *The user-data file* (`docs/user-data-format.md`): UTF-8, one record per line, its kind first (`lexicon`, `exception`; `typo` from 086), tab-separated fields, `#` comments; an exception's keys as hexadecimal scan codes with `+AltGr`-style modifiers, its source written, an optional hint comment the App renders (`Export(store, stream, hint)`). Creation times are not exported.
  - *Import* (`Import(store, stream)` → `UserDataImportReport`): every line is parsed before anything is added; the valid records are added through the store (an existing one is left as it is and counted as already present), a malformed line is reported by number and error kind; a file that cannot be read, is not UTF-8 or exceeds 16 MiB applies nothing. Content-free report.
  - *Delete all my data* (`UserDataEraser.DeleteAll(dataDirectory, userStore, settingsStore)` → `DeleteAllResult`): the user store is emptied in memory and its writer, after the records queued before, closes the database and deletes `user.db`, `user.db-journal` and the set-aside databases; the next record creates a new database. An add and the emptying exclude each other (a short lock, never across I/O), so a record is in memory exactly when it is queued for disk. The settings store deletes `settings.json`, its `.tmp` and its set-aside files and returns to the defaults (`Changed`). The `logs` folder is deleted. Nothing else in the directory is touched; a file that cannot be deleted is counted, never thrown.
- Phase 2: `ngrams.dat` encrypted with DPAPI (CurrentUser).

---

## 9. Privacy and diagnostics (ADR-0011)

- Core performs **no network I/O**. The only networked component is an isolated update checker (off by default for downloading; may only check for new versions when the user allows).
- Typed text is never written to logs, and never to disk except as the user-data records allowed by ADR-0027 (user lexicon entries, exceptions; typo exceptions, ADR-0035). The correction journal (20 entries) lives in memory only. A typo hint's text is shown in the tray tooltip unless the user hides it, and is never logged.
- Diagnostics log: content-free events (state changes, decision reason counters, timings, hook reinstalls). Core and the platform adapters report them through `IDiagnosticsSink` (Platform.Abstractions), which accepts enums and durations only, never strings (ticket 004). The engine times its decisions and the injections and switches it awaits (`EngineMetric`), on the `TimeProvider` it is given (ticket 015).
- Debug mode with token contents is **out of v1** (ADR-0027).
- Crashes: the process is excluded from Windows Error Reporting (no memory dumps); unhandled exceptions are logged content-free — type and stack trace, never the message (ADR-0029).

---

## 10. Feedback and UI

- Tray icon shows current language and engine state; brief icon flash on correction; optional sound. While a typo hint is pending the icon shows it, and its tooltip shows `as-typed → suggestion` unless *hide hint text* is set (ADR-0035, ticket 087).
- Correction journal: last 20 corrections with **Undo** (only when verification confirms the corrected text is still right before the caret in the same focus context, ADR-0028) and **Never like this** (creates exception); two tabs, layout and typo corrections (ADR-0035).
- Settings: languages, hotkeys (with conflict detection; the optional *accept typo fix* hotkey), app profiles/exclusions (with the per-app typo limit), typo correction mode (`off`, `hotkey`, `hint` default, `auto`) and *hide hint text*, three lists (layout exceptions, typo exceptions, user lexicon) with editing and import/export, feedback, retroactive pair rule, about/licenses.
- UI localized EN/RU/UK via resource files. Code, comments and docs in English.

---

## 11. Quality, testing, performance (ADR-0015)

### 11.1 EvalHarness

- **Clean corpora** (en/ru/uk prose, chats, code, logs, mixed-language text, names, abbreviations): expected 0 actions.
- **Broken corpora:** clean text → key sequences in its true layout → rendered in each other layout; expected conversion back to the true language.
- **Regression set** from real reports; **golden pairs** (`ghbdtn→привет`, `руддщ→hello`, uk examples, forbidden cases) as unit tests.
- **The golden suite (ticket 032):** `tests/golden/golden-pairs.tsv`, one *golden case* per row (what is typed where, the setup, the action, the expected text, layout and reason; format in `tests/golden/README.md`), run by Core.Tests through the full engine on the fake platform with an authored fixture lexicon (`tests/golden/lexicon.tsv`) and the committed thresholds. It covers every `NoActionReason` and every conversion direction; EvalHarness runs the same cases against the real packs (ticket 050).
- **The harness (ticket 050):** `eval run --corpus --packs --thresholds --split --out [--golden] [--regression]` (`tools/EvalHarness/README.md`). A corpus is `<dir>/<language>/*.txt`, each non-empty line a *document* typed into a field of its own from session start; the split is the first byte of the SHA-256 of its text (below 128: calibration). Each document is typed (keystroke scripts through the layout snapshots) once in its own layout (clean: every change is an FP) and once with its layout's keys in each other installed layout (broken), on the real packs through `PackLexiconProvider`, US, Russian and Ukrainian installed and enabled, a readable text field of the default profile (`normal.verified`). The fake layout service refuses the engine's switches, so every token stays in the mode's layout while the context history builds. Ticket 051: in clean mode a token its document's layout cannot type is typed in the first other installed layout that types it, after the user's own switch (`Switched` in the report), and left out of the broken modes; a token no installed layout types is skipped. Broken tokens are classified as correctable or by the first hard rule that rules their true layout out, with the engine's own segmentation, rendering and token filter (`InternalsVisibleTo`). `report.json`/`report.md` are deterministic (one engine per document and mode on fake time); `timing.json`/`timing.md` hold throughput and the decision-latency histogram, measured on the system's clock. The golden runner is shared with Core.Tests (`tests/Shared/Golden`) and runs the golden suite and the regression set (`data/eval/regression/*.tsv`) on the real packs, listing every case that ends otherwise.
- **Correctable tokens (ADR-0036, ticket 055):** a token whose as-typed core, or true core's keys rendered as typed, is a word of another enabled language (the other installed layouts' languages) is not correctable (`OtherLanguageWord` in the report's classes), as the policy leaves it as typed.
- Metrics (ADR-0023): FP rate on clean corpora, wrong-language rate on broken corpora, recall over *correctable tokens* per direction (raw recall reported, not gated), per-reason counters, latency, memory.
- **CI gate:** FP ≤ 1 / 10,000 clean words (`normal.verified`); wrong-language ≤ 1 / 10,000 broken words; correctable recall ≥ 90 %; absolute performance budgets; perf regression > 20 % against the *perf reference* fails (ADR-0039).
- **The gates in CI (ticket 054, ADR-0039, `.github/workflows/ci.yml`):** the packs are built in a job of their own (`Language packs`); on them, `Quality gate (<set>)` runs `eval run` on the gate split of the fetched corpora once per threshold set, and for `normal.verified` also the regression set, the golden suite and the authored sets, then `eval gate`, which fails the job on an FP rate above 1 / 10,000 clean words per language (corpora and authored sets), a wrong-language rate above 1 / 10,000 broken words or a correctable recall below 90 % per direction (corpora), or a failed regression case; each limit is checked on the counts, and a rate with nothing counted fails. The golden suite's differences on the real packs are listed for review; the stricter sets and `pair` are reported, not gated. `Perf gate` checks out the commit of `data/perf/reference.json` in a worktree, builds its `EvalHarness` and packs (cached by the commit), and measures it and the head in three pairs taken in turn (3 rounds each, on the head's corpus slice); `eval perf-check` takes a metric's change as the median of the pairs' changes (the runners of one class differ by about 40 % in speed, one machine drifts by up to 20 % between runs in the cloud container) and fails on more than 20 % or the decision's p99 at or above 5 ms. Each job writes its verdict and report to the job summary. Human task H8 makes the gate jobs required for merging.
- Threshold sets (`normal`/`strict` × `verified`/`unverified`, plus `pair`) are calibrated by EvalHarness on the calibration split under their FP targets and committed to `data/thresholds/thresholds.json`; the gate runs on the held-out split.
- **Diagnosis (ticket 059):** `eval misses` types a split as `run` does and lists every false positive, wrong conversion and missed correctable token with the engine's decision, its texts and their score terms (`misses.tsv`, `misses.md`), into the output directory only (ADR-0011).
- **Calibration (ticket 052, `tools/EvalHarness/README.md`):** `eval calibrate` records the calibration split of the corpora (clean and broken) and of the authored sets (clean, pooled with their language's clean words) through the real engine (*calibration recording*), checks that a replay under the recording's thresholds decides every token as the engine did, and searches under 80 % of each target (*calibration headroom*, ADR-0038): the lexicon-frequency weight 1, the user-lexicon weight 10 (no corpus has user data), the character-model and context-prior weights on a grid; per point the stricter set (`normal.unverified`, `strict.*`; FP ≤ 1/30,000) and `normal.verified` (≤ 1/10,000, at most the stricter set), each with wrong-language ≤ 1/10,000 per direction and the highest lowest recall; then `pair`, at least the stricter set (FP ≤ 1/100,000). The engine's own conversions could change what it sees after them, so the corpus is recorded again with the thresholds found until they repeat (since ticket 057, which fixed the fake platform's cause of such a change in mixed text, they repeat at the second recording). It writes `thresholds.json` (format 2) and `calibration.md`, identical for identical inputs. `eval run --set` measures each set on the gate split. Result of 2026-12-05 (ticket 052's report): the FP targets of `normal.verified` and `pair` and every target on the authored sets are met; recall uk→ru, ru→uk, en→uk, wrong-language en→uk and FP of the stricter sets in uk are not (tickets 055, 056). Ticket 055 (ADR-0036) recalibrated with its rule (`charModel` 1.5, `act` 12.5, `pair` 12.75, `margin` 9.25): wrong-language uk→ru 0 and ru→uk 0.08 per 10k on the gate split, recall uk→ru 72.9 %, ru→uk 79.2 %, en→uk 89.6 %; still open: those recalls, wrong-language en→uk 1.62 and FP of the stricter sets in uk 0.45 (ticket 056). Ticket 056 (ADR-0037: ru and uk frequencies from wordfreq) recalibrated (`charModel` 0.5, `contextPrior` 4, `act` 11, `margin` 4.5; `pair` 11.25 and 5): recall en→uk 96.7 %, ru→uk 86.0 %, uk→ru 76.0 %; still open: recall uk→ru and ru→uk, wrong-language en→uk 1.29 and FP of the stricter sets in uk 0.41. Ticket 057 fixed the fake platform (a user's switch during a hold took effect at once): the thresholds are unchanged, and FP of the stricter sets in uk is 0.25, met. Ticket 059 (ADR-0038): a shared word labels nothing, an unseen twin with a strong history keeps a conversion from happening, and the calibrator searches under 80 % of each target (*calibration headroom*, calibrator `059.1`). Recalibrated (`charModel` 2, `contextPrior` 6; `normal.verified` 10.75 / 5.5, the stricter sets 13 / 5.5, `pair` 14.25 / 6.25), every ADR-0023 target is met on the gate split for every set: recall ≥ 96.3 % (`normal.verified`) and ≥ 92.3 % (the stricter sets), wrong-language ≤ 0.62 per 10k, FP of `normal.verified` uk 0.33 and of the stricter sets uk 0.25 per 10k (ticket 059's notes, `docs/eval/CALIBRATION.md`).
- **Typo correction (ADR-0035, tickets 080, 084):** typo corpora are the clean documents with synthetic one-edit typos (never in the first letter, on tokens of 5 letters or more, whose result is no word of an enabled language), typed in their own layout (typo) and in each other layout (combined). Metrics: typo recall over correctable typo tokens, per language and combined direction; wrong-fix rate per 1,000 typo tokens; FP and hint rates on clean text. Sets `typo.*` and `combined.*` (`hint`, `auto.verified`, `auto.unverified`) are calibrated like the others. Gates: FP of `typo.auto` ≤ 1/30,000 and of `combined.auto` ≤ 1/100,000 clean words; hints ≤ 1 per 1,000 clean words; wrong-fix ≤ 1 per 1,000 typo tokens for `auto`; typo recall of `typo.auto` ≥ 60 % per language (raised as the data allow). **Ticket 080** (`tools/EvalHarness/README.md`, *Typo and combined modes*): `eval run` types every document with a synthetic typo in typo mode and in combined mode beside clean and broken (separate passes, so the layout metrics are unchanged), its typos made by `TypoGenerator` (one in 4 eligible tokens on average, seeded by the document's SHA-256; substitution by an ISO-block neighbour, deletion, insertion of a neighbour, doubled letter, swap) and classified by `TypoClassifier` in the order of §5.7 (the case rule on Title case only); `report.json` gains `typo` and `combined` (typo tokens, edit kinds, correctable, typo recall, wrong fixes and hints per 1,000 typo tokens, rules) and, per clean language, typo corrections per 10,000 words and typo hints per 1,000 (`null` where nothing was counted). Hints are the engine's counter `Typo.Hint`. **Ticket 082** (decision of 2026-12-15): clean, typo and combined passes run with the typo mode `Auto`, so that typo corrections and their false positives are measured (a clean token's change counts as a false positive whatever its kind); broken passes with `Hint`, which leaves the text as typed; calibration's recording with `Hint`, its typo-only scored tokens decided as recorded. The OOV forbidden cases run with `typo=auto`. With the provisional sets (`typo.auto.verified` act 24) the gate split shows typo recall 12–18 % per language, wrong fixes 0.25–0.41 per 1,000 typo tokens, clean typo corrections 0.12–0.35 per 10,000 words; the layout metrics are those of master (ticket 082's notes, and 084's for the sweep). The authored sets gain `oov-words` (en, ru, uk), whose words are also forbidden cases of the regression set. Real-typo data were searched (`docs/eval/CORPORA.md`); ticket 088 pins it.
- Corpora: no NC/ND sources even for evaluation; ≥ 300k clean words per language; authored adversarial sets in `data/eval/`.
- **The corpora (ticket 051, `docs/eval/CORPORA.md`):** corpus manifests `data/eval/corpora/<language>.json` pin each source by HTTPS URL and SHA-256 and pass the packs' licence policy (`eval check`, a CI step): Wikipedia featured articles pinned by revision (CC BY-SA 4.0, prose paragraphs of the wikitext), UD treebanks of release r2.19 without NC terms (en EWT, ru GSD and Taiga, uk ParlaMint; CC BY-SA 4.0), and Tatoeba sentences of OPUS's release v2023-04-12 (CC BY 2.0 FR). `eval fetch` downloads them through the packs' source cache and writes `eval/corpora/<language>/<source>.txt`: documents normalised (characters the layouts lack replaced where the text keeps its meaning), deduplicated, sampled to a source's word limit by a hash other than the split's; `eval stats` reports words per language, source and split. About 490k–560k clean words per language. Authored sets: `data/eval/authored/<language>/<category>.txt`; their forbidden cases: `data/eval/regression/authored.tsv`.

- **Performance (ticket 053, `tools/EvalHarness/README.md`):** `eval perf` measures, on the real packs, over a fixed slice of the gate split (every k-th document of each language, about 20,000 words each, so that every source is in it) typed as `run` types it: the decision's p50 and p99 (`EngineMetric.Decision`), a lexicon lookup and a character-model query (the mean per call over every word of the slice in each pack, timed as whole passes: a call takes about as long as reading the clock), each pack's open through `PackLexiconProvider`, and the three packs' memory (resident pages of their mappings plus managed-heap growth); one warm-up round, then the median of N rounds (`perf.json`). `eval perf-check` compares a run with a baseline's `perf.json`, or runs measured in pairs (ADR-0039: a metric's change is the median of the pairs' changes): a metric more than 20 % above the baseline, or the decision's p99 at or above 5 ms, fails (exit 3); runs of another runner class do not compare. Ticket 053 committed a baseline from one CI run; ticket 054 replaced it with the *perf reference* measured in the same job (ADR-0039). The unit tests' own timing assertions (041, 042, 040) stay in `dotnet test` (decision of 2026-12-08).

### 11.2 Performance budgets

| Metric | Budget |
|---|---|
| Hook callback | < 0.5 ms |
| Decision at boundary | < 5 ms p99 |
| UIA verification | ≤ 30 ms, else treated as unavailable (the verifier's own deadline, ADR-0032) |
| Layout switch confirmation wait | ≤ 50 ms |
| Memory (3 packs, UI open) | < 150 MB |
| Memory (tray only) | < 80 MB |
| Cold start to hook ready | < 1.5 s |

Where a unit test holds a wall-clock budget of its own (pack load < 50 ms, lexicon lookup p99 ≤ 10 µs, character-model query p99 ≤ 20 µs; tickets 040–042), it measures in a collection without parallelization, after the project's other tests, and holds the median of five rounds' statistic to the budget (ticket 005, RISKS R22); the engine-side perf measurement on the real packs is `eval perf` (ticket 053).

### 11.3 Test layers

Unit (Core, Linux) → replayed keystroke streams through a fake platform (Core, Linux) → Windows integration tests against a test window (Platform.Windows, E2E; Windows) → EvalHarness gate. Replayed streams are synthesized from text through layout-map snapshots, never recorded from real typing. Test categories per ADR-0020. The E2E tests run the host in the test process, against a test window whose process is on the host's allowlist, typing as test input (ticket 015).

**The fake platform (ticket 020)** is deterministic: its keyboard source plays a *keystroke script* as the engine reads its events, on the engine thread and on fake time (`FakeTimeProvider`). Before each step the engine handles what came before, so it is slower than the user only where it awaits fake time (a switch latency, a verification delay); fake time moves only where the script waits, a millisecond at a time, or where a test moves it, so the 150 ms watchdog fires only then; when the script ends, time runs on until the gate holds nothing and no fake operation waits. The source simulates the input gate of §5.1 (arming, the printable-key count, closings in turn, replay, the watchdog); keys that pass or are replayed reach a *text surface* under the layout then active, and the injector follows the rules of ticket 013. The user's layout switch during a hold is held in its place among the keys and happens when it is replayed, as the switch hotkey's keys are on Windows (ticket 057). The script also reports other programs' input (foreign input, content-free: the surface gets nothing) and publishes focus snapshots through the fake focus provider (ticket 021).

---

## 12. Phase 2 seams: suggestions

Not implemented in v1, but the following ports exist from day one so phase 2 does not restructure the app:

- `ICaretLocator` — caret rectangle (GetGUIThreadInfo / UIA / MSAA).
- `IOverlayPresenter` — click-through, top-most, layered window drawing ghost text near the caret.
- `ISuggestionProvider` — Core-side, fed by the same keystroke/token stream; backed by the word n-gram model (pack section `0x10`) + personal n-grams (DPAPI).
- Input gate supports swallowing the accept hotkey only while a suggestion is visible. Ticket 074 (ADR-0040): a hotkey binding's `HotkeyCondition`, a flag set from any thread; while it is inactive the chord is ordinary input.

---

## 13. macOS readiness (not implemented)

A future `Platform.MacOS` would implement the same ports with: CGEventTap (Input Monitoring + Accessibility permissions), TIS input source APIs for layout maps and switching, AXUIElement for focus/password (`AXSecureTextField`) and text verification. Avalonia covers the UI. Nothing in Core or Abstractions may assume Windows semantics.

---

## 14. Distribution (ADR-0017)

- License: **Apache-2.0** (code). Language packs carry their own licenses (ADR-0018, 0012).
- GitHub Releases + winget. Velopack per-user installer; autostart via `HKCU\Software\Microsoft\Windows\CurrentVersion\Run`.
- Code signing via SignPath Foundation (OSS program); first release may be unsigned/temporarily signed because the program requires a prior release.
- Auto-update off by default; only a new-version notification, if allowed.

---

## 15. Port interfaces

Defined by ticket 004; the code is the reference (every public member is XML-documented). Summary:

```csharp
// LangSwitcher.Platform.Abstractions — primitives
public readonly record struct LayoutId(string Value);          // opaque, OS-neutral; default = no layout
public readonly record struct FocusContextId(string Value);    // default = no focus
public readonly record struct ScanCode(byte MakeCode, bool IsExtended); // Value: 0xE0xx when extended (Right Ctrl = E0 1D)
public enum KeyKind { Other, Printable, Space, Enter, Tab, Backspace, Navigation, Delete, Escape,
                      LeftShift, RightShift, LeftCtrl, RightCtrl, LeftAlt, RightAlt, LeftWin, RightWin, CapsLock,
                      Function }                                   // ADR-0021 groups flattened; IsBoundary(), IsModifier()
[Flags] public enum ModifierState { None, Shift, Ctrl, Alt, AltGr, Win, CapsLock }
public readonly record struct Keystroke(ScanCode Code, KeyKind Kind, ModifierState Modifiers,
                                        KeyDirection Direction, long TimestampMs); // no VK (ADR-0021)
public enum BoundaryKind { None, Space, Enter, Tab }
public sealed class LayoutMap { LayoutMapEntry? Lookup(ScanCode code, ModifierState modifiers); }
                                                               // entry: Text + IsDeadKey; only Shift/AltGr/CapsLock take part
public sealed class LayoutInfo(LayoutId Id, string Language, LayoutMap Map); // Language: BCP-47 of the pack (en, ru, uk)
public enum PasswordStatus { Unknown = 0, NotPassword, Password }             // ADR-0024; Unknown is the default
public readonly record struct FocusSnapshot(FocusContextId Id, string ProcessName, PasswordStatus PasswordStatus,
                                            bool IsElevated, bool CanReadText, bool CanReadSelection);
                                                               // default = not classified yet, most restrictive
public readonly record struct GateEpoch(long Value);          // one closing of the input gate
public readonly record struct GateArming(bool IsArmed, bool IsUndoPending);
public readonly record struct GateRelease(GateEpoch Epoch, bool ReplayClosingKey, LayoutId? Layout);
public sealed record ReplacementPlan(int Backspaces, string Text, BoundaryKind Boundary,
                                     LayoutId? TargetLayout, string ExpectedText); // validated; ToString content-free
public readonly record struct InjectionResult(InjectionStatus Status, int RequestedEvents, int InsertedEvents);
                                                               // NotInserted | Applied | Partial | GateTimeout
public enum VerifyResult { Unavailable = 0, Ok, Mismatch }
public abstract record InputEvent;                             // closed family:
//   KeystrokeEvent(Keystroke)                  passed through, or queued while the gate is closed
//   BoundaryHeld(Keystroke, GateEpoch)         armed boundary held; the gate is closed at the epoch
//   UndoRequested(Keystroke, GateEpoch)        Backspace held while undo was pending (ADR-0025)
//   MouseDown, ForeignInput                    buffer reset triggers, content-free
//   LayoutChanged(LayoutId, bool IsUserInitiated)
//   GateForceOpened(GateEpoch)                 watchdog replayed everything; the epoch is stale
//   HotkeyPressed(Hotkey)                      an assigned chord fired, its keys up (ADR-0040)
public enum Hotkey { ManualConversion, ConvertSelection, Pause, AddLastWord, AcceptTypoFix }
public readonly record struct KeyChord(ModifierState Modifiers, ScanCode Key); // Ctrl/Alt/Shift/Win + a key that is no modifier
public sealed class HotkeyCondition { bool IsActive { get; set; } }          // phase-2 seam: swallowed only while active
public sealed record HotkeyBinding(Hotkey Hotkey, KeyChord Chord, HotkeyCondition? Condition = null);

// LangSwitcher.Platform.Abstractions — ports
public interface IKeyboardSource {            // hook + gate
    IAsyncEnumerable<InputEvent> Events { get; }
    void SetArming(GateArming arming);            // armed / undo pending (ADR-0021)
    void OpenGate(GateRelease release);           // closing key (if asked), then queued keys; text by scan code (ADR-0030)
    void SetHotkeys(IReadOnlyList<HotkeyBinding> bindings); // swallowed chords, reported as HotkeyPressed (ADR-0040)
}
public interface ILayoutService {
    IReadOnlyList<LayoutInfo> Installed { get; }  // immutable snapshot, replaced on change
    LayoutId Current { get; }
    Task<bool> SwitchToAsync(LayoutId target, TimeSpan confirmTimeout);
    event EventHandler<LayoutChanged>? Changed;
}
public interface IFocusContextProvider {
    FocusSnapshot Current { get; }
    event EventHandler<FocusSnapshot>? Changed;
}
public interface ITextVerifier {
    Task<VerifyResult> TextBeforeCaretEndsWithAsync(string expected, TimeSpan timeout);
}
public interface ISelectionReader { Task<string?> GetSelectionAsync(TimeSpan timeout); }
public interface ITextInjector {                  // one atomic batch; a stale epoch => GateTimeout, nothing sent;
    Task<InjectionResult> ApplyAsync(ReplacementPlan plan, GateEpoch? heldGate); // unsafe => NotInserted (013);
}                                                 // once sent, the plan takes the place of the closing key
public interface IClipboardBridge { Task<string?> CopySelectionAsync(TimeSpan timeout); } // restores the clipboard
public interface IDiagnosticsSink {               // content-free: enums and durations, no strings (ADR-0011)
    void Count<TEvent>(TEvent diagnostic) where TEvent : struct, Enum;
    void RecordDuration<TMetric>(TMetric metric, TimeSpan duration) where TMetric : struct, Enum;
}
// phase 2
public interface ICaretLocator { Task<CaretRect?> GetAsync(TimeSpan timeout); }
public interface IOverlayPresenter { void Show(string ghostText, CaretRect at); void Hide(); }

// LangSwitcher.Core (data ports); time comes from the BCL TimeProvider
public interface ILexiconProvider {
    ILanguageInfo? LanguageInfoFor(string language);
    ILexicon? LexiconFor(string language);
    ICharModel? CharModelFor(string language);
}
public interface ILanguageInfo { string Language; string Script; IReadOnlySet<char> Alphabet;
                                 IReadOnlySet<char> InWordChars; byte MinVetoFreq; }
public interface ILexicon { bool TryGetFrequency(ReadOnlySpan<char> word, out byte frequencyClass); }
                                                  // exact form, then lower-cased; apostrophes unified (ticket 041)
public interface ICharModel { double LogProb(ReadOnlySpan<char> word); }   // natural log, not length-normalised
public interface IUserStore {                     // synchronous in-memory reads; writes persisted in the background
    bool ContainsWord(string language, ReadOnlySpan<char> word);                 // any case (ticket 041)
    bool HasException(ReadOnlySpan<Keystroke> keySequence, string fromLanguage, string toLanguage); // Shift/Caps ignored
    void AddWord(string language, string word, UserLexiconSource source);       // Manual | Learned
    void AddException(ReadOnlySpan<Keystroke> keySequence, string fromLanguage, string toLanguage,
                      ExceptionSource source);                                   // Manual | Undo
    bool HasTypoException(string language, ReadOnlySpan<char> word);             // lower-cased lookup form (ticket 081)
    void AddTypoException(string language, string word, TypoExceptionSource source); // Manual | Undo | Ignored
}
public interface ISuggestionProvider { string? PredictNextWord(string language, IReadOnlyList<string> previousWords); } // phase 2
```

---

## 16. Open items (tracked, non-blocking)

- Legal check of the Lebedev dictionary license wording for compiled redistribution.
- Request to dict_uk authors regarding VESUM use in an Apache-2.0 distribution.
- SignPath Foundation application after the first release.
- FST implementation: **resolved** by ticket 041 on 2026-12-04: own DAFSA (§7.1). DawgSharp is GPL-3.0 (commercial licence otherwise), so not Apache-compatible; Lucene.NET's FST is Apache-2.0 but in a 4.8 pre-release, marked experimental, a large dependency with its own serialisation (no lookup over our mapped section) and no known trimming/AOT support. The own automaton is a few hundred lines, zero-copy over the section, allocation-free and AOT-safe.
- Layout-switch fallback (system switch-hotkey emulation, §5.5 step 4): **resolved** by spike 017 on 2026-12-01: dropped (ADR-0034); no measured application refuses the request.

## 17. ADR index

| ADR | Title |
|---|---|
| [0001](adr/0001-dotnet-avalonia-layered-platform.md) | .NET 10 + Avalonia with an OS-neutral platform abstraction |
| [0002](adr/0002-keyboard-hook-sendinput-uia.md) | Low-level hook + SendInput for input, UI Automation for context |
| [0003](adr/0003-key-sequence-buffer-runtime-layout-maps.md) | Buffer key sequences, build layout maps at runtime |
| [0004](adr/0004-decide-only-at-word-boundary.md) | Decide only at word boundaries |
| [0005](adr/0005-layered-scoring-veto-dictionary-targets.md) | Layered scoring with veto and dictionary-only targets |
| [0006](adr/0006-short-words.md) | Short-word policy |
| [0007](adr/0007-candidates-ru-uk-focus-context.md) | Candidate set, RU/UK tie-break, focus context |
| [0008](adr/0008-safe-injection-gate-verification-profiles.md) | Safe injection: input gate, verification, app profiles |
| [0009](adr/0009-layout-switching.md) | Layout switching after correction |
| [0010](adr/0010-security-exclusions.md) | Security exclusions and elevated windows |
| [0011](adr/0011-privacy-offline.md) | Privacy: offline core, no text persistence |
| [0012](adr/0012-language-packs.md) | Language packs as separate versioned data artifacts |
| [0013](adr/0013-user-data-sqlite-learning.md) | User lexicon, exceptions, implicit learning in SQLite |
| [0014](adr/0014-manual-controls-undo.md) | Manual controls: double Right Ctrl, cycling, undo |
| [0015](adr/0015-quality-gate-performance.md) | Quality gate and performance budgets |
| [0016](adr/0016-process-threading-fail-open.md) | Single process, threading model, fail-open |
| [0017](adr/0017-distribution.md) | Distribution, signing, updates |
| [0018](adr/0018-open-source-licensing.md) | Apache-2.0 and data licensing |
| [0019](adr/0019-suggestions-phase-2.md) | Suggestions deferred to phase 2 |
| [0020](adr/0020-solution-additions-test-infrastructure.md) | Solution additions, test infrastructure and test categories |
| [0021](adr/0021-input-event-model-gate-arming.md) | Input event model, gate arming and atomic injection |
| [0022](adr/0022-token-filter-per-candidate.md) | Token filter applies per candidate after segmentation |
| [0023](adr/0023-quality-metrics-thresholds-corpora.md) | Quality metrics, threshold sets and evaluation corpora |
| [0024](adr/0024-unknown-password-status.md) | Unknown password status disables automatic correction |
| [0025](adr/0025-undo-window-manual-conversion.md) | Undo window and manual conversion details |
| [0026](adr/0026-same-script-candidates.md) | Same-script candidates and generalised tie-break |
| [0027](adr/0027-persistence-of-typed-content.md) | Persistence boundaries for typed content |
| [0028](adr/0028-journal-undo.md) | Undo from the correction journal only when verified |
| [0029](adr/0029-crash-reporting.md) | Opt out of Windows Error Reporting; content-free crash log |
| [0030](adr/0030-replay-held-keys-by-scan-code-only-when-they-type-text.md) | Replay held keys by scan code only when they type text |
| [0031](adr/0031-layout-of-the-thread-with-the-keyboard-focus.md) | The layout of the thread with the keyboard focus |
| [0032](adr/0032-uia-timeouts-and-caller-deadlines.md) | UIA timeouts of 50 ms; shorter budgets are the caller's deadlines |
| [0033](adr/0033-resolved-element.md) | The resolved element: positive evidence of a field that is no password field |
| [0034](adr/0034-no-hotkey-emulation-fallback.md) | No hotkey-emulation fallback for layout switching |
| [0035](adr/0035-typo-correction.md) | Typo correction |
| [0036](adr/0036-word-of-another-enabled-language.md) | A word of another enabled language stays as typed |
| [0037](adr/0037-wordfreq-frequencies-for-ru-and-uk.md) | wordfreq frequencies for Russian and Ukrainian |
| [0038](adr/0038-shared-words-unseen-twins-calibration-headroom.md) | Shared words, unseen twins and calibration headroom |
| [0039](adr/0039-perf-gate-reference-measured-in-the-same-job.md) | The perf gate measures its reference in the same job |
| [0040](adr/0040-hotkeys-in-the-input-event-stream.md) | Hotkeys in the input event stream |
