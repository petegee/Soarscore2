# Story stub - 2020 NZ NATS F3J (NZ master comp 48) parity and parallel run

**Started:** 2026-11-24

**Correction 2026-11-24 (plan audit, owner-approved):** adding the tape is a small `src/`
edit (the tape count), so the acceptance criterion and WI-1 now list the places; the
predicted ledger is 0 cells (Decision 4 makes any band/award difference a stop); invariant 8
cites FAI rules as `rule f3j.md F3J.10.5`; WI-1 builds the tape from the existing tape's
cut-offs.

**Raised:** 2026-11-23 (owner: add this F3J competition from the NZ master to the
parallel-run set)

**Refined:** 2026-11-24 (product-owner; premises re-verified against a fresh extract of
`gliderscore/NZContests.mdb` and the tree; nothing built). **Owner decision
2026-11-24:** Decision 4 = Option A (declare a second tape for the club's hybrid
landing entry). Corrections to the stub: 13 registered pilots in groups of 5/4/4 (not
12 in 3 groups of 4); `RoundOrTruncate` 1, so the rounding grids coincide and this is
a near-twin, not a witness; the late-landing setting is live but unexercised; the drop
cannot be shown *not* firing at round 7; landing scheme 4 is a hybrid the declared
`tape-nz-f3j-side` cannot take.

## What

Curate NZ master comp 48, "2020 NZ NATS F3J" (GS class `F3J`, 2020-01-01), as a
fixture, build its oracle with `gs_report.py` (skill `gs-oracle-from-report`), run
it in parity against its own class definition, then parallel-run it against
`tools/Soarscore.SeedData/json/50-f3j.json` and land the ledger. The pair needs one
new declared tape (Decision 4) so that the club's landing readings replay verbatim.

## Why it matters

Comp 48 scored exactly 8 rounds against a drop-at-8 setting, so it checks the drop
threshold from the one side the data can show: the drop fires at the eighth scored
round. Example: with the drop, pilot 77 leads on 6999.8 and pilot 86 is 2nd on 6993.4;
without it, pilot 86 would lead on 7982.7. If Soarscore dropped a round early, late or
never, the top two would swap or the totals would be off by that round's score. The
data cannot show that the drop does *not* fire at 7 (a drop at 7 would also have fired
by 8), so the story does not claim it. It is also the first F3J pair whose landing
readings mix tape points and whole metres, and the first replay of `50-f3j` on a
declared tape. Serves the Organiser and Pilot (`docs/users.md`).

## Premises re-verified 2026-11-24 (kanban rule 8)

- **MDB facts.** Comp 48: `Comps` `Drop1AtRound` 8, `DropScoreOption` 0,
  `GroupScoreOption` 1, `GroupScoreDecimals` 1, `RoundOrTruncate` 1 (truncate),
  `CompSeriesNo` '0', `PrelimCompNo` -1, no teams, retirements, re-flights, penalty
  rows or fillers. `OriginalRoundNo` = `RoundNo` on every row; no pilot twice in a
  round. `Dur`: target 600 s, `durLndg` 4, `durFlightPenalty` 1, `Dur.durPilotsMax`
  12, one timekeeper.
- **Field and groups.** 13 registered pilots hold a slot in all 10 drawn rounds, in
  groups of 5/4/4 (R1 5/4/4, R2 4/5/4, R4 4/4/5). Pilot 78 holds a slot every round and
  never flies, so 12 pilots fly. Pilot 101 is unflown in R7 and R8, so R7 group 1 and
  R8 group 3 have 3 flown pilots. No group has a lone pilot, so no filler or dummy is
  involved (example, R1 group 1: pilot 78's empty slot sits beside 75, 77, 82 and 95).
- **Scored window.** R1-R8: 94 rows `Updated='True'` (R7 and R8 hold 11 of 13 slots); R9-R10
  are all-`False` placeholders and go in `excludedRounds` (GS's drop looks only up to
  the last updated round). Of the 94, 88 hold a flight time and 6 have 0 s (pilot 97
  R3, 77 R4, 80 R7, 131 R5, R6 and R7). Seven rows have `LandingOver75m` true (pilots 97,
  77 and 80 once each, 131 four times); all score 0 except pilot 131's R4 row (a 0.5 s
  flight). The seed's `restedWithin75m` default of true gives the same cells: a
  disclosure, not a difference.
