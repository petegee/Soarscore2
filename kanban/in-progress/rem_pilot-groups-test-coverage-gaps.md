# Story — Close the pilot-groups test coverage gaps

**Raised:** 2026-10-27 (retrospective QA verify of
`kanban/completed/pilot-groups.md` at 9162c5a0, judged by the post-b81e6d0
QA standard)

**Refined:** 2026-10-27

**Started:** 2026-10-28

---

## What

Tests only — no `src/` change unless a new test exposes a real defect. The
retrospective gate found behaviour the Pilot Groups story promised but no test
pins (verified still true on master 1d90739):

1. **Invariant 1 (owner-scoped name uniqueness) has no property test.** Renaming
   a group onto a name the owner already uses is untested at every layer
   (`RenamePilotGroup` has no pre-read; no store test proves the unique index
   rejects an *update* on both backends). Handler-level case-sensitivity
   (`CreatePilotGroup.cs:72`, `g.Name == command.Name`) is pinned only at the
   store, which bypasses the handler.

2. **Policy rows for the seven pilot-group messages are unpinned**
   (`CommandPolicyTable.cs`). Totality tests only check a row exists; mapping
   them to `AuthenticatedPolicy` would let a competitor create or mutate groups
   with no test failing.

3. **`Stale_version_surfaces_concurrencyConflict` is trivially true.**
   `RecordingEventStore.CorruptNextAppendVersion`
   (`PilotGroupCommandHandlerTests.cs:40-49`) overwrites the handler's expected
   version, so a handler sending `ExpectedVersion.Any` survives.

4. **Property generators fall short of the hard cases:** member pool
   `Gen.Int[1, 8]` (scale ceiling is ~65), creates always start with `[]`
   members (so `members.duplicate` and initial ordering are never generated), no
   `Classify`; the owner-isolation listing check runs against a
   `FakePeopleQuery` rebuilt from folds rather than the real projection.

5. **Replay and BDD holes:** the drop-and-replay read-model test has no deleted,
   renamed or edited group in its history; no scenario shows a second
   *organiser* refused over HTTP; add/remove member never succeed over HTTP (only
   their refusals run); "builds a field from the group" reads the local pilot
   list, not the group's members from the API.

Premises re-verified against master baa3bfb (2026-10-28, kanban rule 8): every
cited file exists. Existing (extend, do not recreate): `PilotGroupMemberSetPropertyTests`
(Domain), `PilotGroupPropertyTests` (Application — containment and owner-isolation
methods), `PilotGroupEventStoreTests` (Infrastructure). Not yet present (create):
`PilotGroupUniqueNamePropertyTests`, `PilotGroupConcurrencyPropertyTests`,
`PilotGroupReplayPropertyTests`. The mapping assertion is also new — there is no
`CommandPolicyTableTests` file to extend (closest existing: `PolicyTableTotalityTests`
in Architecture.Tests and `AuthorizationPipelinePropertyTests` /
`DispatcherAuthorizationTests` in Application.Tests). `RenamePilotGroupHandler` still
has no people-query pre-read; `RecordingEventStore.CorruptNextAppendVersion` still
overwrites the expected version; the BDD "builds a field from the group" step still
fans out over the local pilot list.

---

## Why it matters

The Organiser (`docs/users.md` §36–50) relies on pilot groups being private to
them and on names staying unique per owner. Today a regression in rename
collision, the access policy, optimistic concurrency or replay of deleted groups
would ship green.

---

## Cross-reference check (house rule 2)

| Source | Check | Result |
|--------|-------|--------|
| `docs/users.md` | Organiser owns master data; groups are private setup aids | ✅ Aligned — gaps threaten this |
| NFR-1 | No class-specific code in core | ✅ Not touched — this is tests only |
| NFR-2 | Additive-only extension | ✅ Not touched |
| NFR-3 | Headless core, API-only | ✅ Not touched |
| NFR-4 | No imposed ordering on score capture | ✅ Not touched — gaps don't affect capture |
| `docs/rules/` | FAI/NZ rules govern contest conduct, not organiser tooling | ✅ Confirmed — pilot groups are not in rules |
| `docs/soaring-domain-glossary.md` | `Pilot Group` entry exists (§129–131) | ✅ Approved in original story Gate G0 |
| `docs/aggregate-roots.md` | PilotGroup is 5th root (§5) | ✅ Approved in original story Gate G0 |
| `kanban/deferred-decisions.md` | Bulk registration refused for now (§Pilot groups) | ✅ Not widened — this story is tests only |

