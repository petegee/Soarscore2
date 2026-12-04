# Story stub - Jerilderie-2010 tape witness (50-f3j parallel run)

**Started:** 2026-12-04
**First attempt:** 2026-10-04 · **Blocked:** 2026-10-26 · **Unblocked:** 2026-12-04

## Decisions (owner, 2026-12-04)

**Track:** tests-only — a registry mapping, scenario and ledger; no `src/` change.

1. **The R11/G3 pilot-2 100-point penalty is recorded as
   `towlineNotClearedWithin30s`** (F3J.8.3 b: towline not cleared within 30 s,
   100 points). This is the owner's ruling. GliderScore stores no reason and no other
   record of the offence is held, so the mapping's `basisRef` and the fixture's
   provenance say it is assigned by decision, not observed.
2. This decision settles the penalty gate and replaces the acceptance bullet asking for
   evidence, the "Before starting" bullet forbidding the label, the "Gate status:
   BLOCKED" paragraph and the (a)/(b)/(c) question below.

**Mechanism:** a `replay.parallelRun.penaltyInfractions` entry for this fixture (task 1)
in `corpus-registry.json`, as `f3b-international` does. Parity keeps the fixture's own
`competitionPenalty`.

**Added invariant:** in the parallel run pilot 2 carries exactly one 100-point
`towlineNotClearedWithin30s` deduction, no discretionary penalty, and no other pilot
carries a penalty.

**Added work item:** delete the `kanban/tech-debt.md` item saying parallel-run
declared-infraction mapping is unimplemented, after confirming the registry map
discharges it.

**Sequence:** GS 13/13 · Milestone 3: targeted seed witnesses
**Refined:** 2026-10-01 · **Renamed from:** `jerilderie-2010-tape-witness.md`.
**Dependencies:** Evidence-backed disposition of the recorded penalty (the
existing owner gate below), GS 02 complete-result comparison and GS 03 exact
difference contracts. Use GS 04 coverage tooling when available. GS 06 may
strengthen this fixture's reconstructed result oracle independently.

## Premises re-verified (2026-12-04)

- Fixture, seed and tape premises in the 2026-10-04 table hold against the tree.
- The tape's rule ref is `NZ.4.12`, not `NZ.2.4.4`.
- `flyoffMinRounds` is bound 1 by the harness (not the rounds flown) and `carryPenalties`
  is not bound; both are dormant because no fly-off is drawn.
- The "do not weaken the refusal" line, the "Gate status: BLOCKED" paragraph and the
  (a)/(b)/(c) question below are superseded by the decisions above.

## Completion note (2026-12-04)

| | Result |
|---|---|
| Compared | 882 raw cells, 882 normalised cells, 63 pilots; totals, discards, penalty, places and population pinned |
| Raw differences | 227: 82 flights of exactly 600 s, 145 over 600 s |
| Normalised differences | 795: 220 own raw, 414 moved group winner (50 of 70 groups), 161 rounding grid alone |
| Placing differences | 146 cells over 49 pilots |
| Ledger | 54 entries, 1168 cells, all `permanent`; strict mode |
| Draw warnings | none |
| Penalty | pilot 2, 100 points, `towlineNotClearedWithin30s`, assigned by owner decision |

The difference cells match a recompute from `scores-raw.json` under the seed's rules made
without the engine. No scoring defect or model gap was found. The GliderScore ranking
oracle is a reconstruction (`proxy-gs-report`); no Overall Results report is held.

Gate: 2783 solution tests (PostgreSQL storage included) and 520 BDD scenarios on each of
sqlite and postgres passed; format, inspections (after removing one unused using),
complexity and duplication passed. QA verify: clean.

## Delivery and acceptance (2026-10-01 refinement)

The original work and penalty gate below remain. Extend its result assertions to
the complete GS 02 contract and its ledger to GS 03; re-measure all old numeric
predictions against the current seed, including landing-zero/floor changes.

- [x] The 100-point row replays as `towlineNotClearedWithin30s` under the owner's
  2026-12-04 decision, disclosed as assigned rather than observed.
- [x] The adopted definition is the shipped `50-f3j` seed. Tape readings are
  captured verbatim with a declared compatible instrument through the public API.
- [x] The snapshot, dormant bindings and metric assumptions are explicit.
- [x] All available cell, total, discard, penalty, place and population fields
  are compared; reconstructed versus independently observed evidence stays visible.
