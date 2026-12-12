---
name: start-story
description: Start a kanban story — move it to in-progress, then run the process its track calls for. Full - plan audit, contract, red tests by QA, locked, green. Standard - plan audit, then build with tests. Tests-only - QA writes the tests. Run only when the owner asks to start or pick up a story.
argument-hint: "<story file name or path>"
disable-model-invocation: true
---

# /start-story

Takes a story from `backlog/` to implemented-and-green, with only as much
process as its **track** calls for. Load `kanban` for the board rules. Invoking
this command is the owner's go-ahead to make the commits named below (and no
others); never push.

Throughout, "run subagent X" means: in Claude Code, the Agent tool with
`subagent_type: X`; in opencode, the subagent/task tool with agent `X`. Run
independent subagents in parallel.

## Briefing a subagent

Every subagent starts cold, so a good brief is what keeps it cheap. Give it:
the story path and its track; the base ref; the files that matter (what you
already found — paths, and `graphify query` results where you used them); the
owner's decisions so far; and the exact output you want back. Tell it not to
re-derive what the brief already settles. Pass results forward — a later
subagent gets the earlier one's verdict and file list, not a request to redo it.

## 1. Take the story

1. Resolve the story file. If it is already in `in-progress/`, use its
   worktree (step 2) and work from there, then go straight to §2. If
   `kanban/in-progress/` already holds another story, say so and ask whether to park or finish it first (kanban rule 3).
2. **Use the story's own worktree — every story gets one.** Each story is
   worked in an isolated git worktree at
   `.claude/worktrees/<story-file-name-without-.md>` on branch
   `story/<story-file-name-without-.md>`, so parallel agents never share a
   working tree. Never work a story in the main checkout, on `master` or on
   another story's branch.
   - If `git worktree list` already shows the story's worktree (normally made
     when the `product-owner` skill wrote or refined the story), use it.
   - Else if the branch exists without a worktree:
     `git worktree add .claude/worktrees/<name> story/<name>`.
   - Else: `git fetch origin master`, then
     `git worktree add .claude/worktrees/<name> -b story/<name> origin/master`.
     The main checkout's uncommitted changes are untouched, so there is
     nothing to stash or stop for.

   From here on **every command runs inside the worktree** (`cd` to its
   absolute path; in Claude Code, `EnterWorktree` with that path also works) and
   every subagent brief states the worktree's absolute path as its working
   directory. All commits below land on this branch.
3. `git mv` it to `kanban/in-progress/`, add `**Started:** <today>` under the
   title, re-point every citation of the old path, run
   `build/check-citations.sh` (must print nothing).
4. Commit: `Start <story>`.

## 2. Read the track

From the story's `**Track:**` line. An older story with only `Test-first: yes`
is **full**; `Test-first: no` is **standard**. No track and no Test plan → stop
and run the `product-owner` skill's refinement with the owner first.

| Track | §3 Audit | Build |
|---|---|---|
| full | yes | §4 contract → §5 red → §6 green |
| standard | yes | §6 green, tests alongside the code |
| tests-only | no — re-check the story's premises yourself (kanban rule 8) | §7 |

## 3. Plan audit (full and standard) — no code until it is clean

Run subagent **plan-auditor** with: "audit `kanban/in-progress/<story>.md`
(track: <track>)" and the brief above.

- `AUDIT: CLEAN` → continue.
- Problems → **stop.** Put them and the proposed fixes to the owner, in the
  form `AGENTS.md` "Talking to the owner" sets. Apply only what they approve
  (correcting the story with a dated note, kanban rule 8), then re-run the audit.
- Need a deeper opinion on one side? Run **architect** or **product-owner**
  alone, on that question only.

## 4. Contract (full — subagent **developer**)

Run subagent **developer** with: "contract step for
`kanban/in-progress/<story>.md`" plus the auditor's list of contract types. It
adds only the public surface the tests will be written against — command, query
and event records, handler and decide-function signatures, endpoint mappings —
bodies `throw new NotImplementedException()`, and runs the fast loop. Read its
report; commit: `<story>: contract`.

## 5. Red (full — subagent **qa**, author mode)

1. Run subagent **qa** with: "author `kanban/in-progress/<story>.md` — the
   contract is commit `<sha>`" plus the contract's type list.
2. Read its report: every new test fails on an assertion or
   `NotImplementedException`, none on compilation or setup (BDD on SQLite).
   Spot-check one or two by running them; send anything wrong back to **qa**.
3. Commit the tests only: `<story>: red tests`. Then
   `build/test-lock.sh lock <that sha>` and add `**Red commit:** <sha>` to the
   story (it goes in with the green work).

## 6. Green (full and standard — subagent **developer**)

Run subagent **developer** with: "green step for
`kanban/in-progress/<story>.md` — implement the work items until every test
passes", the files the audit named, and on a full story "the red tests are
locked at `<sha>`". It must not edit locked tests; if it reports one as wrong,
stop and ask the owner — only they approve `build/test-lock.sh unlock`.

The developer runs the **fast loop** only. Read its report and run
`build/test-lock.sh check` on a full story; do not re-run its checks — the full
gate runs once, in `/finish-story`.

## 7. Tests (tests-only — subagent **qa**, tests-only mode)

Run subagent **qa** with: "tests-only `kanban/in-progress/<story>.md`" and the
brief. If it reports a failing test that looks like a real bug, stop and put it
to the owner with its worked example; the fix is a new full-track story.

## 8. Hand over

Do not commit the green work unless the owner asks. Stay in the story's worktree;
never merge its branch into `master`. Report what is done, with
the fast-loop result, and suggest `/finish-story <story>`. Put any
`deferred-decisions.md` entry a subagent proposed to the owner, with its drafted
text; add only those they approve.
