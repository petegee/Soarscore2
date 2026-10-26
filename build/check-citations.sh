#!/usr/bin/env bash
# Lists every kanban story citation (kanban/<lane>/<name>.md) whose target file no
# longer exists, ignoring the completed/ historical record and generated graphify-out/.
# Exits non-zero if any are found. Run after moving a story between lanes; also run
# by the pre-commit hook and CI. See the kanban skill, rule 2.
set -euo pipefail
cd "$(dirname "$0")/.."

stale=0
while read -r p; do
  if [ ! -f "$p" ]; then
    echo "STALE CITATION: $p"
    stale=1
  fi
done < <(
  git ls-files -co --exclude-standard '*.md' '*.cs' '*.props' '*.http' '*.sh' \
    | grep -vE '^(kanban/completed/|graphify-out/)' \
    | while read -r f; do [ -f "$f" ] && printf '%s\0' "$f"; done \
    | xargs -0 grep -EohI 'kanban/(backlog|in-progress|completed|blocked)/[A-Za-z0-9._-]+\.md' \
    | sort -u
)
exit "$stale"
