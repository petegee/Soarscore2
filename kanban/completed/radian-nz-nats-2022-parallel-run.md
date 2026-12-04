# Story stub - 2022 Nats ALES Radian GL06 (NZ master comp 89) parity and parallel run

**Started:** 2026-11-24

**Raised:** 2026-11-23 (owner: add this ALES Radian competition from the NZ master
to the parallel-run set)

**Refined:** 2026-11-24 (product-owner; premises re-verified against the NZ master
extract of `gliderscore/NZContests.mdb`, the GliderScore VB source in
`gliderscore/GliderScore_Master/`, `docs/rules/nz/class-p-radian.md`, the seed
`85-nz-p-radian.json`, `Competition.cs`, `ScoringService.cs` and the replay harness;
nothing built). **Owner decisions 2026-11-24:** Decision 5 = Option D (discretionary
penalty on the seed side) and Decision 6 = bind `roundDuration` to 3600 s.

**Correction 2026-11-24 (review):** the stub said "20 pilots in one group". Comp 89
registers and draws **25** pilots in one group of 25 per round (75 `Scores` rows,
`durPilotsMax` 25); 20 of them fly. Pilots 85, 134, 147, 149 and 150 hold a slot in
all three rounds and never fly. The 56 flown rows (20, 18, 18) and the other 19
`Updated='False'` slots are as stated (the 19 are those five pilots x 3, plus pilots
96 and 145 in R2 and R3). Pilot 110's R3 row is `Updated='True'` with 0 s (a flown,
zero-time slot). The stub also did not say that the seed 85-nz-p-radian declares no
infraction for the penalty row (Premises (c)) or that the replay has no binding for
the seed's `roundDuration` (Premises (h)); Decisions 5 and 6 resolve both.

**Correction 2026-11-24 (plan audit, owner-approved):** (1) the replay's fallback to a
discretionary penalty is **implicit** (owner chose it over an opt-in registry key); it
replaces the loud undeclared-infraction throw for every seed, so
`ReplayVerdictTests.cs` (the test pinning that throw) is updated and
`kanban/in-progress/gs_13_jerilderie-2010-tape-witness.md` carries a note that its 100-point
row would now replay as a discretionary deduction; (2) the predicted ledger is two
entries covering two cells (raw and normalised, pilot 95 R1), `ledgerSize` 2 on the
parallel run and 0 on parity; (3) the registry's `uncoveredReason` for
`85-nz-p-radian.json` goes and the G4 line of `extract/templates/parallel-run-mapping.md`
is amended; (4) NZ citation: the CD may zero the round (`NZ.4.17(c)`, `(f)`) or
disqualify (`NZ.4.17(g)`), NZ states no points deduction; (5) counts: 17 distinct landed
readings, 18 class definitions, 32 replay cases, a "5-m step" is 5 tape marks; (6)
Decision 3 declares the parity penalty and timing.

## What

Curate NZ master comp 89, "2022 Nats ALES Radian GL06" (GS class `DurALES`,
2022-01-05), as a fixture, build its oracle with `gs_report.py` (skill
`gs-oracle-from-report`), run it in parity against its own class definition, then
parallel-run it against `tools/Soarscore.SeedData/json/85-nz-p-radian.json` and land
the ledger.

## Why it matters

Class P (ALES Radian) has no fixture, so `85-nz-p-radian.json` is an unwitnessed
seed. Comp 89 is the one real Radian contest with a penalty, and it is also the
corpus's first contest scored by plain raw points with no group normalisation, which
is what NZ.7.7(e)(ix) prescribes for class P. Example: pilot 108 flew 865 points
over three rounds and took a 50-point penalty in round 2; GliderScore places him
15th (815) behind pilots 79 (844), 111 (842) and 94 (832), where without the penalty
he would be 12th. Serves the Organiser and Pilot (`docs/users.md`).

## Premises re-verified 2026-11-24 (kanban rule 8)