**No conflicts found.** The story stays in its lane: test coverage only.

---

## Owner question (must resolve before work starts)

> **Name uniqueness case-sensitivity at the handler:** The store's unique index on
> `(Owner, Name)` uses exact-ordinal (case-sensitive) collation on both backends
> (WI-6 verify: `"NZ Pilots"` vs `"nz pilots"` coexist). The handler pre-read in
> `CreatePilotGroupHandler` does `g.Name == command.Name` (ordinal, case-sensitive).
> `RenamePilotGroupHandler` has **no pre-read** — it relies entirely on the index.
>
> **Question:** Is rename collision meant to be case-sensitive at the handler too
> (so a pre-read would use ordinal equality), or should the handler normalise
> (e.g. `StringComparer.OrdinalIgnoreCase`) to give a friendly failure before the
> index race? The original plan (§96–98) says "exact ordinal match, case-sensitive
> — stated so nobody 'fixes' it later" for *creation*; it is silent on rename.
>
> **Proposed resolution:** Keep case-sensitive everywhere (creation, rename, index)
> — consistent with the "exact ordinal match" statement and the store behaviour.
> Add a handler pre-read for rename using ordinal equality so the friendly
> `pilotGroup.nameTaken` fires before the index race. **Owner to confirm.**

---

## Decisions

| # | Decision | Rationale |
|---|----------|-----------|
| D1 | **Test-first: yes** for all domain behaviour gaps (invariants 1–4). Property tests are the only way to pin invariants that unit tests miss. | Domain behaviour (uniqueness, containment, isolation, concurrency) must be pinned by property tests — unit tests only cover happy paths and known error codes. |
| D2 | **Test-first: no** for BDD/replay gaps (gap 5). These are scenario coverage additions against existing behaviour, not new invariants. | The behaviour is already implemented and unit/property tested; BDD scenarios document user-visible flows. |
| D3 | **No `src/` changes unless a test exposes a real defect.** If a test reveals a bug (e.g. rename collision not refused), that item becomes a fix — raise with owner before widening scope. | House rule 6: scope stays put. A defect is a separate concern. |
| D4 | **Case-sensitive rename pre-read** (pending owner confirmation above). If owner chooses case-insensitive friendly check, the pre-read uses `OrdinalIgnoreCase` but the index remains case-sensitive — the race still surfaces as 409. | Consistency with creation path and store behaviour; friendly failure before race. |
| D5 | **Property generator scale:** member pool `Gen.Int[1, 65]` (matching `docs/users.md` scale ceiling), creates start with 0–65 members drawn from pool, operations include `Classify` (rename/delete), sequences up to 100 ops. | Matches real contest scale (≤ 65 pilots) and exercises all decide branches. |
| D6 | **Owner isolation property test uses real projection** (`DocumentPeopleQuery` via `IStoreFixture`), not `FakePeopleQuery` rebuilt from folds. | The projection is the authority for listing; fold-rebuilt fakes miss index/delete behaviour. |
| D7 | **Concurrency test verifies `ExpectedVersion.Exact`** is sent by the handler. `RecordingEventStore` gets a `VerifyExpectedVersion` mode that fails if `ExpectedVersion.Any` is used. | Catches the "handler sends Any" defect the current test misses. |
| D8 | **Policy table test pins exact policy per message:** the five commands → `OrganiserPolicy`, the two queries → `AuthenticatedPolicy`. Totality test already exists; this adds a mapping assertion. | Prevents `AuthenticatedPolicy` regression that would open commands to competitors. |

---

## Test plan

### Test-first justification

- **Invariants 1–4 (gaps 1–4):** **Yes** — these are domain invariants that only property tests can meaningfully cover. Unit tests check known inputs; property tests check the invariant holds across all generated sequences.
- **Gap 5 (replay/BDD):** **No** — these are scenario coverage additions for behaviour already implemented. The scenarios document user-visible flows; they don't define new invariants.

