#!/usr/bin/env bash
# Per-file duplicate-code ratchet: PMD CPD (C#, 100 tokens minimum) over every .cs
# file outside tests/ (fixtures repeat by design). The per-file number is the
# duplicated-block occurrences in that file; it must not exceed
# build/duplication-baseline.json.
#   build/check-duplication.sh                              # check
#   build/check-duplication.sh --update-baseline            # lower values, add new files
#   build/check-duplication.sh --accept-regression <file>   # raise one file's value
#   build/check-duplication.sh --self-test                  # ratchet and report-parsing checks
# Needs Java 8+ and network on the first run: PMD is downloaded once into
# ${SOARSCORE_CACHE:-~/.cache/soarscore} and checked against the pinned checksum.
# The gate fails if CPD skips a file it cannot lex (for example a quoted string nested
# inside an interpolation hole), so no file goes unmeasured.
set -euo pipefail
cd "$(dirname "$0")/.."

if [ "${1:-}" = "--self-test" ]; then
  python3 build/ratchet.py --self-test
  python3 build/cpd-result.py --self-test
  exit 0
fi

pmd_version=7.29.0
pmd_sha256=d27177c185b837fa57f097e482d1253468aa035379c5eb2671fa0a279109b179
pmd_url="https://github.com/pmd/pmd/releases/download/pmd_releases%2F${pmd_version}/pmd-dist-${pmd_version}-bin.zip"
cache="${SOARSCORE_CACHE:-$HOME/.cache/soarscore}"
pmd="$cache/pmd-bin-$pmd_version/bin/pmd"

work="$(mktemp -d)"
trap 'rm -rf "$work"' EXIT

if [ ! -x "$pmd" ]; then
  mkdir -p "$cache"
  curl -fsSL -o "$work/pmd.zip" "$pmd_url"
  echo "$pmd_sha256  $work/pmd.zip" | sha256sum -c --quiet -
  unzip -q "$work/pmd.zip" -d "$cache"
fi

python3 build/cpd-result.py files . > "$work/files.txt"

"$pmd" cpd --language cs --encoding UTF-8 --minimum-tokens 100 --file-list "$work/files.txt" \
  --format xml --no-fail-on-violation --skip-lexical-errors --report-file "$work/report.xml" 2> "$work/cpd.log" || {
  cat "$work/cpd.log"
  exit 1
}

python3 build/cpd-result.py result "$work/report.xml" "$PWD" "$work/cpd.log" > "$work/result.json"
python3 build/ratchet.py "$work/result.json" build/duplication-baseline.json "$@"
