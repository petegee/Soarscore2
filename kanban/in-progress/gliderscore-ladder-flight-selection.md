# Story — Ladder flight selection (target advances only when reached)

**Started:** 2026-11-18

**Raised:** 2026-11-18 (found while re-refining `kanban/backlog/f3k-gliderscore-variant-mapping.md`;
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
   `f3k-southern-fling` belongs to `kanban/backlog/f3k-gliderscore-variant-mapping.md`
   and `kanban/backlog/f3k-gliderscore-fixture-pairing.md`, which pick up
   this kind once it lands.
6. **Docs reconciled in this story, wording proposed to the owner first**
   (house rules 3, 4, 7): only `docs/soaring-domain-class-diagram.md` changes —
   a new `LadderFlights` class (wire name `ladder`) beside `ExactlyNInOrder`, the inheritance line,
   and the "Six kinds" comment and its table sentence brought to seven.
   `docs/aggregate-roots.md` already draws `FlightSelection` as the abstract
   type and names no subtypes, and the glossary names none, so neither changes;
   the kind is named in the diagram, as `exactlyN` is.

## Test plan
- **Invariants** (CsCheck properties over generated flight sequences):
  1. Credited rungs are exactly `startTarget, startTarget+step, …` in order,
     never skipped or repeated, and at most `count` of them.
  2. Score = sum of credited rungs = `c·start + step·c(c−1)/2` for `c` credited.
  3. Inserting a missed attempt anywhere never changes the score or the
     credited rungs (a miss never moves the target).
  4. Every credited flight's metric is `>=` its rung, and it is the FIRST flight
     after the previous credited one that reaches that rung.
  5. Overshoot never matters: raising a credited flight's metric above its rung
     leaves the score unchanged.
  6. When every flight reaches its rung, the result equals the `exactlyN`
     stand-in with the same targets.
  7. Flights after `count` rungs are credited are never selected.
  8. No flights, or no flight reaching `startTarget`, gives a zero credit
     result under the existing no-flights rules, never an exception.
  9. Pending (not yet captured) flights are skipped, never treated as misses
     (NFR-4 and the existing pending-flight rule).
  10. Core law: the selector contains no reference to a class or task code;
      an Architecture test already guards the Domain, and the kind is
      constructed only from class data.
- **Scenarios** (`Features/F3KLadderScoring.feature`, new):
  - A pilot reaches every rung and scores the full ladder
  - A missed attempt keeps the same target for the retry
  - A flight that overshoots its target credits only the target
  - Rungs stop being credited after seven reached targets
  - A round with no flight reaching 30 seconds scores zero
  - A flight still awaiting capture is not counted as a miss
  - A re-flight of a ladder round uses the same ladder

## Work items
- **WI-1** Add `LadderFlights` (`startTarget`, `step`, `count`) to the
  vocabulary and wire format (`ScoringVocabulary.cs`, seed JSON serialiser);
  reject non-positive `startTarget`, `step` or `count` at class adoption.
- **WI-2** Implement the selection in `FlightSelector` (credit = target, miss
  skipped, stop at `count`) and teach `WindowPlausibility` the new count.
- **WI-3** Contract, then QA writes the invariants and scenarios above red;
  green follows (full-track lifecycle).
- **WI-4** A throwaway seed task proves the round trip through seed JSON and
  adoption; no real class takes the kind in this story (Decision 5).
- **WI-5** Reconcile `docs/soaring-domain-class-diagram.md` (Decision 6),
  wording agreed with the owner first. Applied 2026-11-18 at refinement
  (class, inheritance line, "seven kinds"); the code still has to match it.

## Acceptance criteria
- Given `startTarget 30`, `step 15`, `count 7`, Sam's sequence 34, 41, 52, 58,
  71 scores 135 and shows credited rungs 30, 45, 60 through the task result.
- The same sequence with the 41 and 58 removed scores 135 (a miss changes
  nothing).
- Seven reached rungs score 525; an eighth reached flight adds nothing.
- All ten invariants hold as property tests; all seven scenarios pass on both
  stores.
- A class definition using `ladder` adopts and round-trips through seed JSON;
  one with a non-positive operand is refused at adoption.
- No file outside the kind's own model, its engine branch and the class
  diagram changes.
