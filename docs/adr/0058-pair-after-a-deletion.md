# ADR-0058: A short word typed after a deletion joins the pair where the text read proves its place

Status: Accepted · 2026-12-23 (ticket 114; decision of the user) · Amends ADR-0043, ADR-0045, ADR-0057; ARCHITECTURE §5.1, §5.4 step 9, §5.5

## Context
`zr cghfdb␣` becomes `як справи␣`, but typed after one Backspace too many it became `zr справи␣` (manual round of 2026-12-23,
reproduced on the real packs). A Backspace with no key of the token to take back leaves the next token incomplete (ADR-0043): its keys may
join text the buffer never saw. A long token is then decided as a complete one and converted on the verifier's `Ok`. The retroactive
pair had no such path: `DecisionPolicy` refused an incomplete short word outright. Trying phrases on one line, with deletions between,
met this every time.

## Decision
1. **A short word that is incomplete only because a deletion came before it takes part in the pair where the text can be read,** under
   every other condition of the pair (ADR-0006, ADR-0036, ADR-0057, the `pair` thresholds). As nothing is known before such a token, it is
   always the farthest word of its run.
2. **The text read decides.** Before the plan is applied the verifier is asked whether the whole text it replaces stands alone (white
   space or the start of the text before it, ADR-0045 §1). Only `Ok` converts it whole.
3. **Any other answer takes the conversion without that word,** which is verified as before: `configzr cghfdb␣` gives `configzr справи␣`,
   what it gave until now. `Decision.Convert.Otherwise` (ADR-0056) carries it, with the place the text must have (`RequiredPlace`).
4. **Where the text cannot be read nothing changes:** the short word stays, unless the count of the Backspaces proves its place (ADR-0043).

A token incomplete for another reason (the user's layout switch in it, a focus change, a fault) still takes no part. So does a word of the
current language, but where nothing is before it in its field (ADR-0056).

## Consequences
- One question to the verifier in the good case, as before; two where the short word joins other text or the verifier gives no answer
  (at most 30 ms each, within the gate's 150 ms).
- The corpora have no Backspace, so EvalHarness cannot measure this rule. Golden and regression cases guard it
  (`pair/after-a-deletion*`, `chat-phrases/after-a-deletion*`, `PairAfterDeletionTests`).
- ADR-0045's limit stands for the first word after a click or at the start: a run whose first word joins other text converts nothing, the
  long word included. The fallback of decision 3 would lift it too; not asked for here.

## Alternatives
- **All or nothing,** as after a click: a short word joined to other text would keep the long word from converting, which it does not today.
- **Leave it.** Each phrase typed again after a correction by hand stays half converted.
