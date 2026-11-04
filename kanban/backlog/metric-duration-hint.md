# Story — Declare a duration display hint on the metric definition

**Raised:** 2026-11-03 (hand-over `ss_metric-duration-hint` from SoarscoreUI, raised 2026-10-23)

## What

Add an optional, additive presentation hint to `MetricDefinition` that says a
`Number` metric is a duration to be shown and entered as minutes and seconds
(`7:05`). Declare it on the seeded metrics that read that way, so the UI reads the
hint and not the metric's name. Presentation only: capture, rounding and scoring
do not change.

## Why it matters

The Scorer (`docs/users.md`) enters a flight time with minutes and seconds boxes,
which is how a timekeeper reads a stopwatch outdoors. Today the UI decides which
metric is a flight time by the name `flightTime`. That breaks the core
architectural law (`AGENTS.md`, "Core architectural law"): a class that names its
duration metric `glideTime` or `targetTime` gets plain seconds. The UI has three
`eslint-disable` lines and a tech-debt entry for this.

## Before starting

- **Premises (re-verified 2026-11-03):**
  - `MetricDefinition` is at `src/Soarscore.Domain/PublishedClassDefinition/ScoringVocabulary.cs`.
  - `Metric.Number` is at `tools/Soarscore.SeedData/Authoring.cs:108`, not `:111`.
  - The engine still matches the literal `"flightTime"` in
    `src/Soarscore.Domain/Scoring/WindowPlausibility.cs:69`. That is a separate
    law-4 violation, tracked by the backlog story
    `kanban/backlog/metric-role-in-class-model.md`.
- **Overlap to resolve first (owner):** `kanban/backlog/metric-role-in-class-model.md`
  covers the same law-4 problem for the window-plausibility check. A metric's role
  and its display hint might be declared together, as one design. *Recommended: decide
  the merge before refinement, because the answer changes the work items below.*
- **Owner decisions needed:**
  1. Is the concept "duration", or a display format (`M:SS` or plain seconds) that
     may grow other values such as hours or distances? This is a new concept, so it
     stops the line until you approve it. *Recommended: "duration" for now, since
     that is all the corpus needs.*
  2. Should parameters carry the same hint? `contestTime` and `targetTime` are
     times too. *Recommended: yes, in a follow-up if the first cut is metrics only.*
  3. Is the hint part of the published, hashed class definition (so a change makes
     a new class version), or presentation metadata beside it? *Recommended: part
     of the definition, so the UI never sees a hint that does not match the
     published class version.*
  4. Should a capture precision finer than a second (F3K's 0.1 s) show as `M:SS.s`?
     *Recommended: the UI decides this from `precision`, as it does today.*

## Decisions (proposed by product owner, 2026-11-03 — owner approval pending)

**Track:** standard. It adds an additive field to the class model (NFR-1, NFR-2)
and changes no scoring, capture or rounding. Tests sit alongside the code.

No conflict with users or rules. The hint is presentation, so `docs/rules/` has
nothing to say about it. NFR-2 applies: an absent hint keeps today's meaning.

**Pending:** owner decisions 1–4, and the merge question with
`metric-role-in-class-model.md`.

## Test plan

- **Invariants:**
  - A class definition with no duration hint is read exactly as before (plain number).
  - Adding the hint to a seeded metric changes no scoring output: every corpus
    replay produces the same results before and after.
  - The hint is valid only on `Number` metrics with a time unit. Adoption refuses it
    elsewhere with a stable code (proposed).
  - A class that declares the hint on a metric with any name gets the duration
    display. The engine never branches on the name `flightTime` for this (NFR-1).
  - The hint appears in `GET /class-definition` and `GET /competition` for each
    metric that declares it, and is absent elsewhere.
- **Scenarios** (existing `SeedingTheClassCatalogue.feature`, plus one new feature
  file if the owner approves a separate one):
  - "A duration metric declares the minutes-and-seconds display hint"
  - "A class names its duration metric anything and still gets the hint"
  - "A metric without the hint reads as a plain number"
  - "The hint is refused on a metric that is not a number with a time unit"
  - "The corpus scores identically with the hint declared"

## Work items

Provisional until the owner decides. If the merge with `metric-role-in-class-model.md`
is approved, this story's work items are folded into that story's design.

- **WI-1** — Add the optional, additive display hint to `MetricDefinition`, and
  refuse it on the wrong metric kind or unit (Users: Scorer).
- **WI-2** — Declare it on the seeded duration metrics (`flightTime`, `glideTime`,
  `targetTime`). Do not declare it on `courseTime`, which is seconds, not M:SS.
- **WI-3** — Return it on `GET /class-definition` and `GET /competition`.
- **WI-4** — Publish it in the OpenAPI document, so the UI's `npm run api:generate`
  picks it up.
- **WI-5** — Prove the corpus scores identically with the hint declared.

## Acceptance criteria

- `GET /class-definition` and `GET /competition` carry the hint on each metric that
  declares it, and omit it elsewhere.
- The seeded corpus declares it on the flight, glide and target times, and not on
  the course times.
- The hint is refused on a metric that is not a number with a time unit, with a
  stable code.
- A corpus replay gives the same results with and without the hint.
- The OpenAPI document describes the field.
