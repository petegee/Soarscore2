# Story stub - NATS NZ eRES 2024 (NZ master comp 128, F5L) parity and parallel run

**Started:** 2026-11-24

**Correction 2026-11-24 (finish-story review, owner-approved):** WI-6's claim that comp
128 is "the first NZ-master fixture where the drop fires" was false (six NZ-master
fixtures already cross their thresholds with real discards); WI-6 and the template,
registry notes and ledger prose are corrected.

**Correction 2026-11-24 (plan audit, owner-approved):** Decision 3 and WI-3 pin the
parity drop tie-break to `Latest` (pilots 95, 99 and 122 drop R6) and give the right
reason for `minPerGroup` 4; invariant 3 names those three pilots; premise (g),
invariant 8 and the predicted shape say the 95/99 tie is predicted as a shared 14th
with no ledger entry; premise (d) names `overflySeconds` as the seventh guard metric;
WI-6 also corrects the D6 line of the index template.

**Raised:** 2026-11-23 (owner: add this F5L competition from the NZ master to the
parallel-run set)

**Refined:** 2026-11-24 (product-owner; premises re-verified against the NZ master
extract of `gliderscore/NZContests.mdb`, the GliderScore VB source in
`gliderscore/GliderScore_Master/`, `docs/rules/f5l.md` and the tree; nothing built).

**Correction 2026-11-24 (review):** the stub said "13 pilots" and rounds "6/3/4".
Comp 128 registers and draws 15 pilots; 13 of them fly (pilots 95 and 99 hold a
draw slot in every round and never fly). The drawn groups are 5/5/5 in R1-R3 and
R6-R10, 6/4/5 in R4 and 5/6/4 in R5; "6/3/4" counted only pilots who flew in R4.
The stub's "height penalty 0.5/m up to 200 m" is inert: `durFlightPenalty` is 0 and
every `FlightScoreDeduction` is 0. The stub also did not say that this club scores
eRES differently from the F5L rulebook (see Premises (a)): that is the story's main
finding.

## What

Curate NZ master comp 128, "NATS NZ eRES" (GS class `F5L`, 2024-01-04), as a
fixture, build its oracle with `gs_report.py` (skill `gs-oracle-from-report`), run
it in parity against its own class definition, then parallel-run it against
`tools/Soarscore.SeedData/json/60-f5l.json` and land the ledger.

## Why it matters

F5L has no fixture in the corpus, so `60-f5l.json` is an unwitnessed seed: nothing
shows Soarscore scoring an F5L round the way GliderScore did. Example: in round 4
the three groups hold 6, 4 and 5 drawn pilots (6, 3 and 4 fly); each normalises to
its own winner, so a wrong normalisation basis would shift every pilot's round score
and the final order. The Organiser and Pilot (`docs/users.md`) need that proven
before an F5L event is run on Soarscore. This comp also shows the Organiser what
the club's own eRES scoring does to the order against the rulebook's (Premises (a)).

## Premises re-verified 2026-11-24 (kanban rule 8)

- **MDB facts.** Comp 128 has 15 `CompPilots` rows (75, 77, 80, 82, 83, 86, 88, 95,
  99, 100, 102, 104, 105, 122, 134; none retired) and 150 `Scores` rows (TaskNo 1,
  `ReFlightNo` 0, every `Penalty` 0, `FlightScoreDeduction` 0, `LandingOver75m` false,
  `F5JMotorReStarted` false). 10 rounds are drawn, 5 pilots per group except R4 6/4/5
  and R5 5/6/4. `Updated='True'` rows: 13 in each of R1-R4, 12 in each of R5-R6 =
  76 flown rows; the other 14 slots in R1-R6 are `Updated='False'` zero rows
  (pilots 95 and 99 in all six rounds; pilot 122 in R5 and R6). R7-R10 are 60 wholly
  unflown placeholders. 13 distinct pilots fly; pilots 95 and 99 have no flown row.
  `Comps`: `Drop1AtRound` 6 (Drop2-5 99), `GroupScoreOption` 1, `GroupScoreDecimals` 0,
  `RoundOrTruncate` 0, `DropScoreOption` 0, no teams, `CompSeriesNo` "0",
  `PrelimCompNo` -1, `MergedComps` empty, `GSCompClass` F5L. `Dur`: target 300 s,
  `durLndg` 11, `durNumberOfTimekeepers` 1, `DurPointsPerSecond` 1.0,
  `durFlightPenalty` 0, `F5JMotorRestartOption` 0. `DurTargetTimeByRound` has no
  rows for comp 128.
