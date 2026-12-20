# Story — Finalise a competition that flew fewer rounds than the class minimum

**Red commit:** 8ea4863b · **Started:** 2026-12-20 · **Raised:** 2026-12-20 (counterpart of the UI story `ss_finalise-below-minimum-rounds`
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
   stored on the `Finalisation` beside `unmetMinima`. A non-blank reason is the override.
   No new glossary term.
2. **Scope:** one override covers both `MinRounds` and `MinTasks`.
3. **Draw warning:** both `DrawPhase` and `PrescribeDraw` return an advisory
   (`drawPhase.roundsBelowClassMinimum` / `prescribeDraw.roundsBelowClassMinimum`) when the
   round count is below the resolved `MinRounds`; the check lives in the shared
   `ResolveSchedule`. An unresolvable `MinRounds` gives no warning and never refuses.
4. **Re-finalisation:** the reason is restated each time.
5. **Permission:** same as `Finalise` today (organiser).
6. **Record shape (audit A1):** `Finalisation` gains two optional (not `required`, so old
   events load) fields: `string? BelowMinimumReason` and
   `ImmutableArray<UnmetMinimum> UnmetMinima = []`, where
   `UnmetMinimum { int PhaseOrdinal; ValidityMinimum Minimum; decimal Required; int Achieved }`
   and `enum ValidityMinimum { MinRounds, MinTasks }` (stored as a string). Example:
   `{minimum: "MinRounds", required: 4, achieved: 3}`.
7. **Docs (audit A2):** this story adds both fields to `docs/aggregate-roots.md` and
   `docs/soaring-domain-class-diagram.md` (owner approved 2026-12-20).
8. **Reads (audit P1):** only `/competition` shows the record (it already returns
   `Finalisations`); `/competition-result` holds live scores only and is unchanged.
9. **Nothing flown (audit P3):** zero rounds flown to a result stays
   `finalise.notEnoughRounds` even with a reason: rain before round 1 closes does not
   make 0-point results of 12 pilots a contest result.

Edges: a blank or whitespace reason is not an override. A non-blank reason when every
minimum is met is refused with `finalise.reasonNotNeeded`; a blank one in that case
finalises normally. `finalise.parameterUnbound` and "no phase drawn" stay refusals.

## Test plan

- **Invariants:**
  - Below a minimum with no non-blank reason, `Finalise` fails with the same code and
    message as today (`notEnoughRounds` first when rounds are short).
  - With a non-blank reason and at least one round flown, `Finalise` succeeds and its
    declared results equal those the same record would declare if the minimum were met
    (the override changes the record, never a score).
  - The unmet list is computed in full even when both minima are missed. Rounds are
    missed when rounds flown to Complete < resolved `MinRounds`; tasks are missed when
    `MinTasks` is set and distinct tasks across those rounds < `MinTasks`. The list
    names exactly those, with required and achieved values.
  - A `Finalisation` has a non-empty `UnmetMinima` and a reason exactly when a minimum
    was unmet at declaration.
  - A non-blank reason when every minimum is met is refused; a blank one finalises normally.
  - Zero rounds flown is refused with `finalise.notEnoughRounds` even with a reason.
  - Re-finalising below minimum without a reason is refused even if the previous
    revision had one (setup records a tie-break outcome first, else the test would fail
    as `alreadyFinalised`).
  - Draw: rounds and groups are identical with or without the check; `Warnings` and
    `Advisories` gain exactly one `…roundsBelowClassMinimum` entry when rounds <
    `MinRounds` and `MinRounds` resolves, otherwise none; an unbound `MinRounds` never refuses.
  - An old `Finalised` event without the new fields loads with a null reason and an empty list.
- **Scenarios:**
  - `Features/ClosingACompetition.feature` (alongside the existing "cannot be finalised
    before its class's minimum rounds are flown", not a copy): "The organiser declares
    the three-round result with a reason"; "A blank reason does not override"; "A reason
    is refused when the minimum was met"; "Declaring below the task minimum"; "No round
    flown cannot be declared even with a reason"; "Re-finalising restates the reason".
  - `Features/PrescribingADraw.feature`: "Prescribing three rounds of a four-round class
    warns"; plus a `DrawPhase` scenario "Drawing three rounds of a four-round class warns".

## Work items

- **WI-1** Domain: `Finalise` takes an optional `belowMinimumReason`; `ValidatePhaseValidity`
  computes the full unmet list; below minimum with a non-blank reason and >= 1 round flown
  records `BelowMinimumReason` and `UnmetMinima` on `Finalisation` (no class branching).
  New `UnmetMinimum`, `ValidityMinimum`, code `finalise.reasonNotNeeded`.
- **WI-2** Application/API: `FinaliseCompetition(…, string? BelowMinimumReason = null)`, no new
  route; document the field and error code in `src/Soarscore.Api/wwwroot/integrators-guide.html`.
- **WI-3** Domain: the `roundsBelowClassMinimum` advisory in `ResolveSchedule`, for `DrawPhase`
  and `PrescribeDraw`.
- **WI-4** Read: `/competition` returns the new fields (test that the latest
  competition-scope `Finalisation` shows them); optionally the event-log line says "below minimum".
- **WI-5** Both-store persistence round trip of the new fields and old-event load
  (`CompetitionEventJsonTests`, Infrastructure tests).
- **WI-6** Docs: add the two fields to `aggregate-roots.md` and the class diagram.

## Acceptance criteria

- Without a reason, a below-minimum finalise returns `finalise.notEnoughRounds` /
  `finalise.notEnoughTasks` with today's message.
- With a reason, the 3-of-4-round E-RES case finalises, and `/competition` shows the
  reason and `{MinRounds, required 4, achieved 3}`.
- Zero rounds flown is refused even with a reason.
- Re-finalisation needs its own reason.
- Drawing or prescribing 3 rounds of E-RES 2M succeeds with a `roundsBelowClassMinimum` warning.
- Passes on both stores; full gate green.

## Delivery notes

- The optional event-log "below minimum" wording (WI-4) was left out on purpose;
  `/competition` carries the record.
- "At least one round flown" counts across the whole competition: a phase with
  nothing flown can be declared below minimum while an earlier phase flew.

## Notes for the UI counterpart

When this lands the UI regenerates `src/api/schema.d.ts` and adds a confirmation
carrying the reason in `FinaliseCompetition.tsx`; the new fields are on `/competition`.
