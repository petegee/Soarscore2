# Story — Witness exceptional F5J scoring with the South Island seed run

**Status:** Completed (2026-10-04) · **Raised:** 2026-10-01
**Sequence:** GS 09/13 · Milestone 3: targeted seed witnesses
**Dependencies:** GS 02 complete-result comparison and GS 03 exact difference
contracts. Reuse GS 01 snapshot conventions and GS 04 metadata when available.

## What

Replay `f5j-nz-south-island` under the shipped `30-f5j` seed, pinning the
exceptional height/zeroing rows and the resulting standings at the source snapshot.

## Why it matters

The historical-definition fixture includes a persisted raw score of −2026,
normalisation to zero, a recorded motor-restart/zeroed row and partial-round
history. Christchurch's existing canonical-seed run does not witness the same
exceptional data. Seed portability needs evidence at those boundaries.

## Before starting

- Read the fixture's config, raw rows, expected cells, ladder and provenance;
  identify actual scored-window and exception evidence before constructing replay.
- Read current `SeedF5J`/`30-f5j`, the Christchurch parallel-run provenance and
  `kanban/deferred-decisions.md` floor decisions. Do not rely on old floor defaults.
- Consult `docs/rules/f5j.md` and source clauses via `fai-rules`: `5.5.11.7`,
  `5.5.11.12` and `5.5.11.13`. Establish what a GS motor-restart flag actually
  proves before mapping it to an offence or a seed input.
- Confirm landing evidence/instrument compatibility and preserve recorded readings.
  The seed pairing is canonical F5J, not an inferred NDC classification by venue.
- Requirements: NFR-1/2 class-data law, NFR-4 missing/partial metrics and
  `docs/users.md` raw-metric capture and trustworthy standings.

## Implementation outline

1. Declare source snapshot, observed metrics, evidence limitations, instrument and
   parameter mapping. Separate an observed zero outcome from proof of its cause.
2. Replay with the shipped seed through the shared driver and public API.
3. Assert the extreme-height row at raw and normalised grains, and compare
   zero/no-flight/exception rows according to their actual evidence.
4. Compare totals, available discards, places and complete population. Measure
   drop/grid/floor differences rather than assuming the Christchurch result set.
5. Triage exact differences under GS 03, add the scenario and update coverage.

## Acceptance criteria

- [x] The canonical seed and declared snapshot are verified in the replay.
- [x] The negative-raw source row has an explicit seed-side raw/normalised outcome
  with rulebook versus GS configuration reasoning.
- [x] Motor-restart or other exception mapping is evidence-backed; a flight-less
  replay producing zero is not described as validating a causal penalty branch.
- [x] All available final-result fields and population are compared.
- [x] Unobserved flags/defaults remain disclosed assumptions or coverage gaps.
- [x] Historical parity and all seed comparisons pass strict checks on both stores.

## Completion (2026-10-04)

Measured outcome over the R1–R11 scored window (R12–R16 prescribed-out,
65 oracle cells declared outside the comparison universe): exactly 104
differences in 6 ledger entries — 1 raw floor cell (R3/G3 P99 clamp row:
GS −2026.0 unfloored vs seed-run 0 per FAI 5.5.11.12 f) + 91 normalised
HalfUp-1dp-vs-exact cells (52 exact: 33 winners at 1000.0, 15 zeros,
4 already-on-grid) + 4 pilots × 3 ranking lines (p79 9→8, p104 4→3,
p134 8→9, p158 3→4 under the rulebook drop-from-5 vs GS unset
thresholds). Seed-run aggregates recomputed from the measured exact cells
reproduce all 13 seed placings, including the two adjacent swaps
(104↔158, 79↔134); every dropped round is uniquely lowest (margins ≥ 50,
far beyond rounding-reorder reach) except the three exact-0.0 ties
(P79 R1/R2, P99 R3/R5, P86 R2–R11) resolved by the seed's Latest
tie-break. The motor-restart row (R6/G1 P131) and both 75 m-flagged rows
are zero-time no-flights — 0 both sides by flight-lessness, with the
provenance note separating the observed zero from proof of its cause;
no infraction is emitted and the 7 g penalty branch stays unexercised.
No seed/engine defect found; no domain regression added (floor, tape
composition, drop and SHOULD-warn behaviour are all pre-covered —
minimum-score-floor.md, tape-points-landing-seeds.md, should-level-minima
story). Pairing is canonical F5J per the mapping row's NZ decision over
85c. Teams grain shut: UseTeams=true, NbrForTeamScore=3, all Team='0',
measured 0/0. Parity path asserts all GS 02 fields exact (empty
divergences.json); the seed path pins per-pilot placings with drop
attribution. No tech-debt/deferred-decision change: the run surfaced
nothing new (every-round SHOULD warnings are the landed mechanism
working, not a gap).

Proof, all local, strict mode throughout
(`SOARSCORE_GS_LEDGER_MODE=strict`): new scenario sqlite 1/1,
postgres 1/1 (Testcontainers); full `Category=gliderscore` sqlite 20/20,
postgres 20/20, zero skips each; `validate.py --index` corpus PASS
(11 active, 1 skipped), `--self-test` 29/29; `corpus.py regen --check`
fresh, `--self-test` 16/16; contract suites (`CorpusCoverageTests` +
`ExactDivergenceContractTests` + `CompleteResultOracleTests`) 77/77;
Domain 956, Application 477, Architecture 18; SeedData tool green
(17 classes, 4 tapes, byte-identical). Nothing committed.

Coverage/debt: registry gains the `parallel-run 30-f5j` mode for
f5j-nz-south-island (+ scored-window 11 and nz-f3j-side tape
declarations, fallbacks re-migrated); generated summaries re-ran
(5 seed-witness pairs, 571 structured witness cells; `30-f5j`
witnessed 2 ledgers / 6 + 8 entries). Mapping row flipped to done with
the measured outcome.

## Verification and completion

Use the exceptional real rows as acceptance pins. Add focused domain tests only
for defects or genuinely new boundary behaviour exposed by triage; a known zero
must not substitute for exercising its rule predicate. Update coverage and any
related debt, then move to `completed/`.
