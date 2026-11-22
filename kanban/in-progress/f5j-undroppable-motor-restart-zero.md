# Story — Keep a motor-restart zero out of the F5J drop-worst

**Started:** 2026-11-23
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

## Test plan

- **Invariants** (CsCheck, `Soarscore.Domain.Tests`):
  - With an empty infraction list, the scored result equals today's result for every input
    (existing classes are untouched).
  - A cell zeroed by a listed infraction is never the dropped cell, whatever the other
    cells' scores.
  - It still counts in the total: total = sum of cells − the dropped eligible cell.
  - The dropped cell is the lowest eligible cell, with the tie-break unchanged.
  - When fewer eligible cells exist than `DropCount`, only that many are dropped; an
    undroppable cell is never taken instead.
  - A cell zeroed by any unlisted cause (outside the 75 m, `launchOutsideCorridor`) stays
    droppable.
  - An undroppable zero still counts as a completed round toward
    `ApplyWhenRoundsCompletedAtLeast`.
  - On a by-round drop, a round with several flights is undroppable if any flight in it was
    zeroed by a listed infraction.
- **Adoption check** (next number after 26): every listed infraction type exists in the
  class's penalty definitions and has a `ZeroFlight` effect; otherwise the definition is
  rejected.
- **Scenarios:**
  - `ScoringACompetition.feature`: "A motor-restart zero is kept and the next-lowest round
    is dropped" (pilot with rounds 600, 0 by restart, 362, 580 and a drop of one: total is
    600 + 0 + 580 = 1180 and the 362 comes off).
  - Same feature: "A zero for any other cause is still dropped as the worst round".
  - Same feature: "A class without the opt-in drops the motor-restart zero".
  - `RecordingAGliderscoreFixture.feature`: the South Island parallel run against the
    variant class, showing pilot 131 at 5787.4 with round 8 discarded.

## Work items

- **WI-0** *(owner-gated paperwork, house rules 4 and 7)* Propose wording for the
  glossary's Round entry, the class diagram's `DropPolicy` and `aggregate-roots.md`, and
  get approval before any `docs/` edit: "a drop policy may name infractions whose zeroed
  flights cannot be dropped". Reconcile the three in this story.
- **WI-1** Add the infraction-type list to `DropPolicy` in `ClassDefinition.cs`, serialised
  only when non-empty, and the adoption check above.
- **WI-2** Make the drop candidate selection in `ScoringService.cs` read the list
  generically (no discipline branch), for the by-round and by-task dimensions.
- **WI-3** Add the GliderScore-parity F5J variant class to `tools/Soarscore.SeedData/`,
  emit its JSON, and register it in `corpus-registry.json`.
- **WI-4** Replay: make the harness record a `propellerTurningAfterRun` infraction on a row
  whose `F5JMotorReStarted` is true when the comp's `F5JMotorRestartOption` is 1 (today
  these rows ride the flight-less placeholder, `ReplayDriver.cs`). Re-point
  `f5j-nz-south-island`'s pairing to the variant and regenerate `parallel-run-mapping.md`
  (`python3 extract/corpus.py regen`).
- **WI-5** Delete the two D6 entries (pilot 131's total and discard) from
  `tests/GliderscoreFixtures/f5j-nz-south-island/divergences.json`; both grains run exact.

## Acceptance criteria

- A variant-class competition with a restart zero and a drop of one keeps the zero in the
  total and drops the lowest other round (the example above, through the API).
- The same data on `30-f5j.json` drops the zero, as now.
- The South Island parallel run reports pilot 131 at 5787.4 with round 8 discarded, with no
  ledger entry.
- Every other seed class's JSON content hash is unchanged.
- The adoption check rejects a listed infraction that does not exist or has no
  `ZeroFlight` effect.
- Build, tests, `dotnet format --verify-no-changes` and `build/check-inspections.sh` pass.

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
