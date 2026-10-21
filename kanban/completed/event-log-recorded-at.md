# A recorded-at time on every event-log event

**Status:** Complete — built and verified 2026-10-21 · **Raised:** 2026-10-21 (from SoarscoreUI `kanban/blocked/ss_event-log-timestamps.md`)

## What

Add a non-null `RecordedAt` (UTC instant) to `EventLogEventView`, the time the
event was appended to the store, for every event in every stream of
`GET /competition-event-log`.

## Why it matters

The audit view cannot say *when* anything happened. Payload `At` fields are
partial and mean different things; the store's append time is uniform. Pairs
with `actor` as "who did what, when".

## Before starting

- Re-verify: `RecordedEvent` has no time (`IEventStore.cs`); Marten and Fisher
  both persist a per-event timestamp (`IEvent.Timestamp`) — no schema change.
- Not in scope: a flat cross-stream time-ordered view (separate story if wanted).

## Work items

- **WI-1** `RecordedEvent` gains `DateTimeOffset RecordedAt`, set from
  `IEvent.Timestamp` in `JasperFxEventStore.ReadStreamAsync`, `MartenEventStore.ReadAllAsync`
  and `FisherEventStore.ReadAllAsync`.
- **WI-2** `EventLogEventView` gains `RecordedAt`, filled in `GetCompetitionEventLog`;
  correct the header/record comments that say entry events carry no timestamp.
- **WI-3** Test doubles supply a deterministic instant.
- **WI-4** Tests: handler test (view carries the recorded time); store test run on
  every backend (non-default, UTC, identical between stream read and the log).
  Property-based testing: not applicable — a pass-through field, no algorithm.
