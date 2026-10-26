"""Claude Code PreToolUse hook: refuse edits to tests locked by build/test-lock.sh.

Reads the hook payload on stdin; exits 2 (block, message to the agent) when the
target file is listed in .test-lock. See the start-story skill.
"""
import json
import os
import sys

root = os.environ.get("CLAUDE_PROJECT_DIR") or os.getcwd()
lock = os.path.join(root, ".test-lock")
if not os.path.exists(lock):
    sys.exit(0)

payload = json.load(sys.stdin)
target = (payload.get("tool_input") or {}).get("file_path") or (payload.get("tool_input") or {}).get("notebook_path")
if not target:
    sys.exit(0)

rel = os.path.relpath(os.path.abspath(target), root)
with open(lock, encoding="utf-8") as f:
    locked = {line.strip() for line in f.readlines()[1:] if line.strip()}

if rel in locked:
    print(
        f"{rel} is a locked red-phase test (build/test-lock.sh status). Do not weaken or edit it. "
        "If it is wrong, stop and tell the owner; only they approve build/test-lock.sh unlock.",
        file=sys.stderr,
    )
    sys.exit(2)
