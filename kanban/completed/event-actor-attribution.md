# Story — Event-actor attribution (who is on the immutable event log)

**Status:** Completed · **Raised:** 2026-09-16 (WI-11 of
`kanban/completed/authentication-and-authorisation.md`, decision D6) ·
**Fleshed out to an implementation plan:** 2026-10-19 · **Started:** 2026-10-19 ·
**Completed:** 2026-10-19

---

## What

Record **who** acted, as **append-time metadata on the immutable event log**
(design Option 2 — settled below). The log stays the auditability backbone for
*what happened, when*; this story adds the *who*, as store-level provenance that
accompanies the append, not as a field of any domain event.

Concretely: a new `Soarscore.Application.Auth.Actor` value is required by
`IEventStore.AppendAsync`, both store adapters persist it as an event header
(Marten, Fisher), the read port surfaces it back on
`RecordedEvent`/`ReadStreamAsync`, and `GET /competition-event-log` renders it.

This story is **not** a decision between two designs any more — the decision was
taken on 2026-10-19 and is recorded in §"Decision" below. It is now an
implementation plan in five work items plus housekeeping.

---

## Decision (settled 2026-10-19, owner-confirmed)

The original stub offered two designs and left the choice open. The owner chose,
with the reasoning recorded here so a later reader does not relitigate it:

1. **Design: Option 2 — append-metadata on the store.** The actor is *provenance*
   (store-level), not *domain fact*. It participates in no fold, no aggregate
   invariant reads it, and no `Decide` function branches on it. Option 1 (an
   `Actor` field on every event record) would widen five event union bases
   (`PersonEvent`, `CompetitionEvent`, `EntryEvent`, `ClassDefinitionEvent`,
   `PilotGroupEvent` — `Shared.cs:21-29` lists four, `PilotGroupEvent` was added
   later and the comment is stale), every fold, and force an event-schema
   version bump on an immutable log for a value the domain never uses. Option 2
   leaves the domain untouched and is reversible.
2. **Plumbing: an explicit `Actor` parameter on `AppendAsync`** — required, not
   ambient, not read from a scoped dependency inside the adapter. Every append
   site states the actor. This is the largest mechanical cost (§WI-3) and it is
   accepted for the auditability it buys: the compiler enumerates every site.
3. **Actor shape: a kind + identifiers record.** It must represent linked
   people, authenticated-but-unlinked people, machine/M2M clients (D12: `sub`
   without `|`), the system seeder, and none-mode anonymous — no invented
   identities.
4. **The existing `By` fields stay, subordinate.** `Penalty.By` (`Shared.cs:44-50`),
   `Annulment.By`, `Amendment.By`, `ReflightRuling.By` (`Shared.cs:95`),
   `TieBreakOutcome.By` (`Shared.cs:121`) are client-supplied optional
   annotations. `Actor` is the authoritative provenance. They coexist in v1;
   folding them is a follow-up (§Housekeeping).
5. **Pre-existing events read as no actor.** Nothing is rewritten. Readers render
   missing attribution honestly (null → "unknown"). Consistent with LADR-0001
   §4.10 ("read models are dropped and replayed, never migrated") applied to the
   log itself.
6. **The actor surfaces on the existing endpoint only.** `GET
   /competition-event-log` today covers the competition + entry streams
   (`GetCompetitionEventLog.cs:7-14`). Widening it to person/class streams — the
   one that would answer "who granted this role" — is a **separate backlog
   stub** (§Housekeeping), not this story.
7. **`Actor` is not a glossary/domain term.** Option 2 makes it store provenance.
   It is defined by this story, the port docs, and the LADR-0001 amendment — not
   by `docs/soaring-domain-glossary.md`. No house-rule-7 concept approval is
   needed; no `/docs` edit other than the LADR-0001 amendment (WI-1).

### Owner-confirmed decision

The decision above fixes *that* the actor is explicit, but not *where the actor
is built*. This story takes the position, for the reason given, that:

8. **`ICurrentUser` exposes the actor: `ICurrentUser.Actor`.** The port's own
   header already calls it "Application's one seam to 'who is acting'"
   (`CurrentUser.cs:1-8`), so the actor belongs on it. Each implementation states
   its own truth (`AnonymousCurrentUser` → `Actor.Anonymous`, `SystemCurrentUser`
   → `Actor.System`, `HttpCurrentUser` → person or machine). The alternative — an
   `Actor.From(ICurrentUser)` factory that infers the kind from `Provider` —
   is rejected because machine detection is the *Api's* convention (the private
   `HttpCurrentUser.ClientCredentialsProvider = "client-credentials"`,
   `HttpCurrentUser.cs:33`), and Application must not depend on an Api-layer
   literal. **Confirmed by the owner 2026-10-19** — `Actor` rides
   `ICurrentUser`; the factory alternative is closed.

---

## Why it matters

The audit story is half-told: an organiser investigating "who entered this score
/ who granted this role" can see the event but not the principal behind it. The
trust model (`CLAUDE.md`, immutable event log as the auditability backbone) and
the capture-policy model both lean on being able to answer "who" eventually; the
auth story deliberately did neither design (D6) so it would not grow a second
LADR mid-flight.