- **Raw formula.** Over all 94 rows raw = flown seconds + the scheme-4 award, 0
  mismatches. Times are packed mm:ss, so 949.5 means 589.5 s.
- **Normalisation grid.** All 94 normalised cells equal `raw / group max * 1000` truncated
  to 0.1 (94 of 94; half-up matches only 60). The seed's normalise is Truncate 0.1, so the
  grids coincide (`f3j-international` has `RoundOrTruncate` 0, which is why it split).
  Example: pilot 75's R1 raw is 688.5 and the group winner's is 692.2; 994.65 is stored as
  994.6 by GS and truncated to 994.6 by the seed. Character: a **near-twin**.
- **Landing scheme 4 "F3J Enter Pts to 2m" is a hybrid.** Within 2 m the club enters points
  directly (readings 91-100); beyond 2 m it enters whole metres (readings 3-15). The data has
  72 landed readings: 57 in 91-100 and 15 metre readings with distinct values 3, 4, 6, 7, 8, 9,
  10, 11 and 14. `tape-nz-f3j-side` has marks 100..91, 90, 85, ..., 30 and off-tape 0, so a
  metre reading such as 4 is not a mark and would be refused with
  `captureMeasurement.readingNotOnScale` (`src/Soarscore.Domain/Entries/Entry.cs:472`).
  Sending every reading as a distance would score 55 or more rows as 91 m, which is 0
  points; the harness has a "no decoding" rule. The seed's landing table and scheme 4 award
  the same for every reading in the data once each reading is read as the club meant it.
- **Late-landing setting.** `durFlightPenalty` 1 is live, but `FlightScoreDeduction` is 0 on
  all 130 rows and the seed declares no late-landing metric, so nothing is captured either
  way: setting live, 0 rows carry it, not exercised.
- **Drop.** Final totals exist only for the 8-round window and show the drop firing. Zero
  cells are dropped for pilots 77, 80, 97, 101 and 131; the seed's `Latest` tie-break and
  GS's choice among tied zeros change no total.
- **Seed shape.** `50-f3j` has two phases (Preliminary and Flyoff) and a group floor
  `minPerGroup` 6 with enforcement "Should", which only warns (as `f5l-nz-nats-2024` with its
  never-flying pilots): no draw refusal is expected, but it is checked. `f3j-international`
  never drew its fly-off; here 10 preliminary rounds are drawn and 8 scored, with the
  fly-off phase present.
- **Runnability gates (`parallel-run-mapping.md`).** G1, G2, G3, G4 (no penalty rows, so the
  discretionary fallback is not exercised) and G6 pass; G5 passes only with the new tape
  (Decision 4).
- **Names.** Pilot names carry as in the existing NZ fixtures; no new redaction rule.

## Decisions

**Track:** standard - fixture data, registry, ledger and (Decision 4) one SeedData tape;
no change to `src/` behaviour (the only `src/` edits are the tape count and one stale comment, WI-1). A real scoring defect or model gap found in triage stops
the story: the fix is a new **full** story or a backlog stub (house rule 6).

1. **Scored window is R1-R8.** `excludedRounds` = [9, 10]; the drop must fall on a real
   score.
2. **Source is the NZ master only.** Comp 164 (F3J NZ Nats 2026, 7 pilots, 10 rounds all
   flown, groups of 4 and 3, scheme 3 tape marks verbatim, drop after the threshold) is the
   recorded alternate and a follow-up pair, not part of this story; it needs no new tape.
3. **Own class definition for parity.** `class-definition.json` mirrors GS: F3J flight time
   to a 600 s target, scheme-4 landing lookup keyed by the club's reading, normalise to 1000
   by group maximum with Truncate 0.1, drop 1 at round 8, `validity.minRounds` 1 like the
   siblings, equal places. Parity must be exact (ledger 0).
