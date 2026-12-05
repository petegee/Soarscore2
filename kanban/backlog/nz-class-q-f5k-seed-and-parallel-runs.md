# Story — Add the NZ Class Q (F5K) seed class and run both NZ F5K comps against it

**Raised:** 2026-12-05 (owner, from a review of the two F5K parallel runs)

## What

A seed class for NZ Class Q (NZ.7.8) in its standard contest format, and a
parallel run against it for `f5k-ni-round-2` and `f5k-nz-nats-2025`.

**Both comps would have operated under NZ Class Q, not FAI F5K** (owner,
2026-12-05; NZ.1.8(a): F5K is "currently flown to New Zealand rules. Refer
CLASS Q"). Their landed parallel runs against `40-f5k.json` compare them with
the FAI rulebook, so those differences are not departures from the rules the
comps were flown under.

## Why it matters

An Organiser running an NZ F5K contest has no class to pick: the only Class Q
seed is the four-round NDC format (`85d-nz-f5k-ndc.json`, raw scores, no drop,
tasks A, B, C and E). A Pilot checking Soarscore against the club's results is
currently shown the wrong rulebook's totals. On NI Round 2 (six rounds) FAI
drops nothing, while Class Q drops the lowest score.

## Class Q against what the comps' GliderScore setup did

| Rule | Class Q | GliderScore |
|---|---|---|
| Drop lowest | 6 or more rounds (NZ.7.8(dd)(ii)) | from 5 |
| Task result | truncated to whole seconds (NZ.7.8(cc)(ii)) | half points kept |
| Normalised score | truncated to 1 decimal (NZ.7.8(cc)(v)) | rounded half up to 1 decimal |
| Launch height vs 60 m | free within 2 m, 1 per metre to 6 m, 2 per metre beyond (NZ.7.8(hh)(v)–(vii)) | FAI ladder: +0.5, −1, −3 per metre |
| Landing outside the launch and landing area | flight scores zero (NZ.7.8(l)(iv)) | −10 |
| Bonus on a flight under 30 s | no such limit stated | paid (minimum flight time 0) |

## Before starting

Premises to re-verify (kanban rule 8):

- `tools/Soarscore.SeedData/SeedF5kNdc.cs` already encodes the Class Q metrics,
  launch adjustment, validity conditions, penalties, re-flight rule and tasks A,
  B, C and E. Task D (NZ.7.8(ll)(iv)) is not encoded anywhere, and both comps
  flew it.
- The F5K capture map (`CaptureF5KInputs` in
  `tests/Soarscore.Acceptance.Tests/Support/Gliderscore/ReplayDriver.cs`)
  captures FAI metric names (`landedInPilotArea`, `landedOnField`). Class Q
  declares `landedInLandingArea`.
- Whether a fixture can carry two parallel-run modes (FAI and Class Q) in
  `corpus-registry.json`, `corpus.py` and `validate.py`.

Open questions for the owner, each with a recommendation:

1. **Does GliderScore's "landed out of pilot area" tick mean outside the Class Q
   launch and landing area?** Each comp has two ticked flights. On Nats 2025,
   Steve Warner's round 1 flight 4 would score zero instead of GS's 0.5.
   Recommended: yes.
2. **Which landing clause wins?** NZ.7.8(l)(iv) zeroes a flight that lands
   outside; NZ.7.8(cc)(iii) speaks of a *penalty* for it and gives no amount.
   Recommended: zero, as the NDC seed does.
3. **Task A and D flight-time cap.** NZ.7.8(ll)(i) and (iv) state 9:45 (585 s);
   NZ.7.8(w)(v) states working time less one second per scored flight. On NI
   Round 2 a pilot flying 590 s in task D keeps 585 under the first.
   Recommended: 585, the task's own number.
4. **Ties.** NZ.7.8(ee)(i) breaks a tie on the best dropped score, then a
   fly-off. The 2026-09-04 ruling recorded in `SeedF5kNdc.cs` is that NZ classes
   share the place. Recommended: share the place; confirm the ruling covers the
   standard format.
5. **Fly-off.** NZ.7.8(ff) lets the organiser announce one but states no size.
   Neither comp flew one. Recommended: include it as an optional phase if the
   existing class model expresses it with organiser-set parameters.
6. **Keep the FAI pairs?** Recommended: make Class Q each fixture's primary pair
   and keep the FAI ledgers as a second mode, so `40-f5k.json` keeps its only
   two witnesses. Their notes must say the comps were flown under Class Q.
7. **A condensed rule doc.** `docs/rules/nz/` has none for Class Q. Recommended:
   add `class-q-f5k.md` in this story (needs your approval under `docs/`).

## Decisions (owner, 2026-12-05)

- `f5k-ni-round-2` and `f5k-nz-nats-2025` operated under NZ Class Q, not FAI F5K.

**Track:** full — new scoring behaviour as class data (launch adjustment, drop,
normalisation and a fifth task shape for an NZ class).

## Test plan

- **Invariants:**
  - Launch adjustment at a 60 m height: zero from 58 to 62 m; 1 per metre from
    there to 54 m (bonus) and 66 m (penalty); 2 per metre beyond.
  - A flight landed outside the launch and landing area contributes nothing,
    neither time nor height adjustment.
  - A task result is a whole number and never negative.
  - A normalised score is truncated to one decimal, and each group's best result
    scores 1000.
  - With five or fewer rounds the total is the sum of all scores; with six or
    more it is that sum less the single lowest. Penalty points are deducted
    either way.
  - In tasks A and D each flight counts at most its assigned target, in any
    order, and the task's flight time totals at most its cap.
- **Scenarios** (a new NZ Class Q feature file under
  `tests/Soarscore.Acceptance.Tests/Features/`):
  - A sixth round drops the pilot's lowest score
  - A launch within two metres of 60 m earns nothing and costs nothing
  - A flight landed outside the launch and landing area scores zero
  - Task D scores three flights against 3, 3 and 4 minute targets

## Work items

- **WI-1** Add the standard-format Class Q seed (`88-nz-q-f5k.json`): tasks A–E,
  whole-second flight time and task result, normalisation truncated to 1
  decimal, drop from six rounds, at least three rounds of different tasks
  (NZ.7.8(cc)(i)), with tasks free to repeat after that. Share the rule content
  it has in common with the NDC seed rather than copying it.
- **WI-2** Let the F5K replay capture feed whichever landing metric the seed
  declares (test support only).
- **WI-3** Run both fixtures against the new seed and land a triaged ledger for
  each, with every placing change explained by pilot.
- **WI-4** Update the registry entries and regenerate `index.md` and
  `parallel-run-mapping.md`: record that both comps were flown under Class Q and
  apply the answer to question 6.
- **WI-5** Check the F5K GS-vs-SS comparison page applies the new seed's drop
  and labels which rulebook each tab shows.
- **WI-6** If approved (question 7), add the condensed Class Q rule doc.

Any need to change `src/` to express Class Q is a gap in the class model: stop
and raise it.

## Acceptance criteria

- The Class Q seed publishes and a competition can be created from it through
  the API.
- Both fixtures' Class Q parallel runs pass on SQLite and PostgreSQL with every
  difference triaged in a ledger.
- NI Round 2 drops one round per scoring pilot under Class Q; Nats 2025 drops
  none.
- The generated mapping shows both comps as Class Q contests.
- No file under `src/` changes.
