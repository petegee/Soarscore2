# Story — Pair the GliderScore F3K fixtures with the NZ F3K GliderScore seed

**Raised:** 2026-11-18 (split out of `kanban/in-progress/f3k-gliderscore-variant-mapping.md`
re-refinement)

## What

Once `85e-nz-f3k-gliderscore` exists (the story above), pair the F3K fixtures
the corpus already holds (`f3k-june-2020`, `f3k-southern-fling`,
`f3k-sample-comp`) with it, run parity and parallel-run, and add two or three
more F3K comps from the NZ master. That means: the registry rows and
`tests/GliderscoreFixtures/parallel-run-mapping.md` leave `refused`; the poker
capture (`targetTime` from the one GS slot value) and the 5-flight `E` slot
map are added to the replay harness; and every difference from GS's per-comp
rounding, drops and tie-break chain is a divergence-ledger entry, not a seed
edit.

## Why it matters

The **Organiser** and **Pilot** (`docs/users.md`) need evidence that Soarscore
scores an F3K round the way GliderScore did. The seed class alone proves
nothing until a real comp runs against it.

## Before starting

- Depends on `kanban/in-progress/f3k-gliderscore-variant-mapping.md` (the seed) and,
  for `f3k-southern-fling` and `f3k-sample-comp`, on the ladder `D`
  (`kanban/completed/gliderscore-ladder-flight-selection.md`) and a ruling on how a
  round with no task chosen (`X`) is handled.
- Pair order: `f3k-june-2020` first (all 13 codes draw), then
  `f3k-southern-fling` and `f3k-sample-comp` after the ladder.
- Re-verify (kanban rule 8): the registry gates (G1–G6 in
  `parallel-run-mapping.md`), `ReplayDriver.F3KSlotMap`, and the arithmetic
  differences listed in the variant-mapping story; fixtures' own
  `class-definition.json` encodings (loose positional tasks) do not count as
  evidence of what a GS code means.
- Track to be chosen at refinement (likely **standard**: harness and ledger
  data, no new scoring behaviour).
- NZ master data is gitignored and never committed; candidate extra comps
  noted earlier: 2022 Nats F3K GL07 (comp 92), F3K NI Round 2 (comp 132), 2019
  NI Series 1 3 heats (comp 33). Re-extract and re-check before choosing.
