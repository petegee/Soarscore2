#!/usr/bin/env bash
# Locks the tests written in a story's red phase so the implementing agent cannot
# weaken them (see the start-story skill). The lock lives in .test-lock (untracked):
# line 1 is the red commit, the rest are the locked paths. Agent hooks in
# .claude/settings.json and .opencode/plugins/test-lock.js refuse edits to them.
#   build/test-lock.sh lock <red-commit | from..to>   lock the test files that commit (range) touched
#   build/test-lock.sh status                         show the lock
#   build/test-lock.sh check                          fail if any locked file differs from the red commit
#   build/test-lock.sh unlock                         remove the lock (owner approval only)
set -euo pipefail
cd "$(dirname "$0")/.."
lock=.test-lock

case "${1:-status}" in
  lock)
    spec="${2:?usage: test-lock.sh lock <red-commit | from..to>}"
    if [[ "$spec" == *..* ]]; then
      red="$(git rev-parse "${spec##*..}")"
      files="$(git diff --name-only "$spec" -- tests)"
    else
      red="$(git rev-parse "$spec")"
      files="$(git diff-tree --no-commit-id --name-only -r "$red" -- tests)"
    fi
    [ -n "$files" ] || { echo "no files under tests/ in $spec" >&2; exit 1; }
    { echo "$red"; echo "$files"; } > "$lock"
    echo "locked $(echo "$files" | wc -l) test file(s) at ${red:0:10}"
    ;;
  status)
    if [ -f "$lock" ]; then echo "red commit: $(head -1 "$lock")"; tail -n +2 "$lock"; else echo "no test lock"; fi
    ;;
  check)
    [ -f "$lock" ] || { echo "no test lock"; exit 0; }
    red="$(head -1 "$lock")"
    mapfile -t files < <(tail -n +2 "$lock")
    changed="$(git diff --name-only "$red" -- "${files[@]}")"
    if [ -n "$changed" ]; then
      echo "Locked red-phase tests changed since ${red:0:10}:"
      echo "$changed"
      exit 1
    fi
    echo "locked tests unchanged since ${red:0:10}"
    ;;
  unlock)
    rm -f "$lock"; echo "test lock removed"
    ;;
  *)
    echo "usage: test-lock.sh lock <commit|range> | status | check | unlock" >&2; exit 2
    ;;
esac
