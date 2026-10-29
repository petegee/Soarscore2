# Story — Close the pilot-groups test coverage gaps

**Raised:** 2026-10-27 (retrospective QA verify of
`kanban/completed/pilot-groups.md` at 9162c5a0, judged by the post-b81e6d0
QA standard)

**Refined:** 2026-10-27

**Started:** 2026-10-28

**Red commit:** 303c74f (2026-10-30)

---

## What

Tests only — **no `src/` change at all** (owner decision, 2026-10-28, Option A;
see §Owner decision). The retrospective gate found behaviour the Pilot Groups
story promised but no test pins (verified still true on master 1d90739):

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

## Owner decision (2026-10-28) — Option A: the story stays test-only

> **Question:** should `RenamePilotGroupHandler` gain a name-uniqueness pre-read
> so a rename collision fails with the friendly `pilotGroup.nameTaken`, as
> create does?
>
> **Decision: no.** Rename collision keeps returning **409
> `eventStore.uniqueConstraintViolation`** — the index is the arbiter and it
> already refuses the update (probe evidence in §Audit). The story adds no
> `src/` change; AC1/AC9 are rewritten to the test-only form, and the rename
> scenario pins the store's code, not a friendly one.
>
> **Case-sensitivity:** unchanged and confirmed — exact ordinal, case-sensitive
> everywhere (create pre-read, rename, index). `"NZ Pilots"` and `"nz pilots"`
> remain two different names, pinned by test.
>
> **Why:** the invariant that matters is "no organiser holds two live groups
> with the same name", not which 409 the client sees; every client resolves both
> by renaming. Option B would have bought a nicer code for a `src/` change and a
> race window that still falls through to the store's code.

The other audit findings are resolved mechanically in the sections below: WI-1
and WI-6 leave Domain for the layers that can observe them (the uniqueness
index lives in a store, not an aggregate), the WI-3/WI-4 layer split is fixed,
and the two BDD scenarios that cannot be expressed on the wire are dropped in
favour of store-backed proofs.

---

## Decisions

| # | Decision | Rationale |
|---|----------|-----------|
| D1 | **Test-first: yes** for the invariants (1–6). They are pinned by property tests at the layer that can observe them — Application for handler-composed behaviour, Infrastructure for store/index/projection behaviour, Architecture for the policy table. | Domain behaviour (uniqueness, containment, isolation, concurrency) must be pinned by property tests — unit tests only cover happy paths and known error codes. |
| D2 | **Test-first: no** for the BDD additions (gap 5). These are scenario coverage additions against existing behaviour, not new invariants. | The behaviour is already implemented and property tested; BDD scenarios document user-visible flows. |
| D3 | **No `src/` changes.** (Was "unless a test exposes a real defect"; owner decision 2026-10-28 removes the exception — a defect found now becomes its own backlog story, not a widening of this one.) | House rule 6: scope stays put. Option A keeps the story test-only. |
| D4 | **Rename collision stays un-friendly and untouched:** no pre-read in `RenamePilotGroupHandler`; the `(Owner, Name)` index refuses a rename onto a taken name as 409 `eventStore.uniqueConstraintViolation`, and the tests pin exactly that code. Case-sensitive (exact ordinal) everywhere, as create and the index already are. | Owner decision 2026-10-28, Option A. The index already arbitrates the update (probe: `success=False code=eventStore.uniqueConstraintViolation`, both rows unchanged). |
| D5 | **Property generator scale:** member pool `Gen.Int[1, 65]` (matching `docs/users.md` scale ceiling), create-time member arrays 0–65 drawn from the pool, operations include rename/delete (`Classify`-labelled), sequences up to 100 ops. Store-backed properties use a small iteration count (each sample is a real append + replay round trip). | Matches real contest scale (≤ 65 pilots) and exercises every decide branch, while keeping the store suite's runtime bounded. |
| D6 | **Owner isolation is proved in two places, each where the authority lives:** Application.Tests proves every cross-owner *command* is refused `auth.forbidden` (fake-backed, many samples); Infrastructure.Tests proves the *listing* through the real projection (`DocumentPeopleQuery` over `IStoreFixture`), because `IStoreFixture` and `DocumentPeopleQuery` exist only there. | Application.Tests cannot host `IStoreFixture`; a fold-rebuilt `FakePeopleQuery` is not the listing's authority. Splitting names both, instead of pretending one project holds both. |
| D7 | **Concurrency test records the version the handler sends.** `RecordingEventStore` gains a recording mode (what `ExpectedVersion` actually went out) that fails if a mutation handler sends `ExpectedVersion.Any`. `NoStream` stays legitimate for create. Two handlers that both load version *v* then append: the second gets `eventStore.concurrencyConflict`, delete-vs-edit included. | Catches the "handler sends Any" defect the corrupting double hides. |
| D8 | **Policy table test pins exact policy per message:** the five commands → `OrganiserPolicy`, the two queries → `AuthenticatedPolicy`. Totality test already exists; this adds a mapping assertion. | Prevents an `AuthenticatedPolicy` regression that would open commands to competitors. |
| D9 | **Two promised BDD scenarios are dropped** — concurrency (no expected version on the wire) and replay (no API rebuilds a projection). Both invariants are pinned at the handler and store-backed layers instead. | Neither can be expressed deterministically through HTTP; a flaky scenario is worse than none. |
| D10 | **The second-persona scenario is rewritten to what it proves:** Tama is a *Competitor*, so his refusal is `OrganiserPolicy` at the pipeline (403), not the handler's owner check. Owner isolation of a *second organiser* is proved in Application.Tests (D6) instead of inventing a persona. | The audit's A7: the original scenario would have proved the policy table, mislabelled as owner isolation. |