The named endpoint answers one half of that today; the D10 capture policy already
makes *who may act* a per-competition decision, and this story makes *who did
act* recoverable after the fact.

---

## Non-goals / deliberately not done

- **No event-payload change.** No event record gains an `Actor`. If a change
  makes an `Actor` appear inside a serialised event payload, the design has
  drifted — §WI-3 has a test for exactly that.
- **No upcaster, no event-schema version bump (LADR-0001 §4.8).** Payloads are
  untouched; only append metadata is added.
- **No rewrite of existing events.** Pre-existing events have no actor header and
  read back as null.
- **No `By`-field removal.** See Decision 4.
- **No widening of the audit endpoint** to person/class streams. See Decision 6.
- **No actor display-name resolution** on the endpoint. The view carries the raw
  `Actor` identifiers; a client resolves `PersonId` itself. Resolving a person's
  name for the log is a possible follow-up, not this story.
- **No read-model / projection change.** Projections consume `IEvent` from the
  store and are unaffected by a header.

---

## Before starting

Read these, in this order, and **re-verify every `file:line` and count below
against the tree** (board rule 8) — this plan is a point-in-time claim
(2026-10-19) and the append/read site counts in particular drift as commands are
added:

1. **D6** of `kanban/completed/authentication-and-authorisation.md:153-160` for
   the already-rejected "do it inside the auth story" context.
2. **`docs/ladr/ladr-0001-event-store.md`** — §4 (the ten constraints), §4.1 (the
   port; the amendment widens it), §4.5 (payloads opaque to the store — extended
   here to metadata), §4.8 (event-schema version — *not* bumped), and §8 (the
   in-place-amendment precedent and the "discover by building, not reading"
   lesson this story leans on for Fisher).
3. **`src/Soarscore.Application/IEventStore.cs`** — the port being widened.
   Note its header claim "Exactly the three methods the ADR permits, and no
   more" (`IEventStore.cs:1-4`): the three methods survive; one argument is added
   and one return is widened, which is why WI-1 is an LADR amendment.
4. **`src/Soarscore.Application/Auth/CurrentUser.cs`** — the port gaining
   `Actor`, and the two in-tree principals.
5. **`src/Soarscore.Infrastructure/JasperFxEventStore.cs`** — the portable
   adapter, including the `expectedVersion`-means-different-things lesson at the
   top, which is the exact shape of the Fisher-header seam in WI-3.

### Premises re-verified 2026-10-19 (correct these if wrong)

> **Correction, 2026-10-19 (pre-implementation audit).** The per-store header
> premise below ("Marten persists headers by default") is **false for the
> pinned Marten 9.24.0**: decompiling shows
> `Marten.Events.Schema.EventMetadataCollection.Headers` is constructed
> `Enabled = false`, and `EventsTable.AddIfActive(...)` only adds the
> `headers` column when enabled — so `SetHeader` is silently dropped on
> Postgres unless enabled. **Both** stores therefore need an explicit toggle:
> `MartenConfig.cs` → `opts.Events.MetadataConfig.HeadersEnabled = true;` and
> `FisherConfig.cs` → `opts.Events.EnableHeaders = true;`. LADR-0001 §9's
> store-seam paragraph and this story's §Design/WI-3 have been corrected to
> match (owner-confirmed). Everything else in this section was confirmed.

- `IEventStore` is registered **singleton** (`ServiceCollectionExtensions.cs:94,101`);
  `ICurrentUser` is **scoped** (`Composition.cs:226`). Under Decision 2 this is
  irrelevant — the actor is an argument, not a resolved dependency — but it is
  the reason Decision 2 was taken over "read `ICurrentUser` in the adapter".
- **51 production `AppendAsync` call sites** in `src/Soarscore.Application`
  (`grep -rn "\.AppendAsync(" src`) across ~47 handler/helper methods; three of
  them are inside `LinkSignIn.cs`, one is inside a `TaskRoundLifecycle` helper.
  Re-count before WI-3; the compiler is the authoritative checklist.
- **`ReadStreamAsync` production callers** are the five loaders
  (`PersonLoader.cs`, `CompetitionLoader.cs`, `EntryLoader.cs`,
  `ClassDefinitionLoader.cs`, `PilotGroupLoader.cs`), `CreateCompetition.cs:42`,
  and `GetCompetitionEventLog.cs:77,124`. `ReadAllAsync` has **no production
  caller** today (only tests) — so the read-side widening is small in `src/`.
- **`IEventStore` implementors to change:** the base
  `JasperFxEventStore.cs`; four shared fakes
  (`tests/.../Shared/{People,Entries,Competitions,CompetitionClasses}/TestDoubles.cs`),
  `FakeUniqueIndexEventStore`, `RecordingEventStore`
  (`PilotGroupCommandHandlerTests.cs:32`), and nine `StaleReadEventStore`
  doubles. `grep -rn ": IEventStore" src tests` is the checklist.
