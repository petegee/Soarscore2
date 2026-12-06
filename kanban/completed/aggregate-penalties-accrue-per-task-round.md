# Story — Count a task-round or competition penalty once per task-round, not once per competition

**Started:** 2026-12-06
**Red commit:** 007dfba9

**Raised:** 2026-11-17 (code review of `kanban/completed/f3b-seed-minimum-and-penalty-gaps.md`; not fixed there, per house rule 6)

## What

A class points penalty recorded at TaskRound or Competition scope is charged per
attempt, not once per competition. Accrual, the per-attempt cap and exclusion
groups are resolved separately for each competitor, task-round and flight number
named on the record. The deduction still comes off the final total, after the
drop.

## Why it matters

The Contest Director (`docs/users.md`) records each infringement and expects each
attempt to be charged; the Pilot expects the result the rules give.

- F3B: Sam touches an object in the safety area in round 4 and again in round 9
  (F3B.1.10 b, 300, one per attempt). Today he loses 300; the rules say 600.
  Object in round 4 and person in round 9: today 1000, rules 1300.
- F3B: a winch torn out in two rounds (F3B.1.7 f, 1000): today 1000, rules 2000.
- F3F: 8 safety-plane crossings in round 1 and 7 in round 4: today 1000, because
  the 1000 cap (F3F.1.10) is applied to the whole competition; per attempt 1500.
- NZ Class Q (NZ.7.8(p), (q)): object contact in rounds 1 and 3 deducts 100, not
  200; person in round 1 and object in round 3 deducts 300, not 400. This blocks
  the NZ Class Q seed story (owner: build this first).

## Before starting

- Premises (verified 2026-12-06 against `master` at `0fd14d22`; re-verify,
  kanban rule 8):
  - `ScoringService.GetAggregatePenalties` (`ScoringService.cs`) groups a
    competitor's declared aggregate penalties by infraction only, with no attempt
    coordinate; `PenaltyEngine.Accrue` therefore applies `OncePerAttempt`,
    `MaxDeduction` and exclusion once per competition.
  - `Penalty.TaskRound` is optional. `Competition.RecordPenalty` accepts both
    TaskRound and Competition scope without it, except for zeroing effects.
  - `RecordCompetitionPenalty` takes no flight number.
  - A task-round is not always one attempt: F3K, F5K and Class Q tasks fly
    several flights; F3B A and B allow further attempts (F3B.1.5); a re-flight
    may share the task-round.
  - The GliderScore replay and the literal-record steps record declared
    penalties without a task-round.
- Seeds whose totals can move: F3B, F3F, F3K (and both NZ F3K seeds), F3J, F5J
  (all three), F5K and NZ F5K NDC. Rules checked: F3B.1.7, F3B.1.10 b, F3F.1.10,
  F3J.2.4, F3K.4.3, NZ.7.8(q), (s), (dd)(iii)-(iv), general rules §6.
- No GliderScore ledger is expected to move: the only pilot with two penalty rows
  (`f3k-sample-comp`, pilot 56) replays on a `PerOccurrence` harness infraction.
- Cross-reference: NFR-1 (behaviour comes from effects, accrual and exclusion
  groups; no class branch). NFR-4 (a penalty may be recorded at any time against
  any drawn task-round, whether or not scores are in). The "task-round
  coordinate" entry in `kanban/deferred-decisions.md` is amended.
- Out of scope: flight- and entry-scope penalties; discretionary penalties;
  withdrawing a penalty; showing the task-round in the penalty list
  (`kanban/backlog/penalty-list-shows-task-round.md`); restricting scopes in
  other seeds (`kanban/backlog/final-score-penalties-refused-on-flights.md`); how
  running round totals show deductions; cross-exclusion between a flight-scope
  record and a round-scope record.

## Decisions (owner, 2026-12-06)

1. **A declared penalty with a points deduction must name a task-round**, at
   TaskRound and Competition scope alike; recording without one is refused.
   Disqualify-only and discretionary penalties need none.
2. **A TaskRound- or Competition-scope declared penalty may carry a flight
   number** (1 or more). It labels the attempt and is not checked against
   captured flights. Without one the task-round is one attempt. A re-flight
   flight with the same number as the original is not told apart. A flight number
   with no task-round is refused.
3. **Approved:** the glossary's Penalty entry, the class diagram and
   `docs/aggregate-roots.md` say a class points penalty names its round and may
   name the flight. No new concept.

Settled by the rules: the attempt key is the task-round, not the round, so the
tasks of a multi-task round are charged separately (F3B.1.10 b).

