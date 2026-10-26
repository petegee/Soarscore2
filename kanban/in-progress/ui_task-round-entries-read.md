# Story — One read for a task-round's entries with their flights

**Raised:** 2026-10-26 (from the SoarscoreUI repo's blocked story
`ss_batched-entry-read`, blocked on this engine change; engine observed at `master` @ `b81e6d0`)
**Started:** 2026-10-26

## What

A query that returns every Entry of one task-round, each in the same `EntryView`
shape `GET /entry` returns for one Entry today: identity, role,
`CountsForRoundOrdinal`, `Reason`, `Annulment` and `Flights` with each
measurement's effective value, original, instrument, capture time and
amendments. It takes the competition, phase, round and task-round ordinals,
with an optional group filter. It comes back in one call and is open to any
authenticated caller.

## Why it matters

The **Scorers** (`docs/users.md` §3, one per flying pilot) and the **Contest
Director** watch the Score area's task-round page during a group's working
time. Today the UI builds it from `GET /entries` plus one `GET /entry` per
Entry, each polled every 15 s. For 20 pilots that is 21 reads per poll, about 80
a minute from each phone. Every Scorer at the field may have the page open. The
UI can't cache what it captured to cut the reads, because its law 7 makes the
server the source of truth. Separate reads can also straddle a capture, but one
read is one consistent snapshot.

Nothing is broken at club scale. This matters before a large event, when many
phones poll at once (the scale ceiling is ≤ ~65 pilots, `AGENTS.md`).

## Before starting

**Premises (re-verified 2026-10-26 at `b81e6d0`; re-check at pick-up):**

- `/entries` → `FindEntries`, `/entry` → `GetEntry`
  (`src/Soarscore.Api/Queries/Queries.cs:47-48`). Both use
  `AuthenticatedPolicy` (`src/Soarscore.Application/Auth/CommandPolicyTable.cs:127-128`).
- `FindEntries` returns `EntrySummary` rows from `entry_index` only, with no
  flights (`src/Soarscore.Application/Queries/Entries/FindEntries.cs`).
- `GetEntry` folds one stream through `EntryLoader.LoadAsync` and projects it to
  `EntryView` (`src/Soarscore.Application/Queries/Entries/GetEntry.cs:39-100`).
  The projection is inline in the handler today, so a batch read must share it
  rather than copy it. Field-for-field equality is the acceptance bar.
- The fan-out-and-fold pattern already exists. `EntryCollector`
  (`src/Soarscore.Application/Queries/Entries/EntryCollector.cs`) resolves
  `entry_index` and then folds each stream, competition-wide, for scoring.
- `DocumentEntryQuery.FindAsync` loads every `EntrySummary` row and filters in
  memory (`src/Soarscore.Infrastructure/Entries/DocumentEntryQuery.cs:65`). That
  is the existing, deliberate adapter shape. It is not this story's to change.
- `/task-round-recording` carries recording status but no measured values. It
  is not a substitute.

## Decisions (owner, 2026-10-26)

- **D1 Fold per call, not a new read model.** LADR-0001 §3 calls its
  read-model inventory "complete", and everything else loads a stream. A
  projection of flights and measurements would amend the LADR. Folding at most
  one task-round's streams per call (≤ ~65 short streams) is what
  `EntryCollector` already does for a whole competition, so it is within the
  stated scale.
