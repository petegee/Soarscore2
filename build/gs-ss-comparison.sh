#!/usr/bin/env bash
# Writes the GS-vs-SS side-by-side comparison pages (the gs-ss-comparison skill's
# scripts) into TestResults/. Derived from the fixture oracles and committed
# ledgers, so it needs no test run. Nothing it writes is committed.
#   build/gs-ss-comparison.sh [output-dir]      # default: TestResults
set -euo pipefail
cd "$(dirname "$0")/.."

out="${1:-TestResults}"
scripts=.claude/skills/gs-ss-comparison/scripts
mkdir -p "$out"

for script in "$scripts"/compare_f3k.py "$scripts"/compare_f3b.py; do
  family="$(basename "$script" .py)"
  family="${family#compare_}"
  python3 "$script" "$out/$family-gs-vs-ss.html"
  echo "wrote $out/$family-gs-vs-ss.html"
done

# Every other (single-task) pair is discovered from its ledger: one page per family.
python3 "$scripts/compare_single_task.py" "$out"

# An F3K/F3B pair its own script does not list is invisible on those pages: say so.
for ledger in tests/GliderscoreFixtures/*/parallel-run/85e-nz-f3k-gliderscore.json \
              tests/GliderscoreFixtures/*/parallel-run/20-f3b.json; do
  [ -e "$ledger" ] || continue
  slug="$(basename "$(dirname "$(dirname "$ledger")")")"
  if ! grep -qs "\"$slug\"" "$scripts/compare_f3k.py" "$scripts/compare_f3b.py"; then
    echo "NOT COVERED by compare_f3k.py / compare_f3b.py: $slug" >&2
  fi
done