- [x] Every difference is precisely explained and pinned; no particular ranking
  split is assumed merely because cell scores or totals differ.
- [x] The historical parity replay remains covered, strict GliderScore tests pass
  on both stores and corpus/seed coverage records the completed witness.

**Requirements:** `docs/users.md` raw-metric capture and trustworthy results;
NFR-1/2's class-data law, NFR-4's recorded-data semantics, and the declared-tape
decision in `kanban/deferred-decisions.md`. Verify current F3J.10/11, F3J.3.1 and
NZ.2.4.4 citations through `fai-rules` before authoring differences. This story
does not approve an inferred historical offence or a new domain concept.

**Verification:** Real-data public-API acceptance plus the existing tape mapping
and exact-comparison checks. If triage exposes a genuine engine/seed defect,
pin it with a focused failing-first regression. The original implementation
outline follows; later numbered contracts take precedence over older schemas.

**Raised:** 2026-09-13 — split from `kanban/completed/tape-points-landing-seeds.md`
WI-6 at that story's closure, by owner agreement, so the landed tape capability
did not wait on this witness. This is the WI-6 work verbatim, plus its gate.

## What

The Jerilderie-2010 parallel-run witness under seed `50-f3j`, exercising the
declared-instrument landing model end to end on the corpus's most
tape-shaped fixture:

