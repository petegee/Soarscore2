# Story — Declare a metric's duration in the class model, retiring the `flightTime` name tests

**Started:** 2026-11-26
**Raised:** 2026-10-28 (architect review of the core architectural law after the
`AGENTS.md` / skills / agents rationalisation)

## What

The window-plausibility check is the one place the engine reads class data by a
hard-coded name: `src/Soarscore.Domain/Scoring/WindowPlausibility.cs:69` and
`:160` compare a score term's metric ref to the literal `"flightTime"` to decide
which measurements add up to flown time. A class that names its duration metric
anything else is silently exempt from the check.

Declare the role of a metric in the class definition instead — a `Duration`
metric is the one the window and turn-around checks reason about, whatever the
class calls it — and have the engine read the role. The corpus does not spell
elapsed time one way: `flightTime` appears fifteen times, but `glideTime`
(`SeedX5j.cs:30`), `courseTime` (`SeedF3B.cs:121`, `SeedF3F.cs:31`) and
`motorRestartRunTime` (`SeedX5j.cs:33`) also exist.

## Why it matters

**Organiser** (`docs/users.md` §1) authors and adopts the class model, and
NFR-1 promises "users of the system *can* author their own models for custom
competitions". Today an Organiser who writes a valid multi-flight class whose
time metric is `time` gets a definition that publishes clean, captures clean and
scores clean — and then never receives the two warnings the check exists to
give (`score.windowSumExceeded`, `score.turnaroundCapExceeded`). Nothing errors
and nothing explains the silence, so the Scorer (`docs/users.md` §3) cannot tell
a plausible field readout from an unvalidated one.

Worked example: a club class flown "best 3 flights in a 10-minute window",
metric declared `time`. Sam's three flights total 640 s against a 600 s window.
Every class that spells the metric `flightTime` warns the Scorer at capture;
this one shows three clean rows and the CD finds the error after the round.

**This is latent, not live.** Every shipped multi-flight class happens to spell
its time metric `flightTime`; the differently-named ones (`glideTime`,
`courseTime`) are single-flight, where the check's `n > 1` gate exempts them
anyway (`SeedX5j.cs:45` is `SingleFlight`). So no current class loses a warning
— the corpus is safe by convention, which is exactly the assumption this story
removes.

This is the residual case of the core architectural law (NFR-1, NFR-2): the
core still knows one word of class vocabulary. It is warn-through only — no
score is wrong — which is why it is a backlog story rather than a stop-the-line
defect.

## Before starting

**Premises to re-verify (kanban rule 8).** Both sites were confirmed on
2026-10-28: `WindowPlausibility.cs:69` (which term indices carry flown time) and
`:160` (the per-launch-window ceiling). `ScoreTermRefs.GetTermMetricRef`
(`src/Soarscore.Domain/Scoring/ScoreTermRefs.cs`) already answers "which metric
does this term consume" generically; what it cannot answer is "is that metric
elapsed time". Check the corpus counts before relying on them: duration-ish
metric names are `flightTime` ×15, `courseTime` ×2, `glideTime`,
`motorRestartRunTime` — and re-check the claim that no *multi-flight* task uses a
non-`flightTime` name (true on 2026-10-28; it is the reason this is latent).

**House rule 2 cross-check (2026-10-28).** NFR-1 and NFR-2 support the change;
nothing in `docs/users.md` contradicts it; no rulebook engagement — the window
and turn-around checks are software plausibility aids, not stated rules, so
`docs/rules/` is untouched; `kanban/deferred-decisions.md` §Competition class
model holds nothing about metric names (the nearest entries are predicate
vocabulary and the landing-zero convention, neither engaged).

**Owner decision required — this adds a concept.** A metric gaining a *role* is
a model and glossary change (house rule 7: glossary, `aggregate-roots.md`,
class diagram and `AGENTS.md` reconcile in the same story). Put the concept to
the owner before any code. The question as it should be asked:

> **Should a class say which of its measurements is elapsed time?** Today the
> engine recognises flown time only when a class spells the metric
> `flightTime`; an Organiser's custom class calling it `time` silently gets no
> window warning. **Option A (recommended):** the class declares a role beside
> each metric (`duration` on one metric; `legs`, `startHeight`, flags carry
> none), and the engine reads the role — a one-line change at each of the two
> sites plus a role annotation in the seeds that carry a duration metric.
> **Option B:** keep the magic name and add an adoption check that a class whose
> task has a Fixed working time must name a `flightTime` metric — cheap, but
> writes the magic word into the validation gate where NFR-1 forbids it.

**Other things this touches.**

- Decide whether the role is a closed enumeration (`Duration | Distance |
  Height | Speed | …`) or a stricter "at most one `Duration` per task, and only
  where the class declares it" flag. The narrower shape does everything the two
  call sites need; the enumeration invites a second consumer to appear by
  accident.
- Adoption check needed once the role exists: at most one `Duration` metric per
  task (two would make the sum ambiguous). Mirror the style of
  `ClassDefinitionValidation` checks 1–25.
- Serialisation: additive, omitted when absent — same shape as
  `TaskDefinition.FloorAtZero` and `MetricDefinition.WhenNotRecorded`, so
  existing published definitions and their content hashes are untouched
  (NFR-2). Confirm that: a change to `ClassDefinition` JSON would change every
  `PublishedClassDefinition` content hash and re-open every adopted competition.
- `docs/competition-class-notation.md` — withdrawn 2026-10-29; the role is
  documented in `soaring-domain-class-diagram.md` only.
  Check whether the seed tool's source-gen assertion needs updating with it.
- Do the two call sites still need the metric at all once a role exists? The
  window check wants "the measurements that are elapsed time"; keep the
  reasoning and the `IsPerLaunchWindow` ceiling logic unchanged, only the
  identification of the metric.
