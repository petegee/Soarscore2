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

# The F3K and F3B scripts discover their pairs from the ledgers too; so does this one
# for every other (single-task) pair: one page per family.
python3 "$scripts/compare_single_task.py" "$out"

# One landing page linking every comparison page (and the test-run report, if present).
python3 "$scripts/make_index.py" "$out"