---

## Test plan

### Test-first justification

- **Invariants 1–6:** **Yes** — each is a domain invariant that only a property
  test can cover across generated sequences, at the layer that can observe it.
- **Gap 5 (BDD):** **No** — scenario coverage additions for behaviour already
  implemented and property tested. The scenarios document user-visible flows;
  they don't define new invariants.

### Named invariants (one per line, each gets a property test)

1. **`UniqueNamePerOwner`** — No organiser ever holds two live groups with the
   same name (exact ordinal, case-sensitive). Create's pre-read gives the
   friendly `pilotGroup.nameTaken`; the `(Owner, Name)` index refuses a create
   **and a rename** onto a taken name as `eventStore.uniqueConstraintViolation`.
   **Layer: Application** (handler sequences) **+ Infrastructure** (the index).

2. **`MemberSetIntegrity`** — A group's members are always distinct `PersonId`s.
   Adding a present member is refused (`pilotGroup.memberAlreadyPresent`);
   removing an absent one is refused (`pilotGroup.memberNotFound`). The set is
   invariant under renames and across delete (history kept, mutations refused).

3. **`ReferentialContainment`** — Every `MemberRef` in every group is a
   registered person. The handler's cross-aggregate bulk read enforces this;
   `Person` is never deleted so the read is sound.

4. **`OwnerIsolation`** — Only the owning organiser can mutate a group: every
   cross-owner command is refused `auth.forbidden` with the store untouched
   (Application). The owner-scoped listing never returns another organiser's
   rows, through the **real projection** (Infrastructure). The policy table adds
   that only an organiser reaches the handlers at all (Architecture).

5. **`OptimisticConcurrency`** — Every mutation handler sends
   `ExpectedVersion.Exact(folded.Version)` — `ExpectedVersion.Any` is a defect —
   and the loser of a load-then-append race (including delete-vs-edit) receives
   `eventStore.concurrencyConflict`.

6. **`PolicyMapping`** — The seven pilot-group messages map exactly:
   `CreatePilotGroup`, `RenamePilotGroup`, `AddPilotGroupMember`,
   `RemovePilotGroupMember`, `DeletePilotGroup` → `OrganiserPolicy`;
   `GetPilotGroup`, `FindMyPilotGroups` → `AuthenticatedPolicy`. No other
   mapping is allowed.

> `ReplayFidelity` is kept as a named **store-backed** property (invariant 7
> below) rather than an invariant on its own, because it asserts the same final
> state as 1–3 through the read model rather than new behaviour.

7. **`ReplayFidelity`** — Drop-and-replay of the `people` read model
   reconstructs identical pilot-group rows for histories that include
   create → rename × n → add/remove × m → delete → name reuse: deleted groups
   absent, renames reflected, member sets final. **Infrastructure only**, both
   backends, bounded iterations.

### Property test specifications

| Invariant | Test file | Project | Generator notes |
|-----------|-----------|---------|-----------------|
| `UniqueNamePerOwner` | `PilotGroupUniqueNamePropertyTests` (new) | Application | Two owners, name pool 1–65 from a small name alphabet so collisions are frequent; sequences of create/rename (0–100 ops) with `Classify("created" \| "nameTaken")`; assert no owner ever holds two live groups with the same exact name, every collision is `pilotGroup.nameTaken`, and case-different names coexist. |
| `UniqueNamePerOwner` (arbiter) | `PilotGroupEventStoreTests` (extend) | Infrastructure | Rename onto a taken name → `eventStore.uniqueConstraintViolation`, both rows unchanged; case-different rename succeeds. **Both backends.** |
| `MemberSetIntegrity` | `PilotGroupMemberSetPropertyTests` (extend) | Domain | Pool 1–65 `PersonId`s; create with 0–65 generated members; 0–100 ops (add/remove/rename/delete) with deliberate repetition; `Classify` on each resolved branch; assert distinctness, correct rejection codes, post-delete refusal, rename invariance. |
| `ReferentialContainment` | `PilotGroupPropertyTests` (extend, containment method) | Application | Pool 1–65 real `PersonRegistered` streams; create/add sequences mixing real + bogus ids; assert no bogus member ever accepted and every bogus rejection is `unknownPerson`. |
| `OwnerIsolation` (commands) | `PilotGroupPropertyTests` (extend, owner-isolation method) | Application | Two principals A, B; interleaved commands; assert every cross-owner attempt is `auth.forbidden` and no append lands. Fake-backed — the handler is the authority for the refusal. |
| `OwnerIsolation` (listing) | `PilotGroupEventStoreTests` (extend) | Infrastructure | Two organisers, groups through the real handlers; `FindPilotGroupsByOwnerAsync` returns only the owner's rows through `DocumentPeopleQuery`, both backends. |
| `OptimisticConcurrency` | `PilotGroupConcurrencyPropertyTests` (new) | Application | Two handlers load the same version, then append in sequence; assert the second is `eventStore.concurrencyConflict`; `RecordingEventStore` records the `ExpectedVersion` sent and fails on `Any` (never on `NoStream` for create); delete-vs-edit included. |
| `ReplayFidelity` | `PilotGroupReplayPropertyTests` (new) | Infrastructure | Generated full histories (bounded iterations — each sample is a real store round trip); drop-and-replay; assert rows equal the final folded state. **Both backends.** |
| `PolicyMapping` | `PilotGroupPolicyMappingTests` (new) | Architecture | Assert exact policy type per message key; fail if any command maps to `AuthenticatedPolicy`/`None`, or any query to `OrganiserPolicy`/`None`. |

### Gherkin scenario titles (user-recognisable, under `tests/Soarscore.Acceptance.Tests/Features/PilotGroups.feature`)

