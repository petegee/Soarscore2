# Story — Replay the F5K NI fixture under the canonical seed class

**Status:** Completed (2026-10-03) · **Raised:** 2026-10-01
**Sequence:** GS 07/13 · Milestone 3: targeted seed witnesses
**Dependencies:** GS 01 snapshot semantics, GS 02 complete-result comparison and
GS 03 exact difference contracts. Use GS 04 registry/coverage tooling when landed.

## What

Add the first real-data parallel run of `f5k-ni-round-2` under the shipped
`tools/Soarscore.SeedData/json/40-f5k.json`, comparing the source's scored snapshot
at cell and complete-result levels.

## Why it matters

The fixture currently proves a GS-adapted class definition. The canonical seed
has different discard/precision policy, and those differences have not yet been
measured end to end against this real event.

## Before starting

- Read the fixture's definition/version notes, source config/provenance, GS 01
  outcome and `parallel-run-mapping.md`. Re-verify current seed data; earlier
  task A/D pairing defects recorded in tech debt have already been discharged.
- Consult `docs/rules/f5k.md` and original clauses via `fai-rules`, particularly
  `5.5.10.4`, `5.5.10.15–17`, before interpreting launch scoring, precision, drops
  and ties. Historical GS configuration remains the external comparator.
- Requirements: NFR-1/2 seed definitions govern class behaviour; NFR-4 governs the
  partial snapshot; `docs/users.md` requires trusted results and raw-metric capture.
- Confirm capture mapping for each seed-declared metric and task, including task
  B's launch count, A/D flight selection and constant NLH. Declare assumptions.

## Implementation outline

1. Confirm semantic task/metric/instrument compatibility and parameter bindings.
   Use raw recorded observations, not GS-computed point fields as inputs.
2. Replay the canonical seed through the shared public-command driver using the
   GS 01 source snapshot. Do not adapt the seed to recover historical totals.
3. Compare raw/normalised cells, totals, available discards, places and full field.
4. Triage the measured difference set with exact GS 03 expectations and verified
   rule/configuration citations. Correct actual seed/engine defects at source.
5. Add the acceptance scenario, ledger and corpus/seed coverage entry together.

## Acceptance criteria

- [x] The published/adopted definition is the actual shipped `40-f5k` seed.
- [x] Snapshot and metric/binding provenance are checked mechanically.
- [x] All available result fields run under the complete comparison contract.
- [x] Every observed difference is exact and explained; expected candidates that
  do not occur remain provenance notes rather than dead ledger entries.
- [x] The historical F5K parity scenario remains independently covered.
- [x] Both-store strict GliderScore runs and fixture validation pass.

## Verification and completion

Reuse comparison mutation/self-checks from GS 01–03. The new acceptance scenario
is the real-data portability witness; add a domain regression only if triage
finds a genuine scoring defect. Update coverage/debt and move to `completed/`.

## Completion (2026-10-03)

Measured outcome over the R1–R6 snapshot (R7–R10 prescribed-but-unentered,
8 excluded group-cells): exactly 25 differences in 2 ledger entries —
7 raw whole-point truncations (GS halves → whole, FAI 5.5.10.15) + 18
normalised whole-point roundings (GS HalfUp-1dp → whole, incl. the r4g1p79
boundary cross on own-truncation). The rulebook drop-from-7 never fires at
6 rounds vs the club's GS Drop1At=5, so totals split but final placings are
identical 80/75/82/79/102 — the ranking grain is empty. Drop policy, 30 s
bonus-suppression guard, tie-breaks and floors are UNWITNESSED provenance
notes, not ledger entries. No seed/engine defect found; no domain regression
added. Bindings: minRounds 6 (in-window rounds flown), minPerGroup 2
(smallest entered group, R6 G2), flyoffSize 1 (5.5.10 F12 silence,
least-constraining, never exercised). Teams grain shut: UseTeams=false,
measured 0/0. The historical F5K parity scenario is untouched and green.

Proof, all local, strict mode throughout (`SOARSCORE_GS_LEDGER_MODE=strict`):
new scenario `canonicalF5K` sqlite 1/1, postgres 1/1 (Testcontainers);
full `Category=gliderscore` sqlite 19/19, postgres 19/19, zero skips each;
`validate.py --index` corpus PASS (11 active, 1 skipped), `--self-test`
29/29; `corpus.py regen --check` fresh, `--self-test` 16/16; contract suites
(`CorpusCoverageTests` + `ExactDivergenceContractTests` +
`CompleteResultOracleTests`) 77/77.

Coverage/debt: registry gains the `parallel-run 40-f5k` mode; generated
summaries re-ran (4 seed-witness pairs, 467 structured witness cells; seeds
17 files, 4 witnessed / 13 uncovered; `40-f5k` witnessed 1 ledger, 2 entries /
25 cells). No tech-debt change: the A/D pairing defects were already
discharged, and triage found no new defect. Nothing committed.