*Corrected 2026-12-06 after the plan audit, with the owner: decision 2's last
sentence, the refusal codes, two invariants and WI-5.*

*2026-12-06, finishing: with the owner's approval the locked tests were unlocked
to clear three inspection findings, add an over-cap F3F scenario and correct two
comments naming a removed method. No existing assertion changed.*

**Track:** full — it changes penalty scoring and what may be recorded.

## Test plan

- **Invariants:**
  - A competitor's aggregate deduction for declared penalties equals the sum, over
    each distinct attempt key (task-round plus flight number, an absent number
    being its own key), of that key's deduction resolved on its own.
  - Within one key, a `OncePerAttempt` penalty is charged once however many
    records it has.
  - Within one key, only the largest contribution in an exclusion group is
    charged, a tie going to the earlier-declared definition; a penalty suppressed
    in one key is still charged in another.
  - `MaxDeduction` caps each key separately.
  - A `PerOccurrence` penalty with no cap and no exclusion group costs points
    times records, however they are spread over keys.
  - TaskRound- and Competition-scope records with the same coordinates share a key.
  - Task-rounds of one round are different keys.
  - One competitor's records never change another's deduction.
  - The deduction does not depend on the order of recording.
  - The deduction is the same whether the named task-round is scored, unscored,
    annulled or dropped.
  - A competitor is disqualified exactly when they have a recorded declared
    penalty with a disqualify effect, whatever its task-round or flight number.
  - The discretionary deduction is the sum of the discretionary points, whatever
    their task-rounds.
  - Recording a declared penalty with a points deduction and no task-round is
    refused at either scope (`recordPenalty.deductionRequiresTaskRound`,
    `$.taskRound`) and appends nothing; a definition that also zeroes keeps the
    refusal `recordPenalty.zeroEffectRequiresTaskRound`. Scoring refuses such a
    record rather than guess its attempt (`score.deductionUnanchored`).
  - A flight number below 1 is refused (`recordPenalty.flightSequenceInvalid`,
    `$.flightSequence`).
  - A flight number with no task-round is refused
    (`recordPenalty.flightSequenceRequiresTaskRound`, `$.flightSequence`).
- **Scenarios** (`PenaltiesPerAttempt.feature`, `@penalty-per-attempt`):
  - Object contacts in two F3B rounds deduct 600
  - An object contact in one round and a person contact in another deduct 1300
  - An object contact in Duration and one in Distance of the same round deduct 600
  - A winch torn out in two rounds takes 2000 off the total
  - A points penalty recorded without a task-round is refused
  - Round penalties naming two different flights both charge
  - A person and an object contact naming the same flight deduct only the larger
- **Scenarios** (`PenaltyCap.feature`):
  - F3F crossings in two rounds are capped in each round separately

## Work items

- **WI-1** Resolve aggregate-stage accrual, cap and exclusion per attempt key in
  scoring, with a test that goes through competition scoring from recorded
  penalties, not hand-fed engine input.
- **WI-2** Refuse a declared points penalty with no task-round, at recording and
  at scoring.
- **WI-3** Let `/record-competition-penalty` take an optional flight number,
  record it, list it in the penalty list and the event log, and use it in the key.
- **WI-4** The GliderScore replay and the literal-record steps record each penalty
  row against its own task-round; existing tests that record roundless points
  penalties name one. No ledger changes.
- **WI-5** Reconcile the glossary Penalty entry, the class diagram,
  `docs/aggregate-roots.md` and the "task-round coordinate" entry in
  `kanban/deferred-decisions.md`. Update the integrators' guide entry for
  `/record-competition-penalty`, and the comments on `Penalty.TaskRound`,
  `Penalty.FlightSequence` and `CompetitionPenaltyView` that stop being true.

## Acceptance criteria

- Through the API on the F3B seed, object contacts recorded in rounds 4 and 9
  take 600 off the total; an object contact and a person contact in different
  rounds take 1300; two in one task-round take 300.
- On the F3F-shaped class, crossings over the cap in two rounds are capped in
  each.
- A scenario shows two tasks of one round charged separately.
- `/record-competition-penalty` for a points penalty with no task-round returns
  the refusal code and the penalty list is unchanged; a disqualification and a
  discretionary penalty without one are still accepted.
- Two object contacts in one task-round naming flights 1 and 3 take twice the
  deduction; the penalty list shows both flight numbers.
- Every GliderScore replay and parallel run passes with its ledger unchanged.
- The full gate passes, with store-backed and BDD suites on both stores.