4. **Owner decision 2026-11-24 (Option A): declare a second tape.** Add a tape to
   `tools/Soarscore.SeedData` (catalogue `TapeCorpus.cs`) that is the club's hybrid scale:
   the points marks 100..91 for readings within 2 m, then whole-metre marks 3-15 for
   readings beyond 2 m, and off-tape 0. Its distance boundaries are the NZ F3J tape's
   (`NZ.4.12`, F3J.10.5 read backwards), so it composes with `50-f3j` by refinement; the
   awards come from the rulebook table, never from GS's scheme. The band each metre reading
   stands for (for example "4" for the band (3, 4] m) is **derived from scheme 4's
   LndgPoints rows in the extract and shown to the owner at start**; a metre reading whose
   scheme-4 award differs from the rulebook band's award is a stop, not a ledger entry.
   Options not taken: a per-row hybrid in the harness (rejected for F5J; breaks "no
   decoding"), or parking the comp (comp 164 stays the alternate).
5. **Landing on the declared tape.** The parallel run declares the new tape for
   `landingDistance`, readings verbatim (`replay.parallelRun.landingInstrument` with a
   `basisRef` naming scheme 4).
6. **Ledger, not seed edit.** Every difference from `50-f3j` becomes a named ledger cell
   (kind 1, local practice), only for cells that really differ. Prediction: a parallel-run
   ledger of 0 or a handful of entries, not the 18 of `f3j-international`.

## Test plan

- **Invariants** (pinned witness cells and the strict ledger; no new generators):
  1. **Oracle is the report.** `gs_report.py <fixture> --write` reproduces
     `expected-result.json` byte for byte, and its per-round cells equal the persisted
     `Scores.NormalisedScore` for each of the 94 flown rows and 0 for the 10 unflown slots (pilot 78 eight times, pilot 101 twice) in
     R1-R8.
  2. **Draw shape.** Each round draws groups of 5/4/4 (as the data); pilot 78 is
     drawn but never flies and ranks last; the seed's group floor warns and does not refuse.
  3. **Landing verbatim.** All 72 landed readings (57 points, 15 metres) are accepted
     verbatim on the declared tape (no `readingNotOnScale`), and each scores the same award
     under the tape and the seed's table as under scheme 4.
  4. **The drop fires at the 8th scored round.** Pilot 77 tops the field on 6999.8 and pilot
     86 is 2nd on 6993.4 in the oracle; R9-R10 are excluded.
  5. **Truncate grid.** Every normalised cell equals raw over the group maximum times 1000
     truncated to 0.1 (94 of 94), on both sides.
  6. **Parity is exact.** Replayed against its own class definition every raw, normalised
     and ranking cell equals GS (ledger 0); the five zero-cell pilots' dropped zeros change no
     total.
  7. **Finalisation with unscored rounds.** The seed's finalisation accepts 10 drawn rounds
     with 8 scored while the fly-off phase is present.
  8. **Ledger is complete and minimal** (strict mode, no stale entry): every entry names a
     cell that really differs; the parallel run compares placings, not totals; each states
     GS's effective value and the seed's rule ref in the closed citation form
     (`rule NZ.4.12`, `rule f3j.md F3J.10.5`); `ledgerSize` counts entries and each is single-grain.
  9. **Tape unit tests.** The new tape's marks are ascending by distance, every metre mark
     composes with `50-f3j`'s landing boundaries, and the catalogue test counts include it.
  10. **Registry coherence.** `corpus.py regen --check`, `validate.py --registry
     tests/GliderscoreFixtures/corpus-registry.json` and `python3 -m unittest discover
     tests/GliderscoreFixtures/extract` pass; the row is `done` with a `ledger` citation, its
     `why` counts equal the ledger and generated tables exactly, and no unchecked "first
     fixture" claim is made.
- **Predicted ledger shape (PREDICTION, to be measured at run time).** Raw and normalised:
  0 cells expected (every landing award and flight time agrees row for row, both sides
  truncate to 0.1; a metre reading whose scheme-4 award differs from its rulebook band is a
  stop, Decision 4); ranking: only tie-handling differences, if any. Zero difference is
  acceptable, since the pair is a near-twin; a witness it is not.
- **Scenarios** (registry cases run by `GliderscoreReplayTests.Replay_matches_GliderScore`;
  no new feature files), each on both stores: parity, and parallel-run against `50-f3j`.
  Unchanged: every other fixture's replay case.

## Work items

- **WI-1 - tape.** Build the new tape from `SeedTapeNzF3JSide`'s distance cut-offs and change
  only the reading labels (one scale, one transcription; do not retype the 23 cut-offs). Add the hybrid tape definition and catalogue entry in
  `tools/Soarscore.SeedData` (new file beside `SeedTapeNzF3JSide.cs`, comments self-contained
  and citing `NZ.4.12`), with a header comment listing the seeds it composes with, and update every
  place that counts the tapes: `src/Soarscore.Application/Tapes/TapeView.cs`
  (`ExpectedTapeCount` 4 to 5), the "all four files" comment in `TapeIntegrity.cs`,
  `TapeCorpus.cs` (count and header list), `tests/Soarscore.Domain.Tests/TapeLandingScaleProofTests.cs`,
  `tests/Soarscore.Application.Tests/Tapes/TapeCatalogueTests.cs`,
  `tests/Soarscore.Acceptance.Tests/Tapes/TapeCatalogueHostTests.cs`, the scenario "A fresh
  deployment lists the four pinned tapes" in `ServingTheTapeCatalogue.feature` and its step text
  in `ServingTheTapeCatalogueSteps.cs`, the "four landing tapes" comment in `Dockerfile`, and the
  emitted tape JSON under `tools/Soarscore.SeedData/json/tapes/` (committed, CI's drift check).
  The tape ships in the served catalogue (`GET /tapes`), so Organisers can declare it. Show the mark table to the owner before building on it. If the
  tape builder cannot express non-monotone readings or the metre marks, stop and report; do not
  reshape the harness.
- **WI-2 - slice.** Extract the NZ master to scratch and commit only comp 48's rows as
  `tests/GliderscoreFixtures/<slug>/extract/`, cut as the sibling NZ slices were (`Comps`,
  `CompPilots`, `Scores`, `DBParams`, `comps-field-provenance`, `Dur`, and the `LndgNames`/
  `LndgPoints` rows of scheme 4). The master `.mdb` is never staged; no `Pilots.json`
  committed.
- **WI-3 - oracle.** Write the oracle block (Decision 1). Run `gs_report.py --init-from-extract
  48 <oracle-spec.json>` with the 13 pilots' `Pilots.json` rows present in `extract/` (removed
  before staging); hand-extend `competition.json` with `lookups.landingSchemes` (scheme 4);
  triage block in the NZ-master form. Then `gs_report.py --write`; check invariants 1, 4, 5.
- **WI-4 - class definition and provenance.** Author `class-definition.json` (Decision 3) and
  `provenance.json` (source, extraction, derivation, scheme-4 facts, the hybrid-entry fact,
  oracle by `gs_report.py`, per-file sha256).
- **WI-5 - parity.** Register the fixture (parity mode, `proxy-gs-report` oracleRef) and run
  parity; fix fixture data until exact. A parity difference that is a model gap is a backlog
  stub and stops the story.
- **WI-6 - parallel run.** Add the `parallel-run` mode, the `landingInstrument` (Decision 5) and
  `parallel-run/50-f3j.json`; triage every difference (Decision 6); record counts by grain and
  cause; `seedPairing` `done` with its `why` and `ledger` citation.
- **WI-7 - regen and gate.** `corpus.py regen`, `validate.py`, the extract unit tests, then the
  full gate on both stores: build, tests, `dotnet format --verify-no-changes`,
  `build/check-inspections.sh`, strict ledger mode, `build/check-citations.sh` silent.

## Acceptance criteria

- [ ] The new tape is in the catalogue, composes with `50-f3j`, and its mark table was shown to
  the owner; all 72 landed readings replay verbatim.
- [ ] The fixture's parity replay passes with a ledger of 0 on sqlite and postgres, 94 flown
  rows and the unflown slots of R1-R8 compared, 13 pilots ranked, pilot 77 first on 6999.8
  and pilot 86 second on 6993.4.
- [ ] It replays against `50-f3j` with no draw, binding or capture refusal; strict ledger mode
  passes with every difference explained; measured counts by grain and cause and the final
  placings are in the completion note.
- [ ] Every `Category=gliderscore` test passes unchanged on both stores.
- [ ] `parallel-run-mapping.md` and `index.md` show the fixture (regenerated); `corpus.py regen
  --check`, `validate.py --registry ...` and the extract unit tests pass.
- [ ] `gliderscore/NZContests.mdb` is untracked; nothing under `docs/` changes and `src/` changes only the tape count (`TapeView.cs` `ExpectedTapeCount` 4 to 5) and its stale comment.

## Cross-reference (house rule 2)

No conflict found. `docs/users.md` (Organiser, Pilot) is served; NFR-1 and NFR-2 hold (the
tape is declared data in SeedData, all variance sits in the fixture, tape, registry
declarations and ledger, and extension is additive). NZ refs follow the closed form
(`NZ.4.12` the NZ F3J tape; `NZ.7.4(d)(iii)` style). The pair has no penalty rows, so the
discretionary-penalty fallback is not exercised and `C.19.1` is not cited. Comp 164 is
recorded as the alternate pair. No new domain concept is introduced (a tape is an existing
concept).

## Completion note (2026-11-24)

- **Track:** standard. **Gate:** build, format, inspections and duplication clean; complexity
  passes with one recorded rise (`TapeCorpus.cs`, 3 lines for the fifth tape; baselines
  updated); solution tests 2643 passed; BDD 425 of 426 on sqlite and on postgres, the one
  miss each time being `CorsPreflightSmokeTests` (intermittent, already in
  `kanban/tech-debt.md`; 4 of 4 pass alone on both stores). **Code review:** data, oracle,
  tape and ledger found correct; four hygiene findings fixed (a stale step-method name, a
  comment grammar slip, a header that wrongly said the tape composes with `50-f3j` "by
  identity", and the 3 m and 4 m readings emitting as `3.0` and `4.0`).
- **New tape `tape-nz-f3j-hybrid`:** the club's "points within 2 m, whole metres beyond"
  entry, built from `tape-nz-f3j-side`'s 23 cut-offs with only the readings relabelled:
  readings 100 to 91 for bands up to 2.0 m, readings 3 to 15 for the bands (2, 3] m to
  (14, 15] m (awards 90, 85 down to 30), off-tape 0. Every scheme-4 row equals the
  `rule NZ.4.12` / `rule f3j.md F3J.10.5` band award, so Decision 4's stop did not fire. The
  catalogue now serves five tapes (`ExpectedTapeCount` 5, the only `src/` edits besides one
  comment).
- **Parity (`f3j-nz-nats-2020`):** ledger 0; flight time truncated to 0.1 s because GS stores
  half-second times; 94 flown rows and the unflown slots of R1-R8 compared, 13 pilots
  ranked; pilot 77 first on 6999.8, pilot 86 second on 6993.4, pilot 78 last on 0 (drawn
  every round, never flown). Undropped, pilot 86 would lead on 7982.7: the drop fires at the
  8th scored round.
- **Parallel run against `50-f3j.json`:** no draw, binding or capture refusal; ledger 0 cells
  (raw, normalised and ranking exact; 104 cells compared; near-twin, both sides truncate to
  0.1); 30 warnings from the seed's SHOULD group minimum of 6 across three groups for ten
  rounds; strict ledger mode passes. The ledger needed `excludedOracleCells` for R9-R10 and a
  `declaredInstruments` entry for the new tape.
- **Residual:** the parity class definition's lookup has no rows for readings 16 to 90 and
  would score readings 1-2 as 90; no real reading falls there, and it is fixture-only, not a
  model to copy. The oracle is `gs_report.py` over GliderScore's stored cells, not a real
  GliderScore report.
- **Recorded follow-ups:** `kanban/backlog/hidden-classes-and-tapes.md` (hide selected classes
  and tapes such as this one from the API); comp 164 remains the alternate F3J pair.