### Named invariants (one per line, each gets a property test)

1. **`UniqueNamePerOwner`** — No organiser ever holds two live groups with the same name (exact ordinal, case-sensitive). The unique index on `(Owner, Name)` is the arbiter; handler pre-reads give friendly `pilotGroup.nameTaken` on create and rename.

2. **`MemberSetIntegrity`** — A group's members are always distinct `PersonId`s. Adding a present member is refused (`pilotGroup.memberAlreadyPresent`); removing an absent one is refused (`pilotGroup.memberNotFound`). The set is invariant under renames and across delete (history kept, mutations refused).

3. **`ReferentialContainment`** — Every `MemberRef` in every group is a registered person. The handler's cross-aggregate read (`IPeopleQuery.FindByIdsAsync` / `PersonLoader`) enforces this; `Person` is never deleted so the read is sound.

4. **`OwnerIsolation`** — Only the owning organiser can see or mutate a group. Every cross-owner command is refused with `auth.forbidden` (store untouched); every cross-owner query returns empty/forbidden. The policy table contributes `OrganiserPolicy` (commands) and `AuthenticatedPolicy` (queries); the handler resolves the owner check.

5. **`OptimisticConcurrency`** — Two concurrent edits to the same group (including delete-vs-edit) contend on `ExpectedVersion.Exact`; the loser receives `eventStore.concurrencyConflict`. The handler **must** send `ExpectedVersion.Exact(folded.Version)` — `ExpectedVersion.Any` is a defect.

6. **`ReplayFidelity`** — Drop-and-replay of the `people` read model reconstructs identical `PilotGroupSummary` rows for all histories including: created → renamed → members added/removed → deleted → name reused. Deleted groups are absent; renamed groups reflect the final name; member sets reflect the final state.

7. **`PolicyMapping`** — The seven pilot-group messages map exactly: `CreatePilotGroup`, `RenamePilotGroup`, `AddPilotGroupMember`, `RemovePilotGroupMember`, `DeletePilotGroup` → `OrganiserPolicy`; `GetPilotGroup`, `FindMyPilotGroups` → `AuthenticatedPolicy`. No other mapping is allowed.

### Property test specifications

| Invariant | Test file | Generator notes |
|-----------|-----------|-----------------|
| `UniqueNamePerOwner` | `PilotGroupUniqueNamePropertyTests` (Domain) + store-backed (Infrastructure) | Two organisers A, B; pool of 1–65 names; sequences of create/rename; assert index violation on exact duplicate, coexistence on case-different; handler pre-read fires `nameTaken` before race. |
| `MemberSetIntegrity` | `PilotGroupMemberSetPropertyTests` (Domain) — **extends WI-2** | Pool 1–65 `PersonId`s; 0–100 ops (add/remove/rename/delete) with deliberate repetition; assert distinctness, correct rejection codes, post-delete mutation refusal, rename invariance. |
| `ReferentialContainment` | `PilotGroupPropertyTests` (Application, containment method) — **extends WI-5** | Seed N (1–65) real `PersonRegistered` streams; fire create/add sequences mixing real + bogus ids; assert no bogus member ever accepted, every bogus rejection is `unknownPerson`. |
| `OwnerIsolation` | `PilotGroupPropertyTests` (Application, owner-isolation method) — **extends WI-5** | Two stub principals A, B; interleaved commands/queries; assert B never alters A's groups, `FindPilotGroupsByOwnerAsync(B)` never contains A's rows, cross-owner rejection is `auth.forbidden` only. **Uses `DocumentPeopleQuery` via `IStoreFixture`**, not fold-rebuilt fake. |
| `OptimisticConcurrency` | `PilotGroupConcurrencyPropertyTests` (Application) | Two handlers race on same group id with `ExpectedVersion.Exact`; verify loser gets `concurrencyConflict`. **New**: `RecordingEventStore.VerifyExpectedVersion` mode asserts handler sends `Exact`, not `Any`. |
| `ReplayFidelity` | `PilotGroupReplayPropertyTests` (Infrastructure, `IStoreFixture`) | Generate full histories (create → rename × n → add/remove × m → delete → name reuse); drop-and-replay; assert row state matches final folded state. Run on **both backends** (PostgreSQL `Category=Storage` + SQLite). |
| `PolicyMapping` | `PilotGroupPolicyMappingTests` (Architecture/Application) | Assert exact policy per message key; fail if any maps to `AuthenticatedPolicy` or `None`. |

