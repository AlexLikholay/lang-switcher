# ADR-0033: The resolved element: positive evidence of a field that is no password field

Status: Accepted · 2026-11-30 (spike 016, user decision) · Defines the "resolved element" of ADR-0024; amends ARCHITECTURE §6

## Context
ADR-0024 makes `NotPassword` rest on positive evidence: UIA `IsPassword == false` on a resolved element, or a standard edit control without `ES_PASSWORD`. It does not say what a resolved element is. Spike 016 queried the focused element in 13 applications ([report](../spikes/016-uia-verification.md)). `IsPassword` was true, and MSAA's protected state set, in every password field reached: Chrome, Edge, Firefox and KeePassXC. But the element UIA names as focused is not always the field that has the focus:
- **A Swing window** (Java Access Bridge off, the default) answers with its frame for every field, the password field included.
- **Chromium and Electron applications** answer the first query with their window's pane, without the keyboard focus, and give the field 61–135 ms later.
- **Firefox**, when its accessibility starts while a field already has the focus, answers with the page's document until the focus moves (14 s and more), also when that field is a password field. The document has the keyboard focus and a text pattern, and `IsPassword` false; it is read-only (`ValuePattern.IsReadOnly` true, MSAA read-only state).

Taken as evidence, `IsPassword == false` on that document makes a password field `NotPassword`, and a password typed in the wrong layout would be corrected: the risk ADR-0024 exists for (RISKS R7).

## Decision
- **Resolved element:** the focused element is resolved when it is an editable text input, which takes all three of these:
  - it has the keyboard focus;
  - it is an edit or document control, or offers UIA's text pattern;
  - it is not read-only: `ValuePattern.IsReadOnly` is false, or, without the value pattern, its MSAA state has no read-only flag.
- `Password`: `IsPassword` true, or `ES_PASSWORD` on a standard edit control (ADR-0024).
- `NotPassword`: `IsPassword` false on a resolved element, or a standard edit control without `ES_PASSWORD`.
- Anything else is `Unknown`: no automatic correction unless the profile allows it (ADR-0024).

## Consequences
- **Measured outcome:** Firefox's document after its accessibility starts, a Swing frame, a Chromium pane and a focused tree item are `Unknown`. Every text input measured stays `NotPassword`: browser fields, chat fields, editors, Word, Notepad, and consoles.
- **Cost:** the focus provider (070) reads `ValuePattern.IsReadOnly` and the MSAA state along with the other properties of the focused element.
- **Read-only fields:** a read-only text field is `Unknown`. Typing into it changes nothing, so no correction is lost.
- **ARCHITECTURE §6** reads: "`NotPassword` only on positive evidence: `IsPassword` false on a resolved element (ADR-0033) or a standard edit control without `ES_PASSWORD`."
