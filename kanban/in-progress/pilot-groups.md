# Plan — Pilot Groups (organiser-scoped pilot subsets)

**Status:** In Progress · **Raised:** 2026-10-16 · **Planned:** 2026-10-17 · **Started:** 2026-10-17

**Gate decisions (owner approval, 2026-10-17 — the feature request itself):**
Gate G0 **approved** — the proposed `Pilot Group` glossary text and the
fifth aggregate-root class-diagram addition stand as written; no variants
supplied. Gate G0′ **Option A** — `PilotGroupSummary` rows join the `people`
read model as organiser-owned master data, extending LADR-0001 §3's `people`
inventory line; no LADR amendment, no fifth read model. Per house rules 3–4
no `/docs` file is edited by this plan — transcription of the approved text
is a separate owner-authorised step, not a WI here.
**Residual judgment call (recorded):** `pilotGroup.memberAlreadyPresent` → 409
per the proposal (the `person.roleAlreadyHeld` set-membership precedent).

Work items are numbered `WI-n`, scoped to *this* plan document (WI numbers
reset per plan, per `register-competitor-steel-thread-plan.md`'s numbering note).

## Context

The person register grows system-wide while an organiser's working set stays
small and local. Per `docs/users.md`, the organiser's key need is to get a
competition configured correctly and quickly from reusable master data.
Pilot groups are that reusable master data for the field: an organiser names
a subset of known pilots once (e.g. "NZ pilots"), then picks from that short
list at competition-creation time instead of searching the whole register.

**Most of the surrounding machinery already exists.** Reused as-is, not rebuilt:

- `Person` / `PersonId` (`src/Soarscore.Domain/People/Person.cs`) — the
  registered people a group's members reference by id. Person is never deleted
  (`Person.cs:80`), so a member-existence check cannot go stale the way
  `RegisterCompetitor`'s already cannot (`RegisterCompetitor.cs:33-37`).
- The read-fold-decide-append handler template (`RenamePerson`,
  `RegisterCompetitor`), `PersonLoader` / `CompetitionLoader`, `MapCommand` /
  `MapQuery`, the Marten/Fisher adapter split written against the
  `JasperFx.Events` contracts, and the `SoarscoreEventTypes.All` one-list
  discipline (a thread adding an appended event type adds one line there).
- `CompetitionSummary.OrganiserRef` — the field-level precedent only: the
  organiser-owner column already exists on a read-model row
  (`CompetitionSummary.cs:56`, filter-only, null for pre-field rows), but no
  port method filters by it yet (`ICompetitionsQuery` offers only `SearchAsync`
  plus `FindCapturePolicyAsync` and `FindCompetitorForPersonAsync` — no
  owner-scoped listing). This plan adds the first owner-scoped
  listing method (`FindPilotGroupsByOwnerAsync` on the `people`-model port) —
  the column shape is precedent, the listing method is new.
- The auth pipeline: `ICurrentUser` (identity never comes from request JSON —
  `LinkSignIn`'s precedent), the hand-written `CommandPolicyTable` with its
  fail-closed totality test, and the `ContactDetailsPolicy` /
  last-organiser-guard precedents for checks that combine a policy-table row
  with a handler-resolved fact.

**What is genuinely missing:** a place to keep the groups, five small commands
with handlers, two queries, one projection, the Marten/Fisher wiring, seven
endpoints, and the tests. No existing command, query, event, projection, or
Competition/Person shape changes — the field-building path
(`CreateCompetition`, `RegisterCompetitor`) is untouched by design (see
Out of scope).

### The one design decision this plan makes: a new `PilotGroup` aggregate

Two shapes were considered:

- **A. New aggregate root `PilotGroup`, one stream per group.** Owner held as
  a `PersonId` value on the aggregate (reference across the boundary by id
  only, per `aggregate-roots.md`'s convention). Lifecycle
  create → rename/add/remove → delete is the stream's own.
- **B. Person-scoped collection: groups as entities inside the owner's
  `Person` stream.** No new stream kind, no new read-model rows.

**A wins, for three stated reasons.** First, contention: B serialises every
group edit for an organiser through that organiser's single Person stream, so
two group edits contend on `ExpectedVersion.Exact` where A gives each group
its own version chain — the same "small aggregates" argument
`aggregate-roots.md` §"Why there are four roots" makes for Entry, at lower
volume but identical shape. Second, boundary clarity: `aggregate-roots.md` §2
keeps Person deliberately free of contest-adjacent data (identity, contact,
club, system-level roles/links only); a mutable working-set collection with
its own add/remove/delete lifecycle is not identity data. Third, independent
lifecycle: groups are created, renamed, emptied and deleted on their own
schedule, unrelated to the owner's person record — A deletes by tombstone
event while B would need a within-stream collection plus a deletion marker
anyway, gaining nothing.

The cost of A — a fifth stream kind and new read-model rows — is contained by
siting the rows inside the existing `people` read model (WI-4) **if** the owner
approves that siting at Gate G0′ below. The D2 clarification pattern for
identity rows and the competitor-row pattern in `competitions` are the
precedents put to the owner there, not the decision — asserted by analogy
nowhere in this plan. No fifth read model unless the owner chooses G0′
Option B — either way, nothing asserted by analogy: any amendment rides an
explicit owner decision, never a precedent citation.

### Invariants this thread is really about

1. **Owner-scoped name uniqueness.** One organiser never holds two live groups
   with the same name (exact ordinal match, case-sensitive — stated so nobody
   "fixes" it later). This is cross-stream, so like email uniqueness
   (`ContactDetails` remark, `Person.cs:40-44`) it is *not* a decide check: the
   handler pre-reads the owner's list for the friendly `pilotGroup.nameTaken`
   failure, and the read-model unique compound index on `(Owner, Name)` is the
   arbiter — the `PersonIdentityRow` `(Provider, Subject)` precedent
   (`MartenConfig.cs:52-61`), including the adapter translating the violation
   to `eventStore.uniqueConstraintViolation` (already mapped to 409).
2. **Member-set integrity (aggregate-local).** Members are always distinct
   `PersonId`s; adding a present member is refused
   (`pilotGroup.memberAlreadyPresent`); removing an absent one is refused
   (`pilotGroup.memberNotFound`). Checked in the decide functions, where the
   whole set is visible — the field-duplicate precedent
   (`competition.competitor.alreadyRegistered`).
3. **Referential containment (handler level).** Every `MemberRef` is a
   registered person. The decide cannot check this (an aggregate cannot read
   people — the `CreateCompetition`/`ConfigureCapturePolicy` precedent); the
   handler's cross-aggregate read does (`pilotGroup.unknownPerson`), bulk via
   `IPeopleQuery.FindByIdsAsync` at creation, single via `PersonLoader` at
   add-time. Person-never-deleted makes the read sound in exactly
   `RegisterCompetitor`'s sense.
4. **Owner isolation.** Only the owning organiser can see or mutate a group.
   Authorisation lives in the pipeline only (D1 — no handler-level allow/deny,
   so the routes stay open under `none` exactly like every other route:
   `Composition.cs:252-259` registers no pipeline there, and
   `RegisterCompetitorHandler` — which takes no `ICurrentUser` at all — is the
   precedent for handlers that stay reachable with no principal). The policy
   table contributes the coarse row (`OrganiserPolicy` for the five commands,
   `AuthenticatedPolicy` for the two queries); the handler compares the folded
   `Owner` against `ICurrentUser.PersonId` and denies with `auth.forbidden` on
   mismatch (a handler-resolved fact, the `ContactDetailsPolicy` precedent —
   not an auth gate: anonymous-vs-unlinked is already settled by the pipeline
   before any handler runs, see WI-3). An organiser passing another owner's id
   is impossible by construction — the owner never comes from request JSON
   (`LinkSignIn`'s precedent: a caller can spoof a body, never the token).

### Out of scope (deliberately)

- **Any group reference on Competition.** `CreateCompetition` and
  `RegisterCompetitor` signatures are frozen; the created competition records
  only chosen persons, never which group aided the pick. The acceptance suite
  pins this (WI-8): the competition payload contains no group ref.
- **A bulk "register this whole group" command.** The picker client fans out
  over the existing `RegisterCompetitor` — one person, one command, with its
  own existence + duplicate checks intact. A bulk command would duplicate that
  enforcement surface for one fewer round trip; if organisers feel the pain,
  it is a future backlog stub (WI-9), not part of this thread.
- **Sharing, delegation, or club-wide groups.** Private to the owner, full
  stop. Sharing is the obvious next request and stays a stub until asked for.
- **Draw, scoring, capture, or finalisation contact.** Groups are read on no
  write path except their own five commands and the two picker queries. No
  new gate on capture (NFR-4), no draw input, no classification input.
- **Cascades.** Nothing references a group, so rename and delete cascade
  nowhere. Deleting a group with members is allowed; the members (people) are
  unaffected.
- **Size limits.** Empty groups are valid (a working set filled in later); no
  minimum, no maximum. The rules state none (see below), and
  `register-competitor-steel-thread-plan.md` already refused to invent field
  sizes the rules do not state.

### Governing documents

`docs/users.md` (organiser's reusable-master-data need),
`docs/aggregate-roots.md` §2 (Person's boundary — what groups are *not* part
of) and its by-id-across-boundaries convention,
`docs/non-functional-requirements.md` NFR-3 (headless core — the picker is a
client concern; the API returns data) and NFR-4 (no capture gating),
`kanban/completed/authentication-and-authorisation.md` §Per-command policy
table (the rows WI-7 extends) and D2 (identity from the token, never the
body), `kanban/completed/register-competitor-steel-thread-plan.md` (the field
is still built person-by-person — this plan feeds that path, never bypasses
it), `docs/ladr/ladr-0001-event-store.md` §4.2 (ports point inward; get-by-id
folds the stream), §4.3 (projections are plain functions in Application), §4.8
(event-type registration), §4.10 (replay).

**New vocabulary — approval flagged, not assumed.** `Pilot Group` appears
nowhere in `docs/soaring-domain-glossary.md`. Per CLAUDE.md's glossary rule,
Gate G0 proposes the entry text and the owner approves it before any WI lands
vocabulary in code comments or read-model names; **no `/docs` file is edited
by this plan** (house-keeping rules 3–4 — transcription of approved text, if
ever, is a separate owner-authorised step, not a WI here).

### What the rules do and do not say (checked, not assumed)

Searched `docs/rules/` for group/team vocabulary, in the `fai-rules` skill's
discipline (class doc first, silence is a decision for the CD — never a gap
to fill by inference):

- **The rules know competition-scoped groups, not organiser tooling.**
  `docs/rules/source-docs/ciam-general-rules-2026.md` §C.5 ("Competitors, team
  manager and national team" — individual entry, team management, and national
  representation at championship level) and the class rulebooks built on it
  (e.g. `docs/rules/f5j.md:17-18` — team protection mandatory at World/Continental
  Championships, junior-helper protection) govern *contest conduct* — who must
  be kept apart in a draw, who may help whom. The NZ domestic line is explicit
  (`docs/rules/nz/source-docs/nzmaa-s5-soaring-2024.md`: "All references to
  national teams, team managers etc. do not apply") — below contest conduct
  there is nothing at all. Nothing in either rulebook names a
  pre-competition named subset an organiser keeps for setup convenience.
- **That silence is the design, not a gap.** Per the skill's discipline, no
  rule-derived check is added (no minimum size, no mandated shape), and pilot
  groups therefore carry no `# ref` comment — there is no ref to carry, the
  exact standing `register-competitor-steel-thread-plan.md` records for field
  sizes.
- **Non-duplication is structural, not just nominal.** `Protection Group` is
  a competition-scoped draw input (many-to-many competitors, affects only
  grouping); `Scoring Team` is a competition-scoped classification input
  (affects only standings). A pilot group is organiser-scoped, pre-competition,
  and invisible to the draw, scoring, and capture engines — no command in this
  plan reads one outside the picker queries, so the three cannot interact even
  by accident. Stated here so the house-keeping rule 2 cross-check is on the
  record.

---

## Gate G0 — Glossary approval for `Pilot Group` (no code)

Proposed entry text, for the owner to approve or rework before WI-1 starts:

> **Pilot Group** — an organiser-scoped named set of registered people kept
> by one organiser as a setup aid: the short list they pick from when building
> a competition's field, instead of searching the whole person register. A
> group belongs to exactly one organiser and is visible and usable only by
> them. Groups are creation-time aids only: a competition's field records the
> chosen persons, never which group aided the pick, and no draw, score, or
> capture path ever reads a group.

No `users.md` change is proposed (groups are the reusable master data
`users.md` already names). A class-diagram addition **is** proposed, for the
same approval: a fifth aggregate-root box `PilotGroup` in `aggregate-roots.md`
(one section per root, §1–§4 convention) with dashed by-id arrows to `Person`
— `Competitor`'s arrow does **not** already state this shape (Competitor is an
entity *inside* Competition; PilotGroup is a new root reaching across the
boundary by id, the §1 convention). **Done when:** the owner ticks the glossary
text and the diagram addition (or supplies variants, which replace them here);
WIs below proceed on the approved wording.

### Gate G0′ — Read-model siting decision (no code)

LADR-0001 §3's inventory names four read models; rows for a fifth stream kind
landing inside `people` need the same explicit clarification LADR-0004 §D2
records for identity rows ("not a fifth read model") — put to the owner here,
not asserted by analogy (neither D2 itself nor `competitions`' competitor-row
note covers a new aggregate's rows). The decision:

- **Option A (proposed):** `PilotGroupSummary` rows join the `people` read
  model as organiser-owned master data (the `PersonIdentityRow` D2 precedent),
  extending the §3 `people` inventory line; no LADR amendment.
- **Option B:** a fifth read model, via a LADR-0001 amendment work item taken
  first (not part of this plan).

**Done when:** the owner ticks A or B. WI-1–WI-3 may start on the G0 wording
alone; WI-4 and WI-6 are blocked on this gate.

---

## Phase A — Domain

### WI-1 — `PilotGroup` aggregate, events, decide functions

New folder `src/Soarscore.Domain/PilotGroups/` (BCL only — the Architecture
layer test polices this):

- `PilotGroupId` — `readonly record struct` over `Guid.CreateVersion7()`,
  `IParsable<PilotGroupId>` for query-string binding (`ScoringTeamId`'s
  precedent, `Teams.cs:21-40`).
- `PilotGroupEvents.cs` — union `PilotGroupEvent : IDomainEvent` with
  `$kind` discriminators (registry tag == discriminator, per the
  `SoarscoreEventTypes.cs` discipline):
  `PilotGroupCreated(PilotGroupId Id, PersonId Owner, string Name,
  IReadOnlyList<PersonId> Members, DateTimeOffset At)`,
  `PilotGroupRenamed(string Name, DateTimeOffset At)`,
  `PilotGroupMemberAdded(PersonId PersonRef, DateTimeOffset At)`,
  `PilotGroupMemberRemoved(PersonId PersonRef, DateTimeOffset At)`,
  `PilotGroupDeleted(DateTimeOffset At)`.
  Creation carries the initial members so one call builds a usable working set
  (the stub's "creation-time aid"); change events carry no `Id`
  (stream-scoped, `RoleGranted`'s precedent).
- `PilotGroup.cs` — immutable state `Id`, `Owner`, `Name`,
  `ImmutableArray<PersonId> Members`, `DateTimeOffset? DeletedAt`; `Create`
  fold, one `Apply` overload per event, generic `Apply(PilotGroup?,
  PilotGroupEvent)` switch with the `Require` non-null-current rule
  (`Person.cs:137-151` — a change event can never be first). `Apply` of a
  duplicate add folds to no change (fold tolerance under replay, the
  `PeopleProjection` Grant/Revoke precedent); the *decide* still refuses it.

Decides (single event or failure, `Person.Register`'s discipline):

```csharp
public static Result<PilotGroupCreated> Create(PilotGroupId id, PersonId owner, string name, IReadOnlyList<PersonId> members, DateTimeOffset at)
public Result<PilotGroupRenamed> Rename(string name, DateTimeOffset at)
public Result<PilotGroupMemberAdded> AddMember(PersonId personRef, DateTimeOffset at)
public Result<PilotGroupMemberRemoved> RemoveMember(PersonId personRef, DateTimeOffset at)
public Result<PilotGroupDeleted> Delete(DateTimeOffset at)
```

Checks, in order per function: deleted-stream first (`pilotGroup.deleted`
for all four instance decides — a deleted group is gone from the picker, and
mutations stay refused rather than resurrecting it), then blank name
(`pilotGroup.name.blank`, `Create` + `Rename`), distinct initial members
(`pilotGroup.members.duplicate`, `Create`), present-member add
(`pilotGroup.memberAlreadyPresent`), absent-member remove
(`pilotGroup.memberNotFound`), double delete
(`pilotGroup.alreadyDeleted`). **The id is minted by the handler and passed
in** (never minted here — determinism is what lets WI-2 compare expected
against actual events). **Owner-scoped name uniqueness is emphatically not
checked here** — a decide sees one stream, and the population lives across
them (the email-uniqueness remark, `Person.cs:40-44`); that is WI-3's
pre-read plus WI-6's unique index.

**Verify:** `PilotGroupDecideTests` in `tests/Soarscore.Domain.Tests` — happy
path for all five; each failure code; initial-member duplicates refused while
distinct initials fold in order; add-then-add refused; remove-then-remove
refused; every instance decide against a deleted group refused; existing
suites untouched and green.

### WI-2 — Property test: member-set integrity (named invariant 2)

New `PilotGroupMemberSetPropertyTests` in `tests/Soarscore.Domain.Tests`,
CsCheck, in the model-based style `CompetitionFieldPropertyTests`
establishes. Generate a pool of 1..8 `PersonId`s and a sequence of 0..40 ops
(add/remove drawn from the pool **with deliberate repetition**, plus renames
and a mid-sequence delete) from a fixed owner; fold each accepted event,
discard each rejection. Assert after every step:

- `Members.Distinct().Count() == Members.Count` — members are always a set;
- every rejection carries exactly one of `pilotGroup.memberAlreadyPresent` /
  `pilotGroup.memberNotFound` / `pilotGroup.deleted`, and its `PersonRef` was
  genuinely present/absent as the code claims;
- post-delete, the fold still carries the full member list (history is kept —
  the stream is the audit trail) while every further mutation is refused;
- rename never touches `Members` or `Owner` (projection-independence: the
  member set is invariant under renames).

**Verify:** the tests are the deliverable. State in the header comment that
owner-scoped name uniqueness is *not* asserted here — it is cross-stream and
belongs to WI-3's pre-read (friendly failure) and WI-6's unique index (arbiter).

---

## Phase B — Application

### WI-3 — The five group commands and handlers

New folder `src/Soarscore.Application/Commands/PilotGroups/`, following the
`DefineScoringTeam`/`RegisterCompetitor` read-fold-decide-append template.
The owner comes from `ICurrentUser.PersonId`, never from the body
(`LinkSignIn`'s precedent — a caller can spoof a body, never the token):

```csharp
public sealed record CreatePilotGroup(string Name, IReadOnlyList<PersonId> Members) : ICommand<PilotGroupId>;
public sealed record RenamePilotGroup(PilotGroupId Id, string Name) : ICommand<PilotGroupId>;
public sealed record AddPilotGroupMember(PilotGroupId Id, PersonId PersonRef) : ICommand<PilotGroupId>;
public sealed record RemovePilotGroupMember(PilotGroupId Id, PersonId PersonRef) : ICommand<PilotGroupId>;
public sealed record DeletePilotGroup(PilotGroupId Id) : ICommand<PilotGroupId>;
```

All return `PilotGroupId` — echo-the-id for the four mutations
(`RenamePerson`'s convention), the newly minted id for creation
(`RegisterCompetitor`'s precedent). New `PilotGroupLoader` in
`Shared/PilotGroups/` (`CompetitionLoader`/`PersonLoader` precedent:
load-fold-or-`pilotGroup.notFound`).

Handler flows (`CreatePilotGroupHandler(IEventStore, IPeopleQuery,
ICurrentUser, IClock)` — `ICurrentUser` for owner attribution only, the
`CreateCompetitionHandler(currentUser.PersonId → OrganiserRef)` shape; never
for allow/deny, which is the pipeline's job alone):

1. `Create`: blank name short-circuits **before any store contact** (no pre-read
   is spent on a request the decide refuses unconditionally) — as does null
   `PersonId` → `pilotGroup.ownerMissing` (unattributable in every
   composition, WI-3 note below); then bulk member-existence via
   `IPeopleQuery.FindByIdsAsync` (the `ConfigureCapturePolicy` AllowList
   precedent); any missing → `pilotGroup.unknownPerson`. Owner-list pre-read via
   `IPeopleQuery.FindPilotGroupsByOwnerAsync` for the friendly
   `pilotGroup.nameTaken` failure; mint `PilotGroupId.New()`; decide; append
   `ExpectedVersion.NoStream`. The unique index (WI-6) arbitrates the
   pre-read race — a lost race surfaces as
   `eventStore.uniqueConstraintViolation`, never a duplicate row.
2. The four mutations: `PilotGroupLoader.LoadAsync` → owner mismatch
   (`folded.Owner != user.PersonId`) → `auth.forbidden` (owner isolation,
   invariant 4 — any organiser, only their own groups); single-person
   existence for `Add` via `PersonLoader` → `pilotGroup.unknownPerson` on
   miss (the `RegisterCompetitor` single-read shape; renames, removals and
   deletes name no person and take no extra read); decide; append
   `ExpectedVersion.Exact(version)` — the arbiter for two concurrent edits to
   one group, delete-vs-edit included (a delete racing an edit is just two
   appends at the same expected version: the loser gets
   `eventStore.concurrencyConflict`, whichever op it was). No retry loop (no
   other handler has one).

Owner attribution without an auth gate: `Create` needs a non-null owner and
the principal may not have one (anonymous under `none`; the pipeline already
denies those callers under `mock`/`oidc`, but the handler must stay total for
direct construction). Null `PersonId` at creation fails
`pilotGroup.ownerMissing` — a domain precondition in the 400 default bucket
(no `StatusCodeFor` row), identical in every composition, never an `auth.*`
denial. Neither it nor the owner-mismatch `auth.forbidden` consults
`IsAuthenticated`; there is no principal-shape branch in any handler.

No `auth.notAuthenticated` branch exists in any handler — deliberately. The
anonymous `none`-mode principal (`AnonymousCurrentUser.PersonId` is always
null, `CurrentUser.cs:87-106`) and the authenticated-but-unlinked identity
(`WhoAmI`'s `(true, null, [], token-name)` shape) are distinguished by the
pipeline before any handler runs: anonymous → `AuthenticatedPolicy` denies
401, unlinked → `OrganiserPolicy` denies 403 (no roles to hold). Under `none`
no pipeline is registered at all (`Composition.cs:252-259`), so these routes
are open exactly like every other route; handler tests construct stub
principals carrying fixed `PersonId`s, and the mock-mode persona seeding
(WI-10 precedent) is what gives the manual pass linked identities.

**Verify:** handler tests against `FakeEventStore` with a stub `ICurrentUser`
carrying a fixed `PersonId` and a fake `IPeopleQuery` — success appends
exactly one event at the right version; unknown group → `pilotGroup.notFound`;
unknown member → `pilotGroup.unknownPerson`; duplicate add / absent remove /
blank rename surface the domain codes unchanged (blank-name cases assert no
store contact preceded the refusal); organiser B mutating organiser A's group
→ `auth.forbidden` with the store untouched; stale version →
`eventStore.concurrencyConflict`. Pipeline rows (`OrganiserPolicy` deny paths) are
covered by the policy-table tests, not here.

### WI-4 — Queries, projection, and the `people` read-model siting

Blocked on Gate G0′ (Option A) — the siting below is what the owner approves
there, not an analogy this WI asserts on its own.

`PilotGroupSummary` rows join the **`people` read model** — organiser-owned
master data, the `PersonIdentityRow` (LADR-0004 §D2) and
`CompetitionCompetitorRow` precedents — not a fifth read model. New folder
`src/Soarscore.Application/Queries/PilotGroups/` with the siting stated in its
header comment:

```csharp
public sealed record PilotGroupSummary(PilotGroupId Id, PersonId Owner, string Name, IReadOnlyList<PersonId> Members);
public static class PilotGroupProjection
{
    public static PilotGroupSummary? Apply(PilotGroupSummary? current, PilotGroupEvent @event);
}
```

`Apply` is a plain static function (LADR-0001 §4.3, `PeopleProjection`'s
precedent): `Created` builds the row; `Renamed`/member events fold with set
semantics (duplicate add folds to no change); `Deleted` returns **null** — the
fold-level "row absent" signal while the stream keeps the history (draw
rejection's audit-trail shape: the log remembers, the view forgets).
Change-against-nothing obeys the `Require` rule.

Null alone removes nothing on either backend — that is WI-6's work, stated
here so nobody reads the fold as the deletion: both stores' shims today only
`Store` when the fold is non-null (`PersonSummaryProjection.cs:31-49`,
`CompetitionSummaryProjection.cs:25-44`) and no shim calls `Delete`, so a
null fold would leave the row in place. WI-6 adds the explicit per-store
document delete translating the null signal, proved on both backends; WI-8's
name-reuse assertion is gated on that proof.

Port extension, not a new port (the deferred-decisions "four query ports are
not collapsed" entry cuts against proliferation, not against growing the
port whose read model owns the rows):

- `IPeopleQuery.FindPilotGroupsByOwnerAsync(PersonId owner, CancellationToken)`
  — a cross-stream listing no single stream can answer (the port's stated
  purpose). `Find*` naming, the `FindByIdsAsync` / `FindCapturePolicyAsync` /
  `FindCompetitorForPersonAsync` precedent — not `List*`, which no port
  method uses. No get-by-id on the port, per the rule `IPeopleQuery.cs` and
  `ICompetitionsQuery.cs` both state.
- `GetPilotGroup(PilotGroupId Id) : IQuery<PilotGroup>` — folds the stream
  via `IEventStore` (`GetPerson`'s precedent), then the owner check:
  deleted → `pilotGroup.notFound`; `Owner != user.PersonId` →
  `auth.forbidden`. Returns the folded aggregate, never the row.
- `FindMyPilotGroups : IQuery<IReadOnlyList<PilotGroupSummary>>` — bodiless
  ownership from the principal (`LinkSignIn`/`WhoAmI` shape); null `PersonId`
  (anonymous under `none`, unlinked under `mock`/`oidc`) short-circuits to an
  empty list — an anonymous principal owns no groups, so vacuity, not denial,
  and no store contact. Otherwise straight through to
  `FindPilotGroupsByOwnerAsync(user.PersonId)`. No `auth.notAuthenticated`
  branch in the handler — the pipeline's `AuthenticatedPolicy` owns that denial
  (the `WhoAmI` precedent: open under `none` like every other query, denied at
  the pipeline under `mock`/`oidc`). Privacy by construction: the query
  cannot name another owner.

**Verify:** projection fold tests (create → add ×2 → duplicate-add replay →
remove → rename → delete-returns-null; change-against-null throws);
`FindMyPilotGroups` handler test (owner's groups only; anonymous denial owned
by the pipeline, asserted in the policy-table tests, not here);
`GetPilotGroup` handler tests (fold, deleted-as-notFound, non-owner
forbidden). New theory: member *names* are never denormalised here — the
query handler joins server-side via `IPeopleQuery.FindByIdsAsync`, exactly
the `GetCompetitionRoster` shape (fold stream → batch names → project `Name`
only, never contact details or links); no `/people` call and no organiser-only
read is needed to render a group.

### WI-5 — Property tests: containment and owner isolation (invariants 3–4)

In `tests/Soarscore.Application.Tests`, CsCheck, the handler-level companion
to WI-2 and the analogue of `register-competitor-steel-thread-plan.md` WI-4:

- *Referential containment:* seed a `FakeEventStore` with `N` (1..8) real
  `PersonRegistered` streams; fire generated `CreatePilotGroup` /
  `AddPilotGroupMember` sequences whose member ids mix the N real ids with
  freshly minted bogus ones; fold every group stream and assert no member is
  ever bogus, every bogus rejection is `pilotGroup.unknownPerson`, and total
  distinct members across the owner's groups need not be bounded by N (one
  person belongs to many groups — the protection-group many-to-many shape —
  so the per-competition `Length <= N` bound does *not* transfer; state why
  in the header comment so nobody "fixes" it into a false assertion).
  Owner-scoped name uniqueness is *not* asserted here either — cross-stream,
  WI-3/WI-6 territory (WI-2's header says the same).
- *Owner isolation:* two stub principals A and B; generated interleavings of
  all five commands from both; assert B's commands never alter A's folded
  groups, `FindPilotGroupsByOwnerAsync(B)` never contains A's rows, and every
  cross-owner rejection is `auth.forbidden` — nothing fails a third way.

**Verify:** the tests are the deliverable.

---

## Phase C — Infrastructure, Api, verification

### WI-6 — Event types, projections, adapters, both backends

- `SoarscoreEventTypes.cs`: five `(typeof, alias)` lines
  (`pilotGroupCreated`, `pilotGroupRenamed`, `pilotGroupMemberAdded`,
  `pilotGroupMemberRemoved`, `pilotGroupDeleted`) — aliases equal the
  `$kind` discriminators, registry only once a command appends them (the
  file's own discipline; all five become load-bearing here).
- `PilotGroupSummaryProjection` — the store-agnostic fold from WI-4 wrapped
  in the per-store shims (`Marten*Projection` pattern, `MartenConfig.cs`
  WI-notes); registered `Inline` in **both** `MartenConfig.cs` and
  `FisherConfig.cs` (read-your-own-writes for the WI-3 pre-reads).
- **Explicit document delete on the null-fold signal, in both shims.** The WI-4
  fold returns null for `Deleted`; each per-store shim translates
  null-after-fold into a document delete (not a skipped `Store` — skipping
  leaves the row in place on both backends, verified against
  `PersonSummaryProjection.cs:31-49` and
  `CompetitionSummaryProjection.cs:25-44`, neither of which deletes). Small
  named step, one arm per shim; the fold itself stays store-agnostic.
- `DocumentPeopleQuery` (or the `People/` adapter folder's equivalent):
  `FindPilotGroupsByOwnerAsync` — one filtered document read by owner. The
  deleted row is absent by explicit delete (above), so no deleted-filter is
  needed; comment why.
- **Unique compound index on `(Owner, Name)`** on the group document in both
  configs — the invariant-1 arbiter, mirroring the `(Provider, Subject)`
  index and its comment block (`MartenConfig.cs:52-61`): pre-reads are
  best-effort, the adapter translates the projection-time violation to
  `eventStore.uniqueConstraintViolation`, and no handler retry is added (a
  lost name race is a 409 the client resolves by renaming, not a transient
  to replay — unlike D5's link race, there is no deterministic re-resolution).
- `CompetitionEventJsonTests`-style round-trips for all five events
  (`PilotGroupCreated`'s `Members` list and `Owner` serialise as nested
  `{"value":"…"}` `PersonId`s — assert the shape, consistent with
  `CompetitorRegistered`'s precedent; no flattening converter, a log-wide
  decision if ever).

**Verify:** store-backed tests in `tests/Soarscore.Infrastructure.Tests`,
written once against `IStoreFixture` so the same suite runs unchanged on both
backends (one `dotnet test`; the BDD acceptance suite selects its store per
run via `SOARSCORE_TEST_STORE` in `AcceptanceFixture` — name the mechanism,
don't hand-wave "both stores"): create-with-members round-trip; exact-ordinal
collation theory — `"NZ Pilots"` vs `"nz pilots"` coexist under one owner
(case differs, so no violation on either backend's index) while an exact
duplicate second create → `eventStore.uniqueConstraintViolation` on **both**
backends (PostgreSQL `Trait("Category", "Storage")` real-DB run *and* the
Fisher/SQLite temp-file fast-loop run — the arbiter survives the real append
path on each, not just the fake); delete removes the row on both backends
(the explicit-delete arms above, not the fold); drop-and-replay lands
identical (LADR-0001 §4.10). WI-8's name-reuse assertion is gated on this
proof passing on both backends first.

### WI-7 — Api endpoints, policy table, composition

Through `MapCommand`/`MapQuery` only — verbs, never nouns; GET/POST only
(the route-shape test enforces):

- `POST /create-pilot-group`, `/rename-pilot-group`,
  `/add-pilot-group-member`, `/remove-pilot-group-member`,
  `/delete-pilot-group`;
- `GET /pilot-groups` → `FindMyPilotGroups` (the picker list — owner
  implicit, nothing to spoof); `GET /pilot-group?id=…` → `GetPilotGroup`.
- `Composition.cs`: five handler + two query-handler registrations beside
  the existing blocks; `CommandPolicyTable.cs`: the five commands →
  `OrganiserPolicy` (setup/master-data authority, the `RegisterPerson`
  manual-pre-registration precedent), the two queries → `AuthenticatedPolicy`
  (private-by-construction through the owner filter/check, the `WhoAmI`
  precedent — *not* organiser-only, because the pipeline row only demands
  authentication while the owner check already restricts each caller to their
  own rows).
- `StatusCodeFor` gains exactly three rows — every other new code lands in an
  existing row with no file change:
  - `pilotGroup.nameTaken` → 409 (the `person.roleAlreadyHeld` precedent,
    `EndpointRouteBuilderExtensions.cs:163`);
  - `pilotGroup.memberAlreadyPresent` → 409 (same precedent: a set-membership
    already held);
  - `pilotGroup.notFound` → 404 via the existing `.notFound` suffix row
    (`:125`, no change);
  - `pilotGroup.memberNotFound` → 404 via its own explicit row — the suffix
    row does **not** catch it (it requires the literal `.notFound` boundary;
    verified against `StatusCodeFor`), so without the row it would 400;
  - `pilotGroup.unknownPerson` → 400 default — the
    `registerCompetitor.personNotFound` precedent, which likewise carries no
    dotted suffix and 400s;
  - `pilotGroup.name.blank`, `pilotGroup.members.duplicate`,
    `pilotGroup.deleted`, `pilotGroup.alreadyDeleted`,
    `pilotGroup.ownerMissing` → 400 default (no suffix, no row);
  - `auth.notAuthenticated` → 401 and `auth.forbidden` → 403 already exist;
    `eventStore.uniqueConstraintViolation` → 409 already exists. No new 500
    row (`auth.policyMissing` stays unreachable via the totality test).
- The architecture totality test (every mapped message keyed in the table)
  gains the seven rows — it fails the build otherwise, which is the point.

**Verify:** route-shape + handler-registration + policy-totality tests green;
`none`-mode boot unchanged (no pipeline registered, no policy row consulted —
new routes mapped like all others, open under `none`).

### WI-8 — End-to-end verification and BDD acceptance

Manual pass against a running API + PostgreSQL, in order: register three
people → `POST /create-pilot-group` naming two → `GET /pilot-groups` lists
exactly one group with two members → second group with the same name →
`pilotGroup.nameTaken` → `POST /add-pilot-group-member` with a bogus id →
`pilotGroup.unknownPerson` → duplicate add → `memberAlreadyPresent` →
remove absent → `memberNotFound` → delete → `GET /pilot-group?id=` →
`pilotGroup.notFound`, and the name becomes reusable (deleted names free the
index row — assert it, but only once WI-6's both-backend explicit-delete proof
is green; the reuse boundary is the arbiter, not the fold).

BDD (`tests/Soarscore.Acceptance.Tests`, new `PilotGroups.feature`, real HTTP
surface, run once per store selected by `SOARSCORE_TEST_STORE` — the
`AcceptanceFixture` mechanism, same as every other feature, not a bespoke
dual-run): the organiser creates an "NZ pilots" group,
adds members, and builds a competition field *from* it — issuing the existing
`POST /register-competitor` once per chosen member — then `GET /competition`
shows exactly those persons, numbered, **and the test asserts the competition
payload contains no group reference** (the engine-agnostic pin). A second
persona's `GET /pilot-groups` shows none of the first's groups (owner
isolation over HTTP). Runs in `mock` mode (the auth story WI-10 precedent —
the shipped enforcement path); no capture-path step appears anywhere in the
feature (NFR-4 holds by absence).

### WI-9 — Housekeeping and completion

- Candidate follow-on backlog stubs per house-keeping rule 6 (create the
  files here, do not widen this plan): bulk register-from-group (client pain
  only if witnessed), shared/club-visible groups (ownership-model change,
  needs its own trust-model check), group use in self-service entry (D7's
  story may consume groups as its selection surface).
- `tech-debt.md`: the name-taken pre-read's race tolerance (resolved by the
  unique index, documented — the last-organiser-guard entry's shape); the
  `IPeopleQuery.FindPilotGroupsByOwnerAsync` method-append ripple
  (compile-time, noted); the explicit-delete shim arms on both backends (WI-6,
  noted alongside whichever projection next needs a null-fold deletion).
- `deferred-decisions.md`: bulk registration refused *for now* with the
  single-command-per-person reasoning, so a later thread reopens it
  deliberately.
- Reconcile both inventories; the lane move (`git mv` to `in-progress/` to
  start, `completed/` to finish) *is* the status change with the `**Status:**`
  header updated in the same commit.

---

## Dependency order

```
G0 ── glossary + diagram approval, no code (blocks WI-1)
G0′ ── read-model siting decision, no code (blocks WI-4, WI-6)
WI-1 ── first (aggregate + decides)
WI-2 ─┐ needs WI-1 (domain property)
WI-3 ─┘ needs WI-1 (decides) + WI-4 (FindPilotGroupsByOwnerAsync port signature);
       parallelisable with WI-2 once WI-4's signature is fixed
WI-4 ── needs WI-1 (projection over WI-1 events) + G0′ (siting); parallelisable with WI-2
WI-5 ── needs WI-3, WI-4
WI-6 ── needs WI-1 (event types), WI-4 (projection + G0′ siting); parallelisable with WI-3/WI-5
WI-7 ── needs WI-3, WI-4 (routes over handlers/queries)
WI-8 ── needs WI-6, WI-7, last
WI-9 ── needs WI-8
```

`FisherConfig`/`MartenConfig` symmetry is verified by running WI-6's suite on
both stores — a backend Soarscore claims to support is one that passes the
whole suite unchanged (CLAUDE.md repository map).

## What this unlocks

Competition setup stops re-paying the register-search cost on every event:
create the group once, pick from it forever. The downstream consumers stay
exactly as they are — `RegisterCompetitor` person-by-person, the draw from
the field, capture ungated — which is why this thread is cheap and safe to
take early. The shapes it deliberately leaves for later (bulk registration,
shared groups, self-service entry surfaces) each have a named stub in WI-9
rather than a half-built hook here.
