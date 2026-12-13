---
name: kanban
description: The rules of Soarscore's kanban/ work board — lanes, story files, WI-n citations, moving a story between lanes, tech-debt.md and deferred-decisions.md. Use whenever you create, refine, move, park, complete or cite a story, or touch kanban/tech-debt.md or kanban/deferred-decisions.md.
---

# Working the board

`kanban/` is the single source of truth for what is planned, in flight and done.
Four lanes — `backlog/`, `in-progress/`, `completed/`, `blocked/` — plus two
standing inventories at `kanban/` root:

- `tech-debt.md` — open debt only (house rule 5). Delete an item when it is
  discharged; the discharging story and git history are the record.
- `deferred-decisions.md` — things decided *not* to do yet, with the reasoning.
  Read the relevant section before "fixing" something that looks missing. It is
  long: read its contents table, then only the section you need
  (`sed -n '/^## Draw$/,/^## /p' kanban/deferred-decisions.md`).

## Rules

1. **One story = one markdown file**, named for the work
   (`catalogue-choice-draws-plan.md`). It starts as a short stub in `backlog/`
   (template below) and grows its plan (`WI-n` work items) in place. Code never
   cites the board (`AGENTS.md` "Code comments"); keep the filename stable so
   board citations survive.
2. **The lane is the status.** Move the file between lane folders with `git mv`
   so history follows. Stories carry no `**Status:**` line — dates
   (`**Raised:**`, `**Started:**`) are fine, a status is not, because a second
   copy of the status drifts from the lane. In the *same commit* as the move,
   re-point every citation of the old path: board files and docs cite a story by
   full path (`kanban/<lane>/<name>.md`), `AGENTS.md` included.
   Then run `build/check-citations.sh` — it must print nothing (it also runs in
   the pre-commit hook and CI). A story whose work is delivered *under another
   story* is still moved when that work lands — never leave a finished story in
   `backlog/`.
3. **Take a story into `in-progress/` before writing code** (`/start-story`),
   and keep the lane thin — finish or park before pulling another. Each story
   is worked in its own git worktree, `.claude/worktrees/<file-name-without-.md>`,
   on branch `story/<file-name-without-.md>`, cut from a freshly fetched
   `origin/master` when the story is first written or refined (`product-owner`),
   or by `/start-story` if it was not; never in the main checkout or on
   `master`. Lanes are per-checkout, so "another story in `in-progress/`" means
   one in your own worktree's tree.
4. **Park to `blocked/`** when something outside the story stops it — an owner
   decision, external data, another story — recording the blocker and what would
   unblock it in the file. Waiting is not in-progress.
5. **On completion** (`/finish-story`), move to `completed/` and reconcile
   `tech-debt.md` and `deferred-decisions.md` — delete what the story discharged,
   add what it deferred. Completed stories are the historical record: never edit
   them to match later reality, and never delete one.
6. **Plans in `completed/` describe the tree as built.** Read them as history,
   not instructions; where two disagree, the newer one wins and says so. They cite
   `file:line` and test counts that drift — re-verify before acting on one. Older
   code comments that cite a story, a count or a `file:line` are claims, not
   facts — re-check any you touch and rewrite it to stand alone.
7. **State lives in the tree, not in a status document.** Do not write a
   point-in-time audit of "what the code does not do" — it is stale on the next
   commit. Open work is a `backlog/` story; a settled non-decision is a
   `deferred-decisions.md` entry.
8. **A story is a point-in-time claim — re-verify its premises before acting,
   even in `backlog/`.** Its `file:line` citations, counts and "this exercises X"
   rationales can be false by the time it is picked up. Check them against the
   tree first; if a premise is wrong, correct the story (with a dated note)
   before building on it (`f3j-international-flyoff`'s central premise was false
   when it was audited).

## Story template

```markdown
# Story — <imperative title>

**Raised:** YYYY-MM-DD (<where it came from>)

## What
<the capability, one paragraph>

## Why it matters
<which user (docs/users.md) needs it, and what breaks or is missing without it>

## Before starting
<premises to re-verify (rule 8), open questions for the owner, dependencies>
```

When refined (`product-owner` skill) it gains:

```markdown
## Decisions (owner, YYYY-MM-DD)
**Track:** full | standard | tests-only — <why, one line>

## Test plan
- **Invariants:** <named, one line each — what a CsCheck property must hold>
- **Scenarios:** <Gherkin scenario titles, by feature file>
## Work items
- **WI-1** …
## Acceptance criteria
```

When started, `/start-story` adds `**Started:**` and, on a full-track story
after the red phase, `**Red commit:** <sha>`.
