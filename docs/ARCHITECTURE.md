# Lang Switcher — Architecture

Status: **Accepted baseline** (2026-11-26). Changes to anything here go through a new ADR in [`docs/adr`](adr/). Terms in *italics* are defined in [`CONTEXT.md`](../CONTEXT.md).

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
  LangSwitcher.UserData                SQLite store: user lexicon, exceptions, learning counters
  LangSwitcher.Platform.Windows        hook, input gate, SendInput injector, UIA, HKL, WinEvents
  LangSwitcher.App                     Avalonia tray + settings, composition root, onboarding
tools/
  LangPackBuilder                      builds packs from pinned upstream sources; license ledger
  EvalHarness                          FP/recall/perf evaluation; threshold calibration; CI gate
tests/
  LangSwitcher.Core.Tests              unit + golden pairs + replayed keystroke streams
  LangSwitcher.LanguagePacks.Tests
  LangSwitcher.UserData.Tests
  LangSwitcher.Platform.Windows.Tests  integration tests (Windows runner)
data/
  sources/                             download scripts with pinned versions + SHA-256 (no raw data)
  profiles/app-profiles.json           built-in app profiles
  thresholds/thresholds.json           calibrated thresholds produced by EvalHarness
docs/
  ARCHITECTURE.md, adr/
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
  Tools[tools/*] --> Core
  Tools --> LP
```

Rules (enforced by architecture tests):

- `Platform.Abstractions` references nothing. It contains only OS-neutral types (`LayoutId`, `FocusContextId`, `Keystroke`, `ScanCode`, `ModifierState`) and port interfaces. **No Windows types (HWND, HKL, VK) in any signature.**
- `Core` references only `Platform.Abstractions`. No I/O, no OS calls, no threads of its own except the engine actor loop it is given. Fully testable on Linux.
- `Core` defines data ports (`ILexiconProvider`, `ICharModel`, `IUserStore`); `LanguagePacks` and `UserData` implement them.
- `Platform.Windows` never references `Core`.
- `App` is the only composition root.

---

## 4. Runtime model

### 4.1 Process and threads (ADR-0016)

Single process, single instance (named mutex). Threads:

| Thread | Owns | Rules |
|---|---|---|
| **Hook thread** | `WH_KEYBOARD_LL`, `WH_MOUSE_LL` (button-down only), message loop, *input gate* | Callback does only: classify, gate, enqueue. Budget < 0.5 ms. Catches all exceptions; on any error returns `CallNextHookEx` (key passes through). |
| **Engine thread** | All engine state (token buffer, context histories, undo window, journal) | Single-threaded actor consuming a `Channel<EngineInput>`. No locks in Core. |
| **Platform worker** | UI Automation client (MTA), `SetWinEventHook` (focus, foreground), layout-change notifications | Every UIA call has a timeout (default 30 ms). Timeout ⇒ "capability unavailable", never blocks the engine. |
| **UI thread** | Avalonia tray + windows | Settings window is unloaded when closed (memory target). |

Hook watchdog: every 2 s compare `GetLastInputInfo` with the timestamp of the last hook event. If OS saw input that the hook did not, reinstall the hook and log a content-free diagnostic event. (Windows silently removes LL hooks that exceed `LowLevelHooksTimeout`.)

Gate watchdog: if the input gate stays closed longer than 150 ms, the hook thread force-opens it and replays held keys unchanged. A stuck engine can never eat keys.

### 4.2 Engine states

`Active` · `Paused` (user) · `Excluded` (app profile / RDP / VM / password manager) · `PasswordField` · `Unsupported` (elevated window) · `Degraded` (pack failed to load; manual conversion only if possible). Shown in tray icon.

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
  alt not boundary
    H->>A: pass through
    H->>E: Keystroke
  else boundary (Space/Enter/Tab)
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
- Printable keys append; Backspace pops; *buffer reset triggers* clear (see CONTEXT).
- Our own injected events are recognised by `LLKHF_INJECTED` + a magic `dwExtraInfo` marker and ignored. Replayed held keys carry a distinct "replay" marker and are ignored too (they were already delivered to the engine when held). Foreign injected input (other tools, text expanders) is a *buffer reset trigger*.
- Nothing is buffered until the *focus context* is classified; if it is a password field, nothing is buffered at all (ADR-0010).

### 5.2 Layout maps (ADR-0003)

- Built at startup and on layout-list change, for every installed HKL: for each scan code in the alphanumeric block × {none, Shift, AltGr, Shift+AltGr} × {Caps off/on} call `ToUnicodeEx` with flag `0x4` (do not change kernel keyboard state; avoids dead-key corruption).
- Dead keys are recorded as such; tokens containing dead-key sequences are not auto-converted in v1.
- HKL → language via LANGID → BCP-47 → matching pack. Variants (e.g. "Ukrainian (Enhanced)", "Russian – Typewriter") work automatically.

### 5.3 Decision trigger (ADR-0004)

Decisions happen **only** on Space, Enter or Tab. The boundary key is *held* by the gate until the decision completes, which also prevents the target app's own on-space logic (e.g. Word AutoCorrect) from firing before us.

### 5.4 Decision algorithm (ADR-0005, 0006, 0007)

Input: key sequence `K`, current layout `Lc`, candidate layouts `{Li}`, focus context `C`, app profile `P`.

1. **Segmentation.** Split ambiguous edge keys: produce interpretations where each leading/trailing ambiguous key is either part of the word or punctuation. Inner apostrophe/hyphen are part of the word when the pack's manifest allows them (`uk`: `'`, `ʼ`; `en`: `'`; all: `-`).
2. **Token filter** on as-typed text `s_c = Render(K, Lc)`: reject if it contains digits, `@`, `://`, `\`, `/`, `_`, an inner `.`, camelCase/PascalCase, mixed scripts not explainable by a single layout, or is ALL CAPS of length 2–4. → `NoAction(Filtered)`.
3. **Length.** Rendered length ≤ 2 → `NoAction(ShortWord)` (pair rule may revisit later, step 9).
4. **Veto.** If `s_c` is in the current language lexicon with frequency ≥ `minVetoFreq`, or in the user lexicon for that language → `NoAction(Veto)`.
5. **Candidates.** For each `Li ≠ Lc` in the candidate set: `s_i = Render(K, Li)`. Drop if an *exception* exists for `(K, lang(Lc)→lang(Li))`. Keep only **eligible** ones: `s_i` in pack lexicon or user lexicon of `lang(Li)` (v1: no OOV targets).
6. **Score** each eligible candidate and the as-typed text:
   `S = lexicon log-frequency + char-model log-prob (length-normalised) + context prior(C) + user-lexicon boost`, combined with calibrated weights.
7. **Thresholds.** Pick the threshold set: `verified` if focus supports verification, else the profile's `unverified` (stricter) set. Require `Evidence ≥ T_act` and `Margin ≥ T_margin`.
8. **RU/UK tie-break.** If the top two are `ru` and `uk` and `Margin < T_margin`: use *context history* of `C`; else the *last manual Cyrillic layout*; if neither exists (*session start*) → `NoAction(Ambiguous)`.
9. **Retroactive pair (optional, off by default).** If a correction is decided and the previous token was a short word, immediately adjacent, unconverted, whose rendering in the same target language is a lexicon word and whose as-typed form is not a valid word in the source language — extend the replacement to cover it. Uses a stricter dedicated threshold.
10. **Case.** Preserve the case pattern of the as-typed text (lower / Title / UPPER). Caps Lock state is part of the key sequence, so rendering already yields the right case; ALL CAPS words ≥ 5 chars are eligible with the strict threshold set.

Output: `Convert(target, ReplacementPlan)` or `NoAction(reason)`. Reasons are counted (content-free) for diagnostics and EvalHarness.

### 5.5 Applying a correction (ADR-0008, 0009)

1. Gate is already closed (boundary held). Further physical keys are queued.
2. **Verify** (if capability available): UIA `TextPattern` — text before caret must end with `s_c`. Mismatch → abort, `NoAction(VerifyMismatch)`. Timeout/unavailable → continue only if the unverified threshold set was used in 5.4.
3. **Inject** with `SendInput`: `len(s_c)` × Backspace, target text via `KEYEVENTF_UNICODE`, then re-emit the original boundary key as a real VK (so Enter/Tab keep their semantics).
4. **Switch layout** of the foreground window: `PostMessage(WM_INPUTLANGCHANGEREQUEST)`; fallback: emulate the user's configured system switch hotkey for windows that ignore the message. Respect the system "per-app window input method" setting. Wait (≤ 50 ms, polling `GetKeyboardLayout` of the foreground thread) for confirmation.
5. **Replay** queued keys as scan codes (`KEYEVENTF_SCANCODE`) so they are interpreted under the new layout. Open the gate.
6. Record in journal, open the **undo window**, update context history (language label only).

### 5.6 Undo and manual conversion (ADR-0014)

- **Undo:** if the very next key after a correction is Backspace, swallow it, restore `s_c` + boundary, restore the previous layout, create an exception `(K, from→to)` with source `undo`. Any other key closes the undo window.
- **Manual conversion hotkey (default: double Right Ctrl):** two Right Ctrl press/release cycles, no other key in between, ≤ 300 ms apart (configurable). Ctrl is not swallowed. AltGr's synthetic LCtrl does not interfere.
  - If UIA reports a non-empty selection → convert selection; else convert the last word (current or just-finished token).
  - Repeated presses cycle: best candidate → next candidates by score → original.
  - Manual conversion ignores veto and thresholds (user intent is explicit) but never runs in password fields.
  - Two manual conversions of the same `K` to the same language ⇒ learned user-lexicon entry.
- **Explicit "convert selection" hotkey** (unassigned by default): works everywhere via clipboard (Ctrl+C → convert → type → restore previous clipboard content including formats).
- **Pause**, **add last word to dictionary**: tray menu / journal; hotkeys unassigned by default.
- Onboarding wizard asks the user to press Right Ctrl to confirm the key exists (Copilot-key laptops often lack it) and offers alternatives (double Right Shift, Pause).

---

## 6. Focus context, exclusions, profiles (ADR-0007, 0010)

`IFocusContextProvider` publishes `FocusSnapshot { Id, ProcessName, IsPassword, IsElevated, CanReadText, CanReadSelection }` on focus/foreground change.

- **Password:** UIA `IsPassword` or `ES_PASSWORD`. While true, the engine is in `PasswordField` state: no buffering, no manual conversion.
- **Elevated target:** foreground process integrity level above ours ⇒ `Unsupported` (UIPI would drop our input anyway). Shown in tray.
- **Default-excluded processes:** password managers (KeePass, KeePassXC, 1Password, Bitwarden, …), remote/VM clients (mstsc, VMware, VirtualBox, vmconnect, Parsec, AnyDesk, …).
- **App profiles** (`data/profiles/app-profiles.json`, user overrides in settings): `mode: normal|strict|disabled`, `verification: required|preferred`, quirks (e.g. `word.autocorrect`). Default for unknown apps: `normal` with `preferred` verification ⇒ unverified path uses strict thresholds.
- **Context history** is keyed by `FocusContextId` (window + UIA element runtime id; window only if no element). Stores language labels and timestamps, never words. TTL 10 min idle.

---

## 7. Language packs (ADR-0012)

### 7.1 Format

One file per language: `<bcp47>.lspack`, memory-mapped, immutable.

```
Header    magic "LSPK", formatVersion (u16), packVersion (semver), language (BCP-47), SHA-256 of body
Section table (type id, offset, length)
  0x01 Manifest      JSON: language, script, alphabet, inWordChars, minVetoFreq, sources[], licenses[]
  0x02 Lexicon       minimal acyclic FST (DAFSA) of all word forms → quantized frequency class (u8)
  0x03 CharModel     character n-gram model (order 5, smoothed, quantized)
  0x10 WordModel     reserved for phase 2 (suggestions)
```

- Unknown section types are ignored (forward compatibility). Unknown `formatVersion` major ⇒ pack rejected, engine `Degraded` for that language.
- Packs ship with the app and are updated only with the app in v1.
- Pack license = license required by its sources (e.g. CC BY-SA 4.0 / MPL 1.1), shown in About. Packs are separate artifacts from the Apache-2.0 code.

### 7.2 Sources (pinned in `data/sources/`, not committed)

| Lang | Word forms | Frequencies |
|---|---|---|
| en | SCOWL | OpenSubtitles frequency lists |
| ru | OpenCorpora + Lebedev Hunspell dictionary (expanded) | OpenSubtitles |
| uk | Hunspell uk_UA under MPL 1.1 (expanded). VESUM if authors grant permission compatible with Apache-2.0 distribution | OpenSubtitles |

### 7.3 LangPackBuilder

Downloads pinned sources (checksum-verified), expands affix dictionaries to word forms, merges, joins frequencies, builds FST and char model, writes manifest with a **license ledger** of every source. CI fails if any source carries NC or ND terms or lacks a recorded license.

---

## 8. User data (ADR-0013)

Location: `%LOCALAPPDATA%\LangSwitcher\`.

- `user.db` (SQLite, via Microsoft.Data.Sqlite):
  - `user_lexicon(id, lang, word, source: manual|learned, created_at, last_used_at)`
  - `exceptions(id, key_seq BLOB, from_lang, to_lang, source: manual|undo, created_at)`
  - `learning_counters(key_seq BLOB, to_lang, count, updated_at)` — only for manual conversions
  - schema version table + forward migrations
- `settings.json` — human-readable settings (enabled languages, hotkeys, profiles overrides, feedback options).
- Import/export of lexicon and exceptions as UTF-8 text. "Delete all my data" action.
- Phase 2: `ngrams.dat` encrypted with DPAPI (CurrentUser).

---

## 9. Privacy and diagnostics (ADR-0011)

- Core performs **no network I/O**. The only networked component is an isolated update checker (off by default for downloading; may only check for new versions when the user allows).
- Typed text is never written to disk or logs. The correction journal (20 entries) lives in memory only.
- Diagnostics log: content-free events (state changes, decision reason counters, timings, hook reinstalls).
- Debug mode (explicit, auto-off after 15 min) may log token contents, in a separate file deleted when debug mode ends.

---

## 10. Feedback and UI

- Tray icon shows current language and engine state; brief icon flash on correction; optional sound.
- Correction journal: last 20 corrections with **Undo** and **Never like this** (creates exception).
- Settings: languages, hotkeys (with conflict detection), app profiles/exclusions, user lexicon editor, import/export, feedback, retroactive pair rule, about/licenses.
- UI localized EN/RU/UK via resource files. Code, comments and docs in English.

---

## 11. Quality, testing, performance (ADR-0015)

### 11.1 EvalHarness

- **Clean corpora** (en/ru/uk prose, chats, code, logs, mixed-language text, names, abbreviations): expected 0 actions.
- **Broken corpora:** clean text → key sequences in its true layout → rendered in each other layout; expected conversion back to the true language.
- **Regression set** from real reports; **golden pairs** (`ghbdtn→привет`, `руддщ→hello`, uk examples, forbidden cases) as unit tests.
- Metrics: FP rate (wrong change *or* wrong target language), recall, per-reason counters, latency, memory.
- **CI gate:** FP ≤ 1 / 10,000 words on clean corpora; recall ≥ 90 % on broken; perf regression > 20 % fails.
- Thresholds are calibrated by EvalHarness under the FP constraint and committed to `data/thresholds/thresholds.json`.

### 11.2 Performance budgets

| Metric | Budget |
|---|---|
| Hook callback | < 0.5 ms |
| Decision at boundary | < 5 ms p99 |
| UIA verification | ≤ 30 ms, else treated as unavailable |
| Layout switch confirmation wait | ≤ 50 ms |
| Memory (3 packs, UI open) | < 150 MB |
| Memory (tray only) | < 80 MB |
| Cold start to hook ready | < 1.5 s |

### 11.3 Test layers

Unit (Core, Linux) → replayed keystroke streams through a fake platform (Core, Linux) → Windows integration tests against a test window (Platform.Windows, Windows runner) → EvalHarness gate.

---

## 12. Phase 2 seams: suggestions

Not implemented in v1, but the following ports exist from day one so phase 2 does not restructure the app:

- `ICaretLocator` — caret rectangle (GetGUIThreadInfo / UIA / MSAA).
- `IOverlayPresenter` — click-through, top-most, layered window drawing ghost text near the caret.
- `ISuggestionProvider` — Core-side, fed by the same keystroke/token stream; backed by the word n-gram model (pack section `0x10`) + personal n-grams (DPAPI).
- Input gate supports swallowing the accept hotkey only while a suggestion is visible.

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

## 15. Port interfaces (sketch)

```csharp
// LangSwitcher.Platform.Abstractions
public readonly record struct LayoutId(string Value);          // opaque, OS-neutral
public readonly record struct FocusContextId(string Value);
public readonly record struct Keystroke(ushort ScanCode, ModifierState Mods, KeyKind Kind, long TimestampMs);

public interface IKeyboardSource {            // hook + gate
    IAsyncEnumerable<InputEvent> Events { get; }  // keystrokes, boundaries, mouse-down, foreign input
    void OpenGate(GateRelease release);           // replay held keys, optionally under a new layout
}
public interface ILayoutService {
    IReadOnlyList<LayoutInfo> Installed { get; }  // LayoutId, language (BCP-47), LayoutMap
    LayoutId Current { get; }
    Task<bool> SwitchToAsync(LayoutId target, TimeSpan confirmTimeout);
    event EventHandler<LayoutChanged> Changed;    // IsUserInitiated
}
public interface IFocusContextProvider {
    FocusSnapshot Current { get; }
    event EventHandler<FocusSnapshot> Changed;
}
public interface ITextVerifier {
    Task<VerifyResult> TextBeforeCaretEndsWithAsync(string expected, TimeSpan timeout); // Ok | Mismatch | Unavailable
}
public interface ISelectionReader { Task<string?> GetSelectionAsync(TimeSpan timeout); }
public interface ITextInjector  { Task<InjectionResult> ApplyAsync(ReplacementPlan plan); }
public interface IClipboardBridge { /* explicit selection hotkey */ }
// phase 2
public interface ICaretLocator { Task<CaretRect?> GetAsync(TimeSpan timeout); }
public interface IOverlayPresenter { void Show(string ghostText, CaretRect at); void Hide(); }

// LangSwitcher.Core (data ports)
public interface ILexiconProvider { ILexicon? For(string language); }
public interface ILexicon { bool TryGetFrequency(ReadOnlySpan<char> word, out byte freqClass); }
public interface ICharModel { double LogProb(ReadOnlySpan<char> word); }
public interface IUserStore { /* lexicon, exceptions, learning counters */ }
```

---

## 16. Open items (tracked, non-blocking)

- Legal check of the Lebedev dictionary license wording for compiled redistribution.
- Request to dict_uk authors regarding VESUM use in an Apache-2.0 distribution.
- SignPath Foundation application after the first release.
- FST implementation: own DAFSA vs. an Apache-compatible library — decide during LanguagePacks implementation (performance + licence).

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
