@AGENTS.md

## Claude Code specifics

- `AGENTS.md` (imported above) is the shared, tool-neutral context; put anything
  that applies to opencode too there, not here.
- Subagents live in `.claude/agents/`; run them with the Agent tool's
  `subagent_type`. The opencode copies in `.opencode/agents/` carry the same
  body — change both together.
- When the user types `/graphify`, use the installed graphify skill before
  doing anything else.
- The built-in `/code-review` is a useful second opinion, not a replacement for
  the `code-reviewer` subagent.
