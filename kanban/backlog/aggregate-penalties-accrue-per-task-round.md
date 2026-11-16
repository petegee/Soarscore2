# Story — Count a task-round or competition penalty once per task-round, not once per competition

**Raised:** 2026-11-17 (code review of `kanban/completed/f3b-seed-minimum-and-penalty-gaps.md`; not fixed there, per house rule 6)

## What

A penalty recorded at TaskRound or Competition scope is folded into one tally per
competitor: `GetAggregatePenalties` (`src/Soarscore.Domain/Scoring/ScoringService.cs`)
groups by infraction type and always gives the record no attempt coordinate
(`FlightSequence = null`). `PenaltyEngine.Accrue` then treats the whole competition as
one attempt, so a once-per-attempt penalty is charged once for the whole competition,
and an exclusion group is resolved once for the whole competition.

The record already carries the task-round it was made in. Accrual and exclusion
should be keyed on that task-round, so each task-round is its own attempt.

## Why it matters

Worked example, F3B 14-round day. Sam touches an object in the safety area in round 4
and again in round 9 (`safetyAreaObjectContact`, 300 each, F3B.1.10 b: at most one
per attempt, so two attempts). Today he loses 300; the rules say 600. A contact with
an object in round 4 and with a person in round 9 loses 1000; the rules say 1300.
Two winches torn out (F3B.1.7 f, 1000 each, every event counts) lose 1000; the rules
say 2000. The existing `safetyPlaneCrossing` row has the same problem, and so does any
other class that records an `OncePerAttempt` or exclusion-grouped penalty at these
scopes.

Until this lands, the parallel run of F3B comp 3 matches GliderScore only while no
pilot has two of the same infraction.

## Open question for the owner

A Competition-scoped record with no task-round has no attempt to attach to. Either
require a task-round on every aggregate-scope penalty, or keep treating a record
without one as a single attempt. The product owner should put it to the owner with a
worked example.

## Before starting

- Track: full (scoring behaviour). Other classes' competition totals can move: check
  F3F, F3K and the NZ classes against their rule docs.
- `INV_6_the_engine_charges_contacts_recorded_on_different_attempts_each` in
  `tests/Soarscore.Domain.Tests/F3BSeedMinimumAndPenaltyTests.cs` only proves the
  engine contract with hand-fed attempt numbers; the new story adds the
  `ScoringService`-level test that production never supplied.
