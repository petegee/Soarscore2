# Story — List a competition's penalties in a read

**Raised:** 2026-11-04 (split off `discretionary-penalties`, plan audit)
**Started:** 2026-11-11

## What
A read that lists a competition's penalties (infraction or discretionary effect,
amount, reason, scope and recorder) for the Contest Director and the Pilot. Today the
only read that shows penalties is the event log. Score views carry no penalty list.

## Why it matters
Once discretionary penalties exist, the Contest Director needs to review them in one
place without reading the raw event log. Pilots need to see why a score moved. Neither
is in `discretionary-penalties`, which returns the penalty detail in the event log only.

## Before starting
- **Premises (re-verified 2026-11-04):** the event log is still the only penalty read.
  `GetCompetitionEventLog` and `GetPersonEventLog` return penalties through
  `EventLogSummariser` (`src/Soarscore.Application/Queries/Competitions/EventLogSummariser.cs:113-169`).
  `EntryViewBuilder` states penalties are out of scope (`src/Soarscore.Application/Queries/Entries/EntryViewBuilder.cs:12`).
  Score result types carry only the deduction and disqualified flag, not a penalty list
  (`src/Soarscore.Domain/Scoring/ScoringResultTypes.cs:217`). The `Penalty` record already
  holds the recorder as `By`, optional (`src/Soarscore.Domain/Shared.cs:72-78`), so no new field is needed.
- **Owner decisions (2026-11-04):**
  - Views: a Contest Director per-competition list, plus a Pilot's own penalties only
    (against their own entry). Not all pilots see all penalties.
  - A Pilot sees the Contest Director's reason on penalties against them.
  - **Amended 2026-11-04:** for now, any authenticated person may read the penalties
    of other pilots. Penalties are likely shown on the results screen anyway. The
    Pilot-only restriction is dropped for this story and is revisited only if the
    results screen stops showing them.
- **Pilot-to-entry tie (checked 2026-11-04 against `docs/ladr/ladr-0004-authentication.md`):**
  the signed-in identity resolves to a `PersonId` on each request from the people read
  model, and an entry belongs to a Person. So a Pilot's penalties are those on entries
  whose Person is the caller. **Superseded 2026-11-04:** the owner accepts that any
  authenticated person reads the penalty list (see Decisions), so no per-pilot filter
  or new policy kind is needed for this story.

## Decisions (owner, 2026-11-04)
**Track:** standard — a read model and query wiring, no new domain behaviour. Tests
are written alongside the query.

**Fields (owner, 2026-11-11):** each row shows the competitor (number and name, as the
event log labels them), scope, effect, amount, reason, recorder, and the flight number
for a Flight-scoped penalty. It does not show the task-round coordinate. The deferred
score-sheet read (`deferred-decisions.md`, Annulments and penalties) stays deferred.

**Ordering (owner, 2026-11-11):** one timeline across the competition stream and every
entry stream, by append time (`RecordedAt`), ties broken by stream id then version.

**Amount (owner, 2026-11-11):** only a discretionary penalty shows an amount, from its
effect. An infraction penalty shows its infraction type and no amount. Its cost lives
in the class definition and is scoring work, which this read does not do.

**Unknown id (owner, 2026-11-11):** an unknown competition returns `competition.notFound`
(404), as the event log read does.

**Vocabulary:** no new concept. "Penalty", "scope", "discretionary penalty" and the
recorder (`By`) are existing glossary and model terms.

## Test plan
- **Invariants:**
  - The list holds every penalty from the competition stream and from every entry
    stream of that competition exactly once, and nothing from another competition,
    ordered by append time (`RecordedAt`), ties by stream id then version.
  - Each listed penalty carries its scope, infraction or effect, amount where it
    applies, reason where it applies, and recorder where it was supplied; absent
    fields are absent, not defaulted.
  - Any authenticated person gets the same penalty list for a competition (no
    per-pilot filtering in this story).
  - An unauthenticated caller is refused (401).
  - An unknown competition id is refused (404 `competition.notFound`).
  - Each row names its competitor, and a Flight-scoped row names its flight number.
  - An infraction row carries no amount; a discretionary row carries its effect, and an
    amount only when the effect is a points deduction.
- **Scenarios** (new feature file `tests/Soarscore.Acceptance.Tests/Features/PenaltyList.feature`):
  - Contest Director lists every penalty in a competition
  - Contest Director sees the effect, amount, reason and recorder of a discretionary points deduction
  - A pilot reads the penalty list of a competition they are not scoring in
  - An unauthenticated caller is refused
  - A competition with no penalties lists none
  - An unknown competition is refused with `competition.notFound`
  - A penalty recorded on an entry shows its competitor and, for a flight penalty, its flight number

## Work items
- **WI-1** — Penalty-list query for a competition, returning each penalty's competitor,
  flight number (Flight-scoped only), scope, infraction or discretionary effect, amount,
  reason, recorder, in append-time order across the competition and entry streams.
  Policy `Authenticated` (2026-11-04 owner decision), so the Contest Director and pilots
  share one list. Users: Contest Director, Pilot.
- **WI-2** — Publish the read in the OpenAPI document and map it as a verb route
  (`MapQuery`), with its entry in `CommandPolicyTable.cs`.
- **WI-3** — Acceptance scenarios in `PenaltyList.feature` and property tests for the
  invariants above.

## Acceptance criteria
- A Contest Director can list every penalty recorded in a competition, with competitor,
  effect, amount, reason, scope and recorder shown, through the API (test: the acceptance
  scenarios in `PenaltyList.feature`).
- Any authenticated person can read the same list; an unauthenticated caller gets 401
  and an unknown competition gets 404 `competition.notFound` (test: the pilot,
  unauthenticated and unknown-competition scenarios).
- An infraction row shows no amount (test: the property for the amount invariant).
- The event log output is unchanged.
- The OpenAPI document describes the new read.
