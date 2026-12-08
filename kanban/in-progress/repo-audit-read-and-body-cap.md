# Story — Bound scoring reads and cap request bodies

**Started:** 2026-12-08

**Raised:** 2026-12-07 (split from `kanban/completed/repo-audit-hardening.md`, findings 2 and 3 of the 2026-11-24 repo audit; the load assumed was ~65 pilots, 16 rounds, a few dozen people watching results on a contest day)

## What
1. **Every scoring read re-reads about 1,000 event streams one at a time.** `EntryCollector.CollectAsync` (`EntryCollector.cs:37-46`) fans out one stream read per entry; its callers are `ScoreCompetition`, `ScoreTaskRound`, `GetPendingTieBreaks`, `ScoreTeamStandings`, `GetCompetitionProgress` and `FinaliseCompetition`. A leaderboard refresh costs a bounded, small number of store calls instead.
2. **Only `/publish-class-definition` caps its request body.** Its cap is 256 KiB (`ClassDefinitionIngestion.cs:43`). Every other POST route keeps Kestrel's 30 MB default, and the body is bound before the login check, so an anonymous caller can send 30 MB to any command route on a 1 GB VM. All command routes get a small global cap; the class route keeps its own larger 256 KiB.

## Why it matters
- Contest Director and Pilot: results pages slow down exactly when most people are watching (NFR-4's spirit: the contest must not wait on the system).
- Organiser: an unauthenticated memory-exhaustion path on the deployed API.

## Before starting
Premises re-checked against the tree on 2026-12-08: the loop at `EntryCollector.cs:37-46`, the six callers, `ClassDefinitionIngestion.MaxPayloadBytes = 262_144` (`Application/Commands/CompetitionClasses/ClassDefinitionIngestion.cs:43`), the class-only ceiling middleware (`Composition.cs:354-368`, null-conditional because TestServer has no body-size feature) and LADR-0001 §9 "§4.1's three methods. Still three." all hold. `IEventStore` today has `AppendAsync`, `ReadStreamAsync`, `ReadAllAsync`.

- **Owner decision made 2026-12-07:** read all of a competition's entry events in one batched read (always fresh), not a cache — LADR-0001 §3 forbids projecting scores, and a cache hides staleness from scorers who just captured a flight.
- **LADR-0001 amendment approved 2026-12-08 and written as §10.** It adds `IEventStore.ReadStreamsAsync(IReadOnlyCollection<Guid> streamIds, CancellationToken)` returning `Result<IReadOnlyDictionary<Guid, IReadOnlyList<RecordedEvent>>>`, mapping a missing stream to an empty list as `ReadStreamAsync` does (corrected 2026-12-08 after plan audit; the first §10 draft said it failed). The amendment states (a) whether a stream-id filter on the shared `QueryEventsAsync` gives one shared adapter body or each backend overrides (the earlier rejection of `QueryEventsAsync` was for *global replay ordering*, which this does not need — within a stream, order is by version), and (b) that a 63 × 14 competition may take a few pages, still bounded.
- **Body cap approved 2026-12-08: 128 KiB** for all other POST routes, half the class route's 256 KiB. The largest legal command is `PrescribeDraw`, which lists every competitor id per round (~40 bytes each): 63 pilots × 14 rounds is ~35 KiB, and a class that repeats groups per task round (F3B, three tasks) is ~100 KiB, so 64 KiB would refuse a legal draw. WI-3 measures a 65 × 16 F3B `PrescribeDraw` and reports it to the owner before the cap is fixed.
- **Proving the 413:** the in-memory test host enforces no body limit, so a middleware refuses a POST whose `Content-Length` exceeds the cap with 413 (recommended over booting real Kestrel). A chunked body with no `Content-Length` is still capped by the Kestrel feature in production; the middleware covers only the declared-length case in tests.
- **Counting reads:** count port calls with a fake event store in Application tests; prove the batched read equals per-stream reads on both stores in Infrastructure tests. Do not count database round-trips.
- **Out of scope:** the other per-entry loops (`GetTaskRoundEntries.cs:72`, `TaskRoundRecording.Loader.cs:18`, `GetCompetitionEventLog.cs:126`, `GetCompetitionPenalties.cs:67`, `OpenEntry.Guard.cs:82`) are recorded in `kanban/backlog/repo-audit-other-per-entry-reads.md`.

## Decisions (owner, 2026-12-07)
Batched always-fresh read, no cache (above). LADR-0001 §10 and the 128 KiB cap approved 2026-12-08.

**Track:** standard — a port addition, a read-path change that must return identical results, and API wiring; no scoring behaviour changes, so tests alongside the code. Not corpus-affecting: scores are unchanged, so only the smoke tier of the corpus runs locally.

## Test plan
- **Invariants:**
  - For any set of streams, existing or not, `ReadStreamsAsync` maps each id to exactly the events `ReadStreamAsync` returns (empty list for a missing stream), in version order, on both stores.
  - Any `Guid.Empty` id fails the whole call with `eventStore.emptyStreamId`; an empty id set succeeds with an empty result.
  - Duplicate ids collapse to one key.
  - For each `EntryCollector` caller, the number of event-store calls is the same for 1 entry and for N entries. On the success path that is one competition `ReadStreamAsync`, one `ReadStreamsAsync`, no `ReadStreamAsync` on any entry stream, plus one `AppendAsync` for `FinaliseCompetition`. `ScoreTeamStandings` makes the `ReadStreamsAsync` only when team classification is enabled.
  - `EntryCollector.CollectAsync` returns the same `Entry` per id as folding each stream with `EntryLoader`, for any competition, and still fails with `entry.notFound` when an indexed entry has no events.
  - A POST whose declared body exceeds 128 KiB is refused with 413 before model binding and before the login check (mock auth on), on every command route except `/publish-class-definition`.
  - `/publish-class-definition` still accepts a body up to 256 KiB, and the cap (128 KiB) is below that figure.
  - A 65 × 16, three-task `PrescribeDraw`, serialised with the API's JSON options, is under 128 KiB.
- **Scenarios:**
  - `ScoringACompetition.feature`: unchanged and passing on both stores.
  - API-level tests (not Gherkin): with mock auth on, a 2 MiB POST with a declared length to each command route except the class route gets 413 with no login; a legal class definition still publishes.

## Work items
- **WI-1** Spike the stream-id filter on both stores (LADR-0001 §10), then add `ReadStreamsAsync` to the port and both adapters, with Infrastructure tests against `IStoreFixture` on both stores. Every test double of `IEventStore` gains the method: each fake over its own dictionary, each wrapper (including the ten `StaleReadEventStore` copies — mind the duplication gate) passing it to the store it wraps. No default interface method. Reword the `IEventStore.cs` header comment that says "exactly three methods".
- **WI-2** `EntryCollector.CollectAsync` uses the batched read; signature unchanged; a missing stream still surfaces as `entry.notFound`. Application test with a counting fake store; replay `jerilderie-2010` (63 × 14) locally on both stores.
- **WI-3** Measure a 65 × 16 three-task `PrescribeDraw` and report it to the owner before fixing the cap. Then: set Kestrel's server-wide body limit to 128 KiB (the production defence, including chunked bodies); the class route raises its own per-request limit to 256 KiB before the body is read. Add a 413 middleware for declared-length bodies in tests, placed after `UseCors` and before `UseAuthenticationAndIdentity`, skipping `/publish-class-definition`. The 413 tests send a declared length (`StringContent`/`ByteArrayContent`).

## Acceptance criteria
- A leaderboard request issues a constant number of event-store calls whatever the entry count (counting-fake test), and returns the same scores as before on the 63 × 14 fixture.
- `ReadStreamsAsync` equals per-stream reads on SQLite and PostgreSQL.
- A 2 MiB POST to any command route except `/publish-class-definition` returns 413 with no login; `/publish-class-definition` still accepts a legal class definition.
