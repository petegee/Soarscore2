# Story — Close two F3B seed gaps found by replaying real F3B competitions

**Raised:** 2026-11-16 (found while refining
`kanban/backlog/f3b-nz-parallel-run-fixtures.md`; not fixed there, per house rule 6)

## What

Two places where `20-f3b.json` (`tools/Soarscore.SeedData/SeedF3B.cs`) says less
than the F3B rules, found by comparing it with real competitions:

1. **Group minimums warn, never refuse** (owner decision 2026-11-16, recorded in
   `kanban/backlog/f3b-nz-parallel-run-fixtures.md`). The seed sets the F3B
   group minimums (5 / 3 / 8) as `Shall`, so a draw below them is refused
   (`groupBelowClassMinimum`, or `fieldTooSmall` for a 6 or 7 pilot Task C). NZ
   events often fly smaller groups and matching GliderScore matters more. Make the
   three minimums `Should` so an undersized group schedules with a recorded
   warning. The two-pilot floor stays. `F3B.1.8 b` also says "a minimum of eight
   competitors or all competitors"; with a warning instead of a refusal the
   "or all competitors" arm no longer needs a new way to be expressed, so the
   earlier concept check for it falls away.
2. **Penalty catalogue.** The seed declares two infractions
   (`safetyPlaneCrossing`, `nonConformingWinch`). `docs/rules/f3b.md` lists eight,
   including contact with an object in the safety area (-300, `F3B.1.10 b`),
   lost model part (-100, `F3B.1.7 b`), pulley and winch torn out (-1000,
   `F3B.1.7 e`/`f`) and contact with a person (-1000). GliderScore's F3B
   International has a -300 on a Duration flight (round 4, pilot 37) that no seed
   infraction can carry.

## Why it matters

The **Organiser** and **Contest Director** (`docs/users.md`) run F3B events of
6 to 12 pilots (the NZ master holds 36). Worked example: a six-pilot club F3B
day (comp 165, 6 pilots) is a valid contest, but the seed refuses to draw its
Speed task (Shall minimum 8, field of 6); and a CD who must apply the contact penalty has no infraction to
record. Both also block honest parallel runs of those competitions.

## Before starting

- Premises to re-verify (kanban rule 8): the seed lines above; the six NZ
  competitions with 6 or 7 pilots (comps 93, 154, 165, 172 and others);
  `fieldTooSmall` in `Competition.cs` for a `Shall` minimum larger than the
  field.
- Item 1 is class data only: switch `MinEnforcement` to `Should` on the F3B
  seed. Check that every consumer of the seed honours it (draw, prescribe-draw,
  the warnings carried on `PhaseDrawn`) and that the Shall-pinning tests for F3B
  (e.g. in `PhaseDrawnDecideTests`) change deliberately, not by accident. Item 2
  is class data only (NFR-2, additive). If either turns out to need a new
  concept, stop and ask the owner (house rules 4 and 7).
- `docs/rules/` is read-only; nothing here may contradict it. Keep FAI and NZ
  separate: `docs/rules/nz/` has no F3B rule.
- Track suggestion: **full** (class-model data that changes scoring and draw
  behaviour).
