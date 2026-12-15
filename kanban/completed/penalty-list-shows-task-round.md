# Story — Place each penalty on its competitor and task-round in the penalty list

**Started:** 2026-12-13

**Raised:** 2026-12-06 (refining the per-task-round penalty accrual story);
widened 2026-12-13 (SoarscoreUI hand-over `ss_penalty-placement-read`)

## What

`GET /competition-penalties` names, for every penalty, the competitor by id and
the task-round it fell in, so a client can place it on a results grid without
the organiser-only `GET /competition-event-log`.

Add to `CompetitionPenaltyView`:

- `CompetitorRef` — the competitor id; `Competitor` stays as the display name.
- The task-round coordinate (`PhaseOrdinal`, `RoundOrdinal`, `TaskRoundOrdinal`),
  null when a competition-scoped penalty names none.

For an entry-stream penalty the coordinate is the entry's own task-round
(`Entry.PhaseOrdinal` / `RoundOrdinal` / `TaskRoundOrdinal`); for a
competition-stream penalty it is `Penalty.TaskRound`.

## Why it matters

- Contest Director: cannot check why a Pilot was charged twice.
- Results viewer and Pilot (any signed-in person): see a low round with no
  reason. The UI shows penalty notes only to organisers, because the one read
  that places a penalty is organiser-only. Pilots, Scorers and other viewers
  see the matrix with no notes.
- A name is not enough to place a row: the label is "Name (#number)" and two
  people can share a name, so a client places a row by id, never by parsing
  the label; and a penalty with no task-round cannot go in a column.

Example: Sam is zeroed for a landing infraction in round 3, task-round 1. Today
a non-organiser sees "Sam, Flight scope, 'overfly'" with no round; after this
story the grid can put the note under Sam's round-3 cell.

## Before starting

- Premises checked 2026-12-13 against `origin/master` (`71ee2f4d`):
  `CompetitionPenaltyView` is in `GetCompetitionPenalties.cs`; the read is
  `AuthenticatedPolicy`, the event log `OrganiserPolicy`; `Penalty.TaskRound`
  (`TaskRoundCoordinate`) is optional except on a deducting or zeroing
  TaskRound/Competition penalty; an Entry carries its task-round ordinals.
- The integrators' guide (`integrators-guide.html`, §on `/competition-penalties`)
  says "the task-round coordinate is not included; use the event log". That
  sentence becomes false and is rewritten in this story.
- No new concept: the coordinate is the existing `TaskRoundCoordinate`, so no
  glossary, class-diagram or `docs/` change. No conflict with `users.md`, the
  NFRs or `deferred-decisions.md` found.
- Consumer: the SoarscoreUI story `ss_penalty-placement-read` waits on this; it
  runs `npm run api:generate` once this lands.

## Decisions (owner, 2026-12-13)

**Track:** standard — a read-model shape change on an existing query; no scoring
or capture behaviour changes. Not corpus-affecting.

Proposed by the Product Owner and accepted when the owner asked for the
refinement; reopen if wrong:

1. The coordinate is one nested `TaskRound` (`TaskRoundCoordinate`, null when
   none), not three flat ordinals — it reuses the domain shape and is one null
   check for a client.
2. `Reason` and `By` stay readable by any signed-in person, as today; the policy
   does not change.
3. A penalty with no competitor stays impossible: Competition-stream penalties
   require one, Entry-stream ones take the entry's. `CompetitorRef` is therefore
   non-null.

## Test plan

- **Invariants:**
  - Every row's `CompetitorRef` is the competitor of the entry (entry stream) or
    the penalty's own `CompetitorRef` (competition stream), never another's.
  - An entry-stream row's `TaskRound` equals that entry's phase/round/task-round.
  - A competition-stream row's `TaskRound` equals the penalty's `TaskRound`, and
    is null exactly when the penalty has none.
  - Two competitors whose people share a name ("Sam Smith (#3)" and
    "Sam Smith (#7)") yield rows with different `CompetitorRef`.
  - Order, count and every existing field are unchanged by the addition.
- **Generators:** each entry is opened at a different round and task-round
  (rounds 1-3, task-rounds 1-2), and competition penalties name task-rounds
  that differ from the entries' own, so a handler that mixes them up fails the
  properties. Acceptance scenarios draw more than round 1.
- **Scenarios** (`Features/PenaltyList.feature`):
  - A flight penalty on an entry shows its competitor and the task-round the
    entry was flown in.
  - A task-round penalty shows the task-round it names.
  - A competition penalty that names no task-round lists a null task-round.
  - Two pilots with the same name are told apart by competitor id.
- **Also:** extend `CompetitionPenaltiesOpenApiTests` so the document shows
  `competitorRef` and `taskRound` on the row schema.

## Work items

- **WI-1** Add `CompetitorId CompetitorRef` and `TaskRoundCoordinate? TaskRound`
  to `CompetitionPenaltyView`; `View` fills them from the entry (entry stream)
  or the penalty (competition stream). `PenaltyRow` carries the entry's
  coordinate beside its competitor.
- **WI-2** Handler unit tests for the invariants above; extend the existing
  `GetCompetitionPenaltiesHandlerTests`.
- **WI-3** The four Gherkin scenarios and steps in `PenaltyList.feature` /
  `PenaltyListSteps`.
- **WI-4** OpenAPI test extended for the two new fields.
- **WI-5** Rewrite the `/competition-penalties` paragraph of
  `integrators-guide.html`: it now carries competitor id and task-round; drop
  "use the event log for that".

## Acceptance criteria

- Any signed-in caller of `GET /competition-penalties` gets, for every entry-,
  flight-, task-round- and competition-scoped penalty, `competitorRef`.
- Entry- and flight-scoped rows carry their entry's task-round; a
  competition-stream row carries its own, or null.
- A competition penalty naming no task-round returns `taskRound: null`, 200.
- `/openapi/v1.json` shows `competitorRef` and `taskRound`.
- Policy unchanged: authenticated callers only; unauthenticated still refused.