- **D2 A new query, not a flag on `/entries`.** `MapQuery<TQuery, TResult>`
  fixes one response type per route, and a flag that swaps `EntrySummary` for
  `EntryView` would give the OpenAPI document two shapes on one route. The new
  query is `GetTaskRoundEntries` at `/task-round-entries`, beside
  `/task-round-recording` and `/task-round-result`. `/entries` and `/entry`
  stay untouched (NFR-2's additive-only spirit).
- **D3 No competition-wide variant.** The UI's detailed-results view reads every
  Entry of a competition once (not polled) and can call this read per
  task-round. There is no backlog stub; raise one only when a caller needs it.
- **D4 A filter that matches nothing returns an empty list,** as `/entries`
  does. That covers an unknown competition, phase, round, task-round or group,
  and a task-round with no Entries yet. `/entry`'s not-found applies to a single
  id, not a filter.
- **D5 A total, stable order.** Entries are sorted by group `Ordinal`, then
  competitor number, then `ReflightRole` in declaration order (`Original`,
  `Entitled`, `Filler`), then `EntryId` as the last tie-break. That way a
  phone's list never reshuffles between polls. `EntrySummary` carries only
  `GroupRef` and `CompetitorRef`, so the handler also loads the Competition once
  per call for the group ordinals and competitor numbers. That is one extra
  stream fold, which stays inside D1. An Entry whose group or competitor isn't
  found in the Competition is a data defect: the read fails with the usual
  defect result and does not guess an order. `/entries` keeps its current
  unordered behaviour.
- **D6 Keep the optional `GroupRef` filter** (a Scorer's view of their own
  group). It's one predicate and the UI hand-over names it.

## Test plan

- **Test-first:** yes. This is a new capture-workflow read whose whole contract
  is equivalence with an existing read plus a settled order (D5). The
  properties are cheap and pin the "field for field" bar before any code
  exists. WI-1 is a behaviour-preserving refactor; the existing `GetEntry`
  tests cover it and it needs no new red test.
- **Invariants** (CsCheck properties in `tests/Soarscore.Application.Tests`,
  through the fakes, over generated task-rounds: several groups, Entries in
  each `ReflightRole`, flights with and without measurements, amended
  measurements, and annulled Entries):
  - *Equivalence:* every element of the result equals `GetEntry(element.Id)`
    field for field, including amendments, annulment and empty flights.
  - *Completeness:* the result's ids, as a multiset, equal exactly the
    `FindEntries` ids for the same competition, phase, round and task-round (and
    group, when given). No Entry is missing and none is duplicated.
  - *Scoping:* no element's `CompetitionRef`, `PhaseOrdinal`, `RoundOrdinal`,
    `TaskRoundOrdinal` (or `GroupRef`, when filtered) differs from the request.
  - *Annulled entries included:* an Entry with an annulment is returned with
    that `Annulment`, never filtered out.
  - *Total order (D5):* the result is sorted by group ordinal, competitor
    number, `ReflightRole`, `EntryId`, and the order doesn't depend on the order
    the streams were appended or the index returned them in.
  - *Group filter is a slice (D6):* the result with `GroupRef = g` equals the
    unfiltered result restricted to group `g`, in the same order.
  - *Empty, not failure (D4):* a request whose ordinals or group match no Entry
    succeeds with an empty list.
- **Unit test:** an Entry whose group or competitor is missing from the
  Competition gives a defect failure (D5), not a partial or reordered list.
- **Store-backed:** one `Infrastructure.Tests` case, run on both backends, that
  writes a task-round through the real store and checks the Equivalence
  invariant over HTTP-shaped results. This covers the "both stores" acceptance
  criterion.
- **Scenarios** (`tests/Soarscore.Acceptance.Tests/Features/CapturingAScore.feature`):
  - "A scorer sees every pilot's flights in the task-round in one read"
  - "A corrected flight time shows its correction in the task-round read"
  - "An annulled entry still appears in the task-round read"
  - "A scorer reads only their own group's entries"
  - "Anyone signed in may read a task-round's entries; an anonymous caller may not"

## Work items

- **WI-1** Move `GetEntry`'s Entry → `EntryView` projection into a shared
  function, with no behaviour change, so both reads build the view one way.
- **WI-2** Add the `GetTaskRoundEntries` query (`CompetitionRef`,
  `PhaseOrdinal`, `RoundOrdinal`, `TaskRoundOrdinal`, optional `GroupRef`) and
  its handler. The handler resolves through `IEntryQuery.FindAsync`, folds each
  stream through `EntryLoader`, projects with WI-1's function, loads the
  Competition once, and orders the result per D5. It returns an empty list per
  D4.
- **WI-3** Map `/task-round-entries` in `Queries.cs` and add `AuthenticatedPolicy`
  in `CommandPolicyTable` (the D4 default, like `/entry`).
- **WI-4** Add the endpoint to `src/Soarscore.Api/wwwroot/integrators-guide.html`
  beside `/entries` and `/entry`.

## Acceptance criteria

- `GET /task-round-entries?CompetitionRef=…&PhaseOrdinal=…&RoundOrdinal=…&TaskRoundOrdinal=…`
  returns every Entry of that task-round as `EntryView`, each equal to its
  `GET /entry` response, in the D5 order. A test shows this on both stores.
- Adding `&GroupRef=…` returns only that group's Entries. A request that matches
  nothing returns `200` with `[]`.
- The route appears in `/openapi/v1.json` with a typed `EntryView[]` response,
  so SoarscoreUI's `npm run api:generate` picks it up.
- `/entries` and `/entry` request and response shapes are unchanged (the
  OpenAPI diff for those routes is empty).
- An unauthenticated call is refused, and any authenticated caller is served.
- The SoarscoreUI story `ss_batched-entry-read` can be unblocked. Tell the UI
  side when this lands.
