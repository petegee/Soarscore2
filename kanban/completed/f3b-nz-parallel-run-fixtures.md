# Story — Add F3B competitions to the GliderScore corpus and parallel-run them against the F3B seed

**Started:** 2026-11-17

**Raised:** 2026-11-16 (owner: raise confidence by parallel-running more
competition types, F3B first; the NZ master holds many F3B events)

**Refined:** 2026-11-16 (product-owner; premises re-verified against the tree
and a fresh read of the NZ master extraction).

**Re-refined:** 2026-11-16 (product-owner, after the owner's Decisions 1-4 below
and the two decisions in `kanban/completed/gliderscore-multi-task-replay.md`;
comps 173 and 134 re-vetted against Decision 1 with a scratch extraction of the
master, nothing written to the repo).

**Correction 2026-11-17 (plan audit, owner-approved):** both dependency stories
have landed (`kanban/completed/f3b-seed-minimum-and-penalty-gaps.md`,
`kanban/completed/gliderscore-multi-task-replay.md`) and the comparator-unify
story was not taken, so the stale "not yet landed" text is rewritten. Decision 4
names `safetyAreaObjectContact`. New Decisions 5 (who was entitled to the comp 3
re-flight) and 6 (no discards check for comp 3's parallel run). New WI-3a adds
the two harness additions the plan assumed (a penalty-to-infraction map and a
pinned warning count). WI-1, WI-2, WI-3, WI-5, INV-6, INV-9, INV-14 and
acceptance criteria 2 and 5 are corrected as the audit found.

**Correction 2026-11-18 (finish-story review, owner-approved):** comp 3 flew
only five full rounds plus Duration and Speed of round 6 (Distance of round 6 and
every task of rounds 7 and 8 are all zero), so the seed's per-task drop removes only
zeros and moves no total or place. The four ranking swaps and the team 1/8 swap in
the parallel run are GliderScore's stale stored cells, not the drop; no fixture
witnesses a non-zero per-task drop. The ledger values and sizes are unchanged; the
ledger's causes, rule text and provenance are rewritten, ten Duration and Speed
cells move from the Speed ripple entry to the rounding-grid entry (counts 191 and
70), and Decision 3, Decision 6, INV-5, INV-7, INV-9, INV-10, WI-1 and acceptance
criterion 5 are corrected. The 630 s forfeit and the non-zero drop go to
`kanban/tech-debt.md`.

## What

Add three real F3B competitions from the NZ master to the GliderScore corpus and,
for each, run two checks:

- **parity**: replay it against its own GliderScore-mirrored class definition;
- **parallel run**: replay it against the F3B seed (`20-f3b.json`) and land the
  ledger of every difference.

The three are `f3b-international` (NZ master comp 3, rounds 1-8), and NZ comps 173
("F3B Series 2") and 134 ("NI Series 3"). Afterwards `20-f3b.json` is a witnessed
seed: F3B's Duration, Distance and Speed scoring, per-task drop, re-flight and
penalty handling are checked against what GliderScore scored on the day, and every
difference is a named, rule-cited ledger cell. The NZ events draw smaller groups
than `F3B.1.8 b` allows, so the parallel run also witnesses the owner's decision
that an undersized group warns and is never refused (Decision 1).

## Why it matters

The **Organiser** and **Pilot** (`docs/users.md`) need to be able to say that
Soarscore would have given an F3B pilot the same score and place GliderScore
did, and to see exactly where and why it would not. Today that is unproven:
`20-f3b.json` is a seed with no witnessing fixture, and the only F3B competition
in the corpus registry (`f3b-international`) is skipped and has no fixture folder.
F3B is the one class with three tasks in every round, so a defect in Speed or
Distance scoring has nowhere to show up.

Worked example: in the F3B International (23 pilots, 5 full rounds plus Duration and Speed of round 6) round 2
Speed, the fastest pilot of the one all-pilot group scores 1000 and everyone else
1000 x fastest time / own time. If Soarscore normalised or rounded differently
from GliderScore, every pilot's Speed score, and so every final place, could
move. With the parallel run the difference appears as named cells in a ledger
instead of a surprise on results day. Likewise F3B drops the lowest partial of
*each task* once more than five rounds are flown (`F3B.2.8`); GliderScore's stored
`Drop1AtRound` for this comp is 6, so it drops one partial per task from round 6,
the same rule (corrected 2026-11-17: measured at implementation, not 99). The
fixture's own oracle is undropped because the harness cannot yet name per-task
discards. Corrected 2026-11-18: comp 3 flew only five full rounds plus Duration and
Speed of round 6, so the drop removes only zeros and moves nothing; this story
witnesses no non-zero per-task drop.

A second example, from the NZ events: in "F3B Series 2" (10 pilots) Distance is
flown in five pairs. The rulebook wants groups of 3 or more; the club flew pairs
and GliderScore scored them. Soarscore must schedule those pairs with a recorded
warning and give the same scores, not refuse the round.

## Premises re-verified 2026-11-16 (kanban rule 8)

Re-extracted from `gliderscore/NZContests.mdb` (168 competitions, 36 with GS
class F3B, 28 with at least one flown row) into a scratch directory; nothing was
written to the repo.

- **Counts:** the master has 36 F3B competitions; 28 have any flown score:
  comp 3 (the known `f3b-international`), comp 14 ("F3B Sample Comp", Speed only)
  and 26 NZ events. The NZ events have 6-19 pilots and **3-8 rounds**. Comp 3 has
  **9 rounds** (rounds 1-8 curated; 5 full rounds plus Duration and Speed of round 6,
  Distance of round 6 and every task of rounds 7 and 8 all zero; round 9 Speed only).
- **Not every comp flies all three tasks in each round.** Comp 14 flies Speed
  only, comp 35 Distance only, comp 82 has no Speed rows, comp 70 flies Distance
  in 4 of its 8 rounds, comp 154 flies Duration and Distance in 4 of 6 rounds, and
  comp 3's round 9 is Speed only.
- **Seven comps hold a draw and no scores** (every row `Updated = False`: comps 35,
  62, 82, 99, 123, 152 and 157); they prove nothing.
- **Re-flights and penalties are almost absent in the NZ events.** Only comp 3
  has `ReFlightNo > 0` rows (4, all in round 2 Distance group 6) and only comps 3
  (2), 34 (1) and 49 (2) have a penalty. No NZ event has more than five *full*
  rounds, so only comp 3 can show the per-task drop.
- **Group sizes below the F3B minimums (corrected 2026-11-17).** `20-f3b.json`
  sets group minimums 5 / 3 / 8 for Duration / Distance / Speed, now all
  `MinEnforcement.Should` (`SeedF3B.cs`, landed in
  `kanban/completed/f3b-seed-minimum-and-penalty-gaps.md`), so `prescribe-draw`
  schedules a smaller group with a recorded `PhaseDrawn` warning. The floor of two
  pilots per group (`prescribeDraw.groupTooSmall`, `Competition.cs` ~:1724) is
  generic and stays. The earlier premise that "only comp 3 can be parallel-run" is
  withdrawn.
- **Multi-task replay (landed).** The registry's "unsupportedRoundComposition"
  reason was stale: that code fires only for a multi-task catalogue-choice phase or
  a fixed-sequence phase whose declared task count differs from `TasksPerRound`;
  F3B passes. The harness now replays multi-task rounds in parity and in parallel
  run (`kanban/completed/gliderscore-multi-task-replay.md`).
- **Landing in the NZ events is tape readings, not metres.** Their Duration
  `Landing` is GliderScore scheme 12 ("F3B Enter Points", a fused table: readings
  30-90 in steps of 5 score their own value, 91-95 score 95, 96-100 score 100).
  The right instrument is **`tape-nz-f3j-side`** (the F3J-graduated side,
  `SeedTapeNzF3JSide.cs`), which declares in its header that its boundaries refine
  `20-f3b`'s landing table; its readings 91-100 and 30-90 reproduce scheme 12 row
  for row. (`tape-nz-f3b-side` cannot take readings 91-99 and is not the one.) The
  mapping is registry data, `replay.parallelRun.landingInstrument`, exactly as
  `f5j-christchurch-2019` and `f5j-nz-south-island` already do; no new code. Comp 3
  uses scheme 1 (metres, the FAI 15 m table), identical to the seed's table, and
  needs no tape.
- **F3B International (comp 3) data facts:** 23 pilots, 579 rows, every row
  `Updated = True` (Distance of round 6 and rounds 7 and 8 are all zero); Duration in groups [5,6,6,6], Distance [3,4,4,4,4,4], Speed one group of
  23 (all within the seed minimums, so Decision 1 does not touch it); teams
  (UseTeams, six teams, NbrForTeamScore 3, so `expected-teams.json` is needed); 4
  re-flight rows (the whole of Distance group 6 flew again in round 2); two -300
  penalties (pilot 70 Speed R4, pilot 37 Duration R4); Speed has two timekeepers
  and 61 Speed rows with no positive time (both timers zero), which replay
  flight-less (INV-6); 30 Duration flights
  exceed 600 s, so the decay arm is exercised.
- **Task C starting order not modelled** (`kanban/deferred-decisions.md`,
  "Multi-task rounds (F3B)") does not block this: a replay prescribes the
  realised draw and list order is the flying order.
- **Rules (`fai-rules`, `docs/rules/f3b.md`):** partials `F3B.2.6` (A, B higher
  better, C inverted), round total `F3B.2.7` = A + B + C, drop `F3B.2.8` (lowest
  partial of each task with more than five results, when more than five rounds
  are flown), re-flights `F3B.1.5 e`, minimums `F3B.1.8 b`, annulled single-valid
  group `F3B.1.8 c`. No NZ F3B rule exists (`docs/rules/nz/` checked).

### The NZ candidates vetted against Decision 1 (re-vetted 2026-11-16)

| Comp | Pilots x rounds | Verdict | Why |
|---|---|---|---|
| 3 (F3B International) | 23 x 8 (rounds 1-8) | **Parity + parallel run** | Within the minimums; needs the penalty mapping (Decision 4, via WI-3a) and `expected-teams.json` |
| 173 (Series 2) | 10 x 4 | **Parity + parallel run** | Complete: 120 rows, 10 pilots in every task-round, no re-flight, make-up, retirement or penalty |
| 134 (NI Series 3) | 12 x 4 | **Parity + parallel run** | Needs the make-up and retirement handling listed below, both with precedent |
| 34 (2019 Series R1) | 12 x 5 | **Reject** (unchanged) | Distance R4 has a one-pilot group (below the two-pilot floor), 2 pilots absent from rounds, 79% flown; the floor is not waived |

What the two NZ comps look like against `20-f3b.json` (measured 2026-11-16):

- **Group minimums become warnings.** Comp 173: Duration groups of 3-4 (all 12
  below 5) and 20 Distance pairs (all below 3) warn; Speed is one group of 10 (at
  least the 8 minimum, no warning). Comp 134: Duration 4/4/3, 4/5/4, 4/3/3, 4/3/3
  (11 of 12 groups below 5; the round 2 group of 5 includes the make-up pilot)
  and 22 Distance pairs warn; Speed is one group of 12, 12, 10, 10 (no warning).
  So about 32 and 33 `PhaseDrawn.Warnings` are predicted, to be **re-measured**.
  No group is below the two-pilot floor, so none is refused.
- **Penalties: none** in 173 or 134.
- **Two-pilot floor and annulment (`F3B.1.8 c`).** No group in either comp has
  fewer than two non-zero results, so no group is annulled.
- **Speed timekeepers:** one in both, so the two-timer averaging decision does not
  arise.
- **Duration landing readings:** 173 uses 70-100, 134 uses 50-100 (including 91-98),
  all on `tape-nz-f3j-side`; the decay arm is exercised (2 flights over 600 s in 173,
  3 in 134); the 630 s landing forfeit is not exercised (no flight over 630 s), and comp 3's
  longest flight is 613 s, so INV-7's forfeit clause is witnessed by no fixture.
- **Teams:** both set `UseTeams` with `NbrForTeamScore` 3, but every pilot is on
  team 0, so there are no real teams. Neither fixture carries `expected-teams.json`
  or a teams grain; record this in the fixture provenance. Only comp 3 witnesses
  the team grain.
- **Pilot 136's Duration and Speed rows are placeholders** (`Updated = False`) in
  both comps (Duration rounds 1-3 and Speed rounds 1-4 in comp 173, Duration and Speed
  rounds 1-2 in comp 134); Distance is scored. Only comp 173's round 4 Duration is a
  real flown zero (an ordinary zero score). INV-6 covers the Speed placeholders.
- **Comp 134 retirements:** pilots 100 and 136 are `Retired` and absent from
  rounds 3 and 4 (Speed field 12, 12, 10, 10). Replays as silent absence, ranked on
  rounds flown (INV-9); precedent `f3k-southern-fling` (`index.md`).
- **Comp 134 make-up:** pilot 90's round 1 Duration flight was flown in round 2
  group 2 (`OriginalRoundNo` 1, `RoundNo` 2, `ReFlightNo` 0), so round 1 Duration
  has 11 pilots and pilot 90 is absent from it. This is the destination-bearing
  make-up the harness already replays for single-task fixtures; it needs the
  task-keyed `syntheticSlots` and the task-round ordinal that the multi-task replay
  story supplies. Precedent under a parallel run: `f5k-ni-round-2` and
  `f5j-christchurch-2019`.
- **Comp 134 Distance group numbers are sparse** (round 1 groups 1,3,5,6,7,8;
  round 3 groups 3-7; round 4 groups 3,6,7,8,9). The realised draw is the order and
  membership, not the number; the multi-task replay story's harness already
  accepts a gap (a sparse group number replays).

### What GliderScore did with the in-place re-flight (comp 3 round 2 Distance, group 6)

GliderScore keeps **both** sets of rows: `ReFlightNo` 0 (original) and `ReFlightNo`
1 for the same four pilots, each normalised in its own set. Pilot 13 flew 14 legs
both times, pilot 23 zero both times, pilot 47 32 both times, and pilot 12 flew 17
legs (531.3) then 26 (812.5). Only pilot 12's result differs, and it is higher on the
re-flight. So under `F3B.1.5 e`, whether the re-flight replaces (entitled pilot) or
is the better of two, the engine's official figure for all four pilots is identical;
the oracle needs to know only which row GliderScore's totals took for pilot 12, (GliderScore has no report for the comp, so the row is inferred: `ladder.py` keeps
the highest re-flight row, pilot 12's 26 legs; WI-1).

### Conflicts and gaps (none reconciled silently)

1. **Decision 1 vs the FAI rulebook (settled).** Decision 1 marks F3B's minimum,
   which `F3B.1.8 b` words as "must", as warn-only, deliberately looser than the
   FAI rulebook. `kanban/deferred-decisions.md` already records "F3B 5/3/8 is also
   `Should` by owner decision".
2. The seed's flat Task C minimum of 8 cannot express "eight competitors *or all
   competitors*" (`F3B.1.8 b`); under Decision 1 the minimum only warns, so the
   concern falls away (stated in the seed-gaps story). The seed now declares all eight
   F3B penalties, so comp 3's two -300s map as Decision 4 says, through the WI-3a map.
3. `kanban/backlog/unify-gliderscore-comparators.md` was not taken; the harness story
   widened both comparators itself.
4. `docs/users.md`, the NFRs and the glossary say nothing that conflicts. NFR-4
   (no imposed ordering) is respected: placeholder rows replay as unflown, never
   as flown zeros. No new domain concept is needed: no second timer (stub Decision 1),
   no round with fewer tasks (Decision 3), no new infraction concept (Decision 4, the
   contact infraction is class data).

## Decisions (owner, 2026-11-16)

1. **An undersized group warns; it is never refused.** In NZ events do not always fly
   the minimum group size, for practical reasons, and matching GliderScore's results
   matters more than enforcing the minimum. So the F3B seed's group minimums are
   SHOULD-level: a group below the minimum is scheduled with a recorded warning (the
   existing `MinEnforcement.Should` mechanism,
   `kanban/completed/should-level-minima-warn-dont-refuse.md`), not refused.
   `F3B.1.8 b` says "must", so this deliberately runs the engine looser than the FAI
   rulebook (`docs/rules/` is untouched); the warning stays in the event log so the
   breach is visible. The floor of two pilots per group stays, because one pilot
   cannot group-score. The class data change is carried by
   `kanban/completed/f3b-seed-minimum-and-penalty-gaps.md`.
2. **Corpus: `f3b-international` plus NZ comps 173 and 134**, each in parity and in
   a parallel run against `20-f3b.json` (Decision 1 makes 173 and 134 runnable).
   Comp 34 is rejected.
3. **Round 9 of the F3B International: curate rounds 1-8 only** and say so in the
   fixture's provenance; the oracle is GliderScore's per-cell values for rounds 1-8
   (corrected 2026-11-18: comp 3 flew five full rounds plus Duration and Speed of
   round 6, so the per-task drop acts on zeros only). No round flies fewer tasks, so no
   new domain concept.
4. **The two -300 penalties.** Land the seed data story first
   (`kanban/completed/f3b-seed-minimum-and-penalty-gaps.md`, item 2), then map Speed
   -300 to `safetyPlaneCrossing` and Duration -300 to `safetyAreaObjectContact` (300; the
   seed's other contact infraction, `safetyAreaPersonContact`, is 1000); mapping
   by task is an assumption, but both deduct 300 from the final total so it cannot
   change a score or place.
5. **Comp 3's round 2 Distance re-flight (2026-11-17).** All four re-flying pilots
   (12, 13, 23, 47) are declared entitled in `replay.sameRoundReflights`: a
   whole-group re-flight makes the repeat the official score (`F3B.1.5 e`). It
   cannot change a figure: pilots 13, 23 and 47 scored the same both times and
   pilot 12 gets 26 legs under `Replacement` and `BetterOf` alike.
6. **No discards check for comp 3's parallel run (2026-11-17).** The per-task drop
   removes only zeros in comp 3 (corrected 2026-11-18) and moves nothing; the ranking
   and team differences are GliderScore's stale cells.
   Per-task discard identity stays in
   `kanban/backlog/gliderscore-multi-task-discard-identity.md`.

Related decisions in `kanban/completed/gliderscore-multi-task-replay.md` (both owner,
2026-11-16): Speed's two timekeepers are captured as GliderScore's own averaged raw
(one `courseTime`); the same-round whole-group re-flight replays through the engine's
re-flight ruling path.

**Track:** standard. It adds fixture folders, registry entries and ledgers and
changes no `src/` behaviour, but ledger triage needs judgement, so it keeps the
plan audit. If the first parallel run exposes an engine defect, that fix is a
new **full** story (house rule 6), not a change here.

## Dependency order

Both dependencies have landed: `kanban/completed/f3b-seed-minimum-and-penalty-gaps.md`
(4066234) and `kanban/completed/gliderscore-multi-task-replay.md` (9b738d2). The
comparator-unify story was not taken.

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
  Under the seed, F3B International's rounds 1-8 drop one partial per task, but comp 3
  flew five full rounds plus Duration and Speed of round 6, so each drop removes only a
  zero and moves no total or place; no fixture witnesses a non-zero per-task drop
  (`kanban/tech-debt.md`). The GS-mirrored definition declares no drop and its oracle is undropped (GliderScore
  itself stores `Drop1AtRound` 6; Decision 6). Comps 173 and 134
  (four rounds) drop nothing under either definition.
- **INV-6 Speed validity.** A Speed row with no positive time is drawn with no
  flight, never sets the group winner and scores 0.
- **INV-7 Landing.** A Duration landing reading maps to the bonus the class table
  gives (for the NZ comps, through `tape-nz-f3j-side` composed with the seed table,
  so reading 98 gives 100 and 93 gives 95); reading 0 (off tape) scores 0; the
  bonus is forfeited above 630 s (witnessed by no fixture: comp 3's longest flight is
  613 s; `kanban/tech-debt.md`).
- **INV-8 Penalty placement.** Each penalty row subtracts its amount from the
  pilot's final total after drops and before ranking; the place is computed
  after (comp 3 only; comps 173 and 134 have no penalty).
- **INV-9 Absent-not-zero (NFR-4).** A placeholder slot (`Updated = False`)
  contributes no flown flight; a retired pilot's slots (comp 134 pilots 100 and 136,
  rounds 3 and 4) are drawn with no flight and compared as no result (cell 0), never
  captured as flown zeros; pilot 136's Duration and Speed placeholders in both NZ comps
  replay as unflown, while comp 173's round 4 Duration zero (`Updated = True`) stays a
  flown zero.
- **INV-10 Team grain.** Team standings equal `expected-teams.json` (`NbrForTeamScore`
  3: a team's three best pilots), for `f3b-international` only; comps 173 and 134
  carry no team grain. Amended 2026-11-18: the parity run claims no team grain
  (`expected-teams.json` notes), and the parallel run marks all six team totals as
  differing because GliderScore's stale cells ripple into them (team 7 +16.35 from
  pilot 49's raw anomaly; team 1 +1366.8 from pilots 70 and 72's stale cells; teams
  2, 3, 6 and 8 within 2 points). No test shows the team ladder equal to the
  GS-mirrored engine.
- **INV-11 Ledger exactness (parallel run).** The computed difference set equals
  the declared `parallel-run/20-f3b.json` ledger exactly, in both directions, and
  its size equals the pinned `ledgerSize`, for each of the three fixtures.
- **INV-12 Undersized groups warn, never refuse (Decision 1).** Under `20-f3b.json`
  every group below the task's class minimum (Duration 5, Distance 3, Speed 8) is
  drawn, none is refused, and the run's `PhaseDrawn` warning count equals the pinned
  count, measured as the number of groups below their task's minimum. Witnessed by
  comps 173 and 134; comp 3 pins 0. The refusal of a group of fewer than two pilots
  is covered by the existing domain tests; no fixture has such a group.
- **INV-13 Make-up counts for its origin (comp 134).** Pilot 90's round 2 Duration
  flight is flown in round 2 group 2 and scores toward round 1; round 1 Duration
  has 11 flying pilots and round 2 Duration 12.
- **INV-14 Same-round re-flight (comp 3 round 2 Distance group 6, all four pilots
  declared entitled, Decision 5).** Under the seed
  the official figure of each of the four pilots is the re-flight rule's outcome
  (`F3B.1.5 e`); for pilots 13, 23 and 47 it equals the original, for pilot 12 it is
  26 legs under both `Replacement` and `BetterOf`.

Predicted ledger content (to be **re-measured**; nothing is pre-ledgered, entries
land only after human triage):

- comp 3: the per-task drop was predicted to move totals and places; measured, it
  removes only zeros (rule `F3B.2.8` in words: "lowest partial of each task omitted
  when more than five rounds are flown") and the swaps are GliderScore's stale cells;
- the normalised rounding grid: GliderScore rounds comp 3's Duration and Distance to
  1 decimal half-up and normalised Speed to 2 (for example 17/32 -> 531.3; Speed
  623.56); comps
  173 and 134 show 2 decimals on Distance (for example 714.29) while the seed applies
  none (`F3B.2.6` states no precision), a structured cell block like the F5J pairs';
  the final ranking grain may or may not shift;
- comp 3 Speed raw: GliderScore's stored raw (98 of 123 two-timer rows the unrounded
  mean, 22 rounded to 2 places, 3 matching no mean) is captured as the single course
  time (multi-task story Decision 1), so the raw matches by construction and any
  difference is a defect, not a ledger entry;
- the in-place round 2 Distance re-flight: none expected (INV-14), unless
  GliderScore's totals took the original row for pilot 12.

Scenarios: none hand-written. The replay tests appear on their own from the
registry (`Category=gliderscore`, `GliderscoreReplayTests`), named
`f3b-international / parity`, `f3b-international / parallel-run / 20-f3b`, and the
same two for `f3b-nz-series-2` and `f3b-nz-ni-series-3`.

## Work items

Slug names for the two NZ fixtures are provisional.

- **WI-1 Curate `f3b-international`.** Slice comp 3 (CompNo 3 "F3B International")
  from the committed shared extraction
  `tests/GliderscoreFixtures/sources/gliderscore-example-comps-extract/` (as
  `f3j-international` was), following
  `tests/GliderscoreFixtures/extract/README.md` "Adding a fixture" (extract, six
  JSON files, `validate.py` green), rounds 1-8 per Decision 3, with the shared
  extraction's redaction rules. Comps 173 and 134 (WI-5) come from the gitignored
  NZ master `gliderscore/NZContests.mdb` through `extract.py --tolerant
  --recovered-texts` (README "NZ master caveat"); no master data is committed
  beyond the slices. Record which
  row GliderScore's totals took for round 2 Distance group 6 pilot 12 (INV-14): no GS
  report exists, so the row is inferred (`ladder.py` keeps the highest re-flight row).
- **WI-2 Author `f3b-international/class-definition.json` by hand** (three tasks,
  GS-mirrored: points basis with landing inside the Duration raw, scheme 1 table,
  Distance legs, Speed inverted, no drop declared (the oracle is undropped, Decision
  6); a same-round
  re-flight rule, entitled `Replacement` and others `BetterOf`; and a
  `competitionPenalty` infraction, as `jerilderie-2010` declares), then the
  oracle files: `expected-scores.json`, `expected-result.json` (`ladder.py`), and
  `expected-teams.json` (Nbr 3).
- **WI-3 Parity run and ledger.** Register the entry (`status active`, parity mode,
  `ledgerSize` pin), triage every difference (importer bug, engine defect, or
  intentional divergence), write `divergences.json`; fix or file the first two.
  Add the `replay.sameRoundReflights` entry for task Distance, round 2, group 6,
  entitled pilots 12, 13, 23 and 47 (Decision 5, with its `basisRef`); one entry
  covers both modes.
- **WI-3a Two harness additions (tests only).** (1) A per-fixture registry map from
  GliderScore penalty rows to seed infractions, keyed by task number (Duration to
  `safetyAreaObjectContact`, Speed to `safetyPlaneCrossing`), used in a parallel run
  in place of the fixed `competitionPenalty`; the driver's guard then checks the
  mapped infractions instead (registry schema, `validate.py`,
  `CorpusReplayRegistry.cs`, `ReplayDriver.cs`). (2) A pinned warning count per
  mode, read from `PhaseDrawn.Warnings` through the event-log query and asserted
  by the run, with the schema, `validate.py`, the mode records in
  `CorpusReplayRegistry.cs` and the verdict class that asserts the pin
  (`ReplayVerdict.cs`) all supporting it. Both come with
  tests alongside; neither touches `src/`.
- **WI-4 Parallel run, `f3b-international`.** Registry `parallel-run` mode, `expect`
  per grain, the replay bindings (`minNewGroup` is bound by the driver to a fixed 1,
  which is fine for the four-pilot re-flight group; `minRounds` takes its default), the penalty
  mapping (Decision 4, through the WI-3a map), the discards check left off
  (Decision 6), the pair's `parallel-run/20-f3b.json` ledger with each
  entry citing its rule in words, `ledgerSize` pin, `seedPairing` status `done`.
- **WI-5 NZ fixtures: comps 173 and 134, parity and parallel run.** Curate each as in
  WI-1 (no `expected-teams.json`, provenance says every pilot is on team 0). Author
  each class definition (scheme 12 landing table as GliderScore holds it; Duration
  600 s target, Distance legs, Speed with one timekeeper). Register both modes; for
  the parallel run declare `tape-nz-f3j-side` for `landingDistance`
  (`replay.parallelRun.landingInstrument`), pin the expected warning count (INV-12, WI-3a),
  and ledger the differences. For comp 134 add the task-keyed `syntheticSlots`
  entries: one `prescriptionOnly` entry (`taskNo` 1) for pilot 90's absent round 1
  Duration slot, and 12 `flightLess` entries (pilots 100 and 136, rounds 3 and 4,
  three tasks, each with its `taskNo`), as `f3k-southern-fling` does for pilot 89.
  Every registered pilot must be in every round's draw, so these slots add pilots to
  the round 3 and 4 groups and the predicted warning count (about 33) must be
  re-measured with them included.
- **WI-6 Retire the stale skip.** Replace the `f3b-international` row's
  multi-task refusal text in the registry, `index.md` and
  `extract/templates/`, update the `seeds` section for `20-f3b.json`, and refresh
  generated files with `python3 extract/corpus.py regen`.
- **WI-7 Gate.** Run the store-backed and BDD suites on both stores
  (`SOARSCORE_TEST_STORE=postgres` and `sqlite`), `corpus.py regen --check`,
  `validate.py --registry`, build, `dotnet format --verify-no-changes` and
  `build/check-inspections.sh`.

## Acceptance criteria

- For each of `f3b-international`, `f3b-nz-series-2` and `f3b-nz-ni-series-3`, the
  parity run and the `parallel-run / 20-f3b` run pass on the PostgreSQL and SQLite
  runs, each with a pinned non-negative `ledgerSize` that the harness verifies (a
  perturbed ledger fails the run naming the slug, grain and cell).
- In the two NZ parallel runs every undersized group is drawn with a warning in the
  event log (about 32 for comp 173 and 33 for comp 134, pinned from the measured
  run, with comp 134's retired-pilot slots included), none is refused, and the
  warning count is asserted by the run (WI-3a).
- `20-f3b.json` no longer reads "uncovered" in `parallel-run-mapping.md` and the
  registry `seeds` section; the `f3b-international` row no longer cites
  `unsupportedRoundComposition`; all three seed pairings read `done`.
- Every ledger entry cites its rule (`F3B.2.8`, `F3B.2.6`, `F3B.1.5 e` ...) and says
  the rule in words; no entry is pre-written before triage.
- The comp 3 parallel-run ledger states the per-task drop result: the drop removes
  only zeros (comp 3 flew five full rounds plus Duration and Speed of round 6) and
  moves nothing; the placings and team swaps that differ come from GliderScore's
  stale cells, and no fixture witnesses a non-zero per-task drop (the discards check
  is off, Decision 6).
- `python3 extract/corpus.py regen --check` and `validate.py --registry` are
  clean; all new tests carry `Category=gliderscore`; no NZ master file is
  committed beyond the curated slices.
