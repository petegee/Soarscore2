# Story — Apply single-penalty exclusion per flight attempt, not per Entry

**Raised:** 2026-10-27 (found while refining
`kanban/in-progress/rem_equal-penalties-in-an-exclusion-group-both-deducted.md`)

## What

The rules that collapse simultaneous safety infractions into one penalty are
worded per **flight attempt**: `F3K.4.3` "each flight attempt may only incur a
single penalty", `F3J.2.4 c` "for each attempt only one penalty", `NZ.7.8(q)`,
and `F3B.1.10 b` "maximum one penalty per attempt". The engine applies
exclusion and `OncePerAttempt` accrual per **Entry**:

- A recorded `Penalty` (`src/Soarscore.Domain/Shared.cs:41`) has a scope of
  `Flight` but no flight coordinate.
- `ScoringService.GetEntryPenalties` (`ScoringService.cs:789-793`) groups every
  Flight- and Entry-scoped penalty of an Entry by infraction type.
- `PenaltyEngine.Accrue` charges a `OncePerAttempt` definition once per
  Entry, whatever its occurrence count.

In a multi-attempt task (most F3K tasks), safety infractions on two
*different* attempts should cost one penalty each. Today they collapse to one:
the same infraction type twice costs 100 instead of 200, and two different
types in one exclusion group cost the larger one only. Within a single attempt
the collapse is correct.

## Why it matters

The Contest Director (`docs/users.md` §2) records a safety penalty on each
attempt it happened on and expects each attempt to be charged. Today a pilot
with infractions on several attempts in one task is under-penalised, which
can change places in F3K.

## Before starting

- Re-verify the premises against the tree (kanban rule 8).
- **New concept — stops the line (house rule 7).** Fixing this probably means
  recording which flight attempt a Flight-scoped penalty belongs to. That
  changes the `Penalty` record and the capture API, and needs the glossary
  ("Penalty") and the class diagram reconciled. Put it to the owner before
  refining.
- Ask the owner whether the GliderScore fixtures record per-attempt penalties,
  and how GliderScore charges two infractions on different attempts in one
  task. That is the parity witness.
- Check `OncePerAttempt` against every seed class that uses it: the name
  promises per-attempt behaviour the engine doesn't give.
