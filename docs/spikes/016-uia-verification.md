# Spike 016 — UIA verification and password detection

| | |
|---|---|
| Ticket | [016](../plan/tickets/016-spike-uia-verification.md) (M1) |
| Date | 2026-11-30 |
| Machine | Dev machine: Windows 11 26H2, build 10.0.26300.9974, x64; "different input method for each app window" on |
| Tool | [`spikes/uia/`](../../spikes/uia/README.md): throwaway, outside the solution |
| Consumed by | [031](../plan/tickets/031-engine-states-profiles.md) (profile defaults), [070](../plan/tickets/070-focus-provider.md) (focus provider), [071](../plan/tickets/071-text-verifier.md) (text verifier), [072](../plan/tickets/072-selection-clipboard.md) (selection reader) |
| Decisions | [ADR-0032](../adr/0032-uia-timeouts-and-caller-deadlines.md) (UIA timeouts of 50 ms, budgets as the caller's deadlines), [ADR-0033](../adr/0033-resolved-element.md) (the resolved element of ADR-0024); both accepted on 2026-11-30 |

## Answers

1. **Verification fits the 30 ms budget: go.** Reading the 12 characters before the caret (finding the focused element, its text pattern, the caret range, the text) took 2.1–4.4 ms at the median and 2.6–5.6 ms at p95 in every application that offers a text pattern, 50 reads per field, Latin and Cyrillic read exactly. Above that: Word, p95 18.5–19.0 ms (finding the element), and one of three Telegram runs, p95 74 ms. With the element kept from the focus snapshot a read takes 0.3–1.1 ms at the median and 0.4–1.5 ms at p95.
2. **Verification is unavailable, or useless, in three places:** Java Swing (the Java Access Bridge is off by default, and UIA sees only the frame); Firefox right after its accessibility starts (the page's document answers, with no caret range) until the focus moves; and VS Code's editor (its text pattern is a hidden text area that never holds the typed text, so verification always mismatches).
3. **Password fields are detected:** `IsPassword` was true and MSAA's protected state set in Chrome, Edge, Firefox and KeePassXC, also on the first query to a freshly started Edge. But **`IsPassword == false` is no evidence on its own.** A Swing window answers with its frame for its password field. Firefox, when its accessibility starts while a password field has the focus, answers with the page's document (`IsPassword` false, keyboard focus, a text pattern) for as long as that focus stays, 14 s and more. ADR-0033 defines what a resolved element is.
4. **UIA's timeouts cannot be 30 ms.** `IUIAutomation2` refuses 0–49 ms (`E_INVALIDARG`) and takes 50 ms or more, for the whole process. With 50 ms a call into a hung window fails after 51–53 ms at the median, 65–67 ms at p95 and 116 ms at most. With the defaults it blocks for 2 s, or until the window answers again. ADR-0032 sets 50 ms in UIA and makes the shorter budgets the caller's deadlines.
5. **The selection is readable** through `TextPattern.GetSelection` wherever a text pattern exists. The selected probe came back exactly, p95 ≤ 4.6 ms, in 28 of 31 runs; the other three matched 28–48 of 50 reads. Consoles expose their buffer's selection, not the input line's.
6. **The first query to an application is slow and may be wrong.** The first `GetFocusedElement` took 14–72 ms. Chromium and Electron answer it with their window's pane, without the keyboard focus, and give the field 61–135 ms later. The focus provider makes this query on the focus change; the verifier never does.

## Method

- **The tool** is a UI Automation client as the platform worker will have one (ARCHITECTURE §4.1). It runs on an MTA thread and uses `CUIAutomation8` as `IUIAutomation2`, with `ConnectionTimeout` and `TransactionTimeout` at 50 ms. It calls COM through the vtable slots of the `UIAutomationClient` type library in `UIAutomationCore.dll`, dumped on the machine; the type library also gave the ids and GUIDs. It records flags, counts, lengths and durations only. Text read through UIA is compared with the probe in memory and dropped (ADR-0011).
- **One measurement:** the user put the caret in an empty field and pressed a hotkey.
  1. Classify the focused element (`GetFocusedElement`): control type, framework, class, `IsPassword`, keyboard focus, runtime id, the text, value and LegacyIAccessible patterns, `ValuePattern.IsReadOnly`, MSAA role and state; from Win32, the focus window's class and `ES_PASSWORD`. Then ask again every 50 ms for 1 s and record whether, and when, the answer changes (from round 2 on).
  2. In a password field nothing is typed or read.
  3. Type the probe `ghbdtnруддщ` (11 UTF-16 units, Latin and Cyrillic, no space, so no autocorrection without a boundary) as Unicode characters in one `SendInput`, never Enter, and wait until UIA shows it.
  4. 50 reads 20 ms apart, each timed in four steps: `GetFocusedElement`; `GetCurrentPatternAs` for `TextPattern2`, else `TextPattern`; `GetCaretRange`, else the first range of `GetSelection`; then `MoveEndpointByUnit(Start, Character, −12)` and `GetText(12)`. A read matches when its text ends with the probe.
  5. The last key (round 4): type `x` and read back to back until UIA shows it, then Backspace and read until it is gone; 10 times.
  6. Select the probe through UIA (`IUIAutomationTextRange::Select`) and read the selection 50 times. Not in consoles.
  7. Remove the probe.
- **Rounds, 61 measurements and 2,200 timed reads:**
  - Round 1 (21 measurements): every installed application.
  - Round 2 (23): Edge, never queried before, with its first query in the password field; Chrome and Firefox reopened, first query in the password field; VS Code, Slack and Discord twice; Word and Telegram again.
  - Round 3 (7): MSAA role and state for the applications of round 1.
  - Round 4 (10): the last key.
  - Without input: a self-test on an Edit and a RichEdit control of a hidden child window, and the hang experiment (below).
- **Applications:**
  - Notepad 11.2609.11 (Windows 11).
  - Word 16.0.20625 (Microsoft 365): installed but not activated, so documents are read-only and nothing could be typed.
  - Chrome 158.0.8127.37 and Edge 158.0.4370.45.
  - Firefox 161.0, installed for the spike.
  - Telegram Desktop 7.3.3 (Qt 6.11), VS Code 1.148.0, Slack 4.53.292 and Discord 1.0.9270.
  - Windows Terminal 1.25.3131 (PowerShell) and conhost (cmd).
  - A Swing window (`spikes/uia/SwingProbe.java`) on Amazon Corretto 21.0.13, Java Access Bridge off.
  - KeePassXC 2.8.0.
  - Browser fields came from `spikes/uia/fields.html`.
- **Statistics:** percentiles are nearest-rank, as in the tracer's latency log (ticket 015). A *full read* includes `GetFocusedElement`; a *kept element* read is the same read without it, as a verifier holding the focus snapshot's element would make it. Raw results (content-free JSON lines) stayed in `spikes/uia/results/`, which is not committed.

## Results per application

Times are in ms, as ranges over the runs (2–6 per application). "Last key" is how long after its `SendInput` a single typed character was shown through UIA.

| Application | Focused element (framework) | Caret through | Full read p50 / p95 / max | Kept element p50 / p95 | Last key p50 / p95 | Password field | Password status (ADR-0033) | Selection read | 30 ms budget |
|---|---|---|---|---|---|---|---|---|---|
| Notepad | Document `RichEditD2DPT` (Win32) | `TextPattern2` caret range | 2.9–3.2 / 3.4–3.9 / 4.4 | 0.42–0.46 / 0.47–0.58 | 7.7 / 8.7 | — | NotPassword | 50/50; p95 3.3–3.9 | go |
| Word (not activated) | Document `_WwG` (Win32) | `TextPattern2` caret range | 4.0–4.1 / 18.5–19.0 / 20.5 | 0.74–0.78 / 0.95–0.97 | not measurable | — | NotPassword | not measurable | go; one run of two had 15 of 50 reads fail (3 timeouts) |
| Chrome | Edit, Group (Chrome) | `TextPattern` selection | 3.1–4.4 / 3.5–5.6 / 5.9 | 0.88–0.99 / 1.01–1.17 | 6.0 / 7.2 | detected (3 of 3) | NotPassword; Password | 50/50; p95 3.0–4.6 | go |
| Edge | Edit, Group (Chrome) | `TextPattern` selection | 3.1–4.2 / 3.6–5.1 / 9.2 | 0.97–1.12 / 1.06–1.39 | 6.9 / 16.3 | detected (2 of 2); the first query of a fresh Edge answered with its pane, the field after 61 ms | NotPassword; Password | 50/50, once 28/50 (contenteditable); p95 3.2–4.2 | go |
| Firefox | Edit, Group (Gecko) | `TextPattern2` caret range | 2.9–4.0 / 3.5–4.5 / 6.2 | 0.59–0.62 / 0.62–0.76 | 7.4 / 8.1 | detected (1 of 1); after its accessibility starts, the page's document (2 of 2) | NotPassword; Password; Unknown after start | 50/50; p95 3.3–4.2 | go; unavailable after start until the focus moves |
| Telegram Desktop | Edit (Qt) | `TextPattern2` caret range | 2.9–3.5 / 4.1–5.0, once 74 / 81 | 0.53–0.55 / 1.2–1.5, once 23 | 5.5 / 6.5 | — | NotPassword | 50/50; p95 3.6–4.5 | go; one run of three over |
| VS Code (editor) | Edit (Chrome): a hidden text area | `TextPattern` selection | 3.6 / 4.3 / 4.7 | 1.14 / 1.28–1.30 | not shown | — | NotPassword | not measurable | in time, but never the typed text: always Mismatch |
| Slack | Edit (Chrome) | `TextPattern` selection | 3.6–4.4 / 4.0–4.8 / 5.0 | 0.98 / 1.11–1.24 | 21.5 / 22.9 | — | NotPassword | 48–50/50; p95 3.3–4.4 | go |
| Discord | Edit (Chrome) | `TextPattern` selection | 3.2–4.3 / 3.6–5.0 / 8.6 | 0.89–0.97 / 1.03–1.09 | 30.3 / 79.0 | — | NotPassword | 39–50/50; p95 3.1–4.5 | go |
| Windows Terminal | Text `TermControl` (XAML) | `TextPattern` selection | 3.2–3.5 / 3.6–4.3 / 4.5 | 0.69–0.79 / 0.76–0.91 | 4.0 / 4.7 | a no-echo prompt cannot be seen (not measured) | NotPassword | the buffer's selection | go |
| conhost (cmd) | Document "Text Area" | `TextPattern` selection | 2.1–2.8 / 2.6–3.2 / 3.3 | 0.31–0.38 / 0.42–0.48 | 3.1 / 4.0 | a no-echo prompt cannot be seen (not measured) | NotPassword | the buffer's selection | go |
| Java Swing | Window `SunAwtFrame`: the frame, for every field | no text pattern | — | — | — | not detected: the frame answers | Unknown | — | unavailable |
| KeePassXC | Edit `QLineEdit` (Qt) | `TextPattern2` caret range | 3.2–3.8 / 3.9–4.6 / 24.2 | 0.57–0.59 / 0.67–0.72 | 4.7 / 5.5 | detected (2 of 2) | NotPassword; Password | 50/50; p95 3.5–4.3 | go |

In 2,200 reads UIA timed out 3 times, all in Word's first run. That run also had 12 other failed reads, whose error codes the tool did not record yet; Word's second run had no failure. Reads of Firefox's page document returned `S_OK` with no caret range: 150 reads in 3 runs.

## The first query to an application

| Application | First `GetFocusedElement` | First answer | Then |
|---|---|---|---|
| Notepad | 30.8 ms | the document | — |
| Word | 72.4 ms (60.3 ms in round 2) | the document | — |
| Chrome | 27.8 ms | the window's pane, no keyboard focus | the field at the next query |
| Edge | 30.6 ms | the window's pane, no keyboard focus | the field after 61 ms |
| VS Code | 28.0 ms | the window's pane, no keyboard focus | the field at the next query |
| Slack | 23.8 ms | the window's pane, no keyboard focus | the field at the next query |
| Discord | 23.4 ms | the window's pane, no keyboard focus | the field after 135 ms |
| Firefox | 60.4 ms; 34.6 ms after a restart | the page's document, read-only, also for a focused password field | the field once the focus moved; the same document 14 s later while it stayed |
| Telegram | 20.9 ms | the field | — |
| Windows Terminal | 17.8 ms | the terminal control | — |
| conhost | 6.5 ms | the text area | — |
| Java Swing | 16.2 ms | the frame | always the frame |
| KeePassXC | 18.3 ms | the field | — |

A later client process's first query to an application already queried took 1.6–17 ms. After that, finding the element took 1.7–3.5 ms at the median per run. Reading the element's properties for a classification took 2.4 ms at the median, 13 ms at p95 and 47 ms at most (first queries included). Chrome's "first" query after it was reopened in round 2 answered at once with the field: Chrome had kept running in the background, so its cold start was not measured again.

## Password detection

`IsPassword` false on the focused element counts as `NotPassword` only if that element is the field. ADR-0033 calls such an element *resolved*: it has the keyboard focus, it is an edit or document control or offers a text pattern, and it is not read-only.

| Field | Answer | `IsPassword` | MSAA state | By `IsPassword` alone | With ADR-0033 |
|---|---|---|---|---|---|
| Chrome `<input type=password>` (3 queries) | the field: Edit | true | protected | Password | Password |
| Edge `<input type=password>` (2; the first query of a fresh Edge) | the window's pane without focus, then the field after 61 ms | true | protected | Unknown, then Password | Unknown, then Password |
| Firefox `<input type=password>` | the field: Edit | true | protected | Password | Password |
| Firefox `<input type=password>`, first queries after a restart with the focus already in it (2, 14 s apart) | the page's document: keyboard focus, a text pattern, `ValuePattern.IsReadOnly` true | false | read-only | **NotPassword: wrong** | Unknown |
| KeePassXC master password (2) | the field: Edit | true | protected | Password | Password |
| Swing `JPasswordField` | the frame: Window | false | — | NotPassword if the frame counts: wrong | Unknown |
| KeePassXC group tree (a stray press) | TreeItem with a value pattern | false | selected | NotPassword | Unknown (no text input) |
| Text inputs, text areas, contenteditable, chat fields, editors, consoles | the field | false | not read-only, not protected | NotPassword | NotPassword |

`ES_PASSWORD` applies only to Win32 edit controls. Among the measured text inputs the only one was Notepad's RichEdit-based control, which has the style off.

A terminal's no-echo password prompt (ssh, sudo, a credential helper) cannot be told from ordinary input: the terminal control is the focused element, with `IsPassword` false. But the typed characters never reach the buffer, so a verified correction ends in a mismatch. Not measured with a real prompt.

## Timeouts and hung applications

- **Settable values:** `ConnectionTimeout` and `TransactionTimeout` refuse every value from 0 to 49 ms with `E_INVALIDARG`, keeping the defaults of 2000 and 20000 ms. They take 50 ms and more, up to `UINT_MAX`. The values apply to the whole process: a second `CUIAutomation8` created afterwards reads 50 and 50.
- **Hang experiment.** The `hang` mode blocks the STA UI thread of a child window for 3 s while reads run back to back, in three runs:
  - The Edit control is read through UIA's Win32 proxy, in the client.
  - The RichEdit control is read through its own provider, in the hung process.
  - In "taken each time", `ElementFromHandle` gets the element for every read; in "kept", the element comes from before the hang.

| Control, element | Responsive read p50 | During the hang (44–46 reads, all `UIA_E_TIMEOUT`) | After the hang |
|---|---|---|---|
| Edit, taken each time | 0.7–0.8 ms | fails in `ElementFromHandle`: p50 51.0–51.9, p95 65.4–65.5, max 66.2 ms | first read succeeds |
| Edit, kept | 0.4–0.5 ms | fails in `GetCurrentPattern`: p50 51.1–51.4, p95 65.5–66.1, max 66.8 ms | first read succeeds |
| RichEdit, taken each time | 0.8–1.0 ms | fails in `ElementFromHandle`: p50 51.3–52.7, p95 66.0–66.3, max 67.2 ms | first read succeeds |
| RichEdit, kept | 0.3–0.4 ms | fails in `GetCurrentPattern`: p50 50.7–53.0, p95 65.5–67.3, max 115.9 ms | first read succeeds |

With UIA's default timeouts, one read during a 5 s hang took 2.0–2.1 s with the element taken from the window (connection timeout). With the element kept it took 4.9 s and succeeded once the window answered: the transaction timeout is 20 s.

## The last key before a boundary

The verifier reads right after the gate holds the boundary. If the user typed the boundary sooner after the last letter than the application takes to show that letter through UIA, the verifier reads the token without it. That is a mismatch: no correction, which is safe.

| Application | Shown after p50 / p95 / max | Backspace seen after p50 / p95 |
|---|---|---|
| conhost | 3.1 / 4.0 / 4.0 | 1.9 / 2.3 |
| Windows Terminal | 4.0 / 4.7 / 4.7 | 3.3 / 4.0 |
| KeePassXC | 4.7 / 5.5 / 5.5 | 3.8 / 4.9 |
| Telegram | 5.5 / 6.5 / 6.5 | 5.1 / 7.3 |
| Chrome | 6.0 / 7.2 / 7.2 | 13.9 / 27.9 |
| Edge | 6.9 / 16.3 / 16.3 | 17.1 / 22.8 |
| Firefox | 7.4 / 8.1 / 8.1 | 6.5 / 11.5 |
| Notepad | 7.7 / 8.7 / 8.7 | 8.8 / 9.3 |
| Slack | 21.5 / 22.9 / 22.9 | 15.5 / 25.7 |
| Discord | 30.3 / 79.0 / 79.0 | 156.3 / 170.5 |

These are 10 keys per application, in ms. Each read takes about 3–4 ms, which limits the resolution.

## Selection

- **Setting it:** `IUIAutomationTextRange::Select` on the probe's range selected it in every application with a text pattern except the consoles, where it was not tried.
- **Reading it:** `TextPattern.GetSelection` returned the probe exactly in 50 of 50 reads in 28 of 31 runs. The three others: Edge contenteditable 28/50, Discord 39/50, Slack 48/50, once each. Times: p50 2.3–4.1 ms, p95 ≤ 4.6 ms.
- `SupportedTextSelection`: Single, except Firefox and Word (Multiple).
- **Consoles:** one range, the buffer's selection (degenerate when nothing is selected), not the input line's.

## Recommendations

### For 031: profile defaults

- **Unknown applications** keep `normal`, `verification: preferred` and `passwordUnknown: block`.
- **Fit the defaults:** browsers (`chrome.exe`, `msedge.exe`, `firefox.exe`), Notepad, Word (with its AutoCorrect quirk), Telegram, Slack and Discord. Verification is available in time and password fields are detected. KeePassXC is `disabled` anyway (ADR-0010), and its password field is also detected.
- **Terminals** (Windows Terminal, conhost, OpenConsole): `verification: required`. Their text is read in time. A no-echo password prompt is invisible, but its characters never reach the buffer, so a verified correction aborts on the mismatch. `required` keeps the unverified path from ever applying there.
  - A conhost window's foreground process is the program running in it (`cmd.exe` here); its UIA element belongs to `conhost.exe`. Matching by process name needs one of them chosen (070) or the console window class (`ConsoleWindowClass`).
- **Java** (`java.exe`, `javaw.exe`): leave the default. `Unknown` blocks automatic correction (ADR-0024); a profile that allows it would let a `JPasswordField` be corrected.
- **VS Code** (`Code.exe`): with the defaults, every automatic correction in its editor ends in `VerifyMismatch`. That is safe, and there is no correction there. See open question 1.

### For 070: focus provider

1. **One client:** `CUIAutomation8` as `IUIAutomation2` on the MTA platform worker, with `ConnectionTimeout` and `TransactionTimeout` at 50 ms (ADR-0032). The interop must be AOT-compatible, since Platform.Windows sets `IsAotCompatible`: source-generated COM, or vtable calls as in the spike. Slots, ids and GUIDs from the type library:
   - `IUIAutomation`: `ElementFromHandle` 6, `GetFocusedElement` 8. `IUIAutomation2` timeouts: get/put connection 60/61, transaction 62/63.
   - `IUIAutomationElement`: `GetRuntimeId` 4, `GetCurrentPropertyValue` 10, `GetCurrentPatternAs` 14, `GetCurrentPattern` 16. Getters: process id 20, control type 21, keyboard focus 26, automation id 29, class 30, `IsPassword` 35, window 36, framework 40.
   - `IUIAutomationTextPattern`: `GetSelection` 5, `SupportedTextSelection` 8. `IUIAutomationTextPattern2`: `GetCaretRange` 10.
   - `IUIAutomationTextRange`: `GetText` 12, `MoveEndpointByUnit` 14, `Select` 16. `IUIAutomationTextRangeArray`: `Length` 3, `GetElement` 4.
   - Pattern ids: `TextPattern` 10014, `TextPattern2` 10024, Value 10002, LegacyIAccessible 10018.
   - Property ids: `ValueIsReadOnly` 30046, LegacyIAccessible role 30095 and state 30096.
   - `UIA_E_TIMEOUT` is `0x80131505`.
2. **Password status per ADR-0033:** read the focused element's `IsPassword`, control type, keyboard focus, whether it has a text pattern, `ValuePattern.IsReadOnly`, and the MSAA state (protected `0x20000000`, read-only `0x40`). MSAA's protected state agreed with `IsPassword` in every field measured.
3. **Query on the focus or foreground change, never later:** the first query to a process costs 14–72 ms (Word 60–72, Firefox 35–60).
4. **Ask a Chromium or Electron pane again:** when the answer is a pane without the keyboard focus, query again; the field came after 61 ms (Edge) and 135 ms (Discord). Until then the snapshot is `Unknown`.
5. **Firefox needs no retry:** its document answers until the focus moves, and it is `Unknown` under ADR-0033.
6. **Keep the element, and its text pattern, in the snapshot for the verifier:** finding the element is 1.7–3.5 ms of a 2.1–4.4 ms read.
7. **`FocusContextId` from the runtime id:** every focused element had one, of 2 ints (Win32 controls, Word), 4 (Qt, Gecko, XAML, consoles) or 6 (Chromium).
8. **Capabilities:** `CanReadText` = a text pattern on a resolved element. `CanReadSelection` = a text pattern with `SupportedTextSelection` Single or Multiple, except consoles, whose selection is not the input line's.
9. **The 50 ms snapshot of the hang test is the provider's own deadline (ADR-0032):** UIA's timeout returns after 51–116 ms. A focus change while the worker is still inside a call publishes the `Unknown` snapshot and is classified once the worker is free.
10. **Choose the process name for consoles** (see 031).

### For 071: text verifier

1. **Caret:**
   - `TextPattern2.GetCaretRange` where offered: Notepad, Word, Firefox, Telegram, KeePassXC, and the self-test's Win32 Edit and RichEdit.
   - Otherwise the first range of `TextPattern.GetSelection`, degenerate at the caret: Chrome, Edge, VS Code, Slack, Discord, Windows Terminal, conhost.
   - Then `MoveEndpointByUnit(Start, Character, −(n + 1))` and `GetText(n + 1)`. Both ways read exactly what was typed, Latin and Cyrillic, everywhere but VS Code.
2. **Use the snapshot's element and pattern:** p95 0.4–1.5 ms instead of 2.6–5.6 ms (Word: 0.95 instead of 19).
3. **The 30 ms is the verifier's own deadline (ADR-0032).** Its "`Unavailable` within 30 ms + 5" comes from that deadline. A read still running at the deadline is dropped. A verification requested while the worker is inside a call is `Unavailable` at once.
4. **Mapping:**
   - `S_OK` with no range (Firefox's document) is `Unavailable`.
   - Any failed call, `UIA_E_TIMEOUT` included, is `Unavailable`.
   - Text that does not end with the token is `Mismatch`.
5. **The last key** can be missing from the first read: p95 4.0–8.7 ms in most applications, 16 ms in Edge, 23 ms in Slack, 79 ms in Discord. Open question 3.
6. **VS Code's editor** always mismatches (see 031).

### For 072: selection reader

- `TextPattern.GetSelection` gives the selection in every application with a text pattern, p95 ≤ 4.6 ms. In three runs of 31 some reads differed from the selection, so read it twice and convert only when both reads agree.
- **Consoles** expose the buffer's selection: there, selection conversion goes through the clipboard (the explicit hotkey) only.

## Not measured

- Typing in Word (not activated): in Word, the probe match, the last key and the selection.
- A real no-echo password prompt in a terminal. PowerShell's `Read-Host -AsSecureString` echoes asterisks, which would mismatch as well.
- Chrome's first query after a cold start: Chrome kept running in the background. Edge and Discord stood in for Chromium.
- The Java Access Bridge on; elevated windows (070's manual check); the per-app input method setting off; Windows 10.
- The error codes of Word's 12 failed reads in round 1: the tool recorded codes from round 2 on, and round 2 had no failure.

## Open questions

1. **VS Code:** accept that verification never confirms in its editor, so there is no automatic correction there, or treat its verification as unavailable, so the strict unverified thresholds apply (a profile quirk, 031)? 098 can check whether `editor.accessibilitySupport: on` exposes the typed text.
2. **Terminals:** with `verification: required`, a terminal whose UIA fails gets no automatic correction at all. Acceptable (031)?
3. **The last key (071):** when the text read is the token without its last characters, read again until the 30 ms deadline, or report the mismatch at once?
