#!/usr/bin/env bash
# The full gate in parallel phases, one log per step, one pass/fail table.
#   build/full-gate.sh              # run the gate
#   build/full-gate.sh --corpus     # also replay the whole GliderScore corpus on SQLite
#   build/full-gate.sh --serial     # same steps one at a time (for timing comparisons)
# Phase 1: build, complexity, duplication, test-lock (none needs the others).
# Phase 2, once the build passes: PostgreSQL tests, SQLite BDD, format.
# Phase 3: inspections, alone. They run one analyser process per project and need
# the whole machine; beside the tests they took 40 to 100 minutes instead of 3.
# Baseline updates are not part of it: run `--update-baseline` after a pass.
# The test steps poll for file changes instead of using inotify: two concurrent test
# hosts plus the inspection processes would exhaust the per-user inotify limit.
# Logs go to $SOARSCORE_GATE_LOGS (default: a fresh directory under the temp dir).
set -uo pipefail
cd "$(dirname "$0")/.."

corpus=false
serial=false
for arg in "$@"; do
  case "$arg" in
    --corpus) corpus=true ;;
    --serial) serial=true ;;
    *) echo "unknown option: $arg" >&2; exit 2 ;;
  esac
done

logs="${SOARSCORE_GATE_LOGS:-$(mktemp -d -t soarscore-gate-XXXXXX)}"
mkdir -p "$logs"
smoke='Category!=gliderscore|Tier=smoke'
acceptance=tests/Soarscore.Acceptance.Tests/Soarscore.Acceptance.Tests.csproj
declare -A status seconds
names=()

# run <name> <command...>: log to $logs/<name>.log, record status and duration.
run() {
  local name="$1"; shift
  local start=$SECONDS
  "$@" > "$logs/$name.log" 2>&1
  echo "$?" > "$logs/$name.status"
  echo "$((SECONDS - start))" > "$logs/$name.seconds"
}

# phase <name...>: run each named step (a function step_<name>) together, then wait.
phase() {
  local name
  for name in "$@"; do
    names+=("$name")
    if $serial; then "step_$name"; else "step_$name" & fi
  done
  wait
}

step_build()        { run build dotnet build Soarscore.sln --no-restore; }
step_complexity()   { run complexity build/check-complexity.sh; }
step_duplication()  { run duplication build/check-duplication.sh; }
step_testlock()     { run testlock build/test-lock.sh check; }
step_postgres()     { DOTNET_USE_POLLING_FILE_WATCHER=1 SOARSCORE_TEST_STORE=postgres run postgres dotnet test --solution Soarscore.sln --no-build --filter "$smoke"; }
step_sqlite()       { DOTNET_USE_POLLING_FILE_WATCHER=1 SOARSCORE_TEST_STORE=sqlite run sqlite dotnet test --project "$acceptance" --no-build --filter "$smoke"; }
step_corpus()       { DOTNET_USE_POLLING_FILE_WATCHER=1 SOARSCORE_TEST_STORE=sqlite run corpus dotnet test --project "$acceptance" --no-build --filter "Category=gliderscore"; }
step_inspections()  { run inspections build/check-inspections.sh; }
step_format()       { run format dotnet format Soarscore.sln --verify-no-changes --no-restore; }

# One restore up front: Soarscore.CodeMetrics is in the solution and is also run
# by the complexity check, so concurrent restores would race on obj/.
dotnet restore Soarscore.sln > "$logs/restore.log" 2>&1 || { cat "$logs/restore.log"; echo "restore failed"; exit 1; }

total_start=$SECONDS
phase build complexity duplication testlock

if [ "$(cat "$logs/build.status")" = 0 ]; then
  second=(postgres sqlite format)
  $corpus && second+=(corpus)
  phase "${second[@]}"
  phase inspections
else
  echo "build failed; the steps that need it were skipped" >&2
fi

failed=0
printf '\n%-12s %-8s %s\n' STEP RESULT SECONDS
for name in "${names[@]}"; do
  if [ -f "$logs/$name.status" ]; then
    [ "$(cat "$logs/$name.status")" = 0 ] && result=pass || { result=FAIL; failed=1; }
    printf '%-12s %-8s %s\n' "$name" "$result" "$(cat "$logs/$name.seconds")"
  else
    printf '%-12s %-8s %s\n' "$name" skipped -
    failed=1
  fi
done
printf 'total wall   %ss   logs: %s\n' "$((SECONDS - total_start))" "$logs"

if [ "$failed" != 0 ]; then
  for name in "${names[@]}"; do
    if [ -f "$logs/$name.status" ] && [ "$(cat "$logs/$name.status")" != 0 ]; then
      printf '\n===== %s (last 40 lines) =====\n' "$name"
      tail -n 40 "$logs/$name.log"
    fi
  done
  exit 1
fi