Kept from the original feature: builds a competition field from a pilot group;
a second persona sees none of the first organiser's groups.

- **An organiser adds a member to their group over HTTP and sees them in it**
- **An organiser removes a member from their group over HTTP**
- **An organiser cannot rename a group onto a name they already use → refused**
  (409 `eventStore.uniqueConstraintViolation` — the index is the arbiter, D4)
- **A competitor cannot create or change a pilot group → 403**
  (this proves `OrganiserPolicy`, D10 — not owner isolation)
- **The field is built from the group's members as the API returns them**
  (replaces "reads the local pilot list")

Dropped (D9): "Concurrent edits … → one succeeds, one gets concurrency
conflict" and "Deleted group does not appear in organiser's list after replay" —
neither can be expressed on the wire; both invariants live in
`PilotGroupConcurrencyPropertyTests` (Application) and
`PilotGroupReplayPropertyTests` (Infrastructure).


---

## Red phase report (2026-10-30 — QA author mode, mutation-proofed)

**Author:** QA red phase. The test work was checkpointed at commit 22a69ce
after an interrupted session; master (85a0650) was merged into the branch at
b8a1631 with no conflicts and the pilot test classes verified passing on the
merged tree. The mutation proofs below were completed 2026-10-30 on that
merged tree.

**Coverage story, red = mutation** (owner decision Option A: the behaviour
already exists, so a passing test alone proves nothing). For each work item a
targeted temporary `src/` mutation was applied, the affected project rebuilt,
the WI's test run and observed failing **on its assertion**, then reverted
with `git checkout --`. `src/` is byte-identical to the merge in the red
commit (AC9). Baseline before/after every mutation: the WI's own tests green.

**Tests (all pass against the unmutated tree):**