- **The mechanism exists on the shared contract** (this is what makes Option 2
  cheap): `JasperFx.Events.IEventStoreOperations.BuildEvent(object) -> IEvent`
  ("Helper to create an event wrapper ... when custom metadata is needed") and
  `IEvent.SetHeader(string, object) / GetHeader(string) / IDictionary<string,object>? Headers`.
  Append/StartStream overloads take `IEnumerable<object>`, and both stores use an
  `IEvent` argument as-is rather than rewrapping it.
- **Per-store header facts (verify by building in WI-3, per LADR-0001 §8):**
  Marten persists headers by default (it exposes `IEvent.SetHeader`/`Headers`
  and needs no config toggle). Fisher persists them **only when enabled**:
  `Fisher.StoreOptions.Events.EnableHeaders = true` is required
  (`Fisher.decompiled` `Options.Events.EnableHeaders`, `HeadersEnabled`), and the
  new `headers` column is added by the existing
  `store.ApplyAllConfiguredChangesToDatabaseAsync()` in `FisherConfig.cs:140`.
  This is a **per-store seam** of the same family as the `expectedVersion`
  divergence — it must be proven on both stores, not assumed from Marten.

### House-rule 2 cross-check (2026-10-19)

- **No glossary / class-diagram change** (Decision 7). `docs/users.md` and
  `docs/non-functional-requirements.md` are not engaged.
- **LADR-0001 is amended, with approval** (WI-1; house rules 3–4 gate `/docs`).
- **The one `/docs` edit is WI-1's §9 text below.** Everything else in this story
  is code and kanban.

---

## Design (implementation-grade)

### The `Actor` type

`src/Soarscore.Application/Auth/Actor.cs` (new; sibling of `CurrentUser.cs`):

```csharp
namespace Soarscore.Application.Auth;

/// <summary>What kind of principal caused an append. Not a domain concept —
/// store provenance (see LADR-0001 §9).</summary>
public enum ActorKind { Anonymous, Person, Machine, System }

/// <summary>
/// The acting identity accompanying one append. Recorded as a header on the
/// event, never inside a payload. Identifiers are whatever the principal
/// actually has; nothing is invented for system/anonymous.
/// </summary>
public sealed record Actor(
    ActorKind Kind,
    PersonId? PersonId,
    string? Provider,
    string? Subject)
{
    public static Actor Anonymous { get; } = new(ActorKind.Anonymous, null, null, null);
    public static Actor System { get; } = new(ActorKind.System, null, null, null);
    public static Actor Machine(string clientId) => new(ActorKind.Machine, null, "client-credentials", clientId);
    public static Actor ForPerson(PersonId? personId, string provider, string subject) =>
        new(ActorKind.Person, personId, provider, subject);
}
```

`PersonId` is `Soarscore.Domain.People.PersonId`; `Soarscore.Application`
already references `Soarscore.Domain`. `Actor` lives next to `ICurrentUser`
because `ICurrentUser.Actor` is its source and the port is its consumer.

### `ICurrentUser` gains `Actor`

Add to `ICurrentUser` (`CurrentUser.cs:14`): `Actor Actor { get; }`. Implement:

- `AnonymousCurrentUser` → `Actor.Anonymous`.
- `SystemCurrentUser` → `Actor.System` (no person — `PersonId` stays null,
  `CurrentUser.cs:72`).
- `HttpCurrentUser` → `Actor.ForPerson(PersonId, Provider!, Subject!)` when the
  principal parsed, and `Actor.Machine(Subject!)` when `Provider` is the
  client-credentials provider (`HttpCurrentUser.cs:63-68`); `Actor.Anonymous`
  before bind / for an unauthenticated principal.
- Test fakes (`tests/.../Auth/TestDoubles.cs` `FakeCurrentUser`, and
  `PilotGroupEventStoreTests.cs:47` `StubCurrentUser`) gain the member.

### The actor header contract

`src/Soarscore.Application/Auth/ActorJson.cs` (new):

- `public const string HeaderKey = "soarscore.actor";`
- `public static string Serialize(Actor actor)` and
  `public static Actor? TryParse(string? value)`.
- Wire form: **one compact JSON object string**, keys
  `kind` (lowercase `"anonymous"|"person"|"machine"|"system"`), `personId`
  (Guid `"D"` string), `provider`, `subject`; null fields omitted. Use a
  **dedicated** `JsonSerializerOptions` (camelCase, `WhenWritingNull`) — *not*
  `SoarscoreEventJson.Options`, which carries domain converters that must not
  touch this. Build `kind` from `actor.Kind.ToString().ToLowerInvariant()` and
  parse with `Enum.TryParse(..., ignoreCase: true)`; do not rely on
  `JsonStringEnumConverter`'s casing.
- The value is **opaque to the store and never queried** (LADR-0001 §4.5 applied
  to metadata). It is a `string`, so the header dictionary round-trips as a
  string on both stores — but WI-4's adapter must **defensively accept** a
  `string` or a `System.Text.Json.JsonElement` from `GetHeader`, because a
  store may hand back a parsed JSON node (prove which on both stores in WI-4;
  do not guess).

