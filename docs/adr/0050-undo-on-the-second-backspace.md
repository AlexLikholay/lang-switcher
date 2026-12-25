# ADR-0050: The second Backspace undoes a correction

Status: Accepted · 2026-12-22 (ticket 105; decisions of the user) · Amends ADR-0014, ADR-0021, ADR-0025 · Amended by ADR-0051, ADR-0053, ADR-0071

## Context
At the end of a sentence the user deletes the Space a correction left, to type a full stop. Under ADR-0025 that Backspace
undoes the correction. The user decided on 2026-12-21: inside the undo window the first Backspace only deletes the Space, as
it would without the app; the second one undoes the correction. That decision leaves open:
- which moment the 3 s count from;
- what the undo types once the Space is gone, and what the next Space does with that text: it ends the same keys again, which
  without an exception (ADR-0043) would be corrected again at once;
- a Backspace held down: its auto-repeat reaches the hook as further presses, so a user who holds the key to delete the word
  would have the as-typed text appear in the middle of it.

## Decision
1. **Two steps.** The undo window opens as before (an automatic correction of any kind, boundary Space). The first Backspace
   passes through untouched and deletes the Space. The next non-modifier key, if it is a Backspace, is held and undoes the
   correction. Undo pending (gate arming, ADR-0021) is published only between the two.
2. **3 s from the correction**, for both presses together. The first Backspace does not start the time again.
3. **The undo types the as-typed text without a Space**, and switches the layout back. A retroactive pair gets both words
   back, with the Space between them.
4. **The undone token stays as typed.** It is the current token again: keys typed next join it, and by default no automatic
   correction takes it, at the next Space or later, nor gives it a hint: the user rejected the correction. Manual conversion
   works on it. Once all of its keys are deleted, the word typed anew is decided as the first time (ADR-0043).
   - **An option, off by default, lifts this rule:** the undone token is then decided at its next boundary as any other. The
     user can move a word back and forth (Space corrects it, two Backspaces undo it), or type more letters, and the longer
     word gets candidates of its own. The rule of undos still counts each undo.
   - The gate holds a boundary only after 2 printable keys (ADR-0049), and its count ended with the Space. With the option
     on, the opening of the undo's closing tells it how many keys the undone token has.
5. **Only a new press counts.** Undo pending is published once the first Backspace is released. A Backspace held down only
   deletes, and its first auto-repeat closes the window.
6. **Any other key closes the window**, before the first Backspace and after it: `привет␣`, Backspace, `.` gives `привет.`.
   So do the reset triggers and the timeout, as before; modifier-only presses do not.

Unchanged: verification of an undo (ADR-0025's ticket 027), the label's removal, the rule of undos and the deletion rule
(ADR-0043), undo from the journal (ADR-0028), no window after Enter and Tab.

## Consequences
- Deleting the Space to type punctuation never undoes a correction.
- A user who corrects the ending of a converted word within the 3 s (two separate Backspaces) still undoes it.
- Two Backspaces faster than the engine publishes undo pending delete the Space and a letter, as without the app.
- In a field whose text cannot be read, the engine takes the first Backspace to have deleted the Space. If the application
  deleted something else (a completion it had added), the undo leaves a letter too many, as an undo there could before.
- `GateRelease` gains the number of keys of the token an undo put back (ADR-0021's contract extended).
- The option is an engine setting from ticket 105; ticket 106 stores it and gives it a control, beside the window's length.