1. **Gate before full replay.** Surface the fixture's single 100-point
   competition penalty (R11/G3 pilot 2 — confirmed in
   `tests/GliderscoreFixtures/jerilderie-2010/scores-raw.json`, 882 rows, one
   `Penalty` hit; absent from the fixture's `divergences.json`, i.e. untriaged)
   and obtain an evidence-backed, owner-approved disposition. If none exists,
   leave the pair unrunnable and its mapping status honest. Do not hold
   anything hostage on it.
2. Replay under **`50-f3j`**, declaring the NZ F3J-side tape
   (`tape-nz-f3j-side`) for `landingDistance` and submitting the scheme-3
   readings **verbatim** and naming that tape, including the off-the-tape
   zeros. Every row of this fixture is a tape reading; the composition is the
   identity here (`F3J.10.5` ≡ `NZ.2.4.4`), the cleanest possible first
   witness of it. Validate through the production API, not a harness bypass.
   Record the declared instrument in provenance.
3. Re-verify the seed's no-default bindings. The first plan proposed
   `carryPenalties = false` and `flyoffMinRounds = rounds flown` as dormant
   bindings, only the preliminary being drawn. Keep an unknown parameter a
   loud refusal and disclose dormant bindings honestly; add no seed default to
   suit a fixture.
4. Author the ledger at
   `tests/GliderscoreFixtures/jerilderie-2010/parallel-run/50-f3j.json` and a
   scenario under seed `50-f3j`. Triage measured duration, normalisation and
   drop differences with citations. Do not require identical placings, and do
   not infer a ranking difference from an aggregate difference alone.
5. Verify on both stores. Only then mark the mapping row `done` in
   `tests/GliderscoreFixtures/parallel-run-mapping.md` and record coverage
   under `50-f3j`, with no new seed or count.

## Why it matters

The mapping row (`parallel-run-mapping.md` jerilderie-2010) refuses on the
landings-are-tape-readings diagnosis; the declared-instrument model landed by
the parent story makes them expressible, so the remaining gates are the
unrecorded penalty and the run itself. Landing support alone is not a
completed full-fixture witness — this stub is what finishes the pair.

Planning measurements to re-verify before relying on (2026-09-07, from the
parent story's retained "Jerilderie evidence" section): comp 4 `DurGeneral`,
63 pilots, 14 rounds × 5 groups, target 600 s, landing scheme 3 (23 rows,
30–90 in fives then 91–100 in ones — read correctly, the F3J-side scale and
its identity composition; 84 flown rows read 0 = off-the-tape); 843 flown
rows; 145 flights exceed 600 s (GS decays past target, F3J caps the time
contribution per `F3J.10.1 c` — expect raw/normalised differences, no landing
differences); GS drops at rounds 6 and 12 vs `F3J.3.1 a` single drop after
seven; the R13 pilot 29 make-up row resolves through the existing
destination-round mechanics (landed 2026-08-28,
`kanban/completed/reflight-aggregate-destination.md`).

## Before starting

- **The penalty gate is the owner's, not the agent's.** The fixture's offence
  is unrecorded: do NOT label it `towlineNotClearedWithin30s` because the
  point cost matches, do not drop the row, and do not weaken the harness
  refusal (`RecordPenalty`'s unknown-infraction loud refusal — see
  `kanban/tech-debt.md`'s declared-infraction mapping item). The disposition
  must be evidence-backed and owner-approved before any full replay.
- Read the parent story's WI-6 section and owner decisions
  (`kanban/completed/tape-points-landing-seeds.md`) — the refusal contract,
  the three-way distinction (off-tape / 0 m / no measurement), and the
  cross-story rule that the fixture must not decode its landing scheme in
  harness code.
- `gliderscore-replay-and-compare-harness.md` and
  `seed-definition-parallel-run.md` (both completed) define the harness, the
  ledger shape and the comparator grains; `divergences.json` carries the T1
  team-grain deferral for this fixture already.
- Exact-decimal oracle comparison stands; ledger GS binary64 artefacts, never
  emulate them (`kanban/deferred-decisions.md`, replay harness section).

## Progress 2026-10-04 — non-gated work complete, pair still unrunnable (owner gate holds)

All stale numeric predictions from 2026-09-07 re-measured against the current
tree (seed `tools/Soarscore.SeedData/json/50-f3j.json`, fixture
`tests/GliderscoreFixtures/jerilderie-2010/`). Time decoding: `Time1Mins`
stores M SS (minutes×100+seconds; e.g. 800 = 8:00 = 480 s), verified by
`time+landing = RawScore` on under-target rows (R1/G1 P1: 480+90 = 570).

| Stale prediction | Re-measured 2026-10-04 | Source |
|---|---|---|
| 843 flown rows | 843 confirmed (time > 0); 39 all-zero rows confirmed | `scores-raw.json` (882 rows) |
| 145 flights > 600 s, max 656 s | 145 confirmed; max 656 confirmed (t=601 ×67, 602 ×33, 603 ×24, 604 ×8, 605 ×5, 606 ×2, 608 ×2, 609 ×1, 610 ×2, 656 ×1); 82 rows at exactly 600 | same |
| GS decays past target | Exact: GS flight-part = 1200−t (2 pts/s over), 0 exceptions across all 145 rows (R1/G1 P11: t=601 → 599+97 = 696) | `scores-raw.json` ⋈ `expected-scores.json` |
| Seed caps time per F3J.10.1 c | Seed `Rate(flightTime,1,cap:599)` (`SeedF3J.cs:105`, flyaway rationale cites F3J.10.1 c) → flight-part agrees with GS only at t=601 (67 rows); differs on the other 144 | `50-f3j.json` phases[0].tasks[0].score[0] |
| 84 flown rows read 0 = off-the-tape | 84 confirmed; all-zero rows' landings are all 0 | `scores-raw.json` |
| No landing differences | PARTLY REVISED — zeros agree 0→0 both sides (seed `upTo:0→0` row + `floorTotalAtZero:true`; GS `GetLandingBonus` 0-shortcircuit), but the seed denies the landing bonus for every row at/over 600 s (`flightTime<600` horn condition, `SeedF3J.cs:110-114`, F3J.10.9) while GS awards it (R1/G1 P11 keeps its 97) → expect landing-sourced raw splits on all 227 rows at t≥600 | seed score[2] conditional; F3J.10.9 verified via fai-rules |
| GS drops rounds 6+12 vs F3J.3.1 a single drop after seven | GS side confirmed (`competition.json`: Drop1AtRound 6, Drop2AtRound 12; oracle `discards[]` carry two lowest cells per pilot); seed side confirmed (single ByRound drop, `applyWhenRoundsCompletedAtLeast:8`, tieBreak Latest) → per-pilot total splits predicted, exact set measurable only after ungated replay | `competition.json`, `expected-result.json`, `50-f3j.json` phases[0].drops |
| R13 P29 make-up row via destination mechanics | Two R13 rows for P29 confirmed: G1 `OriginalRoundNo:12` + G2 `OriginalRoundNo:13` | `scores-raw.json` |
| Eligibility assumptions (overfly 0 / untouched / rested) | Consistent with recorded flags: `FlightScoreDeduction` all 0, `LandingOver75m` all false; overfly/touch still unrecorded → remain disclosed assumptions, not observations | `scores-raw.json` |
| GS integral normals vs seed Truncate-0.1 | Oracle cells integral (`GroupScoreDecimals=0` per ladder notes); seed `normalise.round Truncate 0.1` (F3J.10.11) → normalised-grid splits predicted | `expected-scores.json`, `50-f3j.json` |
| Penalty: single 100-pt row, untriaged | Confirmed: exactly one `Penalty≠0` row (R11/G3 P2, t=324 s, L=91, raw 415 = full sum, NO deduction at raw grain); GS applies it at aggregate (`expected-result.json penalties[]`: pilot 2 = 100, rest 0); absent from `divergences.json` (only T1 team deferral present); no `parallel-run/` ledger dir exists | `scores-raw.json`, `expected-result.json`, `divergences.json` |
| Offence type | NO EVIDENCE anywhere in-tree: `class-definition.json` models it honestly as generic `competitionPenalty` (100 pts, PerOccurrence) with no offence claim; seed `50-f3j.json` has six infraction types and no generic mapping; `RecordPenalty` unknown-infraction refusal still stands (`kanban/tech-debt.md:270`, deliberately deferred) | `class-definition.json:25`, `50-f3j.json` penalties[] |

Citation verification via fai-rules (2026-10-04): F3J.10.1 c ✓ (timing ends
at working-time completion), F3J.10.5 ✓ (23-row table, matches seed
`LandingRows`), F3J.10.8 ✓, F3J.10.9 ✓ (no bonus on overfly of working
time — the seed's `<600` horn condition), F3J.10.11 ✓ (truncate to 0.1),
F3J.3.1 a ✓ ("more than seven" = 8+, matches seed `applyWhen≥8`),
F3J.11 ✓ (fly-off org; fixture draws no fly-off — `carryPenalties` /
`flyoffMinRounds` stay dormant, no defaults added). **Correction:
`NZ.2.4.4` is STALE — no such clause exists in the current NZMAA volume**
(`fai-rule.sh show NZ.2.4.4` fails; `§2.4` is NDC-F5J rules). The landing
table text lives at **`NZ.4.12(b)`** (Precision Landings for Gliding events,
15 m circle, 100→30 over 23 rows); "2.4.4" survives only as a dangling
cross-reference inside NZMAA §5.1(c)(iii) ("Landing points scored as per
rule 2.4.4"). The identity claim itself re-verifies against `NZ.4.12(b)`:
row-for-row identical to `F3J.10.5`, so the scheme-3→`tape-nz-f3j-side`
identity composition stands — only the ref changes. `tape-nz-f3j-side.json`
is already seeded (`tools/Soarscore.SeedData/json/tapes/`); no new seed or
count is needed.

**Gate status: BLOCKED on the owner.** No offence evidence exists in-tree
(searched: `scores-raw.json`, `divergences.json`, `provenance.json`,
`class-definition.json`, `competition.json`, `expected-result.json` notes).
The pair stays unrunnable, the mapping row stays honestly
`not-expressible/refused`, no ledger is authored, and nothing else is held
hostage on it (the declared-tape capability already landed independently).
No `kanban/blocked/` follow-up spawned: the gate is an owner question, not
an external acquisition, and it already lives as acceptance criterion 1 —
a second file would only duplicate it.

**Explicit owner question (the gate):** the fixture's R11/G3 pilot-2
100-point `Penalty` row carries no infraction type. Which disposition is
evidence-backed: (a) a named historical offence with a source (then the
harness's declared-infraction mapping can be built for it, justified
against the rulebook, never against GS); (b) record-and-carry the generic
100-point deduction without an offence name (needs a no-new-concept ruling,
since the seed's infraction catalogue has no generic entry); or
(c) permanently leave the pair unrunnable and close this stub as
will-not-replay? Matching the amount (100) to `towlineNotClearedWithin30s`
is not evidence and is explicitly declined.

**Note 2026-11-24 (from `radian-nz-nats-2022-parallel-run`):** the harness no
longer refuses a penalty row whose infraction the seed does not declare. It now
records the row as a discretionary `DeductPoints` penalty (competition-scoped, the
row's points, reason "recorded in GliderScore; reason not stored"). So the 100-point
row would now replay without a named offence, under the model's existing
discretionary-penalty command, with no new concept; this is option (b) above, and
it happens by default, not by the owner's choice. Two things follow: the "do not
weaken the harness refusal" line above no longer holds as written, and the
disposition is still the owner's: if (a) or (c) is wanted, the harness must be made
to refuse again for this pair before any replay. Decide (a), (b) or (c) before the
pair's parallel run is enabled.
