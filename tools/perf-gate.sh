#!/usr/bin/env bash
# The perf gate's measurement (ticket 054, ADR-0039; ticket 018): the perf reference and the head measured with `eval perf`
# in PAIRS pairs of RUNS rounds each (after each process's warm-up round), taken in turn on this machine (the reference first
# in odd pairs, the head first in even ones), then `eval perf-check` over the pairs (a metric's change is the median of the
# pairs' changes; a maximum's is between the lowest process of each side, ADR-0052). Shared by ci.yml's `Perf gate` and perf-rate.yml, so that both measure the same way.
#
# Run from the head's checkout, with both EvalHarness projects built in Release. Every path is absolute or relative to the
# head's checkout. Exits with perf-check's code: 0 passed, 3 failed (ADR-0023), 1 unusable inputs.
#
#   PERF_REFERENCE        the reference's checkout (a worktree)
#   PERF_REFERENCE_PACKS  the reference's packs
#   PERF_PACKS            the head's packs
#   PERF_CORPUS           the fetched evaluation corpora (the head's slice is measured on both sides)
#   PERF_OUT              where reference-<i>/ and head-<i>/ (perf.json, perf.md) and perf-check.md are written
#   PERF_PAIRS            the number of pairs
#   PERF_RUNS             the measured rounds of each process
#   PERF_RUNNER_CLASS     the runner class written to perf.json
set -euo pipefail

absolute() { (cd "$1" && pwd); }
reference=$(absolute "$PERF_REFERENCE")
reference_packs=$(absolute "$PERF_REFERENCE_PACKS")
packs=$(absolute "$PERF_PACKS")
corpus=$(absolute "$PERF_CORPUS")
mkdir -p "$PERF_OUT"
out=$(absolute "$PERF_OUT")

perf_of() {  # perf_of <reference|head> <pair>
  if [ "$1" = reference ]; then
    (cd "$reference" && dotnet run --project tools/EvalHarness -c Release --no-build -- perf --corpus "$corpus" \
      --packs "$reference_packs" --thresholds data/thresholds/thresholds.json --runner-class "$PERF_RUNNER_CLASS" \
      --runs "$PERF_RUNS" --out "$out/reference-$2" > /dev/null)
  else
    dotnet run --project tools/EvalHarness -c Release --no-build -- perf --corpus "$corpus" --packs "$packs" \
      --thresholds data/thresholds/thresholds.json --runner-class "$PERF_RUNNER_CLASS" --runs "$PERF_RUNS" \
      --out "$out/head-$2" > /dev/null
  fi
}

baselines=()
currents=()
for ((pair = 1; pair <= PERF_PAIRS; pair++)); do
  if ((pair % 2 == 1)); then
    perf_of reference "$pair"; perf_of head "$pair"
  else
    perf_of head "$pair"; perf_of reference "$pair"
  fi
  baselines+=("$out/reference-$pair/perf.json")
  currents+=("$out/head-$pair/perf.json")
done

status=0
dotnet run --project tools/EvalHarness -c Release --no-build -- perf-check \
  --baseline "$(IFS=,; echo "${baselines[*]}")" --current "$(IFS=,; echo "${currents[*]}")" \
  --out "$out/perf-check.md" > /dev/null || status=$?
exit "$status"
