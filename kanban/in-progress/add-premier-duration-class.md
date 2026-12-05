# Story — Add the NZ Class C (Premier Thermal Duration) seed class

**Raised:** 2026-12-06 (owner)

**Started:** 2026-12-06

## What

A seed class in `tools/Soarscore.SeedData` for the NZMAA national class C,
Premier Thermal Duration, flown under `NZ.5.3` of
`docs/rules/nz/source-docs/nzmaa-s5-soaring-2024.md` (October 2024 Rev 3.0; the
same text as `S05-Soaring.pdf`), with a rules page and a parallel run against the
2020 NZ Nationals Premier Duration competition.

## Why it matters

The Organiser, Contest Director, Scorer and Pilot (`docs/users.md`) cannot run
or score a Premier Duration contest: no seed class carries it.

## Decisions (owner, 2026-12-06)

1. **Flight points run to 600.** One point per full second up to 600, one
   deducted per second over. `NZ.5.3(e)(i)` says "up to a maximum of 360
   points"; this is read as an error, against the 10 minute flight of `(a)` and
   the deduction from 600 s of `(e)(ii)`.
2. **Landing points use the gliding table of `NZ.4.12`** (100 within 0.2 m down
   to 30 within 15 m, nothing beyond). `NZ.5.3` gives no table of its own.
3. **No dropped round and no fly-off. Ties share the place.**
4. **Silences:** flight time in whole seconds, truncated; normalised scores not
   rounded; round scores and the competition total floor at zero; a group needs
   at least 2 pilots; the Contest Director sets the re-flight group minimum.
5. **Timing ends at first touch of the ground** (`NZ.4.10(b)`), not when the
   model comes to rest as `NZ.5.3(e)(i)` words it.
