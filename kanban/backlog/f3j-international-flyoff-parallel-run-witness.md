# Story stub - f3j-international-flyoff parallel-run witness

**Status:** Backlog
**Raised:** 2026-09-10 — from the `f3j-international` re-triage work: the
fly-off phase is dormant on the 16-round fixture (the fly-off never draws), so
the seed's phase-2 behaviour went unexercised; the mapping table's
`f3j-international-flyoff` row (`parallel-run-mapping.md:100`) records the
planned witness and its measured-during-planning candidates.
**Rescoped:** 2026-10-19 — an audit found the original central rationale ("first
pair to exercise the seed's phase-2 machinery") false. See "Why it matters".

## What

Run the `f3j-international-flyoff` fixture under the seed
`tools/Soarscore.SeedData/json/50-f3j.json` through the parallel-run harness
and ledger the differences — the raw/normalisation-grain twin of the completed
`f3j-international` witness (decision 2 of
`kanban/completed/seed-definition-parallel-run.md:135-136` cites the fly-off as
planned).

Planning-time candidates to re-measure at curation (from the mapping row):

1. **Target/cap split** — GS scored all 4 rounds to the **900 s** target
   (flights to 898 s, R1 raw 996) vs the seed Preliminary's **599-point cap**
   (`json/50-f3j.json:242`). Provable at the raw grain; the seed declares no
   `targetTime` parameter (decision-4 refusal), so the 900 s target is triaged
   kind 1, never bound.
2. **Integer rounding grid** — GS HalfUp on an integer scale vs the rulebook
   Truncate-0.1 (981 vs 980.9).
3. Drops agree at 4 rounds — re-verify; the withdrawn drop claim precedent
   applies until it doesn't.

## Why it matters

*Corrected by the 2026-10-19 audit.* The original text claimed this fixture "is
the first pair that actually exercises the seed's phase-2 machinery". It cannot:
the engine refuses a second phase draw — `Competition.cs:1710-1715` fails an
`alreadyDrawn` phase ("Flyoff-phase draws stay deferred", `deferred-decisions.md`
§Draw) — and the parallel-run driver prescribes a **single** phase
(`ReplayDriver.cs:720`, `view.Competition.Phases.Single()`; see its own comments
at `:376`, `:401-403`). The fixture's provenance agrees
(`f3j-international-flyoff/provenance.json`: "not fly-off mechanics"), as does
`index.md:318`. So the fly-off draw, promotion, `carryPenalties` and tie-break
dormancy **cannot be lifted by this or any fixture under the current engine** —
that is a separate engine decision, not a witness to curate.

What remains genuine: the fixture still exercises the seed's **Preliminary**
flight under GS raw/normalised output, so the 599-point cap and the rounding-grid
split (candidates 1–2) are real, unmeasured differences distinct from the
completed `f3j-international` pair. That raw-grain value is why the stub is kept;
the phase-2 framing is dropped.

## Before starting

- **Deferred decision first:** `kanban/deferred-decisions.md` §Draw holds the
  fly-off-phase-draws deferral. Resolve whether fly-off draws are wanted *at all*
  before assuming any fixture can witness them; the completed story's decision
  5/6 reasoning assumed the fly-off never draws and the engine still enforces it
  (`Competition.cs:1710-1715`). Do not re-plan phase-2 promotion or
  `CarryPenalties` against this fixture.
- The `carryPenalties` bind question is *not* reopened by this fixture — it only
  returns if and when a real fly-off draw is decided.
- Check `kanban/in-progress/` collisions: the tape story
  (`tape-points-landing-seeds.md`) has since moved to `kanban/completed/`; the
  in-progress lane holds `gs_06/08/11/12/13` only.
- The mapping row's cited configs and rule clauses are planning measurements —
  re-verify (`config`/`rule` citations in `parallel-run-mapping.md:100`) before
  trusting any count (the "600" cap here was actually 599).
