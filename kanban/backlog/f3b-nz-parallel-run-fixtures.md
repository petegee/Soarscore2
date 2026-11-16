# Story — Add F3B competitions to the GliderScore corpus and parallel-run them against the F3B seed

**Raised:** 2026-11-16 (owner: raise confidence by parallel-running more
competition types, F3B first; the NZ master holds many F3B events)

**Refined:** 2026-11-16 (product-owner; premises re-verified against the tree
and a fresh read of the NZ master extraction). Several premises of the original
stub were false; they are corrected below and the scope changed with them.

## What

Add real F3B competitions from the NZ master to the GliderScore corpus and
replay each against its own GliderScore-mirrored class definition (parity).
Parallel-run the one competition the F3B seed (`20-f3b.json`) can draw
(`f3b-international`) and land its ledger. Afterwards `20-f3b.json` is a
witnessed seed: F3B's Duration, Distance and Speed scoring, per-task drop,
re-flight and penalty handling are checked against what GliderScore scored on the
day, and every difference is a named, rule-cited ledger cell.

Which competitions is Owner question 1.

## Why it matters

The **Organiser** and **Pilot** (`docs/users.md`) need to be able to say that
Soarscore would have given an F3B pilot the same score and place GliderScore
did, and to see exactly where and why it would not. Today that is unproven:
`20-f3b.json` is a seed with no witnessing fixture, and the only F3B competition
in the corpus registry (`f3b-international`) is skipped and has no fixture folder.
F3B is the one class with three tasks in every round, so a defect in Speed or
Distance scoring has nowhere to show up.

Worked example: in the F3B International (23 pilots, 8 full rounds) round 2
Speed, the fastest pilot of the one all-pilot group scores 1000 and everyone else
1000 x fastest time / own time. If Soarscore normalised or rounded differently
from GliderScore, every pilot's Speed score, and so every final place, could
move. With the parallel run the difference appears as named cells in a ledger
instead of a surprise on results day. Likewise F3B drops the lowest partial of
*each task* once more than five rounds are flown (`F3B.2.8`); GliderScore's drop
thresholds are unset for this comp (`Drop3AtRound`/`Drop4AtRound` = 99), so the
rule and GliderScore must disagree on totals, and the ledger should show by how
much.

## Premises re-verified 2026-11-16 (kanban rule 8)

Re-extracted from `gliderscore/NZContests.mdb` (168 competitions, 36 with GS
class F3B, 28 with at least one flown row) into a scratch directory; nothing was
written to the repo.

- **Counts:** the master has 36 F3B competitions; 28 have any flown score:
  comp 3 (the known `f3b-international`), comp 14 ("F3B Sample Comp", Speed only)
  and 26 NZ events. *Correction:* the NZ events have 6-19 pilots and **3-8 rounds**
  (comp 70 has 8 rounds, comp 154 has 6), not 1-5. Comp 3 has **9 rounds** (8 full
  plus a Speed-only round 9), not 6 scored rounds.
- **False premise: "every one flies all three tasks in each round".** Comp 14
  flies Speed only, comp 35 Distance only, comp 82 has no Speed rows, comp 70
  flies Distance in 4 of its 8 rounds, comp 154 flies Duration and Distance in 4 of
  6 rounds, and comp 3's round 9 is Speed only. Only part of the master is
  uniformly three-task.
- **Seven comps hold a draw and no scores** (every row `Updated = False`: comps 35,
  62, 82, 99, 123, 152 and 157). They look complete in a row count and prove
  nothing; comp 99 (15 pilots) is the only other one whose draw meets the F3B
  group minimums.
- **Re-flights and penalties are almost absent in the NZ events.** Only comp 3
  has `ReFlightNo > 0` rows (4, all in round 2 Distance group 6) and only comps 3
  (2), 34 (1) and 49 (2) have a penalty. No NZ event has more than five *full*
  rounds, so only comp 3 can show the per-task drop.
