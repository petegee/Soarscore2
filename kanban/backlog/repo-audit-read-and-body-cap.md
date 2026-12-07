# Story — Bound scoring reads and cap request bodies

**Raised:** 2026-12-07 (split from `kanban/in-progress/repo-audit-hardening.md`, findings 2 and 3 of the 2026-11-24 repo audit; the load assumed was ~65 pilots, 16 rounds, a few dozen people watching results on a contest day)

## What
1. **Every scoring read re-reads about 1,000 event streams one at a time.** `EntryCollector.CollectAsync` (`EntryCollector.cs:37-46`) fans out one stream read per entry; its callers are `ScoreCompetition`, `ScoreTaskRound`, `GetPendingTieBreaks`, `ScoreTeamStandings`, `GetCompetitionProgress` and `FinaliseCompetition`. A leaderboard refresh costs a bounded, small number of store calls instead.
2. **Only `/publish-class-definition` caps its request body.** Its cap is 256 KiB (`ClassDefinitionIngestion.cs:43`). Every other POST route keeps Kestrel's 30 MB default, and the body is bound before the login check, so an anonymous caller can send 30 MB to any command route on a 1 GB VM. All command routes get a small global cap; the class route keeps its own larger 256 KiB.

## Why it matters
- Contest Director and Pilot: results pages slow down exactly when most people are watching (NFR-4's spirit: the contest must not wait on the system).
- Organiser: an unauthenticated memory-exhaustion path on the deployed API.

## Before starting
- **Owner decision made 2026-12-07:** read all of a competition's entry events in one batched read (always fresh), not a cache — LADR-0001 §3 forbids projecting scores, and a cache hides staleness from scorers who just captured a flight.
- **LADR-0001 amendment needed (owner approval):** §4.1 fixes the event-store port at three methods. Add `IEventStore.ReadStreamsAsync(IReadOnlyCollection<Guid> streamIds, CancellationToken)` returning `Result<IReadOnlyDictionary<Guid, IReadOnlyList<RecordedEvent>>>`, failing on a missing stream as `ReadStreamAsync` does. The amendment states whether the shared `IReadOnlyEventStore.QueryEventsAsync` can filter by stream id (one shared adapter body) or each backend needs a small override, and that a 63 × 14 competition may take a few pages (`QueryEventsAsync` pages by number), still bounded. Draft it for the owner before touching the LADR.
- **Body-cap numbers:** the global cap must sit at or below 256 KiB, or the class route is not the larger exception. Proposed 64 KiB, after checking the largest legal command body.
- **Proving the 413:** the in-memory test host enforces no body limit (`Composition.cs:361-364`). Either a small middleware refuses a POST whose `Content-Length` exceeds the cap with 413, or one test boots real Kestrel. Recommend the middleware.
- **Counting reads:** count port calls with a fake event store in Application tests; prove the batched read equals per-stream reads on both stores in Infrastructure tests. Do not count database round-trips.
- **Out of scope, possible stubs:** per-entry loops in `GetTaskRoundEntries.cs:72`, `TaskRoundRecording.Loader.cs:18`, `GetCompetitionEventLog.cs:126`.
- **Track (proposed):** standard. Not corpus-affecting.

## Test plan (draft)
- **Invariants:**
  - The batched read returns the same events as `ReadStreamAsync` per stream, for any set of streams, on both stores.
  - `ScoreCompetition` calls the event store at most a fixed N times (one competition stream, the class definition, one batched entry read) whatever the entry count.
  - A POST above the cap is refused with 413 before model binding on every command route except `/publish-class-definition`, which still accepts up to 256 KiB.
- **Scenarios:** `ScoringACompetition.feature` keeps passing unchanged; an API-level test for the oversized body.

## Work items (draft)
- **WI-1** LADR-0001 amendment (owner-approved), then `ReadStreamsAsync` on the port and both adapters.
- **WI-2** `EntryCollector.CollectAsync` uses the batched read; signature unchanged.
- **WI-3** Global request-body cap in `Composition.cs` with the 413 middleware; the class route keeps its own limit.

## Acceptance criteria (draft)
- A leaderboard request issues a constant number of event-store calls whatever the entry count, and returns the same scores as before on the 63 × 14 fixture.
- A 2 MiB POST to a command route returns 413 with no login; `/publish-class-definition` still accepts a legal class definition.