### Port widening (exact signatures)

`src/Soarscore.Application/IEventStore.cs`:

```csharp
public sealed record RecordedEvent(
    Guid StreamId, long Version, long Position, Actor? Actor, IDomainEvent Event);

public interface IEventStore
{
    Task<Result<long>> AppendAsync(
        Guid streamId,
        ExpectedVersion expected,
        Actor actor,                       // new, required
        IReadOnlyList<IDomainEvent> events,
        CancellationToken cancellationToken = default);

    Task<Result<IReadOnlyList<RecordedEvent>>> ReadStreamAsync(   // was IReadOnlyList<IDomainEvent>
        Guid streamId,
        long fromVersion,
        CancellationToken cancellationToken = default);

    Task<Result<IReadOnlyList<RecordedEvent>>> ReadAllAsync(
        long fromPosition, int batchSize, CancellationToken cancellationToken = default);
}
```

- `Actor` is **required** — seeding passes `Actor.System`, none-mode appends
  `Actor.Anonymous`, tests pass an explicit test actor. No optional/default that
  would let a site silently omit attribution.
- `Position` stays non-nullable: both read paths already have the store's global
  sequence (`IEvent.Sequence`, returned by `FetchStreamAsync` on both stores), so
  stream reads populate `Position` from `Sequence` rather than leaving it
  meaningless. Update the `RecordedEvent` doc comment (`IEventStore.cs:47-55`)
  accordingly — the old rationale ("single-stream reads return bare events") is
  the exact thing this amendment inverts.
- Update the interface header (`IEventStore.cs:1-4`) to cite LADR-0001 §9. The file
  needs `using Soarscore.Application.Auth;` for `Actor` (`IEventStore.cs` is in
  the parent `Soarscore.Application` namespace; nothing else moves).

### Write mechanism (portable, both stores)

In `JasperFxEventStore.AppendAsync`, before the append, wrap each domain event
and stamp the actor:

```csharp
var stamped = events.Select(e =>
{
    var wrapped = eventOperations.BuildEvent(e);       // shared contract
    wrapped.SetHeader(ActorJson.HeaderKey, ActorJson.Serialize(actor));
    return (object)wrapped;
}).ToList();
```

Pass `stamped` to `StartStream`/`Append`. Both stores accept an `IEvent` argument
as-is (they only build an event when the argument is not already one), so this is
portable and adds **no new abstract member** — the portable body stays portable.
The per-store difference is configuration only:

- `MartenConfig.cs`: add `opts.Events.MetadataConfig.HeadersEnabled = true;`
  (corrected 2026-10-19 — Marten does **not** persist headers by default in the
  pinned 9.24.0; see the correction note above).
- `FisherConfig.cs`: add `opts.Events.EnableHeaders = true;` with a comment
  naming the Fisher-vs-Marten divergence and the LADR-0001 §8 provenance (found
  by building). The `headers` column is added by the existing
  `ApplyAllConfiguredChangesToDatabaseAsync()` (`FisherConfig.cs:140`).

### Read mechanism (portable, both stores)

- `JasperFxEventStore.ReadStreamAsync` returns `RecordedEvent`s:
  `events.Select(e => new RecordedEvent(e.StreamId, e.Version, e.Sequence, ActorOf(e), (IDomainEvent)e.Data))`.
- `MartenEventStore.ReadAllAsync` (`MartenEventStore.cs:128`) and
  `FisherEventStore.ReadAllAsync` (`FisherEventStore.cs:125`) add the same
  `ActorOf(e)` argument.
- A single private helper in the base, `protected static Actor? ActorOf(IEvent e)`,
  reads `e.GetHeader(ActorJson.HeaderKey)` and calls `ActorJson.TryParse`,
  tolerating `string`/`JsonElement`/null. The Tombstone filter stays as-is.

### Endpoint shape

`EventLogEventView` (`GetCompetitionEventLog.cs:59-63`) gains a trailing
`Actor? Actor` member:

```csharp
public sealed record EventLogEventView(
    long Version, string Name, string? Summary, JsonElement? Payload, Actor? Actor);
```

`GetCompetitionEventLogHandler.StreamView` passes `recorded.Actor`. The compact
response now shows provenance per event; `Payload` is unchanged. (Name resolution
for the actor is out of scope — Non-goals.)

---

## Work items

Sequenced so **the build is green after every WI**. WI-1 gates all code.

### WI-1 — LADR-0001 §9 amendment (approval gate; no code)

**Deliverable:** add a new §9 to `docs/ladr/ladr-0001-event-store.md` (append it;
do not rewrite §1–§8). Propose the exact text below and **get the user's
approval before WI-2** (house rules 3–4). `**Status:**` on the ADR gains the
amendment date.

Proposed text (draft; the user may edit before approval):

