#!/usr/bin/env bash
# Lists every prose file an agent is fed in this repo, with its line count and the
# number of lines worded as rules. The count says where to read first; it is not a
# substitute for reading.
set -euo pipefail
cd "${1:-$(git rev-parse --show-toplevel)}"

# Persistent memory lives outside the repo, in a folder named after its path.
memory="$HOME/.claude/projects/$(pwd | sed 's/[^A-Za-z0-9]/-/g')/memory"

{
  git ls-files --cached --others --exclude-standard -- \
    'AGENTS.md' 'CLAUDE.md' '**/AGENTS.md' '**/CLAUDE.md' \
    '.claude/skills' '.claude/agents' '.claude/commands' \
    '.opencode/agents' '.opencode/commands' '.opencode/opencode.json' \
    'docs/*.md' ':!docs/rules' 'kanban/tech-debt.md' 'kanban/deferred-decisions.md' \
    | grep -E '\.(md|json)$' || true
  [ -d "$memory" ] && find "$memory" -name '*.md'
} | sort -u | while read -r file; do
  [ -f "$file" ] || continue
  rules=$(grep -ciE '\b(must|never|always|only|no|not|don.t|do not|every|shall|forbidden)\b' "$file" || true)
  printf '%5d lines %4d rule-like  %s\n' "$(wc -l < "$file")" "$rules" "$file"
done