- **WI-1** `PilotGroupUniqueNamePropertyTests.UniqueNamePerOwner`
  (Application, new) — two owners, a 4-name alphabet with upper-case twins,
  0–100 create/rename ops per sample; the model must mirror the
  `IndexSimulatingEventStore`'s live `(Owner, Name)` rows after every op and
  no owner may ever hold two live groups with the same exact name; create
  collisions refuse `pilotGroup.nameTaken`, rename collisions
  `eventStore.uniqueConstraintViolation` (Option A), case-different names
  coexist. A per-run coverage counter asserts every branch was reached.
  Plus the Infrastructure arbiter facts (WI-6's file):
  `Rename_onto_a_taken_name_is_refused_by_the_index_with_both_rows_unchanged`
  and `Case_different_rename_succeeds_under_one_owner`.
- **WI-2**
  `PilotGroupMemberSetPropertyTests.Random_add_remove_rename_delete_sequences_keep_the_member_set_invariant`
  (Domain) — pool 1–65 `PersonId`s, create with 0–65 members (deliberate
  repetition, so `pilotGroup.members.duplicate` and a non-empty start are
  generated), 0–100 add/remove/rename/delete ops, 13 branch labels asserted
  reached (createdEmpty/WithMembers/Duplicate, add/remove success and both
  refusal arms, rename invariance, delete + double-delete).
- **WI-3**
  `PilotGroupPropertyTests.Create_and_add_sequences_never_let_a_bogus_person_into_any_folded_group`
  (Application) — pool 1–65 real `PersonRegistered` streams, creates with 0–65
  members and 30 adds mixing real and freshly-minted bogus ids; no bogus
  member is ever accepted and every bogus refusal is `pilotGroup.unknownPerson`.
- **WI-4**
  `PilotGroupPropertyTests.Interleaved_commands_from_two_organisers_never_cross_the_owner_boundary`
  (Application — every cross-owner command `auth.forbidden`, no append lands)
  + `PilotGroupEventStoreTests.Two_organisers_never_see_each_others_rows_in_the_listing`
  (Infrastructure — the groups land through the real create handlers, the rows
  are read through the real `DocumentPeopleQuery`, either backend).
- **WI-5** `PilotGroupConcurrencyPropertyTests` (Application, new):
  `Every_mutation_handler_sends_Exact_folded_version_never_Any` — a
  `RecordingEventStore` records the `ExpectedVersion` actually sent
  (NoStream for the create only, then Exact(v) monotonically for the four
  mutations, never Any) — and
  `Race_load_append_loser_gets_concurrencyConflict_delete_vs_edit` — a
  `GatedEventStore` parks both appends conditioned on Exact(1); exactly one
  lands, the loser gets `eventStore.concurrencyConflict`, and the stream holds
  only the winner's event. Replaces the trivially-true
  `Stale_version_surfaces_concurrencyConflict` (removed together with its
  `CorruptNextAppendVersion` double from `PilotGroupCommandHandlerTests`).
- **WI-6** `PilotGroupEventStoreTests.Pilot_groups_read_model_dropped_and_fully_replayed_lands_identical`
  + `PilotGroupReplayPropertyTests.Generated_histories_replay_to_the_final_folded_state`
  (Infrastructure, new abstract suite over `IStoreFixture`; 3 fixed seeds × 8
  generated histories each, rename/edit/delete-and-reuse shapes asserted
  reached, one drop-and-replay of the `people` read model per run; Postgres +
  SQLite subclasses).
- **WI-7** `PilotGroupPolicyMappingTests.Every_pilot_group_message_maps_to_the_expected_policy`
  (Architecture, new) — theory over the seven message types: the five
  commands → `OrganiserPolicy`, the two queries → `AuthenticatedPolicy`.
- **WI-8** `PilotGroups.feature` — 3 new scenarios (add-member success,
  remove-member success, rename onto a taken name → 409
  `eventStore.uniqueConstraintViolation`), and the field-building step now
  reads the group's members back from the API (`GET /pilot-group`) instead of
  the scenario's local pilot list. 5 scenarios pass.

Counts: Domain 1 property · Application 5 · Architecture 7 theory cases ·
Infrastructure 10 per backend (9 `PilotGroupEventStoreTests` facts + 1 replay
property) · Acceptance 5 scenarios.

**Mutations** (each applied, built, run, observed, reverted; expression-swap
edits only — deletions that strand an unused local do not compile under
`TreatWarningsAsErrors`, S1481):

| # | WI | Mutation (file) | Failed | Reason |
|---|----|-----------------|--------|--------|
| M1a | 1 | `CreatePilotGroup.cs` name pre-read scope-confused: `owned.Any(g => g.Name == command.Name)` → `owned.Any(g => g.Owner != owner && …)` (never fires) | `UniqueNamePerOwner` (1) | A colliding create fell through to the store: `result.Code` came back `eventStore.uniqueConstraintViolation`, not the friendly `pilotGroup.nameTaken` |
| M1b | 1 | same pre-read case-insensitive (`string.Equals(…, OrdinalIgnoreCase)`) | `UniqueNamePerOwner` (1) | A case-twin create was wrongly refused — "Expected result.IsSuccess to be True, but found False" (exact-ordinal pin) |
| M2a | 2 | `PilotGroup.AddMember` drops the `memberAlreadyPresent` defect (accepts a present member) | MemberSet property (1) | Adding a present member succeeded — "Expected wasPresent to be False, but found True" |
| M2b | 2 | `ValidateDistinctMembers` inverted to a never-fire comparison (`!=` → `>`) | MemberSet property (1) | A duplicate-member create was accepted — "Expected create.IsSuccess to be False, but found True" |
| M3 | 3 | `AddPilotGroupMemberHandler` person-existence check never fires (`&& command.PersonRef == default`) | Containment property + owner-isolation property (2) | A bogus member was accepted — "Expected result.Code to be pilotGroup.unknownPerson, but found <null>"; the folded end-state held an unregistered person |
| M4a | 4 | `RenamePilotGroupHandler` owner check inverted (`!=` → `==`: refuses the owner, allows everyone else) | Owner-isolation property (1) | A cross-owner rename succeeded — "Expected mutation.Code to be auth.forbidden, but found <null>" |
| M4b | 4 | `DocumentPeopleQuery.FindPilotGroupsByOwnerAsync` owner filter inverted (`==` → `!=`) | Two-organiser listing + 4 neighbouring listing facts (5) | Every listing returned the *other* organiser's rows — the real projection's owner scoping is load-bearing |
| M5 | 5 | `RenamePilotGroupHandler` appends `ExpectedVersion.Any` (version local discarded) | Both concurrency tests (2) | The recording store caught `IsAny == True`; the race let *both* appends land ("Expected (rename.IsSuccess ^ delete.IsSuccess) to be True … but found False") |
| M6a | 6 | `PilotGroupProjection.Apply` rename arm dropped (row keeps its create-time name) | Replay property + rename fold-through + case-different rename + rename arbiter (4) | Rows stopped tracking renames — "Expected liveRow.Name to be the same string, but they differ at index 8" |
| M6b | 6 | `FisherConfig.cs` drops the `(OwnerId, Name)` compound unique index | Both arbiter facts (2) | A duplicate second create and a rename onto a taken name were both accepted — "Expected second.IsFailure to be True, but found False" |
| M7 | 7 | `CommandPolicyTable` row `CreatePilotGroup` → `AuthenticatedPolicy` | The CreatePilotGroup theory case (1) | "Expected type to be OrganiserPolicy … but found AuthenticatedPolicy" |
| M8 | 8 | `PilotGroup.Apply(PilotGroupMemberAdded)` fold returns `this` (adds never land in the fold) | BDD "An organiser adds a member to their group over HTTP and sees them in it" (1) | The member was invisible over HTTP — "Expected view.Members to contain 3 item(s), but found 2" |

**Mutation lessons recorded:**

- **M1a's first run survived — a real test-double defect, fixed in tests/.**
  `IndexSimulatingEventStore` computed its prospective row only inside the
  `stream.Key == streamId` branch of a log group-by, so a **first append**
  (a create's stream is not in the log yet) was never index-checked; the
  handler's pre-read had always masked the hole. The double now defaults the
  prospective row to the new events alone, and M1a re-proved clean. This is
  exactly what mutation proving is for: the unmutated test could not see the
  hole because the pre-read always fired first.
- **A first M2b attempt was a semantic no-op:** `Distinct().Count() <
  members.Count` is *equivalent* to the original `!=` (a distinct count can
  never exceed the list's), so the "mutant" was the original programme and
  the tests correctly stayed green. Re-proven with a true never-fire
  comparison (`>`).
- **M5's first build failed (S1481, the now-unused `version` local) and the
  run silently replayed the previous mutant's binary** — the completed
  cross-group-dominance story's recorded trap. Re-proven as a compilable pair
  (discard the local, send `Any`), with `0 errors` verified on the build line
  before trusting the run.

**Contract deviation (test-helper shape only):** `RecordingEventStore` and
`GatedEventStore` are private nested classes of
`PilotGroupConcurrencyPropertyTests` rather than a separate new file, and the
recording store exposes `SentVersions` with the Exact/never-Any assertions in
the test body rather than `Appends`/`RequireAllExact()`/`RequireNoAny()`. The
pinned behaviour is identical; the contract's helper surface existed to stop
red/green drift, and this story has no green-phase `src/` work to drift
against.

**WI-9 housekeeping:** `kanban/tech-debt.md` and
`kanban/deferred-decisions.md` unchanged — nothing new discharged, nothing
deferred.

**Work items:**

| WI | Test file | Project | Method |
|---|---|---|---|
| WI-1 | `PilotGroupUniqueNamePropertyTests.cs` | Application | `UniqueNamePerOwner` |
| WI-2 | `PilotGroupMemberSetPropertyTests.cs` | Domain | `MemberSetIntegrity` |
| WI-3 | `PilotGroupPropertyTests.cs` | Application | `ReferentialContainment` |
| WI-4 | `PilotGroupPropertyTests.cs` | Application/Infra | `OwnerIsolation` |
| WI-5 | `PilotGroupConcurrencyPropertyTests.cs` | Application | `OptimisticConcurrency` |
| WI-6 | `PilotGroupEventStoreTests.cs` / `PilotGroupReplayPropertyTests.cs` | Infrastructure | `ReplayFidelity` |
| WI-7 | `PilotGroupPolicyMappingTests.cs` | Architecture | `PolicyMapping` |

## Work items

| WI | Description | Layer | Depends on |
|----|-------------|-------|------------|
| WI-1 | **`UniqueNamePerOwner` property test (Application)** — new `PilotGroupUniqueNamePropertyTests` in `tests/Soarscore.Application.Tests/Commands/PilotGroups`. Two owners, a small name alphabet (so collisions are frequent), create/rename sequences; asserts no owner ever holds two live groups with the same exact name, collisions refuse `pilotGroup.nameTaken`, case-different names coexist. The fake `IPeopleQuery` mirrors the projection's `(Owner, Name)` rows. *Not in Domain: the decide deliberately accepts cross-stream duplicates (`PilotGroup.cs:144-148`), so a Domain property could only assert the negation.* | Application | — |
| WI-2 | **`MemberSetIntegrity` property test (Domain)** — extend `PilotGroupMemberSetPropertyTests`: pool 1–65, create with 0–65 generated members (the existing `Create(id, owner, name, members, at)` overload), 0–100 ops including rename/delete, `Classify` labels per resolved branch. Assert distinctness, correct codes, post-delete refusal, rename invariance. | Domain | — |
| WI-3 | **`ReferentialContainment` property test (Application)** — extend `PilotGroupPropertyTests` containment method: pool 1–65 real `PersonRegistered` streams, creates/adds mixing real and bogus ids; assert no bogus member is ever accepted and every bogus refusal is `unknownPerson`. Fake-backed (the handler is the authority for containment). | Application | WI-1 (shared pool generator) |
| WI-4 | **`OwnerIsolation` — commands (Application) and listing (Infrastructure).** Application: extend the owner-isolation property test — every cross-owner command is `auth.forbidden`, no append lands, `Classify`-labelled. Infrastructure: extend `PilotGroupEventStoreTests` with a two-organiser listing through the **real** `DocumentPeopleQuery` (owner A's rows never appear in B's list, both backends). `IStoreFixture` exists only in Infrastructure.Tests, so the listing half lives there (D6). | Application + Infrastructure | WI-1 |
| WI-5 | **`OptimisticConcurrency` property test (Application)** — new `PilotGroupConcurrencyPropertyTests`. Replace the trivially-true `Stale_version_surfaces_concurrencyConflict` (it overwrites the version, so `Any` survives) with a `RecordingEventStore` that **records** the `ExpectedVersion` actually sent: assert `Exact(folded version)` for every mutation and never `Any` (`NoStream` stays legitimate for create); two handlers that both load version *v* then append → the second gets `eventStore.concurrencyConflict`, delete-vs-edit included. | Application | WI-1 |
| WI-6 | **`UniqueNamePerOwner` arbiter + `ReplayFidelity` (Infrastructure)** — extend `PilotGroupEventStoreTests`: rename onto a taken name → `eventStore.uniqueConstraintViolation` with both rows unchanged; case-different rename succeeds. New `PilotGroupReplayPropertyTests` over `IStoreFixture`: generated histories (create → rename × n → add/remove × m → delete → name reuse), drop-and-replay, rows equal the final folded state, bounded iterations. **Both backends.** | Infrastructure | WI-1 |
| WI-7 | **`PolicyMapping` test (Architecture)** — new `PilotGroupPolicyMappingTests` in `tests/Soarscore.Architecture.Tests`, asserting the exact policy type per pilot-group message: five commands → `OrganiserPolicy`, two queries → `AuthenticatedPolicy`. Fail on any other mapping, including `None`. | Architecture | — |
| WI-8 | **BDD scenarios (Acceptance)** — extend `PilotGroups.feature` + `PilotGroupsSteps.cs`: add-member success, remove-member success, rename-onto-taken-name → 409 `eventStore.uniqueConstraintViolation`, competitor → 403 (proves `OrganiserPolicy`), and build the field from the group's members **as the API returns them**. Run on both stores via `SOARSCORE_TEST_STORE`. | Acceptance | WI-6 (rename-collision code proven), WI-7 (403 shape) |
| WI-9 | **Housekeeping** — `kanban/tech-debt.md` / `kanban/deferred-decisions.md` unchanged unless something new is discharged; no `src/` change (AC9). | — | WI-8 |

---

## Acceptance criteria

| # | Criterion | Verified by |
|---|-----------|-------------|
| AC1 | `UniqueNamePerOwner` is pinned where it lives: the Application property test proves no owner ever holds two live groups with the same exact name (`pilotGroup.nameTaken` on create) and that case-different names coexist; the Infrastructure test proves the index refuses a **rename** onto a taken name as 409 `eventStore.uniqueConstraintViolation`, on both backends. | WI-1 (Application) + WI-6 (Infrastructure) |
| AC2 | `MemberSetIntegrity` property test passes; generators cover pool 1–65, initial members 0–65, ops include rename/delete, 0–100 ops. | WI-2 (Domain) |
| AC3 | `ReferentialContainment` property test passes (Application, fake-backed) using real `PersonRegistered` streams; no bogus member ever accepted, every bogus refusal is `unknownPerson`. | WI-3 (Application) |
| AC4 | `OwnerIsolation` is proved twice, each in the project that can observe it: every cross-owner command refused `auth.forbidden` with no append (Application); the owner-scoped listing through the **real** `DocumentPeopleQuery` returns only the owner's rows (Infrastructure, both backends). | WI-4 (Application + Infrastructure) |
| AC5 | `OptimisticConcurrency` property test passes; `RecordingEventStore` records the `ExpectedVersion` actually sent and asserts `Exact`, never `Any`; the loser of a load-then-append race (delete-vs-edit included) gets `eventStore.concurrencyConflict`. | WI-5 (Application) |
| AC6 | `ReplayFidelity` property test passes on **both backends** (PostgreSQL `Category=Storage` + SQLite); histories with delete/rename/reuse reconstruct correctly. | WI-6 (Infrastructure) |
| AC7 | `PolicyMapping` test passes; seven messages map exactly as specified; totality test still green. | WI-7 (Architecture) |
| AC8 | All new BDD scenarios in `PilotGroups.feature` pass on both stores via `SOARSCORE_TEST_STORE`. | WI-8 (Acceptance) |
| AC9 | **No `src/` files changed at all** (owner decision, Option A). | Git diff — `src/` untouched |
| AC10 | Full test suite green: build, all five test projects, `dotnet format --verify-no-changes`, `build/check-inspections.sh`, `build/check-citations.sh`. | CI gate |

---

## Before starting

- [x] Re-verify each premise in the original story against the tree (kanban rule 8) — done 2026-10-28 at master 606165c; results in §Audit.
- [x] **Resolve owner question** on rename case-sensitivity — owner chose Option A (2026-10-28): no pre-read, index arbiter, exact ordinal everywhere.
- [x] Confirm no `src/` changes are intended — confirmed, and D3 now has no exception.
- [x] **Resolve the WI-3/WI-4 layer placement** — split: commands fake-backed in Application.Tests, real-projection listing and replay in Infrastructure.Tests (D6).

---

## Contract (2026-10-28)

**No production surface.** This is a test-only story: there is no command,
query, event or handler signature to add, and no endpoint to map. Build green
means "unchanged". The contract is therefore the **test surface** every work
item is written against, fixed here so the red phase and the green phase cannot
drift.

| Element | Where | Shape |
|---|---|---|
| `PilotGroupUniqueNamePropertyTests` | `tests/Soarscore.Application.Tests/Commands/PilotGroups` | new class; drives `CreatePilotGroupHandler` + `RenamePilotGroupHandler`; 1 property (`UniqueNamePerOwner`). |
| `PilotGroupConcurrencyPropertyTests` | same | new class; 2 properties (version discipline, load-then-append race). |
| `PilotGroupMemberSetPropertyTests` | `tests/Soarscore.Domain.Tests` | existing class, same property name; generators widened. |
| `PilotGroupPropertyTests` | `tests/Soarscore.Application.Tests/Commands/PilotGroups` | existing class, both properties kept; generators widened, coverage asserted. |
| `PilotGroupEventStoreTests` | `tests/Soarscore.Infrastructure.Tests` | existing abstract suite (+ Postgres/SQLite subclasses); 3 tests added: rename collision, case-different rename, two-owner listing. |
| `PilotGroupReplayPropertyTests` | `tests/Soarscore.Infrastructure.Tests` | new abstract suite over `IStoreFixture`, generated histories, bounded iterations, + Postgres/SQLite subclasses. |
| `PilotGroupPolicyMappingTests` | `tests/Soarscore.Architecture.Tests` | new class; theory over the seven message types. |
| `PilotGroups.feature` / `PilotGroupsSteps.cs` | `tests/Soarscore.Acceptance.Tests` | 3 new scenarios + 6 new steps. |

**Test-only helper surface (new, in the test projects):**

- `RecordingEventStore` (Application.Tests, new file) — decorator over
  `FakeEventStore` recording `(Guid StreamId, ExpectedVersion Expected)` for
  every append, exposing `IReadOnlyList<...> Appends` and
  `void RequireAllExact()` / `void RequireNoAny()`. `NoStream` stays legal
  (create).
- `GatedEventStore` (Application.Tests, same file) — holds the first append
  until released, so two handlers deterministically both read version *v*
  before either writes. No sleeps, no retries.
- `IndexSimulatingEventStore` (Application.Tests, unique-name file) — refuses an
  append whose event would create a second live `(Owner, Name)` row with
  `eventStore.uniqueConstraintViolation`. It models the index so the
  Application property can state "no duplicate ever results"; the **real** index
  is proved in Infrastructure.
- `Coverage` counter (per test class, private) — `Hit(label)` during `Sample`,
  `RequireReached(...)` after it. This is the "make the generator's coverage
  visible" requirement: **CsCheck 4.9.1 has no `Classify`** (verified against
  the package XML), so the label counter replaces it and additionally *asserts*
  every branch was reached, which a printed classification would not.
- `CsCheck` package reference added to `tests/Soarscore.Infrastructure.Tests`
  (version already centrally pinned) so the replay property can generate
  histories instead of replaying one hand-written case. Bounded iterations
  because each sample is a real append + replay round trip.

**Behaviour the tests are allowed to assert (no `src/` change):** rename
collision → `eventStore.uniqueConstraintViolation` (owner decision, Option A);
create collision → `pilotGroup.nameTaken`; deleted-group mutations →
`pilotGroup.deleted`; double delete → `pilotGroup.alreadyDeleted`; cross-owner
mutation → `auth.forbidden`; competitor mutation → `auth.forbidden` at the
policy; loser of a version race → `eventStore.concurrencyConflict`.

**Red-phase standard for a coverage story:** the behaviour already exists, so
the proof that a test is not vacuous is a **mutation**: break the pinned
behaviour in `src/` (never committed), watch the new test fail on its assertion,
restore. Each test's mutation is recorded in the red-phase report and the story.

---

## Out of scope (deliberately, per house rule 6)

- Bulk registration from a group (deferred decision in `kanban/deferred-decisions.md` §Pilot groups)
- Shared/club-visible groups (ownership-model change, needs trust-model check)
- Group use in self-service entry (separate story)
- Any `src/` behaviour change at all — a defect found by these tests becomes its own backlog story (D3, Option A)

---

## Dependency order

```
WI-1 ── first (Application property, shared generator)
WI-2 ── independent (Domain property)
WI-3 ── needs WI-1 (shared pool generator)
WI-4 ── needs WI-1 (Application half); Infrastructure half needs WI-6's fixture shape
WI-5 ── needs WI-1 (handler construction shape)
WI-6 ── independent of WI-1 (store-backed; new property class)
WI-7 ── independent (policy table only)
WI-8 ── needs WI-6 (rename-collision code proven), WI-7 (403 shape)
WI-9 ── needs WI-8
```

---

## What this unlocks

The Organiser's reliance on pilot groups being private and uniquely named is now
pinned by property tests at every layer that can observe it (domain, application,
infrastructure), the access policy is guarded by a mapping test, optimistic
concurrency is verified against the actual version the handler sends, and the
BDD suite documents the user-visible flows including a competitor's refusal and
building a field from the group as the API returns it — all without changing a
line of production code.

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

### Resolution (2026-10-28, owner decision — see §Owner decision)

**P1/P2 → Option A:** the story stays test-only; rename collision keeps 409
`eventStore.uniqueConstraintViolation` and the tests pin that code. D4, AC1, AC9
and the rename scenario were rewritten to the test-only form.

Mechanical fixes, all applied above:

- **A3/P3** — WI-1 is no longer a Domain test. `UniqueNamePerOwner` is pinned in
  Application.Tests (handler sequences, many samples) and in
  `PilotGroupEventStoreTests` (the index refusing a *rename*, both backends).
  AC1 now says exactly that.
- **A4/P4** — D6 splits the work: cross-owner *commands* stay fake-backed in
  Application.Tests (the handler is the authority); the *listing* runs through
  the real `DocumentPeopleQuery` in Infrastructure.Tests. AC4 names both
  projects.
- **A5/A6/P5** — D9 drops the concurrency and replay BDD scenarios; WI-5 and
  WI-6 pin those invariants at the handler and store layers instead.
- **A7/P7** — D10 rewrites the second-persona scenario to what it proves: a
  competitor is refused 403 by `OrganiserPolicy`. Owner isolation between two
  organisers stays in the Application property test, which needs no persona.

Re-audit after these edits: the four clean items (core law, dependencies/LADRs,
house rule 7, premises) are unaffected; every problem above has a named fix in
the plan, so the gate is clear to proceed to contract.


## Green phase (2026-10-30)

Commit `f246d73` is **empty by design**: this is a test-only story (owner
Option A — the behaviour already exists), so the red-phase tests pass against
the unmutated tree with no `src/` change to make. Red-ness is carried by the
mutation table in the red-phase report (12 mutants, all caught, all reverted;
`src/` byte-clean at the red commit).

**Test lock:** `.test-lock` (untracked) locks 13 test files at red commit
`303c74f` — the union of the checkpoint commit `22a69ce` and the red commit,
so no red-phase file is left unlockable.

---

## Finish-story gates — 2026-10-30 (tests-only track: code-reviewer + QA verify)

The full gate had already run green on this tree in the QA author pass (build
0 warnings; 2356/2356 default store; postgres re-run 2356/2356 after the
recorded Marten flake; format clean; 22 inspections baselined; citations
clean), so these two gates re-judged the work without re-running it. Diff
reviewed: `85a0650..badf1ec` (16 files, `graphify-out/` regeneration excluded
as generated). No code was changed by either gate, so the full gate was not
re-run.

### Code-reviewer — FINDINGS (5), none correctness, all in locked files

No P0/P1/P2 finding: the tests are correct and layered where the story fixed
them (Domain property in Domain.Tests, fake-backed handler properties in
Application.Tests, real-index and real-projection proofs in
Infrastructure.Tests, the policy table in Architecture.Tests); nothing
over-built; no suppression added; the 13 locked files are byte-identical to
the red commit (`build/test-lock.sh check` passes); `src/` and `tools/` are
untouched (AC9). The inspection-baseline ratchet in badf1ec removes two
entries for `PenaltiesPerAttemptSteps.cs`, a file this branch does not touch —
consistent with the passing gate run on this tree (the entries no longer fire
after the merge), not a suppression. Every finding below is comment hygiene in
a **locked** test file, so none was edited — each is an owner item:

1. **Citations stale at the completed/ move — this blocks the move.** Seven
   locked files open with `// kanban/completed/rem_pilot-groups-test-coverage-gaps.md …`
   (`IndexSimulatingEventStore.cs:1`, `PilotGroupUniqueNamePropertyTests.cs:1`,
   `PilotGroupConcurrencyPropertyTests.cs:1`, `PilotGroupPropertyTests.cs:1`,
   `PilotGroupPolicyMappingTests.cs:1`, `PilotGroupMemberSetPropertyTests.cs:1`,
   `PilotGroupReplayPropertyTests.cs:1`). `build/check-citations.sh` scans
   `*.cs` and requires the cited path to exist, and the pre-commit hook runs
   it `--staged` — once the story moves to `kanban/completed/`, all seven go
   stale and the move's commit is refused. Master's convention is citations
   pointing at `kanban/completed/<story>.md`, updated at the lane move.
   **Recommended:** at the move, unlock (owner sanction), repoint the seven
   line-1 citations to `kanban/completed/…`, commit — one commit, the hook
   then passes; re-lock or drop the lock with the story finished.
2. **Stale generator comment** — `PilotGroupMemberSetPropertyTests.cs:33`:
   "kind 0-3 add, 4-6 remove, 7-8 rename, 9 delete" describes the pre-story
   generator; the code is now `Gen.Int[0, 8]` with 7 = rename, 8 = delete, and
   no kind 9.
3. **History comments** — `PilotGroupCommandHandlerTests.cs:352-359` is a
   tombstone ("Stale_version_surfaces_concurrencyConflict was removed by …",
   past-tense narration citing the story by bare name, untrackable by the
   citation script); `PilotGroupReplayPropertyTests.cs:6-7` cites 'the earlier
   "Progression out of order" failure'. Neither states the code's present
   reason.
4. **Bare, ambiguous WI pointers** — `PilotGroupEventStoreTests.cs:220` and
   `:284` say "WI-6 arbiter" / "WI-4's infrastructure half" inside a file
   whose header cites `kanban/completed/pilot-groups.md WI-6` — a different
   story's WI-6, so the pointers misdirect; same shape in
   `TestDoubles.cs:133` ("WI-1:"), `PilotGroupsSteps.cs:184` ("WI-8: no bulk
   command" — the old story's WI-8), and
   `PilotGroupCommandHandlerTests.cs:353` (story name without the `kanban/`
   path).
5. **Header overpromise** — `PilotGroupUniqueNamePropertyTests.cs:15` says
   the model and the store's live rows "must agree after every op"; the
   agreement assertion runs once per sample, after the op loop.

### QA verify — CLEAN

- **Every named invariant has its test, and the generators reach the hard
  cases for real** (read the generators, not the names): the member pool is
  1–65 with a 50/50 empty/non-empty create split and deliberate repetition;
  the name alphabet carries upper-case twins so case-different coexistence is
  generated, not hoped for; removes are aimed at present members
  (`RemoveTarget`) so the remove-success arm is reached rather than lucky; and
  the Coverage counters assert every branch was hit (CsCheck 4.9.1 has no
  `Classify`).
- **The mutation proofs are sound.** All 12 recorded mutants re-walked
  against the test code: each dies on the named assertion — M1a falls through
  to the index's `eventStore.uniqueConstraintViolation` where the test demands
  `pilotGroup.nameTaken`; M1b trips the exact-ordinal success assertion;
  M2a is caught inside the success arm's `wasPresent.Should().BeFalse()`;
  M2b by the duplicate-create refusal; M3 by `pilotGroup.unknownPerson` and
  the folded end-state; M4a by `auth.forbidden` plus the unchanged stream
  version; M4b by the listing facts; M5 by both the recording store's `IsAny`
  and the race's XOR; M6a by the pre-replay `liveRow.Name` check; M6b by both
  arbiter facts; M7 by the theory case; M8 by the BDD member count. The M1a
  surviving first run was a real test-double defect (the first-append hole in
  `IndexSimulatingEventStore`), fixed in tests/ and re-proved — mutation
  proving doing its job.
- **Failure modes are assertions, not exceptions or timeouts.** The race's
  only timing dependence is `SpinWait.SpinUntil` with a 10 s bound and a named
  because-message; the race is deliberately order-agnostic (the loser is
  identified after the fact and the stream tail asserted per winner), so it
  does not depend on which append wins. No skip, no `Fact(Skip…)`, no
  trivially-true assertion found.
- **No over-fitting to implementation detail.** The fake read model
  (`MirrorRename`) mirrors what the real projection's rename arm does, and the
  real projection is separately proved in Infrastructure; the replay
  property's fixed seeds are deterministic and their shape mix is itself
  asserted (renamed, edited, deleted-and-reused, surviving all required
  present), so determinism does not buy quiet blind spots.
- **Both stores covered.** The Infrastructure suites are abstract over
  `IStoreFixture` with Postgres (`Category=Storage`) and SQLite subclasses;
  the full-gate run passed on both (the first postgres run's 5
  draw-acceptance flakes are the Marten parallel-load race recorded in
  `kanban/tech-debt.md`, untouched by this story's files).
- **AC1–AC10 each has its named proof** (the red-phase report's table); AC9
  verified directly — `git diff 85a0650..HEAD -- src/ tools/` is empty.

QA: CLEAN. REVIEW: FINDINGS (5) — acceptance YES; every finding is
comment-only in a locked file, recorded above for the owner.

### Owner sanction (2026-10-30): one-time unlock, comment-only cleanup

Approved by the owner 2026-10-30. The lock was opened once to (a) re-point the
seven line-1 story citations to the `completed/` lane — they would have gone
stale at this move and blocked the completion commit — and (b) clean the four
cosmetic review findings plus two more bare WI pointers found in
PilotGroupEventStoreTests' header: the stale generator-kind comment (kind
7 rename, 8 delete — there is no kind 9), the tombstone/history comments in
PilotGroupCommandHandlerTests and PilotGroupReplayPropertyTests, the bare
wrong-story WI pointers in PilotGroupEventStoreTests, TestDoubles and
PilotGroupsSteps, and the once-per-sample overpromise in
PilotGroupUniqueNamePropertyTests' header. No assertion was touched; the lock
is re-cut at this completion commit over the same 13-file union.
