# Story — Widen the audit endpoint to person and class streams

**Status:** Completed 2026-10-21 · **Raised:** 2026-10-19 (follow-up of
`kanban/completed/event-actor-attribution.md`, Decision 6; house rule 6)

## What

`GET /competition-event-log` renders the competition stream and every entry
stream of one competition, and nothing else — people and class-definition
streams are deliberately out of scope (`GetCompetitionEventLog.cs:7-14`). Now
that each append carries its actor (event-actor-attribution, LADR-0001 §9), the
audit surface should also expose the events *outside* a competition, so the
other half of the motivating question — "**who granted this role / who bound
this identity**", which are Person-stream events — becomes answerable from the
log rather than only from the current state.

The shape (extend the existing query, or add a sibling audit query/endpoint) is
open; this stub records the work, not the design.

## Why it matters

The trust model makes the immutable event log the auditability backbone
(`CLAUDE.md`), but the only endpoint onto it covers two stream kinds. Actor
attribution is recorded on **every** stream (LADR-0001 §9) yet surfaced for
only competition and entry events, so "who did this" is recoverable for scores
but not for the authority changes — role grants/revocations, identity binds,
person changes, class adoption/retirement — that a later investigation is just
as likely to ask about.

## Before starting

- Read Decision 6 of `kanban/completed/event-actor-attribution.md` and
  `kanban/completed/competition-event-log-endpoint.md` — the latter's header
  records the two constraints this story must respect or explicitly overturn:
  (a) the log is assembled per stream, **not** as a global timeline, because
  entry-scoped events carry no timestamp and a global order is not
  reconstructible (*2026-10-21: no longer true — every event now carries
  `RecordedAt`, see `kanban/completed/event-log-recorded-at.md`; the response
  still keeps the per-stream grouping*); and (b) `ReadAllAsync` is deliberately not used.
- Re-verify the enumeration gap (board rule 8): the endpoint learns "which entry
  streams exist" from `IEntryQuery.FindAsync(competitionId, …)`. There is **no
  equivalent for person streams** — `IPeopleQuery` can search by name / fetch by
  id (`SearchByNameAsync`, `FindByIdsAsync`) but cannot list the person streams
  that exist. Class streams are closer: `IClassLibraryQuery.SearchAsync(null,
  activeOnly: false)` yields `ClassDefinitionSummary` rows whose content hash
  addresses the stream (`ClassDefinitionStreamId.From`). Decide per stream kind
  whether enumeration is a read-model listing, a new query method, or a fold over
  the log (`ReadAllAsync`/a streams index) — and whether that is worth it.
- Decide the read surface and its **policy**. The endpoint is `Authenticated`
  today (`CommandPolicyTable.cs:113`). Person streams carry identity and
  contact data (LADR-0004); widening the log to them widens what *every*
  authenticated principal — including M2M clients — can read. This interacts
  directly with `kanban/backlog/scoped-read-policies-for-integrations.md`;
  do not land a new over-grant here before that story sets the read-scoping
  vocabulary, or scope this endpoint in the same breath.
- Decide display: reuse `EventLogEventView` and its `EventLogSummariser`
  per-event-kind branching (`EventLogSummariser.cs`), which currently knows only
  competition/entry event kinds and degrades to name-only for anything it does
  not recognise — new kinds will render name-only until summaries are added.
- House rule 2 cross-check: no glossary/domain change expected (`Actor` is
  provenance, per event-actor-attribution Decision 7); confirm `docs/users.md`
  and NFRs do not contradict a wider audit read, and that no new read model is
  invented for stream enumeration (LADR-0001 §3 — read models are an index, and
  the existing four are the inventory).

## Outcome (2026-10-21)

Owner decisions: **sibling queries** (the existing `GET /competition-event-log`
is unchanged); **no stream enumeration** — the caller supplies the id and the
stream is read raw (`ReadStreamAsync`), so no new read model and no
`ReadAllAsync`; policies **`SelfOrOrganiserPolicy`** for the person log
(`GetPerson`'s gate, via `ISelfPersonCommand`) and **`OrganiserPolicy`** for the
class log (the latter was the agent's default, not an explicit owner choice).

Premise correction: the policy-table row for the competition log is
`CommandPolicyTable.cs:114`, not 113.

Delivered:

- WI-1 `GET /person-event-log?id=` (`GetPersonEventLog`) and
  `GET /class-definition-event-log?contentHash=` (`GetClassDefinitionEventLog`),
  both returning the existing `EventLogStreamView` (kinds `person`,
  `classDefinition`); `person.notFound` / `classDefinition.notFound` on empty
  streams. `GetCompetitionEventLogHandler.StreamView` is shared (internal).
- WI-2 `EventLogSummariser` branches for the seven person and two class event
  kinds; summaries deliberately carry no contact values or identity subjects.
- WI-3 policy-table rows, routes and handler registrations.
- WI-4 tests: `WidenedEventLogHandlerTests` (handlers) and two
  `DispatcherAuthorizationTests` cases (self allowed / other refused /
  organiser allowed; class organiser-only).
