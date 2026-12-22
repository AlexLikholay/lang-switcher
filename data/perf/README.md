# Perf reference

`reference.json` names the *perf reference* of the perf gate (ADR-0039, ticket 054): the commit that CI's `Perf gate`
job checks out in a worktree and measures in the same job, on the same machine, as the commit under test. The job builds
the reference's `EvalHarness` and packs (cached by the commit), and runs its `eval perf` with its thresholds and the head's
corpus slice, in nine pairs of one round with the head's own run, taken in turn (ticket 018, `tools/perf-gate.sh`,
`tools/EvalHarness/README.md`). `eval perf-check` fails the head when a metric's median change over the pairs (a
maximum's: between the lowest process of each side, ADR-0052) is more than 20 %, or the decision's p99 is at or above 5 ms.

## Format 1

```json
{
  "format": 1,
  "commit": "<40 hexadecimal digits>",
  "reason": "why this commit"
}
```

## Changing it

The reference changes only by a deliberate commit that says why: an intended change in speed (a new pack, a slower but
necessary step), or a reference too old to build or to measure with the same metrics. Name a commit of `master`, in full,
and record the CI run that shows the new reference's numbers in the commit and the ticket.

Ticket 053's `baseline.json` (one CI run's `perf.json`) was removed by ticket 054: hosted runners of one class differ by
about 40 % in speed, twice the gate's 20 % (ADR-0039).