- **MDB facts.** Comp 89: `Comps` `Drop1-5AtRound` 99, `DropScoreOption` 0,
  `GroupScoreOption` 0, `GroupScoreDecimals` 0, `RoundOrTruncate` 0, `UseTeams`
  false, `CompSeriesNo` '0', `PrelimCompNo` -1, `MergedComps` empty. 25 `CompPilots`
  (all `Plt`, none retired, `Team` 0). `Scores`: 75 rows, TaskNo 1, GroupNo 1,
  `ReFlightNo` 0, `OriginalRoundNo` = `RoundNo` on every row, no pilot twice in a
  round, `LandingOver75m` false, `FlightScoreDeduction` 0. `Updated='True'`: 20, 18,
  18 (56 flown); 19 absent slots. One penalty row only: pilot 108, R2, `Penalty` 50.
  `Dur`: target 420 s, `durLndg` 10, `durFlightPenalty` 0, `DurPointsPerSecond` 1,
  `durDecimalsForTiming` 0 (times are packed mmss, 643 = 6:43), no
  `DurTargetTimeByRound` rows.
- **(a) GroupScoreOption 0 = no group scoring; GS sums raw points.**
  `Scoring_MOD.vb` `Update_GroupScores` (0 none, 1 points, 2 time): option 0 sets
  `NormalisedScore` = `RawScore` rounded to `GroupScoreDecimals` (floored at 0) and
  returns. Recomputed over all 56 flown rows: `NormalisedScore` equals `RawScore` on
  every row (0 mismatches). That is the class P rule: raw points summed, no
  normalisation (`NZ.7.7(e)(ix)`); the seed has no `normalise`, a single task `D`
  and no `group`. So the pair has no rounding grid and no composition difference
  except landing (below): GS's per-round cells are whole numbers and the seed's
  flight points are whole seconds. Character: a **witness** (one provable
  club-versus-rulebook difference at the landing grain, plus the penalty), not a
  near-twin. Class N seed `83-nz-n-ales123.json` has the same shape; it is unwitnessed too and is not touched here.