- **The three named candidates, vetted:**

  | Comp | Pilots x rounds | Flown / slots | Drop | Re-flight / make-up | Penalty | Verdict |
  |---|---|---|---|---|---|---|
  | 34 (2019 Series R1) | 12 x 5 | 137 / 174, ragged | none (5 rounds) | 2 make-up rows (Distance, R4 flown in R3 and R5) | one -300 Speed R1 | **Reject.** Distance R4 has a one-pilot group (the engine refuses groups under 2), two pilots absent from rounds, 79% flown |
  | 173 (Series 2) | 10 x 4 | 113 / 120 | none | none | none | **Parity candidate.** Cleanest NZ comp: 0 missing slots, 7 unflown slots, 1 flown zero |
  | 134 (NI Series 3) | 12 x 4 | 128 / 132 | none | one make-up (pilot 90 Duration R1 flown in R2) | none | **Parity candidate.** Two retired pilots (absent from later rounds), speed field 12 then 10 |

- **Where the F3B seed refuses a draw (new, decisive).** `20-f3b.json` sets
  group minimums 5 / 3 / 8 for Duration / Distance / Speed, all `Shall`
  (`SeedF3B.cs`; `F3B.1.8 b` says "must"). `prescribe-draw` refuses a smaller
  group with `prescribeDraw.groupBelowClassMinimum`
  (`Competition.cs` ~:1745-1760) and a field smaller than the minimum with
  `fieldTooSmall`. Of the 28 flown comps, **only comp 3 draws within the
  minimums**; every other flown NZ event flies Distance in pairs (minimum 3) and
  Duration in groups of 3-4 (minimum 5), and the 6-7 pilot events cannot meet the
  flat Task C minimum of 8. So **no NZ F3B event can be parallel-run against
  `20-f3b.json` today**; they can only be replayed in parity under their own
  authored definition. NZ practice contravenes `F3B.1.8 b`; `docs/rules/nz/` has
  no F3B rule, so there is no national exemption.
- **Multi-task replay does not work today; the refusal is in the harness, not
  the engine.** The registry's "unsupportedRoundComposition" reason is stale: that
  code (`Competition.cs` ~:1838, ~:1859) fires only for a multi-task
  catalogue-choice phase or a fixed-sequence phase whose declared task count
  differs from `TasksPerRound`; F3B passes. Multi-task draws and prescriptions
  shipped in `kanban/completed/ss_multi-task-round-draws.md`. But the replay
  harness takes `TaskRounds.Single()` and task-round ordinal 1
  (`ReplayDriver.cs` ~:711-720, :820, :845, :857), has no Distance or Speed
  capture map, and the comparator throws on more than one `TaskNo`
  (`Comparator.cs` ~:311-316). The harness work is its own story:
  `kanban/backlog/gliderscore-multi-task-replay.md`. **This story depends on it.**
- **Landing in the NZ events is tape readings, not metres.** Their Duration
  `Landing` is GliderScore scheme 12 ("F3B Enter Points", a fused table:
  readings 91-99 are the F3J side pre-composed). Example comp 34: reading 98
  scores 100, 93 scores 95. The tape catalogue already has `tape-nz-f3j-side`,
  which refines `20-f3b`'s landing table, so a parity or parallel mapping is
  registry data (`replay.parallelRun.landingInstrument`), no new code. Comp 3
  uses scheme 1 (metres, the FAI 15 m table), identical to the seed's table.
- **F3B International (comp 3) data facts:** 23 pilots, 579 rows, every flown row
  scored; Duration in groups [5,6,6,6], Distance [3,4,4,4,4,4], Speed one group of
  23 (all within the seed minimums); teams (UseTeams, six teams, NbrForTeamScore
  3, so `expected-teams.json` is needed); 4 re-flight rows (the whole of
  Distance group 6 flew again in round 2); two -300 penalties (pilot 70 Speed
  R4, pilot 37 Duration R4); Speed has two timekeepers (GliderScore's raw is the
  mean of two times to 2 places, half-up; 123 of 207 Speed rows) and 84 flown Speed
  rows with time 0; 30 Duration flights exceed 600 s, so the decay arm is exercised.
- **Task C starting order not modelled** (`kanban/deferred-decisions.md`,
  "Multi-task rounds (F3B)") does not block this: a replay prescribes the
  realised draw and list order is the flying order. The same entry's "three
  meetings" consequence is a draw-time matter, not a scoring one.
