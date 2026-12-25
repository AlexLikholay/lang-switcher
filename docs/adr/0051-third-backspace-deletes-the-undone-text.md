# ADR-0051: A third Backspace deletes the undone text

Status: Accepted · 2026-12-22 (ticket 109; decisions of the user) · Amends ADR-0050 · Amended by ADR-0071

## Context
A user who undid a correction often wants the word gone, to type it anew. After the undo's second Backspace (ADR-0050) every
further one deletes a letter. The user wants a third Backspace to delete the whole undone word, as an option. The undo window
may be almost over by then, so the third Backspace cannot share its time.

## Decision
1. **An option, off by default:** the next Backspace after an undo deletes the whole undone text: the as-typed text the undo
   put back, both words and the Space between them for a retroactive pair. It types nothing and keeps the layout the undo
   restored. It follows an undo by Backspace of every kind of correction, not one from the journal's window (ADR-0028).
2. **The deletion window** is one of its own: it opens with the undo and lasts 3 s by default. The user sets its length
   separately from the undo window's: 1 to 10 s, in whole seconds.
3. **What ends it** is what ends the undo window: any other non-modifier key, a buffer reset trigger (a click, a focus change),
   a pause, a manual conversion, the timeout. Backspace then deletes a letter again.
4. **Only a new press counts.** The deletion is pending once the undo's Backspace was released; held down, that Backspace
   deletes letter by letter and its first auto-repeat closes the window.
5. **The text is checked first** where the focus can read it: the text before the caret must end with the undone text;
   otherwise the Backspace is an ordinary one. Where there is no answer, or the field cannot be read, the deletion goes on, as
   the undo itself does (ticket 027): no key came between the two.
6. **Afterwards** the token buffer is as if the text had been deleted letter by letter: the current token is empty and stands
   where the deleted text began, and what is typed there is decided as the first time (ADR-0043). The previous token is the one
   before the deleted token; after a pair there is none, as the pair's short word was it.
7. **It counts for nothing:** no exception, no count for the rule of undos, no context-history label, no journal entry.
8. **No window** where the undo could not restore the layout: the buffer has forgotten the token then.

## Consequences
- With the option on, a user who undid a correction to fix its last letter deletes the whole word unless another key or the
  window's end comes first. Hence off by default.
- A third Backspace faster than the engine publishes the deletion as pending deletes a letter, as in ADR-0050.
- The gate needs no new state: the deletion is announced as undo pending (ADR-0021), and the engine knows which of the two
  it asked for.
- With `CorrectsUndoneTokens` on too, the gate's printable-key count keeps the deleted token's keys but one until the next
  boundary. It may then hold the boundary of a one-letter token, which the engine leaves alone; it never misses one.
- The engine setting comes with ticket 109; ticket 106 stores it and gives it its controls.
