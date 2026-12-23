# ADR-0054: The correction journal keeps up to 500 corrections, and the user clears it

Status: Accepted · 2026-12-23 (ticket 107; decisions of the user) · Amends ADR-0011, ADR-0029

## Context
The correction journal keeps the last 20 corrections in memory (ADR-0011). The user finds that short: a correction noticed an hour
later is gone, and with it "never like this". They asked for up to 500 since the app started, a choice of the size, and a way to
clear it (2026-12-21).

A longer journal exposes more:
- **Typed text stays in memory longer.** Twenty corrections last minutes to hours of typing, 500 last days. A program that can read
  the app's memory, or a memory image Windows writes itself (hibernation, the page file), finds more of it.
- **Anyone at the unlocked computer who opens the journal reads more.** It shows corrected words with their times, not whole texts;
  nothing typed in a password field is ever corrected or journalled (ADR-0010).

What does not change: the app writes none of it to disk (ADR-0011, ADR-0027), it ends with the process, and crash dumps of the
process stay out of Windows Error Reporting (ADR-0029).

## Decision
1. **The user chooses the size: 20, 100 or 500 corrections; 500 by default.** Settings saved before this have no size, so they get
   the default too.
2. **A changed size applies at once.** A smaller one drops the oldest entries for good; a larger one brings none back.
3. **Clear empties the journal,** both tabs, at one press and without asking. It cannot be undone. Exceptions already
   recorded stay. Clearing closes no undo window, but the mouse press on the button does, as any press does (ADR-0025).
4. **The journal stays in memory only.** No size, and no later ticket under this ADR, saves it. The engine refuses a size outside
   1 to 500; the store keeps to the three sizes and takes the default for any other.

## Consequences
- A user who shares the computer, or wants less kept, chooses 20 or presses Clear.
- An undo after Clear, where its window is still open, is journalled as always, with its texts.
- Clear and a smaller size drop the app's references; the memory is reused when the runtime collects it, not wiped.
- "20 entries" in ADR-0011 and ADR-0029 reads "up to 500 entries, as the user chose".
- `EngineSettings.JournalSize` holds the size; `settings.json` keeps it as `journalSize`.
