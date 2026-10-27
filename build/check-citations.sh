#!/usr/bin/env bash
# Lists every kanban story citation (kanban/<lane>/<name>.md) whose target file no
# longer exists, ignoring the completed/ historical record and generated graphify-out/.
# Exits non-zero if any are found. Run after moving a story between lanes; also run
# by CI and (with --staged) by the pre-commit hook. See the kanban skill, rule 2.
#   build/check-citations.sh            the working tree, untracked files included
#   build/check-citations.sh --staged   the index only — what is about to be committed,
#                                       so unrelated in-flight work cannot block a commit
set -euo pipefail
cd "$(dirname "$0")/.."

pattern='kanban/(backlog|in-progress|completed|blocked)/[A-Za-z0-9._-]+\.md'
pathspecs=('*.md' '*.cs' '*.props' '*.http' '*.sh' ':!kanban/completed/' ':!graphify-out/')

if [ "${1:-}" = "--staged" ]; then
  cited="$(git grep --cached -EohI "$pattern" -- "${pathspecs[@]}" | sort -u || true)"
  exists() { [ -n "$(git ls-files --cached -- "$1")" ]; }
else
  cited="$(git grep --untracked -EohI "$pattern" -- "${pathspecs[@]}" | sort -u || true)"
  exists() { [ -f "$1" ]; }
fi

stale=0
while read -r p; do
  [ -n "$p" ] || continue
  if ! exists "$p"; then
    echo "STALE CITATION: $p"
    stale=1
  fi
done <<< "$cited"
exit "$stale"
