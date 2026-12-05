# Story — Add the NZ Class Q (F5K) seed class and run both NZ F5K comps against it

**Started:** 2026-12-05

**Raised:** 2026-12-05 (owner, from a review of the two F5K parallel runs)

## What

A seed class for NZ Class Q (NZ.7.8) in its standard contest format, and a
parallel run against it for `f5k-ni-round-2` and `f5k-nz-nats-2025`, replacing
their runs against FAI F5K.

**Both comps operated under NZ Class Q, not FAI F5K** (owner, 2026-12-05;
NZ.1.8(a): F5K is "currently flown to New Zealand rules. Refer CLASS Q").

## Why it matters

An Organiser running an NZ F5K contest has no class to pick: the only Class Q
seed is the four-round NDC format (`85d-nz-f5k-ndc.json`: raw scores, no drop,
tasks A, B, C and E, no tie-break). A Pilot checking Soarscore against the
club's results is shown the FAI rulebook's totals. On NI Round 2 (six rounds)
FAI drops nothing, while Class Q drops the lowest score. A Contest Director has
no Class Q tie-break or fly-off to resolve.

## Class Q against what the comps' GliderScore setup did

| Rule | Class Q | GliderScore |
|---|---|---|
| Drop lowest | 6 or more rounds (NZ.7.8(dd)(ii)) | from 5 |
| Task result | truncated to whole seconds (NZ.7.8(cc)(ii)) | half points kept |
| Normalised score | truncated to 1 decimal (NZ.7.8(cc)(v)) | rounded half up to 1 decimal |
| Launch height vs 60 m | free within 2 m, 1 per metre to 6 m, 2 per metre beyond (NZ.7.8(hh)(v)–(vii)) | FAI ladder: +0.5, −1, −3 per metre |
| Landing outside the Launch and Landing Area | flight scores zero (NZ.7.8(l)(iv)) | −10 |
| Task A and D total flight time | at most 585 s (NZ.7.8(ll)(i), (iv)) | not capped |
| Bonus on a flight under 30 s | no such limit stated | paid (minimum flight time 0) |

## Decisions (owner, 2026-12-05)

1. `f5k-ni-round-2` and `f5k-nz-nats-2025` operated under NZ Class Q.
2. **GliderScore's "landed out of pilot area" tick means outside the Class Q
   Launch and Landing Area, and the flight scores zero** (NZ.7.8(l)(iv)).
   NZ.7.8(cc)(iii) also mentions a penalty for it but gives no amount.
3. **Task A and D total flight time caps at 585 s**, the tasks' own number, not
   the working time less one second per scored flight of NZ.7.8(w)(v).
4. **Standard-format Class Q breaks ties as NZ.7.8(ee)(i) says:** the best
   dropped score ranks ahead; if still tied, a tie-break fly-off on a task the
   Contest Director names. This makes the standard format an exception to the
   2026-09-04 ruling that NZ ties share the place. The NDC seed and the other NZ
   seeds are unchanged.
5. **The FAI F5K parallel runs of both comps are removed**, not kept beside the
   Class Q runs. `40-f5k.json` is then left with no real-contest witness.
6. **The optional fly-off of NZ.7.8(ff) is in the seed.** The organiser sets its
   size; when none is flown the preliminary results stand; when one is flown,
   earlier points and penalties do not count.
7. **Approved:** add the condensed rule page `docs/rules/nz/class-q-f5k.md`.

**Track:** full — new scoring behaviour as class data (launch adjustment, drop,
normalisation, tie-break, fly-off and a task shape no NZ seed has).

## Before starting

- Re-verify premises (kanban rule 8). Checked against `master` at
  `9e2cb49f` (Class R merged; seed numbers 88 and 89 are its) on 2026-12-05:
  - `tools/Soarscore.SeedData/SeedF5kNdc.cs` encodes the Class Q metrics, launch
    adjustment, validity conditions, penalties, re-flight rule and tasks A, B, C
    and E. Task D (NZ.7.8(ll)(iv)) is encoded in no NZ seed, and both comps
    flew it.
  - "At least three rounds, each a different task" (NZ.7.8(cc)(i)) is
    expressible as minimum rounds 3 with minimum distinct tasks 3.
  - The corpus registry accepts a parallel-run mode per seed; each uncovered
    seed file needs an `uncoveredReason`.
  - The F5K capture map (`CaptureF5KInputs` in
    `tests/Soarscore.Acceptance.Tests/Support/Gliderscore/ReplayDriver.cs`)
    captures `landedInPilotArea` and `landedOnField`. Class Q declares
    `landedInLandingArea`.
  - Nats 2025 holds nine flight slots with zero time and zero launch height (for
    example all four of Richard Thompson's round 1). Class Q has no 30-second
    bonus guard, so capturing them as flights would award 112 s for each.
  - Ticked "landed out" flights: NI Round 2 round 3, Kevin Botherway (123 s) and
    Peter Williams (59 s); Nats 2025 round 1, Steve Warner's flight 4 (0 s,
    GliderScore 0.5) and round 3, David Griffin (138 s, GliderScore 129.5).
  - Task A/D totals over 585 s: NI Round 2, Kevin Botherway, round 1 (587 s) and
    round 4 (590 s).

