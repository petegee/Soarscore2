# Story — Keep a motor-restart zero out of the F5J drop-worst

**Started:** 2026-11-23
**Red commit:** 73fafd6ca807048371456a403b7e6cb3bd54110d
**Raised:** 2026-11-20 (found while correcting the GliderScore oracles in
`kanban/completed/gliderscore-oracle-ignores-gs-drop.md`; not fixed there, per house rule 6)

## What

GliderScore has a per-comp F5J switch, `F5JMotorRestartOption`. At 1 ("allowed but cannot
discard") a flight zeroed for a motor restart stays in the pilot's total as an undroppable
zero: the drop-worst skips it and takes the lowest other round. Soarscore's class model has
no way to say this, so its drop-worst takes the restart zero as the lowest score. Add the
rule to the class model so a class can state that a zero from a motor restart cannot be
dropped.

## Why it matters

The **Organiser** and **Pilot** (`docs/users.md`) read the drop-worst as "the worst round
comes off". With the switch on, GliderScore keeps the restart zero and drops a real flight.

Worked example, NZ South Island F5J (`f5j-nz-south-island`), pilot 131: round 6 is a motor
restart (zero). His other scores run from 362.2 (round 8) up. GliderScore drops round 8:
6149.6 - 362.2 = 5787.4. Soarscore drops the zero from round 6 and shows 6149.6.

## Before starting

- Check the FAI F5J rule text for this: `docs/rules/f5j.md` states the drop-worst but is
  silent on restart zeros, so the rule may be GliderScore's own and the owner decides
  whether Soarscore follows it (`docs/rules/` is read-only).
- The parity ledger `tests/GliderscoreFixtures/f5j-nz-south-island/divergences.json` holds
  the two entries (pilot 131's total and discard) that this story removes.

## Decisions (owner, 2026-11-20)

**Track:** full — it changes drop-worst, a scoring behaviour: test-first, red tests locked.

1. **Soarscore follows GliderScore, as an opt-in per class.** FAI F5J stays as it is
   (`5.5.11.13`: the lowest round score is dropped, no exemption). A class that wants
   GliderScore's behaviour declares it; no competition-level switch, so NFR-1 holds. The
   FAI text (`5.5.11.1.3`, `f5-electric-2026.md:709-713`) says a restart zero "can be
   dropped" — an optional local rule at World Cup and Open events — and GliderScore's
   undroppable zero departs from it. Owner decision 2026-11-20: the variant class takes that
   departure on purpose, and its provenance note says so. `30-f5j.json` keeps the FAI
   behaviour.
2. **Mechanism: the drop policy lists infraction types.** `DropPolicy` gains an optional
   list of infraction types; a cell whose flight was zeroed by a listed infraction is not a
   drop candidate. No new metric: F5J already has the `propellerTurningAfterRun` infraction
   with a `ZeroFlight` effect (`5.5.11.7 g`, `tools/Soarscore.SeedData/SeedF5J.cs`). The
   list is additive (NFR-2): omitted or empty means today's behaviour and unchanged content
   hashes for every existing class.
3. **The list starts with `propellerTurningAfterRun` only.** A landing more than 75 m from
   the spot zeroes the whole flight but is droppable, like any other zero. Any other infraction joins the list only once the owner names the
   source; adding one is a data change to the variant class.
4. **A GliderScore-parity F5J variant class carries the opt-in**, on the
   `SeedNzF3kGliderscore` precedent. `30-f5j.json` is unchanged, and Christchurch (a comp
   whose `F5JMotorRestartOption` is null) stays paired with it.
5. **The parity fixture is fixed too (owner, 2026-11-23, plan-audit option A).**
   `f5j-nz-south-island` replays in two modes: the parity mode against its own
   `class-definition.json` (ledger `divergences.json`), and the parallel run against a seed
   class (ledger `parallel-run/<seed>.json`). Pilot 131's D6 entries are in the parity
   ledger, so the fixture's own class definition declares the infraction and lists it on its
   drop, and both modes then agree with GliderScore.

## Test plan

- **Invariants** (CsCheck, `Soarscore.Domain.Tests`):
  - With no infraction list on the drop policy, the scored result equals today's result for
    every input (existing classes are untouched).
  - A cell is undroppable when the entry selected for it (after the re-flight collapse)
    carries a recorded penalty whose infraction is listed, at flight or entry scope. An
    undroppable cell is never the dropped cell, whatever the other cells' scores.
  - Aggregate = sum of cells − the sum of the dropped cells, and no dropped cell is
    undroppable (this covers a drop count above 1).
  - The dropped cell is the lowest eligible cell, with the tie-break unchanged.
  - When fewer eligible cells exist than `DropCount`, only that many are dropped; an
    undroppable cell is never taken instead.
  - A cell zeroed by any unlisted cause (outside the 75 m, `launchOutsideCorridor`) stays
    droppable.
  - An undroppable cell still counts as a completed round toward
    `ApplyWhenRoundsCompletedAtLeast` and as a result toward `ApplyWhenResultsAtLeast`.
  - On a by-round drop, a round is undroppable if any of its cells is undroppable.
  - If a re-flight replaces the penalised entry, the original entry's penalty no longer marks
    the cell; only the re-flight's own flight- or entry-scope penalties can. The Contest Director
    never grants a re-flight for a pilot's own motor restart, so a re-flight only arises when
    the whole group is re-flown and the original attempt, restart included, is annulled.
  - A listed infraction recorded at task-round scope does not mark a cell (it would outlive
    the re-flight that annuls it).
- **Adoption check 28** (`ClassDefinitionValidation.cs`, defect code
  `class-definition.check-28.<slug>`): every listed infraction type exists in the class's
  penalty definitions and has a `ZeroFlight` effect; otherwise the definition is rejected.
- **Scenarios:**
  - `ScoringACompetition.feature`: "A motor-restart zero is kept and the next-lowest round
    is dropped". Five completed rounds of 600, 0 (restart), 362, 580, 700 with the F5J drop
    (from five rounds): the variant keeps the zero and drops 362, so Score is 1880,
    PreDropScore 2242 and BestDroppedScore 362 (the API shows Score 1880 and that round 3,
    362, is the excluded round, through the existing "leaderboard excludes competitor 1's
    round 3 score" step; a Domain test on `ScoringService`'s result checks PreDropScore and
    BestDroppedScore, which `/competition-result` does not return).
  - Same feature: "A zero for any other cause is still dropped as the worst round" (same
    rounds, the zero from a landing outside 75 m: Score 2242).
  - Same feature: "A class without the opt-in drops the motor-restart zero" (`30-f5j`: Score
    2242).
  - `RecordingAGliderscoreFixture.feature`: the South Island fixture in parity mode shows
    pilot 131 at 5787.4 with round 8 discarded and a ledger of 0; the parallel run against
    the variant has the same raw and normalised splits as today (its two-entry ledger,
    unchanged) and exact placings.

## Work items

- **WI-0** *(owner-gated paperwork, house rules 4 and 7)* Propose wording for the glossary's
  Round entry (`docs/soaring-domain-glossary.md:55`) and the class diagram's `DropPolicy`
  block (`docs/soaring-domain-class-diagram.md:508`); `aggregate-roots.md:119` shows only
  dimension and drop count and may need no change. Get approval before any `docs/` edit:
  "a drop policy may name infractions whose zeroed flights cannot be dropped".
- **WI-1** Add `UndroppableInfractions` (JSON key `undroppableInfractions`) to `DropPolicy` in
  `ClassDefinition.cs` as a nullable `ImmutableArray<string>?` (like `PenaltyDefinition.PermittedScopes`) so a null is omitted
  from the JSON and no existing content hash changes; add adoption check 28 with defect codes
  `class-definition.check-28.undroppable-infraction-undeclared` and
  `class-definition.check-28.undroppable-infraction-not-zero-flight`.
- **WI-2** Add an `Undroppable` marker (default false) to `TaskRoundScore`; `ScoringService`
  sets it from the flight- and entry-scope penalties of the entry selected for the cell (after
  the re-flight collapse; task-round-scope records never mark), and `PhaseAggregator` (`ApplyByRoundDrop`, `ApplyByTaskDrop`) skips marked cells
  as drop candidates. Generic: no discipline branch.
- **WI-3** Add the GliderScore-parity F5J variant class to `tools/Soarscore.SeedData/`, emit
  its JSON, add it to `Corpus.All` and raise `Corpus.ExpectedCount` from 18 to 19 in
  `Corpus.cs`, and register it in `corpus-registry.json`
  (`seeds`). The file is `31-f5j-gliderscore.json`, with the
  same name as `30-f5j` and version "FAI F5 Electric 2026 ed.2 (GliderScore restart parity)".
- **WI-4** Replay: when a row's `F5JMotorReStarted` is true and the comp's
  `F5JMotorRestartOption` is 1, the harness records a `propellerTurningAfterRun` infraction at
  **entry** scope through `/record-entry-penalty` (the row has zero time, so no flight is
  opened and a flight-scoped record is refused). Other pilots' flown-round counts do not
  change. Re-point `f5j-nz-south-island`'s parallel-run pairing to the variant (registry
  `modes[].seed` and `seedPairing`), add `parallel-run/<variant>.json` carrying the two
  existing triaged differences, rewrite its provenance (today's note says the harness emits no
  infraction), rewrite the fixture's `seedPairing.why` (it still says the restart row is
  "undroppable in GS only"), update `85c-nz-f5j-ndc`'s `uncoveredReason` (it says South Island
  chose `30-f5j`) and `86-nz-x5j`'s (it says all three F5J-family fixtures pair with
  `30-f5j.json`) to name the variant, move `f5j-nz-south-island/parallel-run/30-f5j.json` to
  `parallel-run/<variant>.json` (rewritten, not left behind), and regenerate `parallel-run-mapping.md` (`python3 extract/corpus.py regen`).