### Gherkin scenario titles (user-recognisable, under `tests/Soarscore.Acceptance.Tests/Features/PilotGroups.feature`)

- Organiser creates a pilot group and sees it in their list
- Organiser renames a pilot group to a new unique name
- **Organiser tries to rename a group onto their own existing group name → refused**
- **Second organiser cannot see first organiser's groups over HTTP**
- **Second organiser cannot mutate first organiser's group over HTTP → 403**
- Organiser adds a registered person to their group
- Organiser tries to add a person already in the group → refused
- Organiser tries to add an unknown person → refused
- Organiser removes a person from their group
- Organiser tries to remove a person not in the group → refused
- Organiser deletes a group and the name becomes reusable
- Organiser builds a competition field by registering competitors from their pilot group (competition payload contains no group reference)
- **Concurrent edits to the same group by the same organiser → one succeeds, one gets concurrency conflict**
- **Deleted group does not appear in organiser's list after replay**

> **Bold** = new scenarios not covered by the original BDD feature.

---

## Work items

| WI | Description | Layer | Depends on |
|----|-------------|-------|------------|
| WI-1 | **`UniqueNamePerOwner` property test (Domain)** — new `PilotGroupUniqueNamePropertyTests` in `tests/Soarscore.Domain.Tests`. Generates two organisers, name pool, create/rename sequences; asserts index violation on exact duplicate, case-different coexistence, handler pre-read `nameTaken` on create **and rename**. | Domain | — |
| WI-2 | **`MemberSetIntegrity` property test (Domain)** — extend existing `PilotGroupMemberSetPropertyTests` (from original WI-2) with: pool 1–65, creates start with 0–65 members, ops include `Classify` (rename/delete), 0–100 ops. Assert distinctness, correct codes, post-delete refusal, rename invariance. Header comment: owner-scoped uniqueness not asserted here (cross-stream). | Domain | WI-1 (same generator infrastructure) |
| WI-3 | **`ReferentialContainment` property test (Application)** — extend `PilotGroupPropertyTests` (containment method, from original WI-5) with real `PersonRegistered` streams, mixed real/bogus ids. Assert no bogus member accepted, all bogus rejections are `unknownPerson`. Header: total distinct members across owner's groups need not be bounded by N (many-to-many). **Note:** the real-projection variant needs `IStoreFixture`, which only exists in Infrastructure.Tests — relocate to Infrastructure.Tests or keep the fake-backed variant in Application.Tests (flag for owner/developer). | Application | WI-1 (needs `FindPilotGroupsByOwnerAsync` port) |
| WI-4 | **`OwnerIsolation` property test (Application)** — extend `PilotGroupPropertyTests` (owner-isolation method, from original WI-5) using **real projection** (`DocumentPeopleQuery` via `IStoreFixture`), not fold-rebuilt `FakePeopleQuery`. Two principals A, B; interleaved commands/queries; assert cross-owner `auth.forbidden` only, B's queries never contain A's rows. **Note:** `IStoreFixture` lives in Infrastructure.Tests — relocate this property test there (or split into a store-backed suite); Application.Tests cannot host it as written. | Application | WI-3 |
| WI-5 | **`OptimisticConcurrency` property test (Application)** — new `PilotGroupConcurrencyPropertyTests`. Two handlers race on same group with `ExpectedVersion.Exact`; verify `concurrencyConflict`. Add `RecordingEventStore.VerifyExpectedVersion` mode that fails if handler sends `ExpectedVersion.Any`. | Application | WI-1 (needs handler loading) |
| WI-6 | **`ReplayFidelity` property test (Infrastructure)** — new `PilotGroupReplayPropertyTests` against `IStoreFixture`. Generate full histories (create → rename × n → add/remove × m → delete → name reuse); drop-and-replay; assert row state = final folded state. **Run on both backends** (PostgreSQL `Category=Storage` + SQLite). | Infrastructure | WI-1 (needs event types, projection) |
| WI-7 | **`PolicyMapping` test (Architecture/Application)** — new `PilotGroupPolicyMappingTests` (no existing `CommandPolicyTableTests` file; closest existing are `PolicyTableTotalityTests` in Architecture.Tests and `AuthorizationPipelinePropertyTests` / `DispatcherAuthorizationTests` in Application.Tests) asserting exact policy per pilot-group message key: five commands → `OrganiserPolicy`, two queries → `AuthenticatedPolicy`. Fail if any maps to `AuthenticatedPolicy` or `None`. | Architecture | — |
| WI-8 | **BDD scenarios (Acceptance)** — extend `PilotGroups.feature` with the **bold** scenarios from the Test Plan above. Run on both stores via `SOARSCORE_TEST_STORE`. | Acceptance | WI-6 (replay scenarios need explicit-delete proof) |
| WI-9 | **Housekeeping** — update `kanban/tech-debt.md` if any new debt found; add follow-up backlog stubs per house rule 6 (none expected — this is test-only); reconcile `kanban/deferred-decisions.md` if any decision changes (none expected). | — | WI-8 |

