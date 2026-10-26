---
name: finish-story
description: Finish an in-progress kanban story — run the Code Reviewer, QA (verify) and Product Owner (accept) gates in parallel, fix or record every finding, reconcile tech-debt and deferred decisions, unlock the tests and move the story to completed. Run only when the owner asks to finish or complete a story.
argument-hint: "<story file name or path>"
disable-model-invocation: true
---

# /finish-story

Load `kanban` for the board rules. Invoking this command is the owner's go-ahead
for the final commit named below; never push.

"Run subagent X" means the Agent tool with `subagent_type: X` in Claude Code, or
the subagent/task tool with agent `X` in opencode.

## 1. Preconditions

The `developer` skill's "Before you say done" list passes now: build, full test
run, **both** acceptance stores, `dotnet format --verify-no-changes`,
`build/check-inspections.sh`, and `build/test-lock.sh check` on a test-first
story. If not, stop and fix that first.

## 2. Gates — in parallel

Base ref: the parent of the story's `Start <story>` commit.

- subagent **code-reviewer**: "review `kanban/in-progress/<story>.md`, base `<ref>`"
- subagent **qa**: "verify `kanban/in-progress/<story>.md`, base `<ref>`"
- subagent **product-owner**: "accept `kanban/in-progress/<story>.md`, base `<ref>`"

If the story added an aggregate, event concept, port or project reference, also
run subagent **architect**: "review the diff from `<ref>`".

## 3. Every finding is fixed or recorded

Present the merged findings to the owner, most severe first. Then, for each:

- **Fix now** — then re-run the checks it affects.
- **Record** — out-of-scope work becomes a `kanban/backlog/` stub (house rule
  6); deferred debt becomes a `kanban/tech-debt.md` item (house rule 5).
- Anything needing a product or design decision → ask the owner; do not decide
  it yourself.

Re-run a gate if its fixes were substantial.

## 4. Close

1. Reconcile `kanban/tech-debt.md` (delete discharged items, add deferred ones)
   and `kanban/deferred-decisions.md` (add new settled non-decisions; handle a
   decision this story took up the way the file's header says).
2. `build/test-lock.sh unlock`.
3. `git mv` the story to `kanban/completed/`, re-point every citation of the old
   path, and run `build/check-citations.sh` (must print nothing).
4. Commit the green work, the review fixes and the move together:
   `Complete <story>`, listing in the body each gate's verdict and every
   recorded follow-up.