- **(a) The club's eRES scoring is not the F5L rulebook's.** GS stores raw =
  time points + scheme-11 landing points, where time points = flight seconds up to
  the 300 s target and 300 minus the overrun above it (four flights run 301-304 s:
  R1 pilots 100 and 83, R2 pilot 83, R3 pilot 104). Recomputed over all 76 flown
  rows: 0 mismatches with the stored `RawScore` (times are packed mmss: 455 is
  4:55 = 295 s). Scheme 11 "F5J Enter Landing" awards 5 to 50 points for tape
  readings 55 to 100 (not the F5L table's 0 to 100 points). The seed
  (`60-f5l.json`, `docs/rules/f5l.md` 5.5.12.11.1-2) scores 2 points per second up to
  390 s with fold-back beyond, plus a 0-100 landing table. The longest flight is 304 s,
  so the rulebook's 390 s cap is never reached. Every other NZ eRES comp (138, 149,
  158, 169) carries the same `Dur` settings, so this is the NZ practice, not a
  one-off.
- **(b) GroupScoreOption 1 = group score on points.** `Scoring_MOD.vb`
  `Update_GroupScores` (0 none, 1 points, 2 time): option 1 normalises each group's
  stored raw score (time plus landing) to 1000 and rounds half-up to
  `GroupScoreDecimals` (0 here). Recomputed over all 76 flown rows: 0 mismatches
  with the stored `NormalisedScore`. The seed also normalises raw (flight plus
  landing) to 1000 per group (5.5.12.11), so the basis agrees; only the rounding
  grid differs (GS whole numbers, the seed exact). `gs_report.py` never reads the
  option; it reproduces persisted cells.
- **(c) Drop fires on both sides, on the same rounds.** GS `Drop1AtRound` 6 drops one
  round at six scored rounds; the seed's drop (`ByRound`, count 1,
  `applyWhenRoundsCompletedAtLeast` 6, tie-break Latest; rule f5l.md 5.5.12.12, "more
  than 5 rounds") fires with R1-R6 closed. Simulated for all 15 pilots: the dropped
  round is the same on both sides, including the zero rounds of pilots 95, 99 and
  122. Because both sides drop the same cell, the drop is not a ledger entry; the
  differing round cells carry into totals through the normal rollup.
- **(d) Landing evidence and tape (gate G5).** Landing is tape readings on scheme 11
  (distinct values in the data: 0, 55, 60, 70, 75, 80, 85 and 90-100 except 95; 0 =
  off the tape, 16 flown rows). Each reading is a mark on `tape-nz-f3j-side`
  (`SeedTapeNzF3JSide.cs`), whose header states it composes with `60-f5l`
  (5.5.12.11.2) by identity: a reading's seed award equals the reading itself
  (98 scores 98), against GS's scheme-11 award for that reading (98 scores 50). The
  parallel run declares the tape and submits readings verbatim, as the ales and
  F5J pairs do. The landing awards therefore differ on every landed row (a ledger
  cause, not a gate failure). The seed's landing guard needs `landedInLandingArea`,
  `lostPart`, `touchedByCompetitor`, `touchedBeforeMeasuring`, `amrtPresetsCorrect`
  and `timingDeviationInFavour`, all `whenNotRecorded`, and its landing term also
  reads `overflySeconds` (default 0, and the time term reads it too), the seventh; GS records no such column
  except `LandingOver75m` (false on all 150 rows), which corroborates the benign
  default for `landedInLandingArea`.
- **(e) Gates G1-G6 (`parallel-run-mapping.md`).** G1 pass (one fixed task `D`, no
  catalogue). G2 pass (one task per round, one `TaskNo`). G3 pass (the duration
  capture map supplies `flightTime` and `landingDistance`; the seed's other seven
  metrics are `whenNotRecorded`). G4 pass (no penalty rows, `F5JMotorReStarted` false
  everywhere; the seed declares no penalties, so `F5JMotorRestartOption` 0 is moot).
  G5 pass by tape declaration (d). G6 pass (no series, merge or prelim link). The pair
  is runnable.
