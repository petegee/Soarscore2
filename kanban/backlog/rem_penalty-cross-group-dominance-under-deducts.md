# Story — Penalty suppressed in every group leaves a group with no survivor

**Raised:** 2026-10-27 (discovered during architect audit of
`kanban/in-progress/rem_equal-penalties-in-an-exclusion-group-both-deducted.md`
at D4)

## What

A pre-existing, tie-unrelated bug in the conjunctive exclusion rule. A
definition that belongs to multiple groups and is **strictly dominated** in
*every* group it belongs to is suppressed from all of them. That can leave a
group with no surviving penalty at all — the group deducts 0 instead of its
largest contribution.

Worked example (F3F-like geometry):
- Group A = {X, Y}; Group B = {X, Y, Z}.
- Accrued: X = 100, Y = 100, Z = 500.
- X and Y are max in A (100) but lose B strictly (Z = 500). Conjunctive rule:
  a penalty survives only if it is the max in *every* group it belongs to. X and
  Y fail B → both suppressed. Group A now has no survivor → A deducts 0.
  Total = 500 (Z only). Pilot is under-penalised by 100.

This is distinct from the tie bug (this story's fix). It exists today and is not
fixed by the tie-break change.

## Why it matters

A pilot with a genuine safety infraction in one group could walk away with zero
deduction because that same infraction is dominated in another group. In F3F
geometry this is plausible: `person contact` (1000) ∈ `contact` + `safetyMax`;
if a new penalty in `contact` scored >1000, person contact would be strictly
dominated in `contact` and lose `safetyMax` too — leaving `safetyMax` with no
survivor.

## Scope

- No rule change — the conjunctive "max in every group" is what the engine
  implements and the rules imply.
- Fix would change the suppression rule from conjunctive to something else, or
  add a "group floor" that guarantees at least one survivor per group. That is a
  separate design decision.
- No seed class changes; the stub documents the boundary so the new EX-1b
  property in `rem_equal-penalties...` has a backlog item to point at.

## Work items

- **WI-1** Add the EX-1b property in `rem_equal-penalties...` (already done in
  that story) — it pins the current conjunctive behaviour with `Classify`
  visibility.
- **WI-2** Design decision: does the product accept this boundary as-is
  (documented), or does it want a rule change (e.g. "at least one survivor per
  group")? Take to owner with the EX-1b evidence.
- **WI-3** If rule change: implement, add property for "group floor", re-run
  replays.

## Acceptance criteria

- EX-1b in `rem_equal-penalties...` passes and its `Classify` shows the
  overlapping-group boundary.
- Owner decision recorded (accept boundary or open rule-change story).