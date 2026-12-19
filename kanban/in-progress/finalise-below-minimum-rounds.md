# Story — Finalise a competition that flew fewer rounds than the class minimum

**Started:** 2026-12-20 · **Raised:** 2026-12-20 (counterpart of the UI story `ss_finalise-below-minimum-rounds`
in the SoarscoreUI repo, `kanban/blocked/`; a live NZ E-RES 2M competition could not be closed)

## What

Let an organiser declare a competition's results when it flew fewer rounds than
the class's `MinRounds`, or fewer distinct tasks than `MinTasks`, as a
deliberate act that is recorded on the `Finalised` event with a reason. Today
`Finalise` refuses outright (`finalise.notEnoughRounds` / `finalise.notEnoughTasks`)
and there is no override, so the competition can never leave provisional.

## Why it matters

Serves the **Organiser / Contest Director** (`docs/users.md`; the same person at
a club event). Worked example: an organiser draws 3 rounds of NZ E-RES 2M on
purpose, flies all three to Complete, and the day is over. NZ.7.9(f)(i) says
"at least 4" rounds for the contest to be *official*. The engine lets the draw
create 3 rounds with no warning, then refuses to finalise, so the club can
never publish its results. The rulebook's consequence is "not official", not
"no results" — the system should say exactly that on the record.

## Before starting

Premises to re-verify (kanban rule 8; checked 2026-12-20 on `origin/master`):

- `Competition.Lifecycle.cs` `ValidatePhaseValidity` runs on every competition
  `Finalise` and fails with `finalise.notEnoughRounds` (rounds with
  `IsFullyFlown` below the resolved `MinRounds`) or `finalise.notEnoughTasks`.
  `Finalise` (`Competition.cs`, ~`:1730`) has no way to skip it; the command in
  `FinaliseCompetition.cs` carries only the competition and `by`.
- The draw builds whatever number of rounds is asked and never compares it with
  `MinRounds`.
- `SeedNzREres2m.cs` gives `MinRounds = 4` as a literal, so a competition cannot
  bind a lower number. Many seeds (F3F, F3J, F5J, F5L, NZ classes) have the same
  hard minima.
- `Finalisation` today holds scope, revision, by, at and the declared results.
- Warnings now exist: `DrawPhase` already returns a "SHOULD-minimum warning
  beside the id" (`kanban/completed/should-level-minima-warn-dont-refuse.md`).
  Reuse that shape if the draw-time option is chosen.
- Glossary has "Finalisation" but no term for a result declared below the class
  minimum. A new term stops the line (house rule 2): see decision 1.

## Decisions (owner, 2026-12-20)

**Track:** full — it changes finalisation behaviour and the `Finalised` event. Not
corpus-affecting (no fixture finalises below a minimum).

1. **Recording:** an optional free-text `belowMinimumReason` on `FinaliseCompetition`,
   stored on the `Finalisation` with the unmet minima. Present means the override is
   used; no new glossary term, so no `docs/` change.
2. **Scope:** one override covers both `MinRounds` and `MinTasks`; the record names
   which were unmet.
3. **Draw warning:** `DrawPhase` also returns an advisory (the existing
   `Advisories` channel) when the requested round count is below the resolved
   `MinRounds`, so the organiser is told at draw time, not at day end. It never refuses.
4. **Re-finalisation:** the reason is restated each time; each `Finalisation` stands alone.
5. **Permission:** same as `Finalise` today (organiser). No new capture-policy power.

Rules and edges: a blank or whitespace reason does not count as the override. A
reason supplied when every minimum is met is refused (`finalise.reasonNotNeeded`),
so the record only ever says "below minimum" when it was. `finalise.parameterUnbound`
and "no phase drawn" stay hard refusals: nothing flew, or the minimum cannot be read.

## Test plan

- **Invariants:**
  - Below a minimum with no reason, `Finalise` fails with the same code and message as today.
  - With a non-blank reason, `Finalise` succeeds and declared results equal those a
    minimum-met finalisation of the same record would declare (override changes the record, never a score).
  - A `Finalisation` carries a below-minimum note exactly when a minimum was unmet at declaration.
  - A reason on a finalisation that met every minimum is refused.
  - The unmet list names `MinRounds` and/or `MinTasks` precisely as each was missed.
  - Re-finalising below minimum without a reason is refused, even if the previous revision had one.
  - Drawing `r` rounds yields an advisory iff `r < MinRounds`, and the draw outcome is otherwise identical.
- **Scenarios:**
  - `Features/FinalisingBelowTheMinimum.feature`: "Finalising after three of four required rounds is refused"; "The organiser declares the three-round result with a reason"; "A reason is refused when the minimum was met"; "A blank reason does not override"; "Declaring below the task minimum"; "Re-finalising restates the reason".
  - `Features/PrescribingADraw.feature` or the draw feature: "Drawing three rounds of a four-round class warns".

## Work items

- **WI-1** Domain: `Finalise` takes an optional reason; `ValidatePhaseValidity` returns the unmet
  minima instead of only failing; below minimum with a reason records them on `Finalisation`
  (new fields, no class branching). Reason with nothing unmet fails `finalise.reasonNotNeeded`.
- **WI-2** Application/API: add `BelowMinimumReason` to `FinaliseCompetition` (no new route).
- **WI-3** Domain/Application: `DrawPhase` advisory when `rounds < MinRounds`, via the existing advisory shape.
- **WI-4** Reads: `/competition` and `/competition-result` expose the unmet minima and reason on the declared record.
- **WI-5** Both-store persistence round trip of the new `Finalisation` fields (Infrastructure tests).
- **WI-6** Docs reconciliation only if a structural change is found (house rule 7): `aggregate-roots.md`
  lists `Finalisation` fields; check it. Ask the owner before editing any `docs/` file.

## Acceptance criteria

- Without the field, a below-minimum finalise returns `finalise.notEnoughRounds` / `finalise.notEnoughTasks` with today's message.
- With a reason, the 3-of-4-round E-RES case finalises and the competition reads as finalised.
- `/competition` and `/competition-result` show which minimum was unmet and the reason.
- Re-finalisation needs its own reason.
- Drawing 3 rounds of E-RES 2M returns an advisory; the draw still succeeds.
- Passes on both stores; full gate green.

## Notes for the UI counterpart

When this lands the UI regenerates `src/api/schema.d.ts` and adds a confirmation
carrying the reason in `FinaliseCompetition.tsx`. Field names are settled here.