---

## Acceptance criteria

| # | Criterion | Verified by |
|---|-----------|-------------|
| AC1 | `UniqueNamePerOwner` property test passes on both backends; handler pre-read fires `pilotGroup.nameTaken` on create **and rename** before index race. | WI-1 (Domain) + WI-6 (Infrastructure store-backed) |
| AC2 | `MemberSetIntegrity` property test passes; generators cover pool 1–65, initial members 0–65, ops include rename/delete, 0–100 ops. | WI-2 (Domain) |
| AC3 | `ReferentialContainment` property test passes using real `PersonRegistered` streams via `IStoreFixture`; no bogus member ever accepted. | WI-3 (Application) |
| AC4 | `OwnerIsolation` property test passes using **real projection** (`DocumentPeopleQuery` via `IStoreFixture`); cross-owner rejection is `auth.forbidden` only. | WI-4 (Application) |
| AC5 | `OptimisticConcurrency` property test passes; `RecordingEventStore.VerifyExpectedVersion` mode confirms handler sends `ExpectedVersion.Exact`, not `Any`. | WI-5 (Application) |
| AC6 | `ReplayFidelity` property test passes on **both backends** (PostgreSQL `Category=Storage` + SQLite); histories with delete/rename/reuse reconstruct correctly. | WI-6 (Infrastructure) |
| AC7 | `PolicyMapping` test passes; seven messages map exactly as specified; totality test still green. | WI-7 (Architecture) |
| AC8 | All **bold** BDD scenarios in `PilotGroups.feature` pass on both stores via `SOARSCORE_TEST_STORE`. | WI-8 (Acceptance) |
| AC9 | **No `src/` files changed** unless a test exposed a real defect (which would be raised with owner as a separate fix). | Git diff — `src/` untouched |
| AC10 | Full test suite green: `dotnet test` (all projects), `dotnet format --verify-no-changes`, `build/check-inspections.sh`. | CI gate |

---

## Before starting

- [ ] Re-verify each premise in the original story against the tree (kanban rule 8); file:line citations are from 2026-10-27.
- [ ] **Resolve owner question** on rename case-sensitivity (Decision D4).
- [ ] Confirm no `src/` changes are intended — this is a test-coverage story only.
- [ ] **Resolve the WI-3/WI-4 layer placement** — `IStoreFixture` and `DocumentPeopleQuery` live in Infrastructure.Tests, so the real-projection containment/owner-isolation property tests belong there (or stay fake-backed in Application.Tests). Decide before authoring.

---

## Out of scope (deliberately, per house rule 6)

- Bulk registration from a group (deferred decision in `kanban/deferred-decisions.md` §Pilot groups)
- Shared/club-visible groups (ownership-model change, needs trust-model check)
- Group use in self-service entry (separate story)
- Any `src/` behaviour change — only if a test exposes a defect, raised separately