- **WI-5** Declare `propellerTurningAfterRun` (zero-flight) in the fixture's own
  `class-definition.json` and list it on its by-task drop; record why in `provenance.json`;
  delete the two D6 entries from `divergences.json`; set the registry's parity `ledgerSize`
  from 2 to 0. The parity total and discard checks run exact.

## Acceptance criteria

- The first scenario above: the variant keeps the restart zero; the API shows Score 1880 and
  round 3 (362) excluded, and the Domain test shows PreDropScore 2242 and BestDroppedScore 362.
- The same data on `30-f5j.json` drops the zero (Score 2242), as now.
- The South Island fixture reports pilot 131 at 5787.4 with round 8 discarded in parity mode
  with a ledger of 0; the parallel run against the variant has the same raw and normalised
  splits as today (its two-entry ledger, unchanged) and exact placings.
- Every other seed class's JSON content hash is unchanged.
- Adoption check 28 rejects a listed infraction that does not exist or has no `ZeroFlight`
  effect.
- Build, tests, `dotnet format --verify-no-changes` and `build/check-inspections.sh` pass.

**Plan-audit note (2026-11-23):** the first audit corrected the check number (28, in
`ClassDefinitionValidation.cs`), the drop wiring (`PhaseAggregator.cs`, not
`ScoringService.cs`), the ledger the D6 entries live in (decision 5 and WI-5), the
four-round example (the drop needs five rounds) and the invariants above.

