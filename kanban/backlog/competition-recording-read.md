# Story — One read for the recording status of every task-round

**Raised:** 2026-11-03 (hand-over `ss_competition-recording-read` from SoarscoreUI, raised 2026-10-27)

## What

Add a query that returns, in one call, what `GET /task-round-recording` returns
for every drawn task-round of a competition (optionally one phase of it), in a
stable order. Today the UI reads each task-round separately and polls every one.
`/task-round-recording` itself stays unchanged.

## Why it matters

The Organiser (`docs/users.md`) and Contest Director watch the Score round list,
Results' Rounds list and the organiser's chase list of outstanding scores. Each
screen issues one read per drawn task-round and polls every 5–30 s. An 8-round
single-task competition is about 100 reads a minute from one screen, and a
multi-task class multiplies that. This matters before a large event, when many
phones and a results screen poll at once. Nothing breaks at club scale without it.

## Before starting

- **Premises (re-verified 2026-11-03):** `/task-round-recording` is mapped at
  `src/Soarscore.Api/Queries/Queries.cs:53`. The query is in
  `src/Soarscore.Application/Queries/Scoring/TaskRoundRecording.cs`. Line numbers
  in the hand-over are otherwise still accurate there.
- **Owner decisions needed:**
  - Include `Annulled` task-rounds, unmarked? The UI already knows their state
    from `/competition`, so including them is probably enough. *Proposed: include.*
  - One payload shape for the summary lists and the chase list, or two? Today
    one task-round is about 7.5 kB. *Proposed: one shape; the UI counts from list
    lengths.*
- **Engineering choice, recorded here so it is not lost:** whether the read folds
  the competition's entry streams per call or is backed by a read model. The
  product requirement is the same either way, so it is not a story decision. The
  story only requires the observable behaviour below.

## Decisions (proposed by product owner, 2026-11-03 — owner approval pending)

**Track:** standard — a query and API surface. It adds no scoring behaviour and
does not change the existing task-round read, so tests sit alongside the code.

No conflict with users, NFRs, rules or deferred decisions:
- NFR-4: the read states recorded facts and gates nothing. Every field is a fact,
  as `/task-round-recording` already is.
- NFR-2: the existing read keeps its shape.
- No domain concept is new. "Task-round", "recording status" and "drawn" are
  glossary terms.

## Test plan

- **Invariants:**
  - For every drawn task-round of a competition, its element in the competition
    read equals `/task-round-recording` for that coordinate, field for field.
  - Two reads of the same competition state return the same elements in the same
    order (phase, round, then task-round ordinal).
  - A competition with nothing drawn returns an empty list, not an error.
  - Each element is the same whether one phase is requested or all phases are, for
    the task-rounds the phase contains.
  - The read never returns a verdict field (no "complete" or "gated" flag).
  - `/task-round-recording` returns the same JSON as before for the same state.
- **Scenarios:**
  - `SeeingWhatIsRecorded.feature`: "Every drawn task-round of a competition is shown in one read"
  - `SeeingWhatIsRecorded.feature`: "The competition read matches each task-round read"
  - `SeeingWhatIsRecorded.feature`: "A competition with nothing drawn shows an empty list"
  - `SeeingWhatIsRecorded.feature`: "The order holds between two reads of the same state"
  - `ReadingATaskRoundsEntries.feature`: "The API description publishes the competition recording read and leaves the task-round read as it was"

## Work items

- **WI-1** — Add the competition-wide recording query, returning one
  `TaskRoundRecordingView` per drawn task-round, optionally filtered by phase.
  Users: Organiser, Contest Director.
- **WI-2** — Map it as a GET query on the API, and publish it in the OpenAPI
  document with its real shape.
- **WI-3** — Pin the order and the empty-list answer with tests.
- **WI-4** — Confirm `/task-round-recording` is unchanged for existing clients,
  with a regression test on its JSON.

## Acceptance criteria

- One call returns the recording status of every drawn task-round of a
  competition, or of one phase of it. Each element equals that task-round's
  `GET /task-round-recording` response, field for field.
- Two calls on the same state return the same order.
- A competition with nothing drawn returns `200` with an empty list.
- The competition read is in `/openapi/v1.json`, so the UI's `npm run api:generate`
  picks it up.
- `/task-round-recording` is unchanged for existing clients.