- **Rules (`fai-rules`, `docs/rules/f3b.md`):** partials `F3B.2.6` (A, B higher
  better, C inverted), round total `F3B.2.7` = A + B + C, drop `F3B.2.8` (lowest
  partial of each task with more than five results, when more than five rounds
  are flown), re-flights `F3B.1.5 e`, minimums `F3B.1.8 b`, annulled single-valid
  group `F3B.1.8 c`. No NZ F3B rule exists (`docs/rules/nz/` checked).
- **Conflicts and gaps flagged, none reconciled silently:**
  1. The NZ events' group sizes contravene `F3B.1.8 b`, so they cannot run
     against the seed (Owner question 1).
  2. The seed's flat Task C minimum of 8 cannot express "eight competitors *or
     all competitors*" (`F3B.1.8 b`); and it declares two of the eight F3B
     penalties, so the -300 on pilot 37's Duration flight has no infraction to map
     to. Both go to `kanban/backlog/f3b-seed-minimum-and-penalty-gaps.md`; the
     penalty one gates the comp 3 parallel run (Owner question 3).
  3. `kanban/backlog/unify-gliderscore-comparators.md` edits the same comparator
     files as the harness story; sequence them.
  4. `users.md`, the NFRs and the glossary say nothing that conflicts. NFR-4 (no
     imposed ordering) is respected: placeholder rows replay as unflown, never as
     flown zeros.

## Decisions (owner, 2026-11-16)

1. **An undersized group warns; it is never refused (owner, 2026-11-16).** In NZ
   events do not always fly the minimum group size, for practical reasons, and
   matching GliderScore's results matters more than enforcing the minimum. So the
   F3B seed's group minimums are SHOULD-level: a group below the minimum is
   scheduled with a recorded warning (the existing `MinEnforcement.Should`
   mechanism, `kanban/completed/should-level-minima-warn-dont-refuse.md`), not
   refused. Notes: `F3B.1.8 b` says "must", so this deliberately runs the engine
   looser than the FAI rulebook (`docs/rules/` is untouched); the warning stays in
   the event log so the breach is visible. The floor of two pilots per group
   stays, because one pilot cannot group-score. Effect: the NZ events no longer
   fail `groupBelowClassMinimum`, so they become parallel-run candidates; the class
   data change is carried by `kanban/backlog/f3b-seed-minimum-and-penalty-gaps.md`.
   Owner question 1 and the premises that said "only comp 3 can be parallel-run"
   must be re-vetted at the next refine against this decision.

**Track:** standard. It adds fixture folders, registry entries and ledgers and
changes no `src/` behaviour, but ledger triage needs judgement, so it keeps the
plan audit. If the first parallel run exposes an engine defect, that fix is a
new **full** story (house rule 6), not a change here.

## Owner questions (open; recommendation given, nothing decided)

