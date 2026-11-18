# Story — Ladder flight selection (target advances only when reached)

**Started:** 2026-11-18
**Red commit:** 7278ecb (unlocked by the owner at finish for four style-only inspection fixes and a comment trim; no assertion changed)

**Raised:** 2026-11-18 (found while re-refining `kanban/in-progress/f3k-gliderscore-variant-mapping.md`;
the owner decides whether it is wanted, see that story's open question 2)

## What

GliderScore's F3K task `D` ("Ladder, Not FAI") credits a flight only when it
reaches the current target: the first target is 30 s, each reached target adds
15 s, a miss credits nothing and the pilot retries the same target, with up to
seven credited flights in 10 minutes (`GlobalFunctions_MOD.vb` task table;
`Scoring_MOD.vb` `CalcRawScoreF3K`, `Case "D"`). The flight-selection
vocabulary has no kind that says "the target moves only when it is reached"
(`ExactlyNInOrder` pairs targets to slot positions and counts a miss).

## Why it matters

4 of the 25 scored NZ-master F3K comps use `D`, and two of the three F3K
fixtures (`f3k-sample-comp`, `f3k-southern-fling`) cannot draw until it exists.
The fixtures' present stand-in (`exactlyN` 7 in order, 30…120) scores the same
only when every entered flight reaches its rung.

Users (`docs/users.md`): the Scorer and Contest Director get GliderScore-matching
ladder scores; the Pilot sees which rungs they were credited.

## Before starting

- **Owner approval first.** This is a new concept: a model change plus glossary
  and class-diagram reconciliation (house rules 3, 4 and 7), so the owner is
  asked before refinement (worked example in the variant-mapping story's open
  question 2). Track will be **full**.
- Not a rulebook task: `docs/rules/f3k.md` and `docs/rules/nz/` do not mention
  it; label any seed use as GliderScore practice.
- Re-verify the GS arithmetic and the landing-distance/deduction slot quirk
  (slots 6 and 7 count as flight times in GS's `D`) before specifying.

## Re-verification (2026-11-18, GliderScore source at `gliderscore/GliderScore_Master/`)

Premises checked against `Scoring_MOD.vb` `CalcRawScoreF3K` `Case "D"` and the
`GlobalFunctions_MOD.vb` task table:

- **Confirmed** — first target 30 s; each target reached adds 15 s; a miss
  credits nothing and the same target stays; at most seven credited flights.
- **Correction (credit is the target, not the flight time)** — a reached target
  adds the TARGET to the score (`Points += TgtTime`), so a 50 s flight against
  a 45 s target credits 45. "Reaches" is `>=`.
- **Correction ("in 10 minutes")** — the 10 minutes is the working time only.
  `D` computes the total of times but never tests it; there is no
  total-time gate, unlike `O`/`U10`/`U15`.
- **Confirmed (slot quirk)** — `D` scans all seven slots, including `Landing`
  and `FlightScoreDeduction` (`ScrArr(5)`, `ScrArr(6)`), as flight times. That
  is a GliderScore capture-form artefact; Soarscore holds flights as a list with
  no such slots, so it is **not replicated** (Decision 3).
- **Corrected count of slots** — "unlimited flights" in the task name is
  limited in practice to seven attempts, because there are seven slots. The
  best possible score is 30+45+60+75+90+105+120 = **525**.
- **Other GliderScore copies agree** — `App_Code/ShowScores.vb:1247` (the
  web results page) has the identical `TgtTime` loop. `GliderScore_Master/Scoring.vb:1817`
  (the data-entry form) additionally refuses a flight over its SLOT's rung
  (slot 1 over 30 s, slot 2 over 45 s … slot 7 over 120 s) before scoring. That
  is capture-form validation tied to slot position, which is looser than the
  rung once a miss has shifted a retry into a later slot; it is not replicated (overshoot simply
  credits the target, Decision 2).
- The FAI seed's task `D` is "Two flights" (F3K.11.4) — an unrelated task; the
  ladder here is GliderScore practice, never a rulebook task.

## Decisions (owner, 2026-11-18)
**Track:** full — new scoring behaviour in flight selection (a selection kind
whose result depends on the order and outcome of earlier flights).

1. **New selection kind approved** (owner, 2026-11-18): a seventh
   `FlightSelection` subtype, working name `LadderFlights`. It walks the
   task's flights in sequence against a target that starts at `startTarget`
   and rises by `step` each time a flight reaches it. A flight that reaches
   the current target is selected and credits that target; a flight that does
   not is not selected and credits nothing; selection stops after `count`
   credited flights. Nothing about 30, 15 or 7 is in code — they are the
   class's operands, so the core law holds (NFR-1, NFR-2: adding the ladder
   changes no other class).
   *Worked example, Sam, 10 minutes:* 34 s (reaches 30, credits 30; target 45),
   41 s (misses 45, credits nothing), 52 s (reaches 45, credits 45; target 60),
   58 s (misses 60), 71 s (reaches 60, credits 60) → 135. The `exactlyN`
   stand-in pairs flights with rungs by position (30/45/60/75/90) and counts
   the misses: 30 + 41 + 52 + 58 + 71 = 252 against GliderScore's 135. The
   new kind gives 135.
2. **Credit is the target, as in GliderScore.** An overshoot adds nothing
   (same as the existing clamp-to-target behaviour of the targeted kinds).
3. **Slot 6/7 quirk not replicated; no total-time gate.** Landing distance and
   deduction are not flight times here. Where a GliderScore comp captured a
   `D` score into those slots, the fixture pairing story records it as a
   divergence; it is not modelled.
4. **Attempts are not capped by the kind.** The working time bounds attempts;
   `count` bounds credited rungs only. (GliderScore can hold only seven
   attempts, so no fixture exceeds it.)
5. **Scope ends at the model.** This story delivers the kind, its engine
   behaviour, wire format and seed round-trip. Putting `D` into the NZ F3K
   GliderScore seed class and un-sticking `f3k-sample-comp` and
   `f3k-southern-fling` belongs to `kanban/in-progress/f3k-gliderscore-variant-mapping.md`
   and `kanban/backlog/f3k-gliderscore-fixture-pairing.md`, which pick up
   this kind once it lands.
6. **Docs reconciled in this story, wording proposed to the owner first**
   (house rules 3, 4, 7): only `docs/soaring-domain-class-diagram.md` changes —
   a new `LadderFlights` class (wire name `ladder`) beside `ExactlyNInOrder`, the inheritance line,
   and the "Six kinds" comment and its table sentence brought to seven.
   `docs/aggregate-roots.md` already draws `FlightSelection` as the abstract
   type and names no subtypes, and the glossary names none, so neither changes;
   the kind is named in the diagram, as `exactlyN` is.

7. **A flight zeroed by the flight gate is a miss** (owner, 2026-11-18, plan
   audit). It credits nothing and the target stays. *Sam's 52 s flight against
   the 45 s target lands outside the field and is zeroed: the target stays at
   45 and Sam retries it.*
8. **Flying but reaching nothing is a Valid result of 0** (owner, 2026-11-18,
   plan audit), not NoResult — for the ladder only; the other six kinds'
   empty-selection behaviour is unchanged. *Sam flies 25, 28 and 20 s and never
   reaches 30: his round shows 0 with no selected flights. A 100-point landing
   penalty is an aggregate one: it comes off his total while the round still
   shows 0 (a raw penalty is floored at 0, so on a score of 0 it changes
   nothing). With no flights, or only flights awaiting capture, the result
   stays NoResult.*

## Test plan
Definitions for every invariant below. **Reaches:** a flight reaches the current
target when the metric the target clamp reads (the first metric-based score term,
as for `exactlyN`) is a number `>=` the target. A missing or non-number metric, or
a flight zeroed by the flight gate (Decision 7), is a miss. **Rung:** the credited
flight's clamped metric (its `MetricConsumed` on that term); selection records no
target assignments, and misses are not in the selection. Invariants 2, 5, 6 and 10
are stated for a task with one uncapped 1-point-per-unit rate term, no flight
gate and no rounding; their generators build exactly that task.

- **Invariants** (CsCheck properties over generated flight sequences):
  1. Credited rungs are exactly `startTarget, startTarget+step, …` in order,
     never skipped or repeated, and at most `count` of them.
  2. Score = sum of credited rungs = `c·start + step·c(c−1)/2` for `c` credited.
  3. Inserting a flight whose metric is below `startTarget`, at any position,
     never changes the score or the credited rungs (it is always a miss, so the
     property needs no model of the target in force); selected flights' sequence
     numbers may shift.
  4. Every credited flight reaches its rung, and it is the FIRST flight after the
     previous credited one that does.
  5. Overshoot never matters: raising a credited flight's metric above its rung
     leaves the score unchanged.
  6. When the i-th complete flight (counting from 0) reaches
     `startTarget + i·step` for every i below `count`, the result equals
     `ExactlyNInOrder { Count = count, TargetValues = [startTarget + i·step for
     i below count] }`: same raw score, same selected sequence numbers, same
     score per flight.
  7. Flights after `count` rungs are credited are never selected.
  8. With at least one complete flight and none reaching `startTarget`, the
     result is Valid, raw score 0, no selected flights. No flights, or only
     flights awaiting capture, stays NoResult. An aggregate penalty on such a
     round still comes off the total.
  9. Pending (not yet captured) flights are skipped, never treated as misses
     (NFR-4 and the existing pending-flight rule).
  10. Scale invariance (the core law's property check): multiplying
      `startTarget`, `step` and every flight's metric by the same `k > 0`
      multiplies the score by `k` and selects the same flights, so no 30, 15, 7
      or task code is hard-coded.
  11. A flight zeroed by the flight gate never moves the target and is never
      selected.
- **Scenarios** (`Features/ScoringALadderTask.feature`, new; runs on a test-only
  class, not a seed class):
  - A pilot reaches every rung and scores the full ladder
  - A missed attempt keeps the same target for the retry
  - A flight that overshoots its target credits only the target
  - Rungs stop being credited after seven reached targets
  - A round with no flight reaching 30 seconds scores zero and keeps its penalty
  - A flight zeroed by the flight gate does not move the target
  - A flight still awaiting capture is not counted as a miss
  - A re-flight of a ladder round uses the same ladder

## Work items
- **WI-1** Add `LadderFlights` (`startTarget`, `step`, `count`; wire name
  `ladder`) at each touchpoint the plan audit found:
  - `ScoringVocabulary.cs`: the record, its `JsonDerivedType`, the "Six kinds"
    comment; `Enumerations.cs` comment ("the six FlightSelection subtypes").
  - `tools/Soarscore.SeedData/Json.cs`: `JsonSerializable(typeof(LadderFlights))`.
  - `ClassDefinitionValidation.cs`: new adoption check 27 refuses a non-positive
    `startTarget`, `step` or `count`, and a ladder task with no metric-based
    score term.
- **WI-2** Implement the selection in `FlightSelector`: an arm in the
  `SelectFlights` switch (signature widened to read the target metric), a
  `LadderFlights` branch in `ApplyTargets` (selected flight i is clamped to
  `startTarget + i·step`), misses and gate-zeroed flights skipped, stop at
  `count`, and a Valid zero result when nothing is selected (Decision 8) —
  ladder only; the empty-selection NoResult rule is unchanged for the other six
  kinds, and the existing selection tests pass unchanged. `SelectFlights`
  receives the `ResolvedTask` (score terms and flight gate), so a gate-zeroed
  flight is a miss before it moves the target. In
  `WindowPlausibility`: the count in `IsPerLaunchWindow` and the ceiling in
  `CeilingOf` (`count·startTarget + step·count(count−1)/2`, 525 for 30/15/7).
- **WI-3** Contract, then QA writes the invariants and scenarios above red;
  green follows (full-track lifecycle). Tests also update
  `Comparator.cs` `TargetBearing` (`LadderFlights => true`) and the "every
  selection kind" generators in `MetricAbsenceSemanticsPropertyTests.cs` and
  `IsRecordedPredicatePropertyTests.cs`.
- **WI-4** A test-only class definition proves the round trip through
  `SoarscoreJson` and adoption validation; nothing is added to
  `tools/Soarscore.SeedData`'s catalogue (Decision 5).
- **WI-5** Reconcile `docs/soaring-domain-class-diagram.md` (Decision 6),
  wording agreed with the owner first. Applied 2026-11-18 at refinement
  (class, inheritance line, "seven kinds"); the code still has to match it.

## Acceptance criteria
- Given `startTarget 30`, `step 15`, `count 7`, Sam's sequence 34, 41, 52, 58,
  71 scores 135; through the task-round result query flights 1, 3 and 5 are
  selected with points 30, 45 and 60.
- The same sequence with the 41 and 58 removed scores 135 (a miss changes
  nothing).
- Seven reached rungs score 525; an eighth reached flight adds nothing.
- All eleven invariants hold as property tests; all eight scenarios pass on both
  stores.
- A test-only class using `ladder` adopts and round-trips through seed JSON;
  one with a non-positive operand or no metric-based score term is refused at
  adoption.
- No other class's seed JSON in `tools/Soarscore.SeedData/json/` changes, and no
  file outside the touchpoints named in WI-1 to WI-5 changes.
