# Story — Let the organiser set group size on the draw screen

**Raised:** 2026-10-29 (from `docs/draw-group-size-ui-handover.md`, a brief
for the UI client committed with `19a6f96a` and removed from `docs/` as
transient; the full brief is in that commit)

## What
A group-size control on the UI client's draw screen, driving the existing
`targetGroupSize` / `targetGroupSizes` fields of `POST /draw-phase`. The
organiser or CD states Y ("groups of 4"); the group count follows from the
field (`max(1, floor(N / Y))`, sizes spread evenly) and the screen previews
the shape before submitting ("9 pilots → 2 groups: 5 + 4"). Warnings
returned with the draw are shown against it.

## Why it matters
The Organiser and CD (`docs/users.md`) need to split a small NZ field into
groups for flying order — e.g. ALES123 with 9 pilots flown as 5 + 4 — and to
draw above a class minimum, without hand-prescribing every round. The backend
supports this; nothing exposes it.

## Before starting
- **Where this lives.** NFR-3 says Soarscore is headless and builds no UI, and
  there is no UI project in `src/`. This story belongs to the separate UI
  client; confirm with the owner where that work is tracked before refining it
  here.
- **Re-verify the brief (rule 8).** It was written before
  `per-task-group-sizes` added `targetGroupSizes` (one size per task-round;
  supplying both refuses with `drawPhase.targetGroupSizesAndSizeBothSupplied`).
  Contract today: `src/Soarscore.Application/Commands/Competitions/DrawPhase.cs`
  (the `DrawPhase` record's doc comment) and `Competition.ResolveSchedule`.
- **Behaviour to carry over from the brief**, re-checked against the code:
  - *Which control to show* comes from the class definition's
    `phases[n].tasks[m].group`: literal SHALL minimum (F3F 10) → prefill the
    minimum, below it is refused; literal SHOULD minimum (F3K 5, F3J/F5J 6) → below it
    draws with a warning the CD acknowledges at `/accept-draw`; parameterised
    (F5K, F5L, ALES200) → size comes from `/bind-parameter`, the draw-time
    value overrides for shaping; no group constraint (ALES123, Radian) → whole
    field by default, the control is an opt-in "fly in smaller groups" split
    for flying order only.
  - *Codes to handle:* `drawPhase.targetGroupSizeInvalid`,
    `groupBelowClassMinimum` (error under SHALL, warning under SHOULD),
    `operationalGroups` (info), `targetGroupSizeTooLarge`, `fieldTooSmall`,
    `parameterUnbound`.
  - *Re-drawing at another size* is reject → re-draw; `/prescribe-draw` is the
    manual fallback (its class-minimum gate is skipped for individually-scored
    classes).
- **Worked examples (acceptance candidates):** ALES123, 9 pilots, Y=4 → 5 + 4
  with one `operationalGroups` warning; F3K, 12 pilots, Y=6 → 2 × 6, no
  warnings; F3K, 12, Y=3 → 4 × 3 with a recorded warning; F3F, 20, Y=9 →
  refused; F3J, 12, Y=4 → 3 × 4 with a recorded warning; no size given → the class-minimum draw unchanged.
- **Non-goal:** a group-scored Class P pipeline (`SeedNzPRadian.cs` records why
  it is not yet expressible).