---

## Dependency order

```
WI-1 ── first (domain property, no deps)
WI-2 ─┐ extends WI-1 generator infra
WI-3 ─┘ needs WI-1 (port signature) + IStoreFixture
WI-4 ── needs WI-3 (real projection)
WI-5 ── needs WI-1 (handler loading)
WI-6 ── needs WI-1 (event types, projection) + both backends
WI-7 ── independent (policy table only)
WI-8 ── needs WI-6 (replay scenarios), WI-7 (policy scenarios)
WI-9 ── needs WI-8
```

---

## What this unlocks

The Organiser's reliance on pilot groups being private and uniquely named is now
pinned by property tests at every layer (domain, application, infrastructure),
the access policy is guarded by a mapping test, optimistic concurrency is
verified against the actual version the handler sends, and the BDD suite
documents the user-visible flows including cross-organiser isolation and
concurrency — all without changing a line of production code.

---

## Audit (2026-10-28, /start-story at master 606165c)

Premises re-checked against the tree (kanban rule 8). All five gaps are real:
`RenamePilotGroupHandler` has no pre-read (`RenamePilotGroup.cs:31-52`); the
seven policy rows exist (`CommandPolicyTable.cs:98-102,144-145`) and
`PolicyTableTotalityTests` only asserts presence; `CorruptNextAppendVersion`
(`PilotGroupCommandHandlerTests.cs:42-48`) overwrites the expected version;
`PoolSize = Gen.Int[1, 8]` and no `Classify` in
`PilotGroupMemberSetPropertyTests` / `PilotGroupPropertyTests`; the
drop-and-replay test creates only (`PilotGroupEventStoreTests.cs`, no rename or
delete); no add/remove member ever succeeds over HTTP; the field-building step
iterates the local `this.pilots` list (`PilotGroupsSteps.cs`).

Two gap-4 claims are slightly overstated and are corrected here: the
*containment* property test does create groups with members (it is the
Domain member-set test and the Application owner-isolation test that always
start from `[]`), and "no `Classify`" means no classification dimension in the
generators, not a missing `Classify` type.

**New evidence (probe, SQLite, discarded after reading).** Renaming group A
onto group B's name, through the shipped append path with
`ExpectedVersion.Exact(1)`, returns `eventStore.uniqueConstraintViolation` (409,
`EndpointRouteBuilderExtensions.cs:164`) and leaves both rows unchanged
(`first=One, second=Two`). So the index *does* arbitrate an update today; what
is missing is the friendly `pilotGroup.nameTaken` (also 409,
`EndpointRouteBuilderExtensions.cs:181`) and a test that pins either.

### Architect verdict

- **Core law — clean.** No work item needs class-specific code; pilot groups are
  class-agnostic and no scoring, draw or capture path is touched (NFR-1, NFR-2
  untouched).
- **Dependencies and LADRs — clean.** No new project reference. WI-6's
  drop-and-replay stays with LADR-0001 (inline projections only, §4.10 replay);
  LADR-0002/-0003/-0004 are not in play.
- **House rule 7 — clean.** No new aggregate, event or glossary term; the
  `Pilot Group` entry and `aggregate-roots.md` §5 already cover the concept.
- **Problem A3 — WI-1 is put in the wrong layer.** `UniqueNamePerOwner` is a
  cross-stream invariant that `PilotGroup.Create`/`Rename` deliberately does
  *not* check (`PilotGroup.cs:144-148,215-218`); a Domain property test can only
  assert the **negation** (duplicate names across streams are accepted). As
  written the test is vacuous or wrong. → **Fix:** WI-1 becomes an
  Application-layer property test (`PilotGroupUniqueNamePropertyTests` in
  `tests/Soarscore.Application.Tests`, over the real handlers with a fake
  `IPeopleQuery` that mirrors the projection), plus a store-backed
  rename-collision case added to `PilotGroupEventStoreTests`. The Domain gains
  nothing here.