> ## 9. Amendment, 2026-xx-xx — append-time actor metadata
>
> **Status: Accepted.** This records the identity that caused each append as
> **store-level event metadata**, not as a field of any domain event. Unlike §8
> this adds no reasoning it overturns; it extends a seam §4.1 left narrow.
>
> **Decision.** Every append carries the acting identity as an event header.
> The actor is provenance — it participates in no fold, no aggregate invariant
> reads it, no `Decide` function branches on it — so it does not belong in the
> domain model.
>
> **Actor contract.** `Soarscore.Application.Auth.Actor(ActorKind Kind,
> PersonId? PersonId, string? Provider, string? Subject)`; `ActorKind` ∈
> {anonymous, person, machine, system}: *person* is an interactive identity
> (`PersonId` set when linked, null while authenticated-but-unlinked), *machine*
> is a client-credentials principal, *system* is seeding/bootstrap, *anonymous*
> is none-mode. No identifiers are invented for system/anonymous.
>
> **Port.** `IEventStore.AppendAsync` gains a required `Actor` argument; the
> three methods of §4.1 survive unchanged in name and number. `ReadStreamAsync`
> returns `IReadOnlyList<RecordedEvent>` (was bare `IDomainEvent`s) and
> `RecordedEvent` gains `Actor? Actor`. §4.1's doc-comment rationale that
> single-stream reads need no addressing metadata is inverted by this amendment,
> because a stream read now carries provenance.
>
> **Serialization.** One canonical JSON string per actor, under the header key
> `soarscore.actor`. It is opaque to the store and never queried — §4.5, applied
> to metadata rather than payload.
>
> **Store seams.** The write path is portable —
> `IEventStoreOperations.BuildEvent(data)` + `IEvent.SetHeader(key, value)`.
> Per-store: Marten persists headers by default; Fisher persists them only with
> `Options.Events.EnableHeaders = true`, and its `headers` column is added by
> `ApplyAllConfiguredChangesToDatabaseAsync`. Both readings are established by
> building and by a shared test run against both stores — the §8 "sixth seam"
> discipline, not a reading of a package's documentation.
>
> **What it does not overturn.** §4.5/§4.6 (payloads untouched; headers carry no
> decimals); §4.8 (no event-schema version bump — no payload changes, so no
> upcaster); §4.4 (concurrency unchanged); §2/§3 (feature inventory and the four
> read models unchanged). §5's replay migration now also carries headers, since a
> replay reads one store and appends to the other through this same port.
>
> **Not decided here.** Whether the audit endpoint resolves a person's display
> name; whether the pre-existing client-supplied `By` annotation fields are ever
> folded into this. Tracked at `kanban/completed/event-actor-attribution.md`.

**Done when:** the user approves the §9 text (or amends it) and it is committed.
**Do not start WI-2 before this.**

> **Done 2026-10-19:** §9 landed in `docs/ladr/ladr-0001-event-store.md` and the
> ADR header now cites it. WI-2 may start.

### WI-2 — `Actor`, `ICurrentUser.Actor`, `ActorJson` (additive; green)

**Context needed:** `CurrentUser.cs`, `HttpCurrentUser.cs`, `ActorJson` (new),
`Auth/TestDoubles.cs`, `PilotGroupEventStoreTests.cs`.

**Steps**
1. Add `Actor`/`ActorKind` (`src/Soarscore.Application/Auth/Actor.cs`) exactly as
   in §Design.
2. Add the header convention — `ActorJson` with `HeaderKey`, `Serialize`,
   `TryParse`.
3. Add `Actor Actor { get; }` to `ICurrentUser` and implement in
   `AnonymousCurrentUser`, `SystemCurrentUser`, `HttpCurrentUser`, and every test
   fake (`grep -rn ": ICurrentUser" src tests`).
4. Unit tests (`tests/Soarscore.Application.Tests/Auth/`): each kind round-trips
   through `ActorJson`; nulls omitted; a person with a null `PersonId` and a
   machine (`client-credentials`) are distinct; `TryParse(null)`/garbage → null;
   `System`/`Anonymous` carry no identifiers.

**Done when:** everything compiles and the new tests pass. No behaviour change to
any existing path.

### WI-3 — Write side: `AppendAsync` requires and persists the actor (atomic; green)

**Context needed:** `IEventStore.cs`, `JasperFxEventStore.cs`, `MartenConfig.cs`,
`FisherConfig.cs`, all `src` append sites, all `IEventStore` test doubles.

**This WI is atomic** — a required parameter on the port cannot land in pieces.
The compiler is the checklist; when it is clean, every site is done.

**Steps**
1. Add the required `Actor` parameter to `IEventStore.AppendAsync` and to
   `JasperFxEventStore.AppendAsync`; stamp the header via
   `BuildEvent`+`SetHeader` before the append (§Design).
2. `MartenConfig.cs`: `opts.Events.MetadataConfig.HeadersEnabled = true;`;
   `FisherConfig.cs`: `opts.Events.EnableHeaders = true;` (corrected
   2026-10-19 — both stores need the toggle; see the correction note above).