## Before starting (re-verify, rule 8)

- Whether a restart row recorded as a `ZeroFlight` infraction (flown, zero) scores the same
  as today's flight-less placeholder everywhere except the drop. GliderScore ignores
  placeholder rounds in its drop (see `kanban/completed/gliderscore-oracle-ignores-gs-drop.md`),
  so WI-4 must not change which rounds count as flown for other pilots.
- `5.5.11.7 g` zeroes a propeller still turning after the 30 s motor run; the harness maps
  GliderScore's restart flag to that infraction. State this as a provenance note in the
  fixture, as the flag is GliderScore's own wording (confirm with the `fai-rules` skill).
- That story's oracle work lands first; this story's WI-5 edits the same ledger.

- **Settled (owner, 2026-11-20):** a landing beyond 75 m zeroes the whole flight, as
  `5.5.11.7 d` and `F3J.5.1` say and `SeedF5J.cs:107-110` models. That zero stays droppable;
  only the motor-restart zero is undroppable in the variant.

**Second audit (2026-11-23):** the API returns only Score, Disqualified and Placing, so
PreDropScore and BestDroppedScore are checked in a Domain test; the parallel run compares no
totals or discards, so the pilot 131 total and discard are parity-mode checks; a re-flight
annuls the restart (owner: the CD never re-flies a restart on its own, so only a whole-group
re-flight reaches it), so task-round-scope records are not read; `Corpus.ExpectedCount` and
two stale registry texts joined WI-3 and WI-4.

**Third audit (2026-11-23):** the re-flight invariant now allows a re-flight's own restart to
mark its cell; the parallel-run claim is the unchanged two-entry ledger plus exact placings;
the contract names (`UndroppableInfractions`, the two check-28 codes, `31-f5j-gliderscore.json`)
are fixed; the `86-nz-x5j` registry text and the old parallel-run ledger file joined WI-4.