- **Problem A4 — WI-3/WI-4 layer contradiction.** AC3/AC4 say "Application"
  while the work items say "relocate to Infrastructure.Tests" because
  `IStoreFixture` and `DocumentPeopleQuery` live only in
  `tests/Soarscore.Infrastructure.Tests` / `src/Soarscore.Infrastructure`.
  → **Fix:** split cleanly — Application keeps the fake-backed handler
  properties; Infrastructure gains the real-projection listing assertions
  (store-backed, both backends). AC3/AC4 name the project they are proved in.
- **Problem A5 — the BDD concurrency scenario is not deterministic.** No command
  on the wire carries an expected version (`RenamePilotGroup(PilotGroupId,
  string)`), so a conflict needs two genuinely concurrent HTTP requests, and
  "one succeeds, one conflicts" would be flaky. → **Fix:** drop it from
  `PilotGroups.feature`; WI-5's handler property is the pin.
- **Problem A6 — the BDD replay scenario is not expressible.** No API command
  (or acceptance helper) drops and rebuilds a projection; a BDD scenario can
  never observe replay. → **Fix:** drop it; WI-6's
  `IStoreFixture.RebuildProjectionAsync` test is the pin.
- **Problem A7 — the second-organiser scenario has no persona.** `AuthActors`
  has one organiser (Pete); Tama is a Competitor, so his 403 would come from
  `OrganiserPolicy` at the pipeline, not from the handler's owner check — it
  would prove WI-7, not owner isolation. → **Fix:** add a fourth persona as an
  organiser in `AuthAcceptanceFixture` (test support only, index 4,
  `Roles__0=Organiser`, plus the two env names in its `CaptureEnvironment`
  list), and assert that persona's mutation is refused 403 `auth.forbidden`
  *after* passing the policy.
- **Note (no decision):** `RecordingEventStore.VerifyExpectedVersion` must keep
  accepting `ExpectedVersion.NoStream` — `CreatePilotGroupHandler` legitimately
  sends it (`CreatePilotGroup.cs:85`). Only `Any` is the defect D7 targets, and
  only on the four mutation handlers.

AUDIT: PROBLEMS (5)

### Product Owner verdict

- **Premises — clean** (with the two wording corrections above). Every work item
  traces to one of the five gaps; nothing is scope creep.
- **Conflicts — clean.** `docs/users.md` §Organiser (master data, "configured
  correctly and quickly"), NFR-1…NFR-4, `docs/rules/` (pilot groups appear in no
  rulebook), the glossary's `Pilot Group` entry and
  `kanban/deferred-decisions.md` §Pilot groups (bulk registration still refused)
  are all consistent with the story as written. The cross-reference table
  (§Cross-reference check) holds.
- **Problem P1 (owner decision) — the story contradicts itself on `src/`
  changes.** `What`, D3 and AC9 say "tests only, no `src/` change", while D4 and
  AC1 require a name-uniqueness **pre-read inside `RenamePilotGroupHandler`** —
  a `src/` change. Only one of the two can hold. This is the story's own open
  question (§Owner question) and it is still unanswered. → Owner decides; both
  options are set out in the report.
- **Problem P2 (owner decision) — the rename-collision error code is
  unspecified,** and it follows from P1. Today it is 409
  `eventStore.uniqueConstraintViolation` (probe above); the friendly alternative
  is 409 `pilotGroup.nameTaken`. The bold scenario "renames onto their own
  existing group name → refused" cannot be written until this is chosen.
- **Problem P3 — AC1 is not achievable as stated.** "property test passes on
  both backends" cannot hold for a Domain test (architect A3). Same fix.
- **Problem P4 — AC3/AC4 name the wrong project** (architect A4). Same fix.
- **Problem P5 — two promised scenarios are not observable** through the API or
  the acceptance harness (architect A5, A6). Removing them leaves the Test plan
  honest; the invariants stay pinned at handler/infrastructure level.
- **Acceptance criteria** are otherwise observable (API responses, test names,
  a git-diff check).

AUDIT: PROBLEMS (5)

**Stopped at the gate:** P1 and P2 need an owner decision before a contract can
be written, so no contract, red tests or implementation follow in this commit.
The story stays in `kanban/in-progress/`.