3. Walk every `AppendAsync` call site in `src` (51 at 2026-10-19) and pass the
   actor. In practice: inject `ICurrentUser currentUser` into each handler that
   appends but does not already, and pass `currentUser.Actor`. Sites already
   holding a user (`CreateCompetition.cs:35`, the PilotGroup handlers,
   `LinkSignIn.cs:58`) reuse it. `TaskRoundLifecycle` threads the actor from its
   handler into its helper. Seeders keep working through the seeder scope's
   `SystemCurrentUser` (`ClassCorpusSeederHost.cs:66`, `MockPersonaSeederHost.cs:45`).
4. Update every `IEventStore` implementor/test double signature
   (`grep -rn ": IEventStore" src tests`) and give test appends an explicit actor
   (a shared `Actor` test double, e.g. `Actor.ForPerson(PersonId.New(), "test", "t")`).
5. Tests (shared store suite, `tests/Soarscore.Infrastructure.Tests`, which runs
   the same tests against **both** stores via `IStoreFixture`): append under each
   `ActorKind`, then assert the header is present and parses back to the same
   actor; and — the non-invasiveness test — read the raw event payload JSON back
   and assert it contains **no** `actor` key.

**Done when:** compiles; both stores' shared append/round-trip tests pass; the
payload non-invasiveness test passes; `SOARSCORE_TEST_STORE=postgres` and
`=sqlite` both green.

### WI-4 — Read side: `RecordedEvent` carries the actor (atomic; green)

**Context needed:** `IEventStore.cs`, both `*EventStore.cs`, the five loaders,
`CreateCompetition.cs`, `GetCompetitionEventLog.cs`, all read callers in tests.

**This WI is atomic** — the `ReadStreamAsync` return type changes.

**Steps**
1. Add `Actor? Actor` to `RecordedEvent`; change `ReadStreamAsync` to return
   `IReadOnlyList<RecordedEvent>`.
2. `JasperFxEventStore.ReadStreamAsync` (and both `ReadAllAsync`s) populate it
   via the shared `ActorOf(e)` helper (§Design), tolerating `string`/`JsonElement`.
3. Adapt the `src` read callers: the five loaders and `CreateCompetition.cs:50`
   now map `read.Value` to events before folding (e.g.
   `read.Value.Select(r => r.Event).ToList()`); `events.Count`/existence checks
   are unaffected. `GetCompetitionEventLog.cs:77,124` pass `RecordedEvent`s to
   `StreamView`.
4. Adapt every read caller in tests (`grep -rn "ReadStreamAsync\|ReadAllAsync"
   src tests`): map `.Event` where the event itself is asserted; where the port
   is just a fixture, the returned list is still a list.
5. Tests: append with an actor, read the stream back, assert the actor equals
   what was written; append without a header (or pre-existing rows) read back
   null. Both stores.

**Done when:** compiles; the read round-trip and absent-actor tests pass on both
stores; existing fold tests pass unchanged.

### WI-5 — Endpoint surfaces the actor

**Context needed:** `GetCompetitionEventLog.cs`, its Application tests, the
store-backed endpoint tests.

**Steps**
1. Add `Actor? Actor` to `EventLogEventView` and pass `recorded.Actor` in
   `StreamView`.
2. Tests: `tests/Soarscore.Application.Tests/Queries/Competitions/GetCompetitionEventLogHandlerTests.cs`
   (compact + `IncludePayload`) assert the actor appears, and that an event with
   no actor renders null; store-backed
   `CompetitionEventLogEventStoreTests.cs` (both stores) asserts the actor set at
   append time comes back on the view.

**Done when:** the endpoint tests pass on both stores; the compact JSON shows
per-event provenance.

### WI-6 — Housekeeping (on completion)

1. **Backlog stub (house rule 6):** `kanban/backlog/widen-audit-endpoint-to-person-and-class-streams.md`
   — widen the audit endpoint to person + class-definition streams so "who
   granted this role" is answerable; it records the stream-enumeration and
   read-policy gaps that block it. **Created with this plan, 2026-10-19.**
2. **`kanban/tech-debt.md` (house rule 5):** the client-supplied `By` fields
   coexist with `Actor`; note the possible future fold and that `By` is never
   authoritative.
3. **Confirmed on both stores:** record the Fisher `EnableHeaders` finding in the
   story's completion note and, per LADR-0001 §8's discipline, whether the
   header read back as `string` or `JsonElement`.
4. **Fix the stale `Shared.cs:21-29` comment** ("the four event-union bases")
   now that `PilotGroupEvent` makes five — doc hygiene touched by this story.
5. Reconcile `tech-debt.md` / `deferred-decisions.md`; move the story to
   `completed/`, set the status header, re-point citations (`CLAUDE.md`'s board
   check), and reconcile any inventory counts.

## Completion note (2026-10-19)

All work items **WI-1 … WI-6 delivered**. WI-1 (LADR-0001 §9) had already landed
and was approved before implementation; WI-2…WI-5 were built child-WI by
child-WI, the build green after each. Superseding this plan's point-in-time
claims, the tree as built records:

