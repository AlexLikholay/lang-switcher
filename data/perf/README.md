# Performance baseline

`baseline.json` is the baseline of the perf gate (ADR-0023, ticket 053): the `perf.json` of one CI run of `eval perf`
(`tools/EvalHarness/README.md`) on the runner class it names, the median of its N rounds (`runs`) per metric.
`eval perf-check` fails a run more than 20 % slower than it on any metric, or whose decision p99 is at or above 5 ms.
It changes only by a deliberate commit that says why (a new pack, an intended change in speed, another runner class).

## Format 1

```json
{
  "format": 1,
  "runnerClass": "github-ubuntu-latest",
  "runs": 7,
  "wordsPerLanguage": 20000,
  "packs": { "en": "<SHA-256>", "ru": "<SHA-256>", "uk": "<SHA-256>" },
  "thresholds": "<SHA-256 of data/thresholds/thresholds.json>",
  "metrics": [ { "name": "decision.p99", "unit": "us", "median": 0.0, "min": 0.0, "max": 0.0 } ]
}
```

- `runnerClass`: the machine class, given as `--runner-class`; only runs of one class compare.
- `runs`, `wordsPerLanguage`: the rounds after the warm-up, and the words of each language's slice of the gate split.
- `packs`, `thresholds`: what was measured; a run on other ones is compared, with a note.
- `metrics`: each metric's median, lowest and highest round; lower is better. Units: `us`, `ns`, `ms`, `MB`.

## Changing it

Take `perf.json` from the `perf` artifact of a green CI run on `master` (or the branch that changes the speed), copy it
here as `baseline.json`, and record the run and why in the commit and the ticket.