1. **Which competitions go into the corpus?** Only the F3B International can be
   parallel-run against the F3B seed, because every NZ club event draws smaller
   groups than `F3B.1.8 b` allows. Take comp 173: Distance is flown in pairs of 2
   (rule minimum 3) and Duration in 3-4 (minimum 5); the seed refuses to accept
   that draw, so there is no seed run to compare.
   - **Option A (recommended):** three fixtures. `f3b-international` (parity and
     parallel run against `20-f3b`: drop, re-flight, two penalties, teams, a
     23-pilot field) plus NZ comps 173 and 134 in **parity only** (they prove the
     Duration/Distance/Speed readings and the tape landings on real NZ data; their
     seed pairing is recorded as refused with the new reason "draw below the F3B
     group minimum"). Comp 34 is rejected (a one-pilot group).
   - **Option B:** `f3b-international` only. Fastest; but all NZ-run data (tape
     landings 91-99, retirements, make-up flights) stays unwitnessed.
   - Superseded by Decision 1: the seed's minimums now warn, so comps 173 and 134
     can also be parallel-run. Re-vet which of them to run in parallel at the next
     refine (the 'parity only' wording above predates the decision).
2. **What about round 9 of the F3B International, which only flew Speed?** The
   engine draws every F3B round as all three tasks, so round 9 cannot be drawn as
   it was flown. **Option A (recommended):** curate rounds 1-8 only and say so in
   the fixture's provenance; the oracle is GliderScore's per-cell values for
   rounds 1-8, and the per-task drop then acts on 8 / 8 / 8 results. **Option B:**
   keep round 9 by letting a round fly fewer tasks: a new domain concept, so it
   stops until the owner approves it. Example: round 9's 23 Speed rows are left
   out of the fixture by A; B would score them as a ninth Speed result.
3. **How are the two -300 penalties mapped in the parallel run?** GliderScore
   stores only the amount. Pilot 70's round 4 Speed -300 fits the seed's
   `safetyPlaneCrossing`; pilot 37's round 4 Duration -300 fits no infraction the
   seed declares (contact with an object, `F3B.1.10 b`, is also -300). **Option A
   (recommended):** do the small class-data story first
   (`kanban/backlog/f3b-seed-minimum-and-penalty-gaps.md`, item 2), then map Speed
   -300 to `safetyPlaneCrossing` and Duration -300 to the contact infraction; a
   mapping by task is an assumption, but both deduct 300 from the final total, so it
   cannot change a score or place. **Option B:** land the parity run now and park
   the comp 3 parallel run until the seed has the infraction. The harness stub
   also holds two open owner questions (Speed's two timekeepers; the in-place
   whole-group re-flight), both needed here.

## Test plan

Named invariants (each is a statement the replay and the ledger must satisfy):

- **INV-1 Draw round-trip.** For every round and every task-round, each flying
  pilot appears in exactly one group, and group membership and order equal the
  fixture rows (`SeqNo`).
- **INV-2 Parity exactness.** Every raw and normalised cell, and the final
  ranking, of every fixture equals GliderScore's stored value except the cells
  listed in its `divergences.json`; the ledger holds exactly the pinned
  `ledgerSize`, each entry witnessed by a computed difference and none
  unwitnessed.
- **INV-3 Partial scores (`F3B.2.6`).** In every non-annulled group of every
  task-round the group winner's normalised score is 1000, Duration and Distance
  others are 1000 x own / winner, Speed others are 1000 x winner time / own time.
- **INV-4 Round total (`F3B.2.7`).** A pilot's round total equals partial A plus
  partial B plus partial C.
- **INV-5 Per-task drop (`F3B.2.8`).** With more than five complete rounds, for
  each task independently, exactly one lowest partial is omitted from the sum
  (when that task has more than five results); at five or fewer rounds none is.
  Under the seed, F3B International's rounds 1-8 drop one partial per task; under
  GliderScore's own definition (thresholds 99) none is dropped.
- **INV-6 Speed validity.** A flown Speed row with time 0 never sets the group
  winner and scores 0 (`validWhen` requires a positive course time).
- **INV-7 Landing.** A Duration landing reading maps to the bonus the class table
  gives; reading 0 (off tape) scores 0; the bonus is forfeited above 630 s.
- **INV-8 Penalty placement.** Each penalty row subtracts its amount from the
  pilot's final total after drops and before ranking; the place is computed
  after.
- **INV-9 Absent-not-zero (NFR-4).** A placeholder slot (`Updated = False`)
  contributes no flown flight; a retired pilot's missing slots do not become
  zero scores.
- **INV-10 Team grain.** Team standings equal `expected-teams.json` (`NbrForTeamScore`
  3: a team's three best pilots).
- **INV-11 Ledger exactness (parallel run).** The computed difference set equals
  the declared `parallel-run/20-f3b.json` ledger exactly, in both directions, and
  its size equals the pinned `ledgerSize`.

Predicted ledger content for the comp 3 parallel run (to be **re-measured**;
nothing is pre-ledgered, entries land only after human triage):

- per-task drop moves totals, and possibly places, against GliderScore's none
  (rule `F3B.2.8` in words: "lowest partial of each task omitted when more than
  five rounds are flown");
- the normalised rounding grid: GliderScore rounds Duration and Distance to 1
  decimal half-up and Speed to 2 (for example 17/32 -> 531.3; Speed 623.56) while
  the seed applies none (`F3B.2.6` states no precision), a structured cell block
  like the F5J pairs'; the final ranking grain may or may not shift;
- the in-place round 2 Distance re-flight (`F3B.1.5 e`: entitled pilots' repetition
  is official, others keep the better), if GliderScore differs;
- Speed raw, if the capture choice (harness stub question 1) leaves a half-up
  mean difference.

Scenarios: none hand-written. The replay tests appear on their own from the
registry (`Category=gliderscore`, `GliderscoreReplayTests`), named
`f3b-international / parity`, `f3b-international / parallel-run / 20-f3b`,
and, under Option A, `f3b-nz-series-2 / parity` and `f3b-nz-ni-series-3 / parity`.

## Work items

Blocked until `kanban/backlog/gliderscore-multi-task-replay.md` has landed and
Owner questions 1-3 are answered. Slug names for the two NZ fixtures are provisional.

- **WI-1 Curate `f3b-international`.** Slice comp 3 from the master following
  `tests/GliderscoreFixtures/extract/README.md` "Adding a fixture" (extract, six
  JSON files, `validate.py` green), rounds 1-8 per question 2, with the shared
  extraction's redaction rules; no master data committed beyond the slice.
- **WI-2 Author `f3b-international/class-definition.json` by hand** (three tasks,
  GS-mirrored: points basis with landing inside the Duration raw, scheme 1 table,
  Distance legs, Speed inverted, no drop because thresholds are 99), then the
  oracle files: `expected-scores.json`, `expected-result.json` (`ladder.py`), and
  `expected-teams.json` (Nbr 3).
- **WI-3 Parity run and ledger.** Register the entry (`status active`, parity mode,
  `ledgerSize` pin), triage every difference (importer bug, engine defect, or
  intentional divergence), write `divergences.json`; fix or file the first two.
- **WI-4 Parallel run against `20-f3b`.** Registry `parallel-run` mode, `expect` per
  grain, the replay bindings (`minNewGroup` has no default and is bound from the
  comp's smallest re-flight group; `minRounds` takes its default), the penalty
  mapping (question 3), the pair's `parallel-run/20-f3b.json` ledger with each
  entry citing its rule in words, `ledgerSize` pin, `seedPairing` status `done`.
- **WI-5 NZ parity fixtures (Option A only).** Curate comps 173 and 134 the same
  way, with the `tape-nz-f3j-side` landing mapping and, for comp 134, the
  prescription-only slot for pilot 90's absent Duration slot; seed pairing recorded
  as `refused` under a new runnability gate for a draw below the F3B group minimum
  (cite `rule F3B.1.8 b` and `refusal prescribeDraw.groupBelowClassMinimum`).
- **WI-6 Retire the stale skip.** Replace the `f3b-international` row's
  multi-task refusal text in the registry, `index.md` and
  `extract/templates/`, add the new gate to the mapping-table vocabulary, update
  the `seeds` section for `20-f3b.json`, and refresh generated files with
  `python3 extract/corpus.py regen`.
- **WI-7 Gate.** Run the store-backed and BDD suites on both stores
  (`SOARSCORE_TEST_STORE=postgres` and `sqlite`), `corpus.py regen --check`,
  `validate.py --registry`, build, `dotnet format --verify-no-changes` and
  `build/check-inspections.sh`.

## Acceptance criteria

- `f3b-international / parity` and `f3b-international / parallel-run / 20-f3b`
  pass on the PostgreSQL and SQLite runs, each with a pinned non-negative
  `ledgerSize` that the harness verifies (a perturbed ledger fails the run
  naming the slug, grain and cell).
- Under Option A, `f3b-nz-series-2 / parity` and `f3b-nz-ni-series-3 / parity` pass
  on both stores, and their seed pairings read `refused` with the new reason.
- `20-f3b.json` no longer reads "uncovered" in `parallel-run-mapping.md` and the
  registry `seeds` section; the `f3b-international` row no longer cites
  `unsupportedRoundComposition`.
- Every ledger entry cites its rule (`F3B.2.8`, `F3B.2.6`, `F3B.1.5 e` ...) and says
  the rule in words; no entry is pre-written before triage.
- The comp 3 parallel-run ledger shows the per-task drop result: for each task,
  which pilots' totals and places moved against GliderScore, or an empty
  difference if none did.
- `python3 extract/corpus.py regen --check` and `validate.py --registry` are
  clean; all new tests carry `Category=gliderscore`; no NZ master file is
  committed beyond the curated slices.