- **Both stores need the header toggle — the plan's Marten premise was false.**
  A pre-implementation audit (CLAUDE.md agent QA gate) disproved "Marten
  persists headers by default": Marten 9.24.0's
  `Marten.Events.Schema.EventMetadataCollection.Headers` is constructed
  `Enabled = false`, and `EventsTable.AddIfActive(...)` adds the `headers`
  column only when enabled — so `SetHeader` is silently dropped on Postgres
  without it. Both configs now enable headers: `MartenConfig.cs`
  `opts.Events.MetadataConfig.HeadersEnabled = true;` and `FisherConfig.cs`
  `opts.Events.EnableHeaders = true;`. LADR-0001 §9's store-seam paragraph and
  the story's §Design/WI-3 were corrected to match (owner-confirmed
  2026-10-19).
- **The header read-back shape differs by store** (established by building, per
  LADR-0001 §8, not from docs — observed by a build-time probe in WI-4 and not
  pinned by an assertion, since the helper is correct either way):
  **Marten/Postgres returns `System.String`; Fisher/SQLite returns
  `System.Text.Json.JsonElement`**. The adapter's `ActorOf` helper is therefore
  dual-accepting `string`/`JsonElement` — that tolerance is load-bearing, not
  defensive padding.
- **Sequencing refinement:** WI-3's per-`ActorKind` header *round-trip* test
  moved to WI-4, because WI-3 cannot read a header through the Application port
  (`ReadStreamAsync` still returned bare events until WI-4). WI-3 kept the
  non-invasiveness test; WI-4 carries the round-trip and the absent-header-null
  tests.
- **`ReadAllAsync` remains production-caller-free**, as the plan's premises
  said; the read-side widening touched it only for the adapter signature.
- **Test counts at completion** (whole solution, both stores where store-backed):
  Domain 1050, Application 602, Architecture 19, Infrastructure 216
  (108 SQLite + 108 Postgres/Marten), Acceptance 231 — all green. A final
  review run reconfirms this before the lane move.

### WI-6 housekeeping record

- Backlog stub created: `kanban/backlog/widen-audit-endpoint-to-person-and-class-streams.md`
  (Decision 6 follow-up; house rule 6).
- `kanban/tech-debt.md` gained the "client-supplied `By` fields coexist with the
  authoritative `Actor`" entry (WI-6 item 2).
- Stale `Shared.cs` "four event-union bases" comment corrected to five
  (includes `PilotGroupEvent`) — WI-6 item 4.
- The per-store header findings above are recorded here and in LADR-0001 §9 —
  WI-6 item 3.
- `CLAUDE.md` needed no count changes: no new command handler or port was added
  (only constructor parameters on existing handlers), so the
  `HandlerRegistrationTests` floor and the Repository map are unaffected.

### Acceptance criteria (whole story)

- [x] LADR-0001 §9 approved and committed (WI-1).
- [x] `IEventStore.AppendAsync` requires an `Actor`; every `src` append site
  supplies one; no site supplies a default/omitted actor.
- [x] Both stores persist and return the actor; a **shared** store test passes on
  `SOARSCORE_TEST_STORE=postgres` **and** `=sqlite` (the LADR-0001 §8 discipline).
- [x] No event payload contains an `actor` key (non-invasiveness test).
- [x] `ReadStreamAsync`/`ReadAllAsync` return `RecordedEvent` with the actor;
  pre-existing/absent rows read null.
- [x] `GET /competition-event-log` renders the actor per event.
- [x] No fold, `Decide`, or projection reads `Actor` (`grep -rn "Actor" src/Soarscore.Domain` is empty).
- [x] All existing suites green on both stores; architecture tests
  (`Soarscore.Architecture.Tests`) and `HandlerRegistrationTests` unchanged and
  green.
- [x] Housekeeping done; story moved to `completed/`.

---

## Appendix A — production `AppendAsync` sites to stamp (WI-3)

Every line below needs an actor argument. Sites in files whose handler already
injects `ICurrentUser` (marked ✅) reuse it; the rest inject one. **Re-count
before WI-3 — the compiler, not this list, is the checklist.**

