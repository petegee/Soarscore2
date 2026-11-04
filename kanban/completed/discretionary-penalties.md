# Story — Let the Contest Director record a discretionary penalty

**Raised:** 2026-11-03 (hand-over `ss_discretionary-penalties` from SoarscoreUI, raised 2026-10-27)
**Started:** 2026-11-03
**Red commit:** 10205ad
**Red amendment:** 8da1f79 (owner-approved, 2026-11-04: the event-log step accepts the amount as a decimal string, because event payloads write decimals as JSON strings)
**Test-fix commit:** 4717891 (owner-approved, 2026-11-04: zero-before-normalisation test, exact amount check, story references removed from test comments, style-only inspection fixes). The locked set is at this commit.

## What

Let an Organiser record a penalty against a competitor for an infraction that the
adopted class does not declare: unsporting behaviour, cheating or dangerous flying.
The recorder chooses the effect (one of `PenaltyEffect`) and, for `DeductPoints`, the
amount, and gives a required reason in their own words. Scoring applies it like any
declared penalty, and the event log returns the effect, amount and reason.

## Why it matters

The Contest Director (`docs/users.md`) imposes conduct penalties under the general
rule `docs/rules/00-general-rules.md` §6, which cites `C.19.1`. That rule applies
across every class. The NZ classes have their own basis, `docs/rules/nz/00-nz-general-rules.md`
`NZ.4.17(g)`, which treats subverting the limiter as unsportsmanlike conduct. Today `RecordPenalty` refuses any infraction type the class does
not declare (`recordPenalty.infractionTypeNotDeclared`), so the CD's ruling is either
missing from the results or fixed outside the system. The UI cannot invent the
infraction or its cost, because the engine owns both.

## Before starting

- **Premises (re-verified 2026-11-03):**
  - `Competition.RecordPenalty` runs `ValidateInfractionType`. `ValidateInfractionType`
    is now at `src/Soarscore.Domain/Competitions/Competition.cs:2926`, not `:2919` as
    the hand-over says.
  - `Penalty` in `src/Soarscore.Domain/Shared.cs:41` carries no reason field.
  - `PenaltyEffect` is in `Enumerations.cs`, as the hand-over says.
- **Glossary — approved and done (2026-11-03).** The Penalty entry in
  `docs/soaring-domain-glossary.md` now says an undefined conduct infraction may be
  penalised under `C.19.1`, and that such a penalty is a **discretionary penalty**.
  The Contest Director chooses its cost when recording it, up to disqualification,
  with a reason.
- **Reconciliation (house rule 7) — docs follow the decisions below.**
  `docs/aggregate-roots.md` and `docs/soaring-domain-class-diagram.md` gain the
  discretionary cost and reason on `Penalty`.
