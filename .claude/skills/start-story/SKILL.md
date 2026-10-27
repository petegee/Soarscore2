---
name: start-story
description: Start a kanban story — move it to in-progress, run the Architect and Product Owner audits, then (on a test-first story) contract → red tests by QA → locked → green by the developer. Run only when the owner asks to start or pick up a story.
argument-hint: "<story file name or path>"
disable-model-invocation: true
---

# /start-story

Takes a story from `backlog/` to implemented-and-green. Load `kanban` for the
board rules. Invoking this command is the owner's go-ahead to make the commits
named below (and no others); never push.

Throughout, "run subagent X" means: in Claude Code, the Agent tool with
`subagent_type: X`; in opencode, the subagent/task tool with agent `X`. Run
independent subagents in parallel.

## 1. Take the story

1. Resolve the story file. If it is already in `in-progress/`, go straight to
   §2 Audit. If `kanban/in-progress/` already holds another story, say so and
   ask whether to park or finish it first (kanban rule 3).
2. `git mv` it to `kanban/in-progress/`, add `**Started:** <today>` under the
   title, re-point every citation of the old path, run
   `build/check-citations.sh` (must print nothing).
3. Commit: `Start <story>`.

## 2. Audit — do not write code until both are clean

Run subagents **architect** and **product-owner** in parallel, each with:
"audit `kanban/in-progress/<story>.md`".

- Both `AUDIT: CLEAN` → continue.
- Any problem → **stop.** Put the problems and the proposed fixes to the owner.
  Apply only what they approve (correcting the story with a dated note, kanban
  rule 8), then re-run the audit that failed.
- No Test plan in the story → stop and run the `product-owner` skill's
  refinement with the owner first.

## 3. Branch on the Test plan

**Test-first: no** → go to step 6; the **developer** writes tests alongside
the code.

**Test-first: yes** → steps 4–6.

## 4. Contract (subagent **developer**)

Run subagent **developer** with: "contract step for
`kanban/in-progress/<story>.md` — the architect audit listed these contract
types: …". It adds only the public surface the tests will be written against: command, query
and event records, handler and decide-function signatures, endpoint mappings —
bodies `throw new NotImplementedException()`. Check its report yourself: build
green, existing tests still pass. Commit: `<story>: contract`.

## 5. Red (subagent **qa**, author mode)

1. Run subagent **qa** with: "author `kanban/in-progress/<story>.md` — the
   contract is commit `<sha>`".
2. Check its report yourself: build, then run the new tests (BDD on **both**
   stores). Every new test fails on an assertion or `NotImplementedException`;
   none fails to compile or fails on setup. Send anything wrong back to **qa**.
3. Commit the tests only: `<story>: red tests`. Then
   `build/test-lock.sh lock <that sha>` and add `**Red commit:** <sha>` to the
   story (it goes in with the green work).

## 6. Green (subagent **developer**)

Run subagent **developer** with: "green step for
`kanban/in-progress/<story>.md` — implement the work items until every test
passes" (on a test-first story, add: "the red tests are locked at `<sha>`"). It
must not edit locked tests (`build/test-lock.sh status`); if it reports a locked
test as wrong, stop and ask the owner — only they approve
`build/test-lock.sh unlock`.

Then confirm its report yourself: run the `developer` skill's "Before you say
done" list, including both acceptance-store runs and `build/test-lock.sh
check`. Send anything failing back to **developer**. Do not commit the green
work yet unless the owner asks; report what is done and suggest
`/finish-story <story>`.
