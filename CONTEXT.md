# CONTEXT — Domain Glossary

The shared vocabulary of Lang Switcher. Code, docs, tests and issues use these terms with exactly these meanings. If a new concept appears, add it here before using it in code.

| Term | Meaning |
|---|---|
| **Keystroke** | One physical key press as the engine sees it: scan code, virtual key, modifier state (Shift, AltGr, Caps Lock), direction, timestamp. The engine never treats characters as primary input; characters are always *rendered* from keystrokes. |
| **Key sequence** | An ordered list of keystrokes that make up one token. The unit of conversion. Stored in the **token buffer**. |
| **Token buffer** | In-memory buffer holding the key sequence of the token currently being typed (plus the previous token, for the short-word rule). Cleared on any **buffer reset trigger**. Never persisted. |
| **Buffer reset trigger** | An event after which the buffer no longer reliably reflects text before the caret: mouse button down, focus change, navigation keys (arrows, Home/End, PgUp/PgDn), Delete, Escape, Ctrl/Alt/Win shortcuts, user layout switch, foreign injected input. |
| **Word boundary** | Space, Enter or Tab. The only keys that trigger a **decision**. They produce the same meaning in every layout. |
| **Ambiguous edge key** | A key at the start/end of a token that is punctuation in one layout and a letter in another (`, . ; ' [ ] \``  ↔ б ю ж э/є х ъ/ї ё/ʼ). Evaluated in both interpretations. |
| **Layout** | A Windows keyboard layout (HKL) installed on the system, abstracted as `LayoutId`. Each layout maps to one **language** (BCP-47, e.g. `en`, `ru`, `uk`). |
| **Layout map** | Table `(scan code, modifier state) → character(s)` for one layout, built at runtime from the OS (`ToUnicodeEx`), never hard-coded. |
| **Render** | Turning a key sequence into a string through a layout map. `Render(K, L)`. |
| **As-typed text** | `Render(K, current layout)` — what is actually on screen. |
| **Candidate** | A layout (other than the current one) whose rendering of the key sequence might be what the user meant. Candidate set = installed layouts ∩ enabled languages ∩ available language packs. |
| **Conversion direction** | Ordered pair `(from language, to language)`, e.g. `en→ru`. Exceptions and statistics are per direction. |
| **Eligible candidate** | A candidate whose rendering is a known word (language pack lexicon or user lexicon) and passes all filters. In v1 only eligible candidates can be converted to. |
| **Veto** | Hard rule: if the as-typed text is a valid word in the current language (lexicon above min frequency, or user lexicon), no conversion happens, regardless of score. |
| **Token filter** | Hard pre-scoring rejection of tokens that look like code/URLs/e-mail/paths/identifiers/abbreviations. |
| **Score** | Calibrated log-likelihood-based number expressing how plausible a rendering is as text in its language, in the current context. |
| **Evidence** | `Score(best eligible candidate) − Score(as-typed)`. Must exceed the action threshold. |
| **Margin** | `Score(best eligible candidate) − Score(second eligible candidate)`. Must exceed the margin threshold, otherwise the case is **ambiguous**. |
| **Decision** | Output of the decision policy for a token: `NoAction(reason)` or `Convert(target layout, replacement text)`. |
| **Correction** | A decision of type Convert that was actually applied to the text. |
| **Replacement plan** | Concrete instructions to the injector: number of backspaces, text to type, boundary key to re-emit, layout to switch to, expected text for verification. |
| **Input gate** | Hook-level mechanism that swallows physical keystrokes while a correction is being applied and replays them afterwards (hold-and-replay). |
| **Verification** | Reading text before the caret via UI Automation before replacing, to confirm it matches the as-typed text. |
| **Verified / unverified path** | Whether verification was possible for this focus. The unverified path uses the stricter threshold set of the app profile. |
| **App profile** | Per-process policy: `normal`, `strict`, `disabled`, plus app-specific quirks (e.g. Word autocorrect). Built-in list, user-editable. |
| **Focus context** | Identity and properties of the currently focused input: `FocusContextId` (window + UIA element where available), process, password flag, elevation, capabilities (can read text, can read selection). |
| **Context history** | Per focus context ring buffer of the **languages** (not the words) of the last 5–10 tokens. Expires after 10 min of inactivity. |
| **Last manual Cyrillic layout** | The Cyrillic layout (ru or uk) the user most recently switched to by themselves. Global, in-memory, survives focus changes, not app restarts. Used to break RU/UK ties. |
| **Session start** | State in which neither context history nor a last manual Cyrillic layout exists. Ambiguous RU/UK cases are never corrected in this state. |
| **Short word** | Token of 1–2 characters. Never corrected on its own. |
| **Retroactive pair correction** | Optional (off by default): correcting a short word together with the following long word when the long word was corrected in the same direction. |
| **Undo** | Backspace pressed as the very next key after a correction: restores the as-typed text and layout, and creates an **exception**. |
| **Manual conversion** | User-triggered conversion via hotkey (double Right Ctrl by default) of the last word or UIA-reported selection. Repeated presses **cycle** through candidates and back to the original. |
| **User lexicon** | User-owned list of words valid in a language. Entries are `manual` or `learned`. Boosts conversion *to* that language and vetoes conversion *away* from it. |
| **Exception** | User-owned rule "never convert key sequence K in direction A→B". Created explicitly or by undo. |
| **Implicit learning** | Automatic creation of user data: an exception after an undo; a learned user-lexicon entry after 2 manual conversions of the same key sequence to the same language. |
| **Language pack** | Versioned, immutable, separately licensed data artifact for one language: manifest, word-form lexicon (FST with frequencies), character n-gram model; later a word n-gram model. |
| **Lexicon** | The FST of all word forms of a language with quantized frequencies, inside a language pack. |
| **Character model** | Character n-gram language model inside a language pack; used as supporting signal and for vetoes, not as a sole basis for conversion in v1. |
| **Correction journal** | In-memory list of the last 20 corrections with undo / "never like this" actions. Never persisted. |
| **False positive (FP)** | Any change the user did not want: converting correct text, or converting to the wrong language (e.g. ru instead of uk). The primary quality metric. |
| **Recall** | Share of genuinely wrong-layout words that were corrected. Secondary metric. |
| **EvalHarness** | Offline tool that replays clean and synthetically broken corpora through the engine and measures FP rate, recall and performance. Gates CI. |
| **Suggestion (phase 2)** | Predicted next word shown as ghost text near the caret, inserted by a hotkey. Not in v1; only seams are reserved. |