- **Deferred decision to reconcile:** `kanban/deferred-decisions.md` ("Annulments
  and penalties") says a declared points deduction stays direction-blind before
  normalisation, and that no lower-is-better behaviour is needed until a fixture
  exercises it. A discretionary points deduction applies after normalisation, so it
  does not reopen that decision. The entry should still record that discretionary
  deductions apply to the normalised score, when the story finishes.

## Decisions (owner, 2026-11-03)

**Track:** full — it changes penalty behaviour, and scoring applies the result.
Test-first: contract, red, locked, green.

- **One general penalty.** The engine always accepts a discretionary penalty, whatever
  the class. No per-class declaration.
- **Points deductions apply to the normalised score, on every task.** A discretionary
  `DeductPoints` is applied at the final-aggregate stage, after normalisation and the
  drop, on higher-is-better and lower-is-better tasks alike. The recorder does not
  choose a basis. *Basis: `docs/rules/00-general-rules.md` §6 (class points penalties
  are subtracted from the final score) and `C.19.1.1` (a conduct penalty is sized
  against the best score). No rule gives a non-normalised points deduction.*
- **Reason required on discretionary penalties only.** Declared penalties keep their
  current shape.
- **Scope: competition and task-round.** This matches today's organiser penalty
  commands. Flight and entry scopes stay out of this story.

**Rule-grounded bound (proposed, not an owner question):** `C.19.1` lets the CD
impose penalties "up to disqualification". A discretionary effect is therefore never
harsher than `Disqualify`.

**Out of scope unless the owner says so:** withdrawing a penalty recorded in error.
No penalty can be withdrawn today; this would be a separate backlog stub.

**Ready to start.** The `aggregate-roots.md` and class-diagram reconciliation,
including `infractionType` becoming optional, was approved 2026-11-03.

**Audit decisions (owner, 2026-11-03)** — from the plan audit; these override the lines above where they conflict:
- A discretionary `ZeroFlight` is refused. Flight scope is out of this story.
- Discretionary penalties use a new command, `RecordDiscretionaryPenalty`, at
  `/record-discretionary-penalty`. `RecordCompetitionPenalty` stays unchanged.
- A discretionary penalty is refused at flight and entry scope.
- WI-3 covers the event-log summary and payload only. Any penalty-list read is a
  separate backlog stub.

## Test plan

- **Invariants:**
  - A discretionary penalty's effect is one of `PenaltyEffect`; any other effect is
    refused. A `DeductPoints` needs an amount above zero; other effects refuse an
    amount (`C.19.1`).
  - A discretionary `ZeroFlight` is refused (flight scope is out of this story).
  - A discretionary zeroing effect requires a task-round.
  - Discretionary penalties against one competitor are cumulative; none is suppressed
    by an exclusion group.
  - A discretionary deduction applies after the drop, so it counts even when its
    task-round is dropped.
  - A declared penalty carrying a reason or a discretionary cost is refused.
  - A discretionary penalty is refused at flight and entry scope.
  - A discretionary penalty is refused without a non-empty reason.
  - A discretionary penalty is refused unless the recorder is an Organiser.
  - A discretionary `DeductPoints` reduces the normalised total on every task. Where
    the class floors its total, a discretionary deduction never takes it below zero
    (`docs/rules/00-general-rules.md` §6).
  - A discretionary `ZeroRound` or `ZeroTask` zeroes only its named task-round, before
    normalisation, and acts nowhere else. The competitor's total is not deducted for
    it a second time.
  - A discretionary `DeductPoints` is never applied to a raw, non-normalised score.
  - Every discretionary penalty is stored in the competition's event stream with the
    signed-in recorder, effect, amount and reason, so the audit trail holds it. `By`
    stays optional.
  - A discretionary `Disqualify` gives the competitor no placing and marks them
    disqualified, as a declared disqualification does.
  - Recording a declared penalty behaves exactly as before this story.
- **Scenarios** (new feature file `DiscretionaryPenalties.feature`):
  - "The Contest Director records a discretionary penalty with a reason"
  - "A discretionary penalty without a reason is refused"
  - "An effect outside the defined penalty effects is refused"
  - "A discretionary deduction reduces the normalised score on a higher-is-better task"
  - "A discretionary deduction reduces the normalised score on a seconds-based task"
  - "A discretionary deduction cannot take a total below zero in a class that floors its total"
  - "A discretionary disqualification leaves the competitor unplaced and marked disqualified"
  - "A discretionary zero removes the competitor's score for that round"
  - "The event log shows a discretionary penalty's effect, amount and reason"
  - "A competitor cannot record a discretionary penalty"
  - "A declared penalty records exactly as before"

## Work items

- **WI-1** — Accept a discretionary penalty at record time through a new command,
  `RecordDiscretionaryPenalty`, at competition or task-round scope: competitor,
  optional task-round, one `PenaltyEffect` other than `ZeroFlight`, an amount for
  `DeductPoints`, a required reason, and the signed-in recorder. Users: Contest
  Director. Reuses `PenaltyRecorded`. Decided by a new
  `Competition.RecordDiscretionaryPenalty`. `Entry.RecordPenalty` and
  `Competition.RecordPenalty` refuse any `Penalty` carrying `Discretionary` or
  `Reason`. `Competition.RecordPenalty` still requires `InfractionType`. Scope is
  derived: Competition with no task-round, TaskRound with one.
- **WI-2** — Apply a discretionary penalty in scoring. A zeroing effect (`ZeroRound`,
  `ZeroTask`) acts at the task-round stage before normalisation, as a declared one
  does, and needs a task-round. A `DeductPoints` reduces the normalised total at the
  final-aggregate stage, after the drop. `Disqualify` acts as a declared one does.
  Each record counts once, cumulatively, and no exclusion group suppresses it. Where
  the class floors its total, the floor holds. Users: Contest Director, Pilot.
- **WI-3** — Return effect, amount and reason in the event-log summary and payload.
  Any penalty-list read is a separate backlog stub. Users: Contest Director, Pilot.
- **WI-4** — Publish `RecordDiscretionaryPenalty` and the read fields in the OpenAPI
  document.
- **WI-5** — Reconcile `docs/aggregate-roots.md` and the class diagram with the
  discretionary cost and reason. Carried by this story (approved 2026-11-03).
- **WI-6** — Update the deferred-decisions entry for "Annulments and penalties" when
  the story finishes: discretionary points deductions apply to the normalised score.

## Acceptance criteria

- An Organiser can record a penalty against a competitor for an infraction the class
  does not declare, with an effect, an amount where it applies, and a reason. A
  non-Organiser is refused.
- A discretionary points deduction reduces the normalised total on every task type.
  Where the class floors its total, no total goes below zero.
- Standings and task-round results reflect it, including disqualification (no
  placing, marked disqualified).
- The event log's penalty entries return its effect, amount and reason.
- The OpenAPI document describes the new command and read fields, so the UI can
  regenerate its client.
- A declared penalty records exactly as it did before this story.
