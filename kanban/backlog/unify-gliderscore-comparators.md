# Story — Unify the parity and parallel-run comparators

**Raised:** 2026-11-16 (split out of
`kanban/in-progress/rationalise-gliderscore-harness.md` as its larger, optional
third step)

## What

Parity and parallel run are the same check with two inputs. Parity replays a
fixture under its GliderScore-mirrored class and expects the data quirks in
`divergences.json`; a parallel run replays it under a real seed class and
expects the cited rulebook splits in `parallel-run/<seed>.json`. Today they
have two comparators (`Comparator.cs`, `ParallelRunComparator.cs`, the second
calling into the first), two ledger models (`DivergenceEntry`,
`ParallelRunDifferenceEntry`) and two verdicts (subtract-and-assert versus
set-equality). Replace them with one rule — the computed difference set must
equal the ledger exactly — one comparator and one ledger schema keyed by the
class definition used. The one real behavioural split (parity composes GS's
raw-score terms onto the fetched pre-normalisation score; the parallel run
compares the seed's raw as produced) becomes a per-mode setting.

## Why it matters

Same audience as the parent story: whoever keeps the GliderScore proof honest
for every Organiser and Pilot. Two comparators means every new grain, ledger
field or report change is made twice, and a fix in one can silently miss the
other.

## Before starting

- Only after `rationalise-gliderscore-harness.md` lands, and only if the
  two-comparator split keeps causing friction — this is a large refactor of
  heavily tested code.
- Keep `deferred-decisions.md` (GliderScore replay harness): the parallel run
  does not run the conservation grain; R1 and T1 entries stay ledgered, never
  tolerated.
- Ledger files are committed evidence; migrating their schema must keep every
  entry's wording and citation verbatim.