- **(b) Landing scheme 10 "ALES Radian Landing"** (`LndgNames`/`LndgPoints`, 23
  rows): readings 30-70 award 25, readings 75-100 award 50 (a step of 5 tape marks for
  30-90, then 91-100 by 1). The seed's lookup is `rule NZ.7.7(e)(v)`: inside 7 m 50,
  inside 15 m 25, outside 0, keyed on metres. `tape-nz-f3j-side` composes with
  `85-nz-p-radian` (its boundaries {7, 15} refine the seed's; the header of
  `SeedTapeNzF3JSide.cs` lists it), so G5 passes by tape declaration, as for
  `ales-nz-nats-2020`. Readings in the data: 35 landed rows over 17 distinct
  readings (30, 35, 40, 45, 50, 55, 60, 70, 75, 80, 85, 90, 93, 95, 97, 98, 99; 0
  on 21 flown rows, including pilot 110's zero-time R3 row). **One reading
  differs:** mark 70 is the tape band (6, 7] m, which the seed awards 50 (inside
  7 m); GS's scheme 10 awards 25 (its 50 starts at mark 75, (5, 6] m). It occurs
  once: pilot 95 R1, flight 210 s, GS raw 235, seed 260. Every other reading
  awards the same under both (readings 75-100 -> 50, 30-65 -> 25, 0 -> 0).
- **(c) The penalty (Decision 5).** GS applies `Scores.Penalty` to the **total**, not
  the cell: `gs_report.py` `build_rows` subtracts `abs(sum of the pilot's penalties)`
  from the summed cells and floors at 0 (the stored R2 raw for pilot 108 is 357, not
  307). Pilot 108: 865 -> 815. The harness replays a penalty row as a
  competition-scoped `/record-competition-penalty`, which needs an infraction the class
  declares (`penaltyInfractions` map, G4). Parity declares the harness's
  `competitionPenalty` infraction in its own class definition, as `f3k-sample-comp`
  does. `85-nz-p-radian.json` has `"penalties": []`, as does `NZ.7.7` (no penalty;
  class N and the general ALES rules state none either), so `ReplayDriver.cs`
  (~:1011) throws `NotSupportedException` before any seed run: **G4 would fail**.
  The NZ rules give the Contest Director discretion to zero a round or disqualify
  (`NZ.4.17(c)` and `(f)` zero the round, `NZ.4.17(g)` disqualifies for unsportsmanlike conduct; `docs/rules/nz/00-nz-general-rules.md`)
  but state no points deduction; the model's general discretionary penalty
  (`Competition.RecordDiscretionaryPenalty`, authority FAI `C.19.1`, cited only as `rule 00-general-rules.md C.19.1`, which the NZ
  rulebook does not inherit) does not need a declared infraction. Verified in the tree:
  the command takes a competitor, an optional task-round, an effect
  (`PenaltyEffectSpec(DeductPoints, 50)`), a reason and `by`; with no task-round the
  penalty is competition-scoped; its decide function checks only that the competitor
  exists, the reason is non-blank, the amount is above zero and `by` is set (no
  lifecycle-phase gate, like `RecordPenalty`), so it is accepted at the point the
  harness replays penalties (after the draw, before `finalise-competition`).
  `ScoringService` takes a discretionary `DeductPoints` off the final total after the
  drop (`GetDiscretionaryAggregate`; `deferred-decisions.md` "A discretionary points
  deduction applies to the normalised score", decided 2026-11-03), then applies
  `FloorTotalAtZero`. Class P has no normalisation and no drop, so that deduction
  equals GS's total-level one: pilot 108 -> 815. The reason for the 50 points is not
  recorded in the data.
- **(d) Ragged rounds.** The 19 absent slots are real zero rows
  (`Updated='False'`, time 0, landing 0, raw 0): the harness opens them flight-less
  (no result, cell 0) and GS stores 0, as in `ales-nz-nats-2020`'s three. Pilot
  110's R3 row (0 s, flown) gives the same outcome. The five never-flown pilots
  score 0 and share the last place on both sides (equal places, the seed's
  `EqualPlaces`; GS ties equal totals, as `f5l-nz-nats-2024` pilots 95 and 99
  show); predicted no ledger entry.
- **(e) Raw formula.** Over all 56 flown rows: raw = (seconds up to 420, then
  420 minus seconds over) + landing award from scheme 10 on the stored `Landing`
  reading: 0 mismatches. Overtime occurs once (pilot 148 R3, 7:02 = 422 s, raw
  418 + 25 = 443; the seed's `-1` per second over 420 gives the same). A 700 reading
  is exactly 420 s. `NZ.7.7(e)(iii)` states +1/s to 420 s then -1/s; the seed
  agrees.
- **(f) No filler.** No pilot has two rows in a round and no row has
  `OriginalRoundNo` different from `RoundNo`; a single group of 25 never needs one
  (`kanban/backlog/filler-completes-a-regular-group.md` is not touched).
- **(g) Runnability gates (`parallel-run-mapping.md`).** G1 pass (one fixed task
  `D`, no catalogue); G2 pass (one task per round, one `TaskNo`); G3 pass
  (`flightTime` and `landingDistance` captured, the two flag metrics are the seed's
  `whenNotRecorded` false); G4 does not arise (Decision 5: the seed side records the
  row as a discretionary penalty, which needs no declared infraction); G5 pass by tape
  declaration ((b)); G6 pass (`CompSeriesNo` 0, `PrelimCompNo` -1, `MergedComps`
  empty). Both halves are runnable once WI-1 and WI-2 land. A no-group
  class draws one whole-field group of any size from 2 (`Competition.cs`
  "No GroupConstraint (NZ N/P)"), so the 25-pilot group draws without a
  `groupSize`/`minPerGroup` binding.
- **(h) Parameter binding gap (Decision 6).** The seed's only parameter,
  `roundDuration` (`NZ.7.7(e)(xi)`: set by the CD, "for example 1 hour"), has no
  default and is bound before flying. `ReplayDriver.cs` `DeriveParallelRunBindings`
  has no arm for it and throws `NotSupportedException` ("declares no-default
  parameter 'roundDuration' ... a mapping gap"). The data holds no round duration (`Dur` has none),
  so the value is a choice. `ScoringCorpusPropertyTests.cs` already uses 420 for
  this seed in a domain test, where the working time does not matter.
- **(i) Untried paths.** No fixture's `class-definition.json` omits `normalise` (all 18
  carry it) and no seed run so far used a class without a `group`/`normalise`
  (80-nz-m-ales200, 60-f5l and the rest all normalise). The comparator's normalised grain
  is expected to read the cell as raw when the class does not normalise
  (`NormalisationEngine.cs` returns early on a null `Normalise`), but that has no
  witness yet: if parity or the parallel run refuses on it, that is a harness or
  model gap and the story stops (Track note).
- **Names.** Pilot names carry as in the existing NZ fixtures; no new redaction rule.

## Decisions

**Track:** standard - fixture data, registry, ledger and (Decision 6) one
test-support derivation; no new scoring behaviour. A real scoring defect or model gap
found in triage stops the story: the fix is a new **full** story or a backlog stub
(house rule 6).

1. **Scored window is all three rounds (R1-R3).** No `excludedRounds`; no
   placeholder round exists.
2. **Source is the NZ master only.** Comps 110, 125 and 144 (other Radian Nats, 3
   rounds, no penalty) are not part of this story; they could follow once this pair
   works.
3. **Own class definition for parity, non-normalising.** `class-definition.json`
   mirrors GS option 0: one task `D`, no `group`, no `normalise`, flight time
   piecewise (+1/s to 420 s, then -1/s), the landing lookup keyed by tape reading
   (scheme 10) inside `score`, `validity.minRounds` 1 like the siblings, no drops,
   and the harness's `competitionPenalty` penalty declared (`DeductPoints` 50, `PerOccurrence`). Parity's
   round timing is `UntilAllFlightsComplete`, not the seed's `workingTime: {param:
   roundDuration}`. Parity drop tie-breaks
   do not arise (no drop). Pilot 108's total 815 and place 15 must reproduce.
4. **Landing on the declared tape.** The parallel run declares `tape-nz-f3j-side`
   for `landingDistance`, readings verbatim: `replay.parallelRun.landingInstrument`
   = `{"instrument": "nz-f3j-side", "tapeFile": "tape-nz-f3j-side", "basisRef": ...}`
   naming scheme 10.
5. **Owner decision 2026-11-24 (Option D): the penalty is a discretionary penalty on
   the seed side.** In the parallel run the replay records pilot 108's `Scores.Penalty`
   row (R2, 50) through the existing `RecordDiscretionaryPenalty` command: effect
   `DeductPoints` 50, competition-scoped (no task-round), reason "recorded in
   GliderScore; reason not stored", instead of throwing when the seed declares no
   matching infraction (owner chose the implicit fallback over a per-pair opt-in: any seed
   that declares no matching infraction takes this route). The model deducts it from the final total after the drop, so
   the seed run gives pilot 108 815 and 15th, behind 79 (844), 111 (842) and 94 (832),
   as GS does. The existing infraction-map path stays for classes that declare the
   infraction (`f3b-international`, `f3k-sample-comp`, the F3K and F5J pairs). **Parity
   keeps its own declared `competitionPenalty` infraction** (the sibling mechanism,
   already exact against GS's total-level deduction, no new concept); the discretionary
   route is taken whenever a seed class declares no matching infraction. This changes the
   harness's loud refusal for every pair, so the jerilderie-2010 story carries a note.
   **Caveat to carry into provenance, the ledger and the pairing text:** the authority
   for a discretionary penalty is the FAI general conduct rule `C.19.1`, which the NZ
   rulebook does not inherit; the NZ rules let the CD zero a round or disqualify
   (`NZ.4.17(c)`, `(f)`, `(g)`) but state **no** points deduction. The seed side therefore
   applies the model's general discretionary-penalty mechanism to reproduce what the
   club did; it is not an NZ rule and is never cited as one.
6. **Owner decision 2026-11-24: bind `roundDuration` to 3600 s.** The seed's no-default
   `roundDuration` (`NZ.7.7(e)(xi)`: the CD decides, "For example, each round could be
   1 hour") gets a test-support arm in `DeriveParallelRunBindings` with a short
   why-comment (self-contained, no story reference). It governs contest flow only and is
   never scored; any value above the longest flight (422 s) is harmless. Disclosed as a
   derivation in the ledger's bindings.
7. **Ledger, not seed edit.** Every difference from `85-nz-p-radian.json` becomes a
   named ledger cell (kind 1, local practice), only for cells that really differ.

## Test plan

- **Invariants** (pinned witness cells and the strict ledger; no new generators):
  1. **Oracle is the report.** `gs_report.py ales-radian-nz-nats-2022 --write`
     reproduces `expected-result.json` byte for byte, and its per-round cells
     equal the persisted `Scores.NormalisedScore` for each of the 56 flown rows
     (20, 18, 18) and 0 for the 19 absent slots.
  2. **No normalisation.** Every flown `NormalisedScore` equals its `RawScore` (56
     of 56) and the class definition carries no `normalise`; pilot 75 totals 1378
     (453 + 455 + 470).
  3. **The penalty lands on the total, on both sides.** Pilot 108's cells are 228,
     357, 280 (865); the oracle total is 815 after the 50-point penalty and he places
     15th (behind 79, 111, 94; unpenalised 12th). In parity (declared
     `competitionPenalty`) and in the seed run (discretionary `DeductPoints` 50, no
     task-round) pilot 108's total is 815 and no cell changes.
  3b. **The discretionary route replaces the throw for an undeclared infraction.** Under a seed
     that declares the mapped infraction (`f3b-international`, `f3k-sample-comp` and
     the other penalty pairs) the replay records it through the infraction path
     unchanged; a seed with no matching infraction takes the discretionary one, and the test that pinned the old throw (`ReplayVerdictTests.cs`) now pins the fallback.
  4. **Parity is exact.** Replayed against its own class definition every raw,
     normalised and ranking cell equals GS (ledger size 0); no drop fires; the five
     never-flown pilots (85, 134, 147, 149, 150) share the last place with total 0.
  5. **Flown seconds and overtime.** The seed's flight points equal GS's raw minus the
     landing award on every flown row; pilot 148 R3 (422 s) scores 418 flight
     points.
  6. **Landing agrees on the tape except mark 70.** Every one of the 35 landed
     readings scores the same award under the declared tape and the seed's table as
     under GS scheme 10, except mark 70 (pilot 95 R1: GS 25, seed 50).
  7. **Parameter binding.** The replay binds `roundDuration` to 3600 s (Decision 6,
     disclosed in the ledger's bindings) and the seed run draws three rounds of one
     whole-field group of 25 with no `prescribeDraw.*` refusal.
  8. **Ledger is complete and minimal** (strict mode, no stale entry): every entry
     names a cell that really differs; the parallel run compares placings, not
     totals; each states GS's effective value and the seed's rule ref in the closed
     citation form (`rule NZ.7.7(e)(v)`, `rule NZ.7.7(e)(ix)`). The penalty wording
     names the model's discretionary mechanism and never cites `C.19.1` as an NZ rule.
  9. **Registry coherence.** `corpus.py regen --check` and `validate.py --registry
     tests/GliderscoreFixtures/corpus-registry.json` pass; the row is `done` with a
     `ledger` citation (its `why` counts equal the ledger and generated tables
     exactly; no unchecked "first fixture" claim); `python3 -m unittest discover
     tests/GliderscoreFixtures/extract` passes.
- **Predicted ledger shape (PREDICTION, from my arithmetic; to be measured at run
  time).** Raw: 1 cell (R1 pilot 95: seed 260 vs GS 235, tape mark 70). Normalised:
  1 cell (the same value, no normalisation). Ranking: none; pilot 108's 815 and 15th
  match GS, pilot 95's total (946 against 921) stays 9th. No drop entry (none fires).
  The five never-flown pilots share last place on both sides (no entry). So **two entries
  covering 2 cells** (one raw, one normalised; a ledger entry is single-grain and
  `ledgerSize` counts entries): parallel-run `ledgerSize: 2`, `expect: {raw: split,
  normalised: split, ranking: exact}`; parity `ledgerSize: 0`. If the discretionary route does not reproduce 815 and 15th, that is
  a finding, not a ledger entry.
- **Scenarios** (registry cases run by `GliderscoreReplayTests.Replay_matches_GliderScore`;
  no new feature files), each on both stores (`SOARSCORE_TEST_STORE`):
  - *`ales-radian-nz-nats-2022 / parity`.*
  - *`ales-radian-nz-nats-2022 / parallel-run / 85-nz-p-radian`*.
  - Unchanged by WI-1 and WI-2: every other fixture's replay case (all `gliderscore`
    replay cases, in particular `f3b-international` and `f3k-sample-comp`).

## Work items

- **WI-1 - test-support derivations (Decisions 5 and 6).** In
  `tests/Soarscore.Acceptance.Tests/Support/Gliderscore/ReplayDriver.cs`: (a) bind
  `roundDuration` to 3600 in `DeriveParallelRunBindings` with a short why-comment and
  extend the method's doc comment with the class P derivation; (b) where a seed class
  declares no matching infraction, replay each `Scores.Penalty` row as a
  `RecordDiscretionaryPenalty` (`DeductPoints` with the row's points, no task-round,
  reason "recorded in GliderScore; reason not stored", `By` the CD) instead of
  throwing at the undeclared-infraction check (~:1011); keep the existing
  infraction-map path whenever the seed declares the mapped infraction. Update the
  nearby doc comments so they match. Nothing under `src/` or `tools/`. Done when
  **every** `Category=gliderscore` test (the 32 `Replay_matches_GliderScore` cases today, plus the two new
  ones) passes on sqlite and postgres with the strict ledger, `f3b-international` and
  `f3k-sample-comp` in particular; `ReplayVerdictTests` is updated for the removed throw.
- **WI-2 - slice.** Extract the NZ master to scratch and commit only comp 89's rows
  as `tests/GliderscoreFixtures/ales-radian-nz-nats-2022/extract/`, cut as the sibling NZ
  slices were (`Comps`, `CompPilots`, `Scores`, `DBParams`, `comps-field-provenance`,
  `Dur`, and the `LndgNames`/`LndgPoints` rows of scheme 10). The master `.mdb` is
  never staged. No server-only table.
- **WI-3 - oracle.** Write the oracle block (Decision 1). Run `gs_report.py
  ales-radian-nz-nats-2022 --init-from-extract 89 <oracle-spec.json>` with the 25
  pilots' `Pilots.json` rows present in `extract/` (copied from the scratch extract,
  removed before staging) so `entries.json` carries names. Triage block in the
  NZ-master form: `UseTeams`, `UseTeamProtection`, `NbrForTeamScore` plus
  `CompSeriesNo`, `PrelimCompNo` and `MergedComps` from comp 89's `Comps` row. Hand-extend
  `competition.json` with `lookups.landingSchemes` = `[{LndgNo: 10, Name: "ALES Radian
  Landing", points: [the 23 LndgPoints rows]}]` (the init writes no `lookups` block and
  `validate.py` fails without it). Then `gs_report.py --write`; check invariants 1-3.
- **WI-4 - class definition and provenance.** Author `class-definition.json`
  (Decision 3) and `provenance.json` (source, extraction, derivation, scheme-10
  facts, the penalty-on-total fact, oracle by `gs_report.py`).
- **WI-5 - parity.** Register the fixture (`corpus-registry.json`: parity mode,
  `proxy-gs-report` oracleRef, notes) and run parity; fix fixture data until exact.
  Parity keeps the declared `competitionPenalty` infraction (Decision 5). A parity
  difference that is a model gap (for example the non-normalising comparator path,
  premise (i)) is a backlog stub and stops the story, not a change.
- **WI-6 - parallel run.** Add the `parallel-run` mode,
  `replay.parallelRun.landingInstrument` (Decision 4) and
  `parallel-run/85-nz-p-radian.json` with the `roundDuration` binding disclosed and the
  discretionary-penalty route and its `C.19.1` caveat stated in the provenance and the
  ledger wording; triage every difference (Decision 7); record counts by grain and
  cause; `seedPairing` `witness`/`done` with its `why` and `ledger` citation; delete the
  `uncoveredReason` for `85-nz-p-radian.json` in the registry's seeds; amend the G4 line
  of `extract/templates/parallel-run-mapping.md` (a penalty row whose infraction the seed
  does not declare replays as a discretionary penalty) before regenerating.
- **WI-7 - regen and gate.** `corpus.py regen`, `validate.py`, the extract unit
  tests, then the full gate on both stores: build, tests, `dotnet format
  --verify-no-changes`, `build/check-inspections.sh`, strict ledger mode,
  `build/check-citations.sh` silent.

## Acceptance criteria

- [ ] `ales-radian-nz-nats-2022` parity replay passes with a ledger of 0: 75 raw and
  75 normalised cells compared (56 flown, 19 absent slots at 0), 25 pilots ranked,
  pilot 108 at 815 and 15th, on sqlite and postgres.
- [ ] `ales-radian-nz-nats-2022` replays against `85-nz-p-radian` with no draw or
  binding refusal; the seed side records pilot 108's penalty as a discretionary
  `DeductPoints` 50 and he totals 815 and places 15th; strict ledger mode passes with
  every difference explained; measured counts by grain and cause and the final
  placings (pilots 108, 79, 111, 94, and pilot 95's total) are in the completion note.
- [ ] Every `gliderscore` replay case, `f3b-international` and `f3k-sample-comp`
  included, passes unchanged on both stores after WI-1.
- [ ] The provenance, ledger and pairing text state that the seed side applies the
  model's discretionary mechanism and that `C.19.1` is not an NZ rule.
- [ ] `parallel-run-mapping.md` and `index.md` show the fixture (regenerated);
  `corpus.py regen --check`, `validate.py --registry ...` and the extract unit tests
  pass.
- [ ] `gliderscore/NZContests.mdb` is untracked; nothing under `src/`, `tools/` or
  `docs/` changes.

## Cross-reference (house rule 2)

No conflict found. `docs/users.md` (Organiser, Pilot) is served; NFR-1 and NFR-2 hold
(all variance sits in the fixture's class data, the declared tape, the registry
declarations and the ledger); `NZ.7.7(e)(iii)`, `(e)(v)`, `(e)(ix)` and `(e)(xi)` are
cited as the seed's side and not edited; `NZ.7.7(e)(x)`'s defect (airborne at round end)
is not exercised (no `airborneAtRoundEnd` in the data). Class P and N do not normalise
(`NZ.7.5(j)`, `NZ.7.7(e)(ix)`). The seed-side penalty uses the model's existing discretionary penalty (`C.19.1`, not inherited by the NZ rulebook, which states no points deduction), recorded as such. No new domain concept is introduced.

## Completion note (2026-11-24)

- **Track:** standard. **Gate:** build, format and inspections clean; solution tests 2639
  passed; BDD 424 of 424 on postgres and 423 of 424 on sqlite, the one miss being the
  intermittent `CorsPreflightSmokeTests` failure already in `kanban/tech-debt.md` (passes
  alone). **Code review:** `ACCEPT: YES`; the data, oracle, ledger and replay change were
  found correct, and three low wording findings were fixed (parity class-definition
  settings explained in the provenance, the seed-side discretionary route and the
  `C.19.1` caveat added to the fixture provenance, the landed-reading count wording).
- **Parity (`ales-radian-nz-nats-2022`):** ledger 0; 75 raw and 75 normalised cells
  compared (56 flown, 19 absent slots at 0); 25 pilots ranked; pilot 75 first with 1378,
  pilot 108 15th with 815 after the 50-point penalty; the five never-flown pilots (85,
  134, 147, 149, 150) share 21st with 0.
- **Parallel run against `85-nz-p-radian.json`:** no draw or binding refusal
  (`roundDuration` bound to 3600 s, disclosed); 2 ledger entries covering 2 cells, both
  triage kind 1, strict ledger mode passes. Raw 1 cell and normalised 1 cell: R1 pilot 95,
  tape mark 70 is the band (6, 7] m, which the seed awards 50 and GS scheme 10 awards 25
  (seed 260, GS 235). Ranking exact: pilot 95 totals 946 in the seed against 921 in GS and
  places 9th on both sides; pilots 108 (815, 15th), 79 (844), 111 (842) and 94 (832)
  agree. The other 34 landed readings award the same on both sides.
- **Penalty:** the seed declares no infraction, so the replay records pilot 108's row as
  the model's discretionary `DeductPoints` 50 (competition-scoped); `C.19.1` is not an NZ
  rule and the NZ rulebook states no points deduction. The fallback is implicit for every
  pair that declares no matching infraction (owner decision); no registered pair relied on
  the old throw. `kanban/in-progress/gs_13_jerilderie-2010-tape-witness.md` carries a note that
  its 100-point row would now replay this way.
- **Residual risk (not recorded as debt, owner's call):** a typo in a pair's
  `penaltyInfractions` map now becomes a discretionary deduction instead of a loud
  failure; totals still match, so the typo would not show. `ReplayVerdictTests` pins it.
- **Index/mapping docs:** G4 line amended in `extract/templates/parallel-run-mapping.md`;
  the registry's `uncoveredReason` for `85-nz-p-radian.json` removed (9 seeds witnessed);
  generated docs regenerated.


## Corrections

- The rule is a 7 m radius (NZ.7.7(e)(v)), not "7 m 50" as written above; the ledger text is
  corrected.
- The club lays the NZ F3J tape (15 m long) and each band carries the number printed in it,
  so mark 70 is the 6-7 m band, mark 75 the 5-6 m band, and mark 30 runs from the 30 | 35
  line to the 15 m end, inside the circle. The
  declared `tape-nz-f3j-side` is therefore the right tape, and the mark-70 difference stands as
  a GS-side error (mis-keyed scheme or entry error): scheme 10 starts its 50 at mark 75, so it
  awards 25 inside 7 m where the rule awards 50.
- The oracle is now the real Overall Results report (`overall-results-transcript.csv`,
  reproduced byte for byte by `gs_report.py`), no longer the proxy.