## Test plan

- **Invariants:**
  - Launch adjustment at a 60 m height: zero from 58 to 62 m; 1 per metre from
    there to 54 m (bonus) and 66 m (penalty); 2 per metre beyond.
  - A flight landed outside the Launch and Landing Area contributes nothing,
    neither time nor height adjustment.
  - A task result is a whole number and never negative.
  - A normalised score is truncated to one decimal, and a group with any score
    above zero has its best result at 1000.
  - With five or fewer rounds the total is the sum of all scores; with six or
    more it is that sum less the single lowest. Penalty points are deducted
    either way, and the total is never negative.
  - In tasks A and D each flight counts at most one assigned target, the longest
    flight against the longest target whatever order they were flown in, and the
    task's total flight time counts at most 585 s.
  - A preliminary ladder is never valid with fewer than three flown rounds or
    fewer than three distinct tasks.
  - Of two pilots level on total with different dropped scores, the better
    dropped score ranks ahead. Level on both, or with nothing dropped, they are
    reported as awaiting a tie-break fly-off and never ordered by anything else.
  - When a fly-off is flown, the finalists' places depend only on fly-off scores
    and fly-off penalties.
- **Scenarios** (a new `NzClassQ.feature` under
  `tests/Soarscore.Acceptance.Tests/Features/`):
  - A sixth round drops the pilot's lowest score
  - A launch within two metres of 60 m earns nothing and costs nothing
  - A flight landed outside the Launch and Landing Area scores zero
  - Task D scores three flights against 3, 3 and 4 minute targets
  - Pilots level on total are split by their dropped score
  - Pilots level on total with nothing dropped wait for a tie-break fly-off
  - A fly-off sets the finalists' places on its own scores

## Work items

- **WI-1** Add the standard-format Class Q seed (`85f-nz-q-f5k.json`): tasks
  A–E; whole-second flight time (NZ.7.8(w)(ii)) and task result; normalisation
  to 1000 per group truncated to 1 decimal; drop from six rounds; minimum three
  rounds and three distinct tasks, tasks free to repeat; tie-break per decision
  4; optional fly-off per decision 6, with values the rules leave unstated as
  organiser parameters. Share the rule content it has in common with the NDC
  seed; the NDC seed's JSON stays byte-identical.
- **WI-2** Let the F5K replay capture feed whichever landing metric the seed
  declares: either GliderScore tick (out of pilot area, out of field) records a
  landing outside for Class Q. A flight slot with zero time and zero launch
  height is not captured as a flight. Test support only; both parity runs keep a
  ledger of zero.
- **WI-3** Run both fixtures against the new seed and land a triaged ledger for
  each, with every placing change explained by pilot.
- **WI-4** Remove both `40-f5k` parallel runs (ledgers, registry modes, replay
  derivations that only they use). Make Class Q each fixture's seed pairing,
  record that both comps were flown under Class Q, give `40-f5k.json` its
  uncovered reason, and regenerate `index.md` and `parallel-run-mapping.md`.
  Fixture parity definitions and `40-f5k.json` do not change.
- **WI-5** Check the F5K GS-vs-SS comparison page reads the Class Q ledgers,
  applies the seed's drop and names the rulebook.
- **WI-6** Add `docs/rules/nz/class-q-f5k.md`, condensed from the NZMAA source,
  noting decisions 2 and 3 as local readings of clauses that disagree.
- **WI-7** Record in `kanban/deferred-decisions.md` that the 2026-09-04
  share-the-place ruling no longer covers standard-format Class Q, and the
  readings in decisions 2 and 3. Correct any seed comment on a touched line that
  claims the ruling covers every NZ class.

Any need to change `src/` to express Class Q is a gap in the class model: stop
and raise it.

## Acceptance criteria

- The Class Q seed publishes and a competition can be created from it through
  the API.
- The new feature file passes on SQLite and PostgreSQL.
- Both fixtures' Class Q parallel runs pass on SQLite and PostgreSQL with every
  difference triaged in a ledger.
- NI Round 2 drops one round per scoring pilot under Class Q; Nats 2025 drops
  none.
- Each of the four ticked flights scores zero, and Kevin Botherway's NI rounds 1
  and 4 count 585 s of flight time.
- The generated mapping shows both comps paired with the Class Q seed only, and
  `40-f5k.json` as uncovered with a reason.
- `85d-nz-f5k-ndc.json` and `40-f5k.json` are byte-identical to before.
- No file under `src/` changes.
