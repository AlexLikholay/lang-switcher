#!/usr/bin/env bash
# Ticket 044: the Hunspell expander on the real dictionaries, with Hunspell itself as the reference.
#
# Downloads the pinned uk_UA and ru_RU (Lebedev) dictionaries of LibreOffice, checks their SHA-256, and for each:
#   1. expands the whole dictionary and reports the form counts; spot forms must be among them;
#   2. checks every distinct form with Hunspell (hunspell -l): the forms it rejects must be exactly the explained ones
#      in expected-rejects.txt;
#   3. compares a sample of 1,000 entries with Hunspell's unmunch: every form only the expander makes must be accepted by
#      Hunspell, every form only unmunch makes must be rejected by Hunspell (unmunch matches affix conditions byte by
#      byte, so on UTF-8 dictionaries it misses forms and invents others; ticket 044, implementation notes).
# Needs dotnet (the builder already built), curl, sha256sum, hunspell and unmunch (Ubuntu: hunspell, hunspell-tools).
# Usage: compare.sh <work directory>
set -euo pipefail

work="${1:?usage: compare.sh <work directory>}"
here="$(cd "$(dirname "$0")" && pwd)"
commit=79195b017e6d70151337856c59e7d13d311d6630
base="https://raw.githubusercontent.com/LibreOffice/dictionaries/$commit"
declare -A pins=(
  [ru_RU.aff]=38ce7d4af78e211e9bafe4bf7e3d6a2c420591136cb738ec6648f8fdf6524cd7
  [ru_RU.dic]=f6047416a0204adbecf3a451b874ec8a97ee37e2cbc714466ef04d8dbcc0d6fc
  [uk_UA.aff]=2219dd15e9802adebc45722c60943b1472640260491af38dd3e43b07e75585e6
  [uk_UA.dic]=2e5a9e67be63bdb089b3459addb5d71113319d13768e277bcae20f3cc1ad5a93
)
declare -A spots=([ru_RU]="хорошо" [uk_UA]="привіт дякую п'ять люблю")
sample_size=1000
export LC_ALL=C.UTF-8

mkdir -p "$work"
for file in "${!pins[@]}"; do
  if ! echo "${pins[$file]}  $work/$file" | sha256sum --check --status 2>/dev/null; then
    # Ticket 128: 7 retries after 1, 2, 4 ... 64 seconds outlast an outage of the server of about two minutes.
    curl --fail --silent --show-error --location --retry 7 --retry-connrefused --output "$work/$file" "$base/${file%%.*}/$file"
    echo "${pins[$file]}  $work/$file" | sha256sum --check --quiet
  fi
done

expand() { dotnet run --project "$here/.." --no-build -- expand --aff "$1" --dic "$2" --out "$3"; }
failed=0
fail() { echo "FAIL: $*" >&2; failed=1; }
report=("| Dictionary | Entries | Forms (repeats) | Distinct forms | Rejected by Hunspell | Sample entries | Sample forms | Only expander | Only unmunch |" "|---|---|---|---|---|---|---|---|---|")

for dict in ru_RU uk_UA; do
  aff="$work/$dict.aff"
  dic="$work/$dict.dic"
  echo "== $dict"

  # 1. The whole dictionary.
  expand "$aff" "$dic" "$work/$dict.forms"
  sort -u "$work/$dict.forms" > "$work/$dict.distinct"
  entries=$(tail -n +2 "$dic" | grep -c -v '^[[:space:]]*$')
  for spot in ${spots[$dict]}; do
    grep -q -x -F "$spot" "$work/$dict.distinct" || fail "$dict: the spot form '$spot' is missing."
  done

  # 2. Every form against Hunspell; the rejections must be the explained ones.
  hunspell -i utf-8 -d "$work/$dict" -l < "$work/$dict.distinct" | sort -u > "$work/$dict.rejected"
  { grep "^$dict " "$here/expected-rejects.txt" || true; } | cut -d' ' -f2- | sort -u > "$work/$dict.expected-rejects"
  if ! diff "$work/$dict.expected-rejects" "$work/$dict.rejected" > "$work/$dict.rejects.diff"; then
    fail "$dict: Hunspell's rejections differ from expected-rejects.txt (< expected, > found):"
    head -n 40 "$work/$dict.rejects.diff" >&2
  fi

  # 3. A sample of 1,000 entries (every n-th) against unmunch, with Hunspell as the arbiter of every difference.
  awk -v size="$sample_size" 'NR == 1 { step = int($1 / size); if (step < 1) step = 1; print size; next }
    /^[[:space:]]*$/ { next } { if (n % step == 0 && taken < size) { print; taken++ } n++ }' "$dic" > "$work/$dict.sample.dic"
  unmunch "$work/$dict.sample.dic" "$aff" 2> /dev/null | sort -u > "$work/$dict.sample.unmunch"
  expand "$aff" "$work/$dict.sample.dic" "$work/$dict.sample.forms" > /dev/null
  sort -u "$work/$dict.sample.forms" > "$work/$dict.sample.distinct"
  comm -23 "$work/$dict.sample.distinct" "$work/$dict.sample.unmunch" > "$work/$dict.sample.only-expander"
  comm -13 "$work/$dict.sample.distinct" "$work/$dict.sample.unmunch" > "$work/$dict.sample.only-unmunch"
  unexplained=$(hunspell -i utf-8 -d "$work/$dict" -l < "$work/$dict.sample.only-expander" | sort -u | comm -23 - "$work/$dict.expected-rejects")
  [ -z "$unexplained" ] || fail "$dict: forms only the expander makes that Hunspell rejects: $(echo "$unexplained" | head -n 20 | tr '\n' ' ')"
  accepted=$(hunspell -i utf-8 -d "$work/$dict" -G < "$work/$dict.sample.only-unmunch" | sort -u)
  [ -z "$accepted" ] || fail "$dict: forms only unmunch makes that Hunspell accepts (the expander misses them): $(echo "$accepted" | head -n 20 | tr '\n' ' ')"

  report+=("| $dict | $entries | $(wc -l < "$work/$dict.forms") | $(wc -l < "$work/$dict.distinct") | $(wc -l < "$work/$dict.rejected") | $(($(wc -l < "$work/$dict.sample.dic") - 1)) | $(wc -l < "$work/$dict.sample.distinct") | $(wc -l < "$work/$dict.sample.only-expander") | $(wc -l < "$work/$dict.sample.only-unmunch") |")
done

printf '%s\n' "${report[@]}"
if [ -n "${GITHUB_STEP_SUMMARY:-}" ]; then
  { echo "### Hunspell expansion (ticket 044)"; printf '%s\n' "${report[@]}"; } >> "$GITHUB_STEP_SUMMARY"
fi
exit "$failed"
