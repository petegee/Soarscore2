---
name: whats-next
description: Suggest what to pick up next on the Soarscore board — scan kanban/backlog, tech-debt.md and deferred-decisions.md, then offer four ranked candidates with a plain overview and short what/why/how bullets so the owner can choose quickly. Use for "what's next", "what should I work on", "suggest the next story" or picking the next item.
argument-hint: "[optional focus: a user, risk, quick win, class or area]"
---

# What's next

Help the owner choose the next piece of work in a minute or two. This is a
read-only advisory pass: never edit, move, start or commit anything on the board.
`/start-story` starts a story; this skill only recommends one.

Load `kanban` for the board rules. Read `docs/users.md` for who each option
serves; reach for `fai-rules` only when a candidate turns on a rule.

## 1. Read the board

1. `ls kanban/in-progress/` — if a story is already there, lead with "finish or
   park that first" (kanban rule 3) and offer options only as what follows it.
2. `kanban/backlog/*.md` — skim every story's title, `## What`, `## Why it
   matters` and `## Before starting`; read the finalists in full. `smaller-items.md`
   is a holding list, not a story: use an item only inside an option already
   touching that file (its own rule).
3. `kanban/tech-debt.md` — separate debt that can corrupt a result or hide a
   regression from hygiene. Respect each entry's own "revisit only if…" clause.
4. `kanban/deferred-decisions.md` — read the contents table, then only the
   sections that could plausibly be due now. These are settled non-decisions,
   not work: offer one only when its stated trigger has arrived, and frame it as
   "reopen this decision", not a job.
5. `kanban/blocked/` and `kanban/completed/` — names only. Never offer a blocked
   story whose blocker still stands (verify the blocker in the file) or resurface
   completed work under a new name.

## 2. Verify the premise before recommending

Every story is a point-in-time claim (kanban rule 8). Re-check a finalist's
central premise against the tree — the `file:line`, the count, the "X does Y".
If it is false, either say the story needs re-scoping first or drop it. Never
repeat a stale claim as fact; a re-scope can itself be the quick-win option.

## 3. Choose four, for range

Pick four that give a real choice, one from each kind (merge or drop a kind when
the board genuinely has nothing):

- **Biggest user win** — a contest-day task the Organiser, Contest Director or
  Scorer cannot do today, or does with friction.
- **Biggest risk reduction** — debt or a missing witness that could let a wrong
  score, draw or audit trail through.
- **Quick win** — standard or tests-only work, or a stale-premise fix, finishable
  in one sitting.
- **Unblocker or decision now due** — a story several others cite, or a deferred
  decision whose trigger has arrived.

Prefer, in order: unblocks other stories; breaks a contest-day task; protects
results or the audit trail; can be finished soon; premise still true; a corpus
fixture can witness it. Use the owner's `argument-hint` focus to tilt the four
when they give one.

Do not offer: in-progress work as a candidate, a blocked story whose blocker
still stands, a settled decision with no trigger, `smaller-items` on its own, or
work the tree already does.

## 4. Write it for a fast decision

Lead with the recommendation, then the four options. Keep the whole answer
scannable in one screen.

```
**Start with <option> — <one-line reason>.** <One line of evidence: what you
checked and the signal that makes it first.>

Checked: <n> backlog stories, <n> debt items, <n> deferred decisions.
<nothing in progress | in progress: X — finish or park it first>.

### 1. <Imperative title> — <source path>
<One short paragraph: what it is in the users' words, and what changes on a
contest day. No jargon, no history, no file dump.>

- **What:** <one sentence.>
- **Why:** <one sentence — the user, rule or risk that makes it worth a turn.>
- **How:** <one sentence — track and rough size, then the first concrete step.>
- **Watch out:** <one sentence — the real unknown, dependency or decision, or
  "nothing beyond the usual gate".>
```

Repeat for 2–4, shortest-to-longest or best-to-least; say which. Rules for the
write-up:

- Every bullet is **one sentence**. No sub-bullets, no tables, no `file:line`
  dumps — one ref, restated in a few words.
- Use the glossary's terms and the four users' names, not internal shorthand.
- Say plainly when two options are close, when one is bigger than it looks, or
  when an option depends on another. Honesty beats a tidy ranking.
- Exactly four options. If the board cannot support four, say why and offer
  fewer rather than padding.

## 5. Close

End with one line: "Say the word and I'll start <option> with `/start-story
<path>`", or "this one needs your call first" when the recommendation is a
reopened decision.

If nothing on the board is worth a turn, say so — finish or park what is in
progress, write a missing story, or stop for the day are valid answers. Never
invent work to fill four slots.