6. **Contact with any person before the model comes to rest forfeits the landing
   points** (`NZ.4.10(d)`, wider than `NZ.5.3(k)(iv)`'s pilot or helper).
7. **The parallel run against the 2020 Nationals is in this story.**
8. **Approved:** add `docs/rules/nz/class-c-premier-duration.md`, list it in
   `docs/rules/nz/00-nz-general-rules.md`, and record Decisions 1, 2 and 5 on it.
   The source text is not edited.

**Track:** full — a new class definition is new domain behaviour.

## The class

- One 10 minute flight in a 720 s working time, 300 s preparation, flown in
  groups. Unlimited launches; the last flight counts (`NZ.5.3(a)`, `(d)`,
  `(f)(i)`, `(g)(i)`).
- Flight points per Decision 1. Landing points per Decision 2. Distance has no
  stated capture precision: rounded up to 0.1 m, so a model outside a band never
  earns it.
- No landing points if the model is airborne when the working time ends
  (`(e)(iii)`; time stops at the signal) or touches a person (Decision 6).
- Each group's winner scores 1000, others in proportion (`(j)`).
- At least 3 rounds, no maximum (`(i)(i)`).
- Re-flight: the entitled pilot's repeat replaces; others in that group take the
  better score (`(h)(i)`). Annulling a group (`(h)(ii)`) is a Contest Director
  act. `NZ.3.6(b)` repeat attempts exclude this class.
- No 75 m zero (`NZ.4.13(c)` reaches electric classes only) and no outside-field
  rule.

## Seed names

| | |
|---|---|
| Emitted file | `79-nz-c-premier-duration` |
| C# class (`.Definition`) | `SeedNzCPremier` |
| Number metrics | `flightTime`, `landingDistance` |
| Flags (absent: false) | `airborneAtWorkingTimeEnd`, `touchedByPerson` |
| Flags that zero that flight (absent: false) | `lostPart` (`(k)(ii)`), `launchDeviceThrown` (`(k)(v)`), `annulledForInfraction` (`(k)(i)`, `NZ.3.7`) |
| Penalties zeroing the round | `modelControlledByAnother` (`(k)(iii)`), `winchPulleyCameLoose` (`(k)(vi)`), `winchPartEjected` (`(k)(vii)`) |
| Penalties deducting 100 | `safetyAreaContact` (`(l)(iii)`, once per flight), `winchLineNotRetrieved` (`NZ.4.8(b)(iii)`) |
| Penalty disqualifying | `flagrantViolation` (`(k)(i)`) |
| Parameters | `minNewGroup` |

The flight annulments are flags, not penalties, because a zeroing penalty zeroes
the whole round, and a pilot may relaunch after losing a part. Both 100 point
deductions are recorded against the pilot's task round, so they come off after
normalising.

## Before starting

### Premises (rule 8; checked 2026-12-06)

- No seed class or `docs/rules/nz/` page covers Class C. The corpus has 21
  classes (`tools/Soarscore.SeedData/Corpus.cs`).
- On reading, the class is expressible as class data, close to the FAI F3J seed
  (`SeedF3J.cs`). A needed change under `src/` stops the story for the owner
  (NFR-1, NFR-2).
- The NZ GliderScore master lists "2020 NZ NATS Premiere Duration", CompID
  `2F0CBe9421c22`, `GSCompClass` `DurGeneral`
  (`tests/GliderscoreFixtures/extract/nz-master/comps-var-columns.json`).

### To confirm at start

- The competition's settings and scores have not been read: the extractor needs
  `access_parser` 0.0.6 (`tests/GliderscoreFixtures/extract/README.md`), which is
  not installed here. Ask the owner before downloading it, and check the file
  hashes the README pins.
- The competition was flown in January 2020 or thereabouts; the Class C text then
  in force has not been checked. The ledger states which edition it is compared
  with.
- If the club's scores contradict Decision 1, 2 or 5, report it to the owner
  before writing the ledger.

## Test plan

- **Invariants:**
  1. For whole seconds *t* from 0 to 720, flight points are *t* up to 600 and
     1200 − *t* above.
  2. Captured flight time is truncated to the whole second.
  3. Landing points never rise as distance grows, are 100 for distances above 0
     up to 0.2 m, 30 at 15 m, and 0 beyond 15 m. Exactly 0 m scores 0 (the paper
     "beyond the tape" convention).
  4. A flight airborne at the end of working time, or touching a person before
     rest, earns no landing points and keeps its flight points.
  5. Only the last flight scores. Adding or zeroing an earlier flight never
     changes the round's raw score.
  6. A last flight flagged `lostPart`, `launchDeviceThrown` or
     `annulledForInfraction` scores 0, with no fall-back to an earlier flight.
  7. When a group's best raw score is above 0, each valid pilot scores
     1000 × own ÷ best, computed in that order, with no rounding. An all-zero
     group and a pilot with no valid result score 0.
  8. A competition total is the sum of every completed round less recorded
     deductions, is never negative, and drops no round however many are flown.
  9. Equal totals share a place, the next total's place counts everyone above it,
     and no tie-break is pending.
  10. A `safetyAreaContact` deducts at most 100 per flight.
  11. Every reading of the F3J-side tape composes with the landing table.
  12. In the parallel run every ledger difference is explained, and the ledger is
      complete and minimal in strict mode.
- **Scenarios** (`tests/Soarscore.Acceptance.Tests/Features/`):
  - `ScoringACompetition.feature` — "A Premier Duration flight of 9:50 landing
    4 metres from the spot scores 675"; "A Premier Duration flight of 10:10 loses
    10 points for its overrun"; "A Premier Duration model still airborne when the
    working time ends earns no landing points"; "Only the last Premier Duration
    flight counts after a lost part".
  - `DiscretionaryPenalties.feature` — "A Premier Duration safety area contact
    takes 100 points off the total".
  - A registry case run by `GliderscoreReplayTests.Replay_matches_GliderScore`
    for the new fixture, parity and parallel run. All on both stores.

## Work items

- **WI-1** — The rules page and the `00-nz-general-rules.md` updates (its class
  table, and any passage naming who uses the `NZ.4.12` table), committed alone
  before the seed. The page notes the stale references in `NZ.5.3(d)(vii)`,
  `(e)(i)` and `(j)(ii)`.
- **WI-2** — The seed definition and its regenerated JSON, with everything that
  pins the corpus: `Corpus.cs` (entry, `ExpectedCount` 21 to 22, header
  comment), the seed tool's `README.md`, the tape composes-with comments, the
  counts in `TapeCatalogueTests.cs`, `ScoringCorpusPropertyTests.cs`,
  `NzF3KGliderscoreSeedPropertyTests.cs`, `TapeLandingScaleProofTests.cs` and
  `SeedingTheClassCatalogueSteps.cs`, and a hash in `DurationFlagHashTests.cs`.
  `build/check-duplication.sh` stays green; the landing table repeats F3J's.
- **WI-3** — Tests for invariants 1-11 and the scenarios.
- **WI-4** — Add the 2020 Nationals competition to the corpus (`gs-data-formats`
  and `gs-oracle-from-report` skills): slice, oracle, parity run, Class C
  parallel run, ledger with a rule ref for every difference, registry entry.
- **WI-5** — Follow through: `kanban/deferred-decisions.md` entries for the
  Decision 1, 2 and 5 readings; regenerate the corpus indexes; `validate.py
  --registry`, the extract unit tests and the story gate on both stores.

## Acceptance criteria

- [ ] `docs/rules/nz/class-c-premier-duration.md` exists in its own commit ahead
      of the seed; nothing else under `docs/` changes beyond
      `00-nz-general-rules.md`.
- [ ] The class catalogue serves Class C, and the seed drift guard passes.
- [ ] The invariants and scenarios pass on sqlite and postgres.
- [ ] The 2020 Nationals fixture passes parity and replays against Class C with
      every difference explained; counts, warnings and top placings are in the
      completion note.
- [ ] No change under `src/`.
