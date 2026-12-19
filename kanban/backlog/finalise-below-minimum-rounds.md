# Story — Finalise a competition that flew fewer rounds than the class minimum

**Raised:** 2026-12-20 (counterpart of the UI story `ss_finalise-below-minimum-rounds`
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

## Questions for the owner (answer before refining)

**1. How is "declared below the minimum" recorded?** Say the organiser of the
7-pilot E-RES comp finalises after 3 of the required 4 rounds. **Option A
(recommended):** a required free-text reason on the finalise command, stored on
the `Finalisation`; its presence is the flag, so no new concept — results read
"declared with 3 of 4 rounds: *day ended by weather*". **Option B:** a boolean
`acceptBelowMinimum` plus optional reason — easier for a UI to send, but a
silent "yes" with no explanation in the log. **Option C:** a new glossary term
(for example "unofficial result") — richest, but needs your approval of a new
concept and changes to the glossary, class diagram and aggregate docs.

**2. Does the same override cover `MinTasks`?** An F3K comp that flew 5 rounds
but only 3 distinct tasks is the same situation. **Option A (recommended):**
one override covers both, since both are class validity minima and the event
records which were unmet. **Option B:** rounds only; tasks stay a hard refusal.

**3. Should the draw warn first?** The organiser above had no warning when
drawing 3 rounds. **Option A (recommended):** also warn at draw time, reusing
the SHOULD-warning shape, when the requested round count is below `MinRounds`;
the day-end surprise goes away. **Option B:** override only. A is a separate
small piece of scope; if you prefer, it becomes its own backlog story.

**4. Does the override carry over on re-finalisation?** After the tie-break
re-finalise path, **Option A (recommended):** it must be restated each time,
because each `Finalisation` is its own declaration and stays self-explanatory
in the log. **Option B:** inherit from the last revision.

**5. Is it organiser-only?** **Recommended:** yes, same permission as `Finalise`
today (trust model: organisers do everything; no new capture-policy power).

## Proposed shape (for refinement, once answered)

**Track:** full — it changes finalisation behaviour and the event. Not
corpus-affecting unless a fixture finalises below minimum (none expected).

- **Invariants:** finalising below a minimum without the override is always
  refused with the same code and message; with the override it never changes any
  score or placing (only the record); the override is never accepted when the
  minimum is met (no gratuitous flag); a finalisation carries the unmet
  minimum(s) exactly when it was declared below them.
- **Scenarios** (`Features/Finalisation.feature`): "Finalising after three of
  four required rounds is refused"; "The organiser declares the three-round
  result with a reason"; "A declared-below-minimum result is shown as such on
  the competition read"; "Re-finalising restates the reason".
- **Acceptance:** command refusal unchanged without the field; with it the
  competition reads as finalised and `/competition` and `/competition-result`
  expose which minimum was unmet and the reason; tests cover `MinRounds`,
  `MinTasks` and re-finalisation, on both stores.

## Notes for the UI counterpart

When this lands the UI regenerates `src/api/schema.d.ts` and offers a
confirmation carrying the reason in `FinaliseCompetition.tsx`. The command and
read field names are settled here, not in the UI.
