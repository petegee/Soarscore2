# Story — Choose one null-handling convention for optional fields in API JSON

**Raised:** 2026-11-27 (code review of `kanban/completed/metric-role-in-class-model.md`)

## What

The API serialiser writes null optional fields (`whenNotRecorded`, `precision`,
`floorAtZero` as `null`), but `MetricDefinition.duration` carries
`JsonIgnore(WhenWritingNull)` and is omitted when absent. Decide one convention
for every optional field, and apply it.

## Why it matters

The UI's generated client (Scorer and Contest Director screens) sees two
conventions for "not set": a present `null` and a missing key. Sam's flagged
`flightTime` metric shows `"duration": true`, his unflagged `height` shows
nothing, while `height`'s `whenNotRecorded` shows `null`.

## Before starting

Re-verify the claim against `src/Soarscore.Api/Composition.cs` serialiser options
and the OpenAPI schema. Owner decision: drop nulls everywhere, or write them
everywhere. The wire scenario "the metric … carries no duration on the wire"
pins today's `duration` behaviour.