- Scope boundary (house rule 6): the *other* shape leak found in the same
  review — the two-phase ranking hard-wiring at `ScoringService.cs:678` and
  `:703`, recorded as deferred at `kanban/deferred-decisions.md:634` — is **not**
  this story.

## Premise re-check (2026-11-26)

- The two name tests are at `WindowPlausibility.cs:69` and **`:164`** (not
  `:160`); both read `GetTermMetricRef(...) == "flightTime"`. Still true.
- The check's real gate is `taskResult.Selection.Flights.Length <= 1` → skip
  (`WindowPlausibility.cs:52`), i.e. the number of flights *selected*, not
  `SingleFlight`. `courseTime` (F3B tasks, `LastFlight` selects one flight) and
  `glideTime`/`motorRestartRunTime` (`SingleFlight`) are all exempt through it, so
  "latent, not live" still holds. Corpus: `courseTime` is declared by F3B (one
  task) and F3F; `flightTime` is declared across the other seeds.
- `MetricDefinition` (`ScoringVocabulary.cs:39`) already carries `Unit`,
  `DeclaredBeforeLaunch`, `Precision`, `WhenNotRecorded`; the JSON writer omits
  nulls (`EventJson.cs:55`), so an optional role is additive and existing content
  hashes are untouched — to be proved by a test, not assumed.
- Option C considered and rejected: infer "elapsed time" from `Unit == "s"`. A
  Poker `targetTime` is also seconds, and the check must ignore it.

## Decisions (owner, 2026-11-26)

- **One `duration` flag, not an open role list, no `flightTime` name rule.** At
  most one metric per task carries it: the task's flown time. The engine's window
  and turn-around checks read it, and the UI reads it to show and enter that
  metric as minutes and seconds (`7:05`). This story absorbs the former
  `metric-duration-hint` story (raised 2026-11-03 from SoarscoreUI), which asked
  for the display half of the same declaration.
- **Part of the published, hashed definition.** A flag change is a new class
  version; the UI never sees a flag that disagrees with the published version.
  Seeds that gain the flag get new hashes; seeds without it are unchanged.
- **Metrics only.** Time *parameters* (`contestTime`) and the other time metrics
  — Poker `targetTime` (shares a task with `flightTime`) and X5j
  `motorRestartRunTime` (shares a task with `glideTime`) — stay plain seconds,
  because one flag per task cannot cover them. Follow-up stub:
  `kanban/backlog/duration-display-other-times.md`.
- **No format field.** The UI picks `M:SS` or `M:SS.s` from the metric's
  `precision`, as it does today.
- **Seeds marked:** `flightTime` (every class that has it), `glideTime`
  (X5j) and `courseTime` (F3B, F3F — single-flight, so the engine check still
  skips them).
- Requires `Number` kind with unit `s`; adoption refuses the flag elsewhere.

**Track:** full — a new model field, a new adoption check and a change to when
the engine warns; test-first so the named invariants are red before the change.
(The API and display half is standard-shaped work riding in the same story.)

## Test plan

- **Invariants:**
  - A class that marks metric M `duration` gets the same window and turn-around
    warnings as an otherwise identical class that names M `flightTime`; the
    warning depends on the flag, never on the name.
  - Renaming every `duration` metric in a class changes no warning, score or
    ranking.
  - A task with no `duration` metric never produces a window or turn-around
    warning.
  - A definition with no `duration` flag serialises byte-for-byte as before
    (so unmarked seeds keep their content hash).
  - Marking a metric `duration` changes no score: every corpus replay produces
    the same results with the flags declared.
  - Adoption rejects a task with more than one `duration` metric, and a
    `duration` metric that is not a `Number` in seconds; one or none is accepted.
  - `GET /class-definition` and `GET /competition` carry the flag exactly on the
    metrics that declare it.
- **Scenarios** (window-plausibility feature, class-adoption feature,
  `SeedingTheClassCatalogue.feature`):
  - "A club class whose time metric is called `time` warns when three flights exceed the window"
  - "A task with no duration metric raises no window warning"
  - "A task declaring two duration metrics is rejected at adoption"
  - "A duration flag on a flag-kind or non-seconds metric is rejected at adoption"
  - "A class names its duration metric anything and still gets the flag in the catalogue"
  - "A metric without the flag reads as a plain number"
  - "The corpus scores identically with the flag declared"

## Work items

- **WI-1** Add the optional `duration` flag to `MetricDefinition`, omitted when
  absent (Users: Organiser).
- **WI-2** Adoption checks: at most one `duration` metric per task; only on a
  `Number` metric in seconds.
- **WI-3** `WindowPlausibility` finds flown time by the flag at both sites;
  `IsPerLaunchWindow` and the ceiling logic unchanged.
- **WI-4** Mark the seeds (`flightTime`, `glideTime`, `courseTime`); regenerate
  `json/`.
- **WI-5** Return the flag on `GET /class-definition` and `GET /competition`, and
  describe it in the OpenAPI document so the UI's `npm run api:generate` picks it
  up (Users: Scorer).
- **WI-6** Reconcile glossary (Measurement) and class diagram (and `AGENTS.md`
  if its map is touched) for the flag; wording shown to the owner before it lands.

## Acceptance criteria

- The `time`-named club class above warns at capture through the API.
- No `"flightTime"` literal remains under `src/`.
- Every seed publishes; marked seeds declare exactly one duration per task, and
  unmarked seeds keep their hashes.
- The flag is visible on both GET endpoints and in OpenAPI.
- A corpus replay gives the same results with and without the flag.
- Build, tests, format and the three static-analysis gates pass.