- **(f) Draw gate: no harness change needed.** The harness binds every seed
  parameter that has no default (`ReplayDriver.cs` `DeriveParallelRunBindings`):
  `groupSize` is the smallest drawn group over all drawn rows, `flyoffSize` 1,
  `minNewGroup` 1, and `carryPenalties` is skipped. For comp 128 the smallest drawn
  group is 4 (R4 group 2 and R5 group 3; pilots 95 and 99 hold drawn slots, so the
  draw sees 4 where only 3 fly), so `groupSize` binds 4 and every drawn group, R1-R10,
  prescribes with no `prescribeDraw.groupBelowClassMinimum`. The fly-off group is not
  affected: the replay prescribes the seed's first phase only (`phase =
  view.Competition.Phases.Single()`, the fly-off is never drawn), and
  `promotion.minGroupSize` and `maxGroupSize` are only checked as parameter
  references at publication (`ClassDefinitionValidation.cs` `CheckNumberRef`) and
  read nowhere else in `src/`. So "groupSize 4" sizes nothing in the fly-off and no
  second-phase draw is attempted (`kanban/deferred-decisions.md` "Flyoff-phase
  draws"). The seed's phase validity `minRounds` 4 is a literal; six closed rounds
  meet it. The ales follow-up note is therefore resolved: no cap on the fly-off group.
- **(g) Never-flown pilots and a ranking tie.** Pilots 95 and 99 score 0 in every
  round, so GS ranks them tied (`=14`). The seed's tie-break is
  `undefinedRequiresRuling`, under which a Score tie pends (it never blocks closing or
  finalising, NFR-4). Whether the seed run reports the pair as a shared place or in
  an order is measured at run time (WI-5). Predicted: the engine already gives a
  pending tie group a shared place (`ScoringResultTypes.cs` `PendingTieBreak`), so both
  pilots place 14th, matching GS's `=14`, and need no ledger entry; a different measured
  result is a finding to raise, not to absorb.
- **(h) Names and sources.** Pilot names carry as in the existing NZ fixtures; no new
  redaction rule. The only source is the NZ master; the master `.mdb` stays untracked.

## Decisions (owner, 2026-11-24)

**Track:** standard - fixture data, registry, ledger and a generated-doc template
line; no new scoring behaviour and nothing under `src/`, `tools/` or `docs/`. A real
scoring defect, a model gap or a harness gap found in triage stops the story: the fix
is a new **full** story or a backlog stub (house rule 6).

1. **Scored window R1-R6, R7-R10 excluded.** `scoredWindow` rounds 1-6,
   `excludedRounds` `[7, 8, 9, 10]`; all ten rounds stay in `scores-raw.json`. The
   ledger declares R7-R10 (three groups each, 12 entries) in `excludedOracleCells`.
   The 14 `Updated='False'` slots inside R1-R6 are real zero slots: the harness opens
   them flight-less and GS stores 0, so they are compared (90 cells per grain).
2. **Source is the NZ master only.** Comps 138, 149, 158 and 169 (same club scoring)
   are not part of this story.
3. **Own class definition for parity.** `class-definition.json` mirrors GS: time
   points `min(t, 300)` minus one per second above 300, plus the scheme-11 landing
   lookup keyed by tape reading, both inside `score` (option 1 normalises the raw
   including landing), normalised per group to 1000 and rounded half-up to whole
   numbers, one `ByRound` drop at 6 completed rounds whose tie-break is `Latest` (GS
   drops the latest of a pilot's tied lowest rounds: pilots 95 and 99 hold six zeros
   and drop R6, pilot 122 holds two zeros and drops R6), `validity.minRounds` 1 as the
   sibling parity definitions pin it, and `minPerGroup` 4 (the smallest drawn group,
   R4 group 2 and R5 group 3). No launch-height or
   penalty term (every deduction is 0).
4. **Landing on the declared tape.** The parallel run declares `tape-nz-f3j-side` for
   `landingDistance` and submits readings verbatim; the registry entry carries
   `replay.parallelRun.landingInstrument` with a `basisRef` naming scheme 11 and
   saying the tape composes with `60-f5l`'s table by identity.
5. **Ledger, not seed edit.** Differences from `60-f5l.json` become named ledger cells
   (triage kind 1, local variation: the club runs eRES on its F5J-style points, which
   is correct on both sides). Only cells that really differ; the drop is not an entry
   (c). The seed is not changed and the club's scoring is not added to the model.
6. **Pair character is `witness`, with honest limits.** The pair witnesses the seed's
   normalise-the-raw basis, its drop gate firing at six rounds, group handling with
   absent seats, and tape landing composition. It cannot witness the rulebook's 2
   points per second beyond 390 s or the 0-100 landing values against GS (no flight
   reaches 390 s; GS never awards the 100-point table). The registry `why` and the
   provenance say so.

## Test plan

- **Invariants** (pinned witness cells and the strict ledger; no new generators):
  1. **Oracle is the report.** `gs_report.py <slug> --write` reproduces
     `expected-result.json` byte for byte, and its R1-R6 per-round cells equal the
     persisted `Scores.NormalisedScore` for all 76 flown rows (13, 13, 13, 13, 12, 12
     by round) and 0 for the 14 absent slots; all 15 pilots are ranked, pilots 95 and
     99 tied on 0.
  2. **Window honesty.** Only R1-R6 cells are compared (90 raw, 90 normalised); R7-R10
     rows stay intact in `scores-raw.json` and no unflown placeholder is scored.
  3. **Parity is exact.** Replayed against its own class definition every raw,
     normalised and ranking cell equals GS (ledger size 0); the one drop fires on the
     same round per pilot as GS (all 15 `discards` lines equal), including pilots 95, 99
     and 122 dropping R6 on both sides.
  4. **No draw refusal.** The seed run binds `groupSize` 4, `flyoffSize` 1,
     `minNewGroup` 1 (`carryPenalties` unbound) and prescribes all ten drawn rounds (5/5/5,
     R4 6/4/5, R5 5/6/4) with no `prescribeDraw.*` refusal; only R1-R6 are entered and
     closed; the fly-off phase is never drawn.
  5. **Landing agrees on the tape.** Every one of the 76 readings is accepted on the
     declared tape (readings 55-100 and the off-tape 0); the seed awards each reading
     its table points (identity) and GS awards the scheme-11 points for it; the only
     raw-grain landing difference is that table, never the reading.
  6. **Both drops fire and coincide.** At six closed rounds the seed drops one round
     per pilot, the same round GS drops, so no total moves because of the drop itself.
  7. **Ledger is complete and minimal.** Every entry names a cell that really differs
     and every differing cell has one (strict ledger mode, no stale entry); each
     states GS's effective value and the seed's rule ref; the seven seed-declared
     `whenNotRecorded` metrics are disclosed with a P1 justification.
  8. **Placings are stated.** Each moved final placing names its pilot and the cell
     difference behind it; the 95/99 tie is predicted as a shared 14th with no ledger
     entry and recorded as measured.
  9. **Registry coherence.** `corpus.py regen --check` and `validate.py --registry
     tests/GliderscoreFixtures/corpus-registry.json` pass; the row is `done` with a
     `ledger` citation and its `why` counts match the landed ledger; the `60-f5l.json`
     seed line names the fixture (no `uncoveredReason`); `python3 -m unittest discover
     tests/GliderscoreFixtures/extract` passes.
- **Predicted ledger shape (my arithmetic over the persisted cells, to be measured
  at run time).** Raw: all 76 flown cells differ (the seed's 2 points per second plus
  the 0-100 table against GS's 1 point per second, the 300 s overrun deduction on four
  flights and the 5-50 table); the 14 absent slots agree at 0. Normalised: about 60 of
  the 90 cells (the two rate/landing bases give different group ratios, GS also rounds
  half-up to whole numbers; the winner changes in R1 group 2, pilot 82 in GS against
  pilot 83, and R2 group 2, pilot 105 against 83). Final placings: not exact. GS order
  75, 105, 80, 104, 83, 77, 86, 102, 82, 100, 88, 134, 122, then 99 and 95 tied; seed
  order 75, 105, 83, 80, 104, 102, 77, 86, 82, 100, 88, 134, 122: pilots 83 (5th to 3rd),
  80 (3rd to 4th), 104 (4th to 5th), 102 (8th to 6th), 77 (6th to 7th) and 86 (7th to
  8th) move, the other places are predicted equal. Total values differ everywhere and
  are not ledger entries (the run compares placings). Pilots 95 and 99 are predicted to
  share 14th in the seed run as in GS, so no ranking line for them. Expected registry `expect`: raw
  split, normalised split, ranking split. If the measured placings differ from this,
  the ledger records the measured ones.
- **Scenarios** (registry cases run by `GliderscoreReplayTests.Replay_matches_GliderScore`;
  no new feature files), each on both stores (`SOARSCORE_TEST_STORE`):
  - *`f5l-nz-nats-2024 / parity`.*
  - *`f5l-nz-nats-2024 / parallel-run / 60-f5l`.*
  - Unchanged: every other fixture's replay case.

## Work items

- **WI-1 - slice.** Extract the NZ master to scratch and commit only comp 128's rows
  as `tests/GliderscoreFixtures/f5l-nz-nats-2024/extract/`, cut as the ales slice was
  (`Comps`, `CompPilots`, `Scores`, `DBParams`, `comps-field-provenance`, `Dur`, and
  the `LndgNames`/`LndgPoints` rows of scheme 11). The master `.mdb` is never staged.
  No server-only table.
- **WI-2 - oracle.** Write the oracle block (Decision 1, `discardUnit` `round`). Run
  `gs_report.py f5l-nz-nats-2024 --init-from-extract 128 <oracle-spec.json>` with the 15
  pilots' `Pilots.json` rows present in the fixture's `extract/` (copied from the
  scratch extract and removed before staging), so `entries.json` carries all 15 names.
  The triage block is the NZ-master form (`f3b-nz-series-2`): `UseTeams`,
  `UseTeamProtection`, `NbrForTeamScore` plus `CompSeriesNo`, `PrelimCompNo` and
  `MergedComps` from comp 128's `Comps` row. Hand-extend `competition.json` with
  `lookups.landingSchemes` = `[{LndgNo: 11, Name: "F5J Enter Landing", points: [the 18
  LndgPoints rows]}]` (the init writes no `lookups` block and `validate.py` rule 2
  fails without it). No server-only fields. Then `gs_report.py --write`; check
  invariant 1.
- **WI-3 - class definition and provenance.** Author `class-definition.json`
  (Decision 3, drop tie-break `Latest`) and `provenance.json` (source, extraction, derivation, window facts, the
  club-vs-rulebook scoring facts of Premises (a), the drop facts, oracle by
  `gs_report.py`).
- **WI-4 - parity.** Register the fixture (`corpus-registry.json`: parity mode,
  `proxy-gs-report` oracleRef, notes) and run parity; fix fixture data until exact.
  A parity difference that is a model gap is a backlog stub, not a change.
- **WI-5 - parallel run.** Add the `parallel-run` mode,
  `replay.parallelRun.landingInstrument` (Decision 4) and
  `parallel-run/60-f5l.json`: the parameter bindings of invariant 4 with derivations
  (`groupSize` 4 smallest drawn group; `carryPenalties` disclosed unbound), seven
  `metricMappings` disclosures, R7-R10 in `excludedOracleCells`; triage every
  difference (Decision 5); record counts by grain and cause; `seedPairing`
  `witness`/`done` with its `why` and `ledger` citation (`rule f5l.md 5.5.12.11.1`,
  `rule f5l.md 5.5.12.11.2`, `rule f5l.md 5.5.12.12`), stating the Decision 6 limits.
- **WI-6 - regen and gate.** Drop `uncoveredReason` from the `60-f5l.json` entry in
  `seeds`, and fix the two generated-doc lines it stales in
  `tests/GliderscoreFixtures/extract/templates/index.md` ("F5L/F5B families - still
  absent entirely") and the `70-f3f.json` `uncoveredReason` ("records the sibling
  F5L/F5B absence"), so only F5B stays absent. Also correct the D6 divergence line of that template
  (about :173-176), which says every drop threshold crossed so far is custom
  (8; 5/9; 6/12) and that the drop-config columns are unset on all 168 `Comps` rows of
  the NZ master: they are populated on every row, and the NZ-master fixtures cross 5,
  6 (comp 128) and 12 (`f3k-june-2020`, where a default and a club choice cannot be
  told apart). `corpus.py regen`, `validate.py`, the
  extract unit tests, then the full gate on both stores: build, tests, `dotnet format
  --verify-no-changes`, `build/check-inspections.sh`, strict ledger mode,
  `build/check-citations.sh` silent.

## Acceptance criteria

- [x] `f5l-nz-nats-2024` parity replay passes with a ledger of 0: 90 raw and 90
  normalised cells compared (76 flown, 14 absent slots at 0), 15 pilots ranked,
  placings equal to the oracle, on sqlite and postgres.
- [x] `f5l-nz-nats-2024` replays against `60-f5l` with no draw refusal (ten rounds
  prescribed, `groupSize` 4, no fly-off drawn); strict ledger mode passes with every
  difference explained; measured counts by grain and cause, the moved placings by
  pilot and the 95/99 tie outcome are recorded in the completion note.
- [x] Every other fixture's replay case passes unchanged on both stores.
- [x] `parallel-run-mapping.md` and `index.md` show the fixture and no longer list
  F5L as absent (regenerated); `corpus.py regen --check`, `validate.py --registry ...`
  and the extract unit tests pass.
- [x] `gliderscore/NZContests.mdb` is untracked; nothing under `src/`, `tools/` or
  `docs/` changes.

## Cross-reference (house rule 2)

No conflict found. `docs/users.md` (Organiser, Pilot) is served; NFR-1 and NFR-2 hold
(all variance sits in the fixture's class data, the declared tape and the ledger; the
club's eRES scoring is not added to the model); NFR-4 holds (the pending 95/99 tie
gates nothing). `docs/rules/f5l.md` 5.5.12.11.1 (2 points per second, 390 s cap),
5.5.12.11.2 (0-100 landing table) and 5.5.12.12 (drop beyond five rounds) are cited as
the seed's side of the ledger and not edited. `kanban/deferred-decisions.md` "Flyoff-phase
draws" is respected (no second phase is drawn). No new domain concept is introduced.
Comp 169 (F5L eRES Nats 2026: 4 groups, 17 pilots, 4 rounds, `GroupScoreOption` 0, same
club scoring) is a possible later pair, not part of this story.

## Completion note (2026-11-24)

**Track:** standard. NZ master comp 128 is now the fixture `f5l-nz-nats-2024` (R1-R6 of
10 drawn rounds; 76 flown rows plus 14 absent zero slots); no change under `src/`,
`tools/` or `docs/`, and no harness change (the `groupSize` binding to the smallest
drawn group already existed). `60-f5l.json` is now a witnessed seed.

- **Parity:** exact against the fixture's own class definition; ledger 0, 90 raw and 90
  normalised cells compared, 15 pilots ranked, all 15 discards lines equal (the drop's
  tie-break is `Latest`: pilots 95, 99 and 122 drop R6); sqlite and postgres.
- **Parallel run against `60-f5l.json`:** no draw refusal (`groupSize` 4, `flyoffSize` 1,
  `minNewGroup` 1, `carryPenalties` unbound and disclosed); 154 cells differ in 3 ledger
  entries, all triage kind 1, strict ledger mode passes. Raw 76 cells: the club scores
  eRES on F5J-style points (1 point per second to a 300 s target with the overrun
  deducted, plus the scheme-11 tape reading as 5-50 points), the seed scores 2 points per
  second plus the 0-100 landing table (`5.5.12.11.1`, `5.5.12.11.2`), so every flown
  cell differs by 128 to 362 points. Normalised 60 cells (40 higher, 20 lower in the
  seed; group winners change in R1 group 2, 82 to 83, and R2 group 2, 105 to 83).
  Ranking 18 lines for 6 pilots: 83 5th to 3rd, 80 3rd to 4th, 104 4th to 5th, 102 8th
  to 6th, 77 6th to 7th, 86 7th to 8th; the other nine placings agree, and pilots 95 and
  99, who never fly, share 14th on both sides with no ledger line.
- **Drop:** fires on the same round on both sides for all 15 pilots (`5.5.12.12`), so it
  is a ledger note, not an entry.
- **Honest limits (Decision 6):** the pair cannot witness the rulebook's 2 points per
  second beyond 390 s (no flight passes 304 s) or the 0-100 landing values against GS.
- **Gates:** full gate passed except one `CorsPreflightSmokeTests` failure on sqlite, the
  intermittent failure already in `kanban/tech-debt.md` (passes alone on both stores).
  Code review found the data, oracle and ledger correct; four findings (a false "first
  NZ-master fixture where the drop fires" claim in the template, registry notes and this
  story's WI-6, a wrong round cited for pilot 102, a missing `CompPilots.json` checksum, a
  formula nit) were fixed. Another Claude session was running tests on the same machine
  during the gate.
- **Index template:** the D6 line now says the NZ master populates `Drop1AtRound` on all
  168 rows (5 on 58, 6 on 43, 8 on 12, 12 on 19, 99 on 36) and that the NZ-master fixtures
  cross 5, 6 and 12; the F5L-absent lines are gone, so only F5B stays absent.