| File | Line(s) | Handler holds a user? |
|---|---|---|
| `Commands/CompetitionClasses/PublishClassDefinition.cs` | 50 | no |
| `Commands/Competitions/AcceptDraw.cs` | 34 | no |
| `Commands/Competitions/AddProtectionGroupMember.cs` | 38 | no |
| `Commands/Competitions/AssignGroupSpots.cs` | 64 | no |
| `Commands/Competitions/AssignScoringTeamMembership.cs` | 39 | no |
| `Commands/Competitions/BindParameter.cs` | 67 | no |
| `Commands/Competitions/ClearScoringTeamMembership.cs` | 35 | no |
| `Commands/Competitions/ConfigureBackToBackPolicy.cs` | 33 | no |
| `Commands/Competitions/ConfigureCapturePolicy.cs` | 55 | no |
| `Commands/Competitions/ConfigureTeamClassification.cs` | 36 | no |
| `Commands/Competitions/CorrectInstrumentDeclaration.cs` | 48 | no |
| `Commands/Competitions/CreateCompetition.cs` | 91 | ✅ `currentUser` already injected |
| `Commands/Competitions/DeclareInstruments.cs` | 47 | no |
| `Commands/Competitions/DefineProtectionGroup.cs` | 35 | no |
| `Commands/Competitions/DefineScoringTeam.cs` | 35 | no |
| `Commands/Competitions/DrawPhase.cs` | 65 | no |
| `Commands/Competitions/FinaliseCompetition.cs` | 103 | no |
| `Commands/Competitions/PrescribeDraw.cs` | 63 | no |
| `Commands/Competitions/RecordCompetitionPenalty.cs` | 50 | no |
| `Commands/Competitions/RecordTieBreakOutcome.cs` | 61 | no |
| `Commands/Competitions/ReflightGroups.cs` | 62 | no |
| `Commands/Competitions/ReflightRulings.cs` | 67 | no |
| `Commands/Competitions/RegisterCompetitor.cs` | 52 | no |
| `Commands/Competitions/RejectDraw.cs` | 50 | no |
| `Commands/Competitions/RemoveProtectionGroupMember.cs` | 36 | no |
| `Commands/Competitions/TaskRoundLifecycle.cs` | 101 (+ helper 48/58/68) | no — thread actor from handler into the helper |
| `Commands/Competitions/WithdrawCompetitor.cs` | 31 | no |
| `Commands/Entries/AmendMeasurement.cs` | 77 | no |
| `Commands/Entries/AnnulEntry.cs` | 36 | no |
| `Commands/Entries/CaptureMeasurement.cs` | 56 | no |
| `Commands/Entries/OpenEntry.cs` | 220 | no |
| `Commands/Entries/OpenFlight.cs` | 70 | no |
| `Commands/Entries/RecordEntryPenalty.cs` | 53 | no |
| `Commands/People/BindIdentity.cs` | 37 | no |
| `Commands/People/ChangePersonClubAffiliation.cs` | 35 | no |
| `Commands/People/ChangePersonContactDetails.cs` | 35 | no |
| `Commands/People/GrantRole.cs` | 34 | no |
| `Commands/People/LinkSignIn.cs` | 229, 286, 341 | ✅ `currentUser` already injected |
| `Commands/People/RegisterPerson.cs` | 30 | no |
| `Commands/People/RenamePerson.cs` | 38 | no |
| `Commands/People/RevokeRole.cs` | 59 | no |
| `Commands/PilotGroups/AddPilotGroupMember.cs` | 49 | ✅ |
| `Commands/PilotGroups/CreatePilotGroup.cs` | 83 | ✅ |
| `Commands/PilotGroups/DeletePilotGroup.cs` | 38 | ✅ |
| `Commands/PilotGroups/RemovePilotGroupMember.cs` | 38 | ✅ |
| `Commands/PilotGroups/RenamePilotGroup.cs` | 44 | ✅ |

## Appendix B — read call sites to adapt (WI-4)

`src` (production): `Shared/People/PersonLoader.cs`,
`Shared/Competitions/CompetitionLoader.cs`, `Shared/Entries/EntryLoader.cs`,
`Queries/CompetitionClasses/ClassDefinitionLoader.cs`,
`Shared/PilotGroups/PilotGroupLoader.cs`, `Commands/Competitions/CreateCompetition.cs:42`,
`Queries/Competitions/GetCompetitionEventLog.cs:77,124`.

Tests (assert on events, so map `.Event`): the fakes in
`tests/.../Shared/*/TestDoubles.cs`, the nine `StaleReadEventStore`s, plus every
`ReadStreamAsync`/`ReadAllAsync` assertion under
`tests/Soarscore.Application.Tests`, `tests/Soarscore.Infrastructure.Tests`,
`tests/Soarscore.Acceptance.Tests`. `grep -rn "ReadStreamAsync\|ReadAllAsync"
src tests` is the authoritative list at execution time.

---

## Appendix C — house-rule-2 cross-references checked (2026-10-19)

- `docs/soaring-domain-glossary.md`, `docs/aggregate-roots.md`,
  `docs/soaring-domain-class-diagram.md` — **untouched** (Decision 7; `Actor` is
  provenance, not aggregate state, and no new domain concept arises).
- `docs/users.md`, `docs/non-functional-requirements.md` — no requirement is
  contradicted or duplicated. NFR-4 (no imposed ordering on score capture) is
  unaffected: attribution is written in the same append transaction, never as a
  gate.
- `CLAUDE.md` trust model ("immutable event log of all mutations remains the
  auditability backbone") — this story completes it.
- `docs/ladr/ladr-0004-authentication.md` — untouched; `Actor` is defined by the
  port and LADR-0001 §9, and `ICurrentUser` remains the one auth seam.
- No inconsistency to flag to the user beyond the stale 'four event-union bases'
  comment in `Shared.cs:21-29` (fixed in WI-6).
