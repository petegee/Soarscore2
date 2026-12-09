---
name: finish-story
description: Finish an in-progress kanban story — run the full gate once, then the gates its track calls for (full - code reviewer and QA; standard - code reviewer; tests-only - QA), fix or record every finding, reconcile tech-debt and deferred decisions, unlock the tests and move the story to completed. Run only when the owner asks to finish or complete a story.
argument-hint: "<story file name or path>"
disable-model-invocation: true
---

# /finish-story

Load `kanban` for the board rules. Invoking this command is the owner's go-ahead
for the final commit named below; never push.

"Run subagent X" means the Agent tool with `subagent_type: X` in Claude Code, or
the subagent/task tool with agent `X` in opencode. Brief each one as the
`start-story` skill's "Briefing a subagent" section says.

## 0. Be on the story's branch

The story lives on `story/<story>` (cut by `/start-story`). Confirm
`git branch --show-current` names it before anything else; if not, switch to it,
and if no such branch exists stop and ask the owner. Never finish a story on
`master`.

## 1. The full gate — once

Run, and keep the output:

1. `dotnet build Soarscore.sln`
2. `SOARSCORE_TEST_STORE=postgres dotnet test --solution Soarscore.sln --filter "Category!=gliderscore|Tier=smoke"`
   (PostgreSQL storage tests included; this is the BDD run on PostgreSQL)
3. BDD on SQLite, the other store:
   `SOARSCORE_TEST_STORE=sqlite dotnet test --project tests/Soarscore.Acceptance.Tests/Soarscore.Acceptance.Tests.csproj --filter "Category!=gliderscore|Tier=smoke"`

   The filter keeps the GliderScore replay corpus to its smoke tier (one
   fixture per competition class, `Tier=smoke`). CI replays the whole corpus
   (`Category=gliderscore`) on both stores. Run it here too, on SQLite only
   (`--filter "Category=gliderscore"`), when the story is **corpus-affecting**
   — the story says so; see `product-owner`.
4. `dotnet format Soarscore.sln --verify-no-changes`
5. `build/check-inspections.sh`
6. `build/check-complexity.sh` and `build/check-duplication.sh` — the per-file
   ratchets; a file that got worse fails, and a deliberate rise is recorded with
   `--accept-regression <file>`, never by editing the baseline by hand. Once both
   pass, run `build/check-complexity.sh --update-baseline` and
   `build/check-duplication.sh --update-baseline` and commit the lowered
   baselines, so gains lock in
7. Full track: `build/test-lock.sh check`

A story touching the API, auth, an endpoint, a store adapter or configuration
also records "security checklist applied" (the code-reviewer's Security section).

Anything failing → fix it (or send it to **developer**) before the gates. Note
the commit the gate passed on; it is not re-run later unless the code changes,
and then only the checks the change touches.

## 2. Gates — by track, in parallel

Base ref: the parent of the story's `Start <story>` commit. Give each gate the
full-gate output, so none re-runs it.

| Track | Gates |
|---|---|
| full | **code-reviewer** (includes acceptance) + **qa** verify |
| standard | **code-reviewer** (includes acceptance) |
| tests-only | **qa** verify (includes acceptance) |

- subagent **code-reviewer**: "review `kanban/in-progress/<story>.md`, base `<ref>`"
- subagent **qa**: "verify `kanban/in-progress/<story>.md` (track: <track>), base `<ref>`"

If the story added an aggregate, event concept, port or project reference, also
run subagent **architect**: "review the diff from `<ref>`".

## 3. Every finding is fixed or recorded

Present the merged findings to the owner, most severe first, in the form
`AGENTS.md` "Talking to the owner" sets. Then, for each:

- **Fix now** — then re-run only the checks it affects.
- **Record** — out-of-scope work becomes a `kanban/backlog/` stub (house rule
  6); deferred debt becomes a `kanban/tech-debt.md` item (house rule 5).
- Anything needing a product or design decision → ask the owner; do not decide
  it yourself. That includes every `deferred-decisions.md` entry a subagent
  proposed: show the drafted text and add only those the owner approves.

Re-run a gate only if its fixes were substantial.

## 4. Close

1. Reconcile `kanban/tech-debt.md` (delete discharged items, add deferred ones)
   and `kanban/deferred-decisions.md` (add only the entries the owner approved; handle a
   decision this story took up the way the file's header says).
2. Full track: `build/test-lock.sh unlock`.
3. `git mv` the story to `kanban/completed/`, re-point every citation of the old
   path, and run `build/check-citations.sh` (must print nothing).
4. Commit the green work, the review fixes and the move together:
   `Complete <story>`, listing in the body the track, each gate's verdict and
   every recorded follow-up.
5. Leave the branch as it is: do not merge it into `master`, delete it or push
   it. Tell the owner it is ready to merge, naming `story/<story>`.
