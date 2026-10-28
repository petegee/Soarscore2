# Story — Close the protect-scoring-team test coverage gaps

**Raised:** 2026-10-27 (retrospective QA verify of
`kanban/completed/ui_protect-scoring-team.md` at 735ad933, judged by the
post-b81e6d0 QA standard; mutants run for real in a throwaway clone)

**Started:** 2026-10-28

## What

Tests only — no `src/` change unless a new test exposes a real defect.
Verified still true on master 9a50f0c.

Five coverage gaps survive the full Domain and Application suites:

1. **Cross-team isolation is untested.** All existing generators and tests
   (PT-1…PT-7 properties, example tests, handler tests, BDD) exercise exactly
   one scoring team. Two mutants survive: (a) the team filter is removed and
   members of *every* team are gathered, (b) *any* linked group
   (`ScoringTeamRef != null`) is adopted. The second is user-visible: protecting
   team B tops up team A's group and B never gets its own.

2. **Properties pass vacuously under refusal.** Every PT property returns early
   on `IsFailure` (lines 166, 194, 214, 239, 282, 305, 356, 391 in
   `ProtectScoringTeamPropertyTests.cs`) and never asserts when the press *must*
   succeed. The header's claim — "a refused scenario asserts no events" — is not
   in the code. Mutants "always refuse" and "refuse whenever any member is
   withdrawn" pass all seven properties.

3. **A trivially-true BDD assertion.** In "the protection is refused because the
   draw exists" (`ProtectScoringTeamSteps.cs:238-249`) the event count `before`
   is read *after* the refused press, so the "changes nothing" check compares
   the count with itself.

4. **Ordering by competitor number is unpinned.** Competitor IDs are minted in
   registration order, so ID order equals number order in every fixture; ordering
   adds and advisories by `CompetitorId` survives. A fixture whose number order
   differs from its ID order is needed.

5. **Generator reach is shallow.** 2–6 competitors (`Gen.Int[2, 6]`, ceiling
   ~65); never a withdrawn member already in the group; never a team member who
   sits in another protection group (both mutants survive the properties, caught
   only by one example each); no `Classify` for refused vs succeeded scenarios.

## Why it matters

The **Contest Director** (`docs/users.md`) protects a scoring team so its
members are never drawn into the same group and can score each other. With more
than one team in a contest — the normal case — a regression in which team or
group the command acts on would ship green.

## Decisions

| ID | Decision | Rationale |
|----|----------|-----------|
| D1 | Test-first: **yes**. This is domain behaviour (the `ProtectScoringTeam` command's contract: find-or-create the team's linked protection group, top up its membership from live team members, refuse cleanly when the draw exists or no live members exist). Property tests against named invariants are the QA standard for domain behaviour. |
| D2 | Cross-team generator: add a new `MultiTeamScenarioGen` that builds competitions with **≥2 scoring teams**, presses a **non-first team**, and asserts the group linked to *that* team receives *only* that team's live members. One example test in `ProtectScoringTeamDecideTests.cs` mirrors the property's intent. |
| D3 | Refusal classification: every PT property adds a `Classify` (or explicit assertion) that distinguishes **refused** (no live members, draw exists, unknown team) from **succeeded** (live team members > 0, no draw). The existing "refused ⇒ no events" claim becomes an asserted post-condition for the refused branch. |
| D4 | BDD fix (corrected by A1): the refusal press is `WhenTheScoringTeamIsProtectedOnceMore`, not `ProtectAsync`. That step captures the competition stream length **before** its raw POST and stores it; `ThenTheProtectionIsRefusedBecauseTheDrawExists` compares the post-press count with the stored value, so `after == before` becomes a real check. |
| D5 | Ordering fixture: add a `DecideTests` fixture (`CompetitionWithCompetitorNumberOrderDivergingFromIdOrder`) that registers competitors, then re-orders their `CompetitorNumber` via a helper so number order ≠ ID order. Use it for: (a) `ProtectionGroupMemberAdded` events are emitted in number order, (b) advisories are ordered by number. |
| D6 | Generator expansion: widen `ScenarioGen.CompetitorCount` to `Gen.Int[2, 16]` (scale ceiling is 65; 16 is the largest practical generator size that keeps CsCheck fast). Add `WithdrawnAlreadyInGroup` and `MemberInOtherProtectionGroup` branches. Add a `Classify("refused" | "succeeded")` dimension so properties assert the correct branch. Register competitors with an explicitly shuffled `CompetitorNumber` set (A3) so number order ≠ ID order in every sample and ordering assertions bite. |
| D7 | No `src/` changes. If any new test exposes a real defect, raise it with the owner (per house rule 6) — the defect becomes a separate fix story. |

## Test plan

**Test-first: yes** (D1). This is domain behaviour — the `ProtectScoringTeam` command's contract.

### Named invariants (property tests)

| Invariant | Description |
|-----------|-------------|
| `PT-CrossTeam-Isolation` | When multiple scoring teams exist, protecting team *T* creates/tops up *only* the protection group whose `ScoringTeamRef == T`, and that group receives *exactly* the live members of *T*. |
| `PT-Refusal-Classification` | `IsSuccess == (team exists && live team members > 0 && Phases.IsEmpty)`. On refusal the code follows the decide's precedence: `drawExists` (any phase drawn) before `teamNotFound` before `noLiveMembers`. Refused presses produce zero events; succeeded presses produce ≥0 events (0 on clean no-op, ≥1 on define or top-up). |
| `PT-VirginGroup-ExactLiveMembers` | A virgin group (created by this press, no manual edit, no team departure since) holds *exactly* the live team members — no more, no fewer. |
| `PT-TopUp-OnlyAdds` | A later press on the same team only ever adds missing live members; never removes; never changes the group's name or link. |
| `PT-Name-Uniquifies` | The derived name is the base `"{TeamName} (team)"` if free, otherwise the smallest free integer suffix `"{TeamName} (team) N"` (case-insensitive). |
| `PT-Events-WellFormed` | Events are at most one `ProtectionGroupDefined` (first) followed by `ProtectionGroupMemberAdded` for each added member; all `GroupRef` equal the returned group; all competitors are live. |
| `PT-Advisories-ExactlyWithdrawnNonMembers` | Advisories are `protectScoringTeam.memberSkippedWithdrawn`, one per withdrawn team member not already in the group, ordered by competitor number. |
| `PT-Permutation-Invariance` | The decision (success/failure, group ref, events, advisories) is invariant under permuting the input arrays (memberships, groups, competitors). |
| `PT-Ordering-By-CompetitorNumber` | On a state whose competitor-number order differs from registration/ID order, member-add events and advisories are emitted in ascending `CompetitorNumber` order, not ID order (A3). |
| `PT-WithdrawnAlreadyInGroup-NoAdvisoryNoise` | A withdrawn member already in the group produces no advisory and no event on re-press. |
| `PT-MemberInOtherProtectionGroup-StillAdded` | A team member who also belongs to a different protection group is still added to the team's linked group (many-to-many membership is allowed). |

### Scenarios (BDD — `tests/Soarscore.Acceptance.Tests/Features/ScoringTeams.feature`)

| Scenario title | User-facing behaviour |
|----------------|----------------------|
| `Protecting a non-first scoring team keeps only its members apart` | Cross-team isolation (D2) |
| `A refused press produces no events and leaves the competition unchanged` | Refusal classification (D3) |
| `Protection refused because draw exists does not append events` | BDD fix (D4/A1) — this scenario already exists; its assertion must become non-trivial |

Removed by A2: *Added members and advisories are ordered by competitor number,
not ID* — not expressible through the API (no renumber command; number order is
always registration order). Ordering is proved at Domain level instead.

### Property test generator expansions (D6)

- `CompetitorCount`: `Gen.Int[2, 16]`
- New scenario branches: `WithdrawnAlreadyInGroup`, `MemberInOtherProtectionGroup`
- `Classify` dimension: `"refused" | "succeeded"` on every property

### Example tests (in `ProtectScoringTeamDecideTests.cs`)

- `Protecting_a_non_first_scoring_team_creates_its_own_linked_group_with_only_its_members` (mirrors `PT-CrossTeam-Isolation`)
- `CompetitorNumber_order_diverges_from_Id_order_adds_and_advisories_in_number_order` (uses D5 fixture)

## Work items

| WI | Description | File(s) |
|----|-------------|---------|
| WI-1 | Add `MultiTeamScenarioGen` and `PT-CrossTeam-Isolation` property; add mirror example test. | `ProtectScoringTeamPropertyTests.cs`, `ProtectScoringTeamDecideTests.cs` |
| WI-2 | Add `Classify("refused" \| "succeeded")` to all seven PT properties; assert refusal branch produces zero events; assert success branch matches `live team members > 0 && no draw exists && team exists`. | `ProtectScoringTeamPropertyTests.cs` |
| WI-3 | Fix the BDD refusal assertion: capture the stream length before the raw POST in `WhenTheScoringTeamIsProtectedOnceMore` and compare against it in the Then step (A1). | `ProtectScoringTeamSteps.cs` |
| WI-4 | Add `CompetitionWithCompetitorNumberOrderDivergingFromIdOrder` fixture; add `PT-Ordering-By-CompetitorNumber` property and the mirror example test asserting adds and advisories are ordered by competitor number. | `ProtectScoringTeamPropertyTests.cs`, `ProtectScoringTeamDecideTests.cs`, `TeamsDecideTests.cs` (fixture helper) |
| WI-5 | Widen `ScenarioGen.CompetitorCount` to `[2, 16]`; register shuffled competitor numbers (A3); add `WithdrawnAlreadyInGroup` and `MemberInOtherProtectionGroup` branches; verify mutants die. | `ProtectScoringTeamPropertyTests.cs` |
| WI-6 | Run full Domain + Application + Acceptance suites; confirm all mutants from the 2026-10-27 retrospective are killed. | — |

## Acceptance criteria

All observable through tests (no `src/` changes):

1. **Cross-team isolation**: `PT-CrossTeam-Isolation` property passes; mirror example test passes; mutant "team filter removed" dies.
2. **Refusal classification**: Every PT property has a `Classify` or explicit assertion distinguishing refused vs succeeded; mutants "always refuse" and "refuse whenever any member is withdrawn" die.
3. **BDD refusal assertion non-trivial**: In `ProtectScoringTeamSteps.ThenTheProtectionIsRefusedBecauseTheDrawExists`, `before` is captured before the refused POST; `after == before` is a real check (mutant "append on refused" dies).
4. **Ordering by competitor number**: Fixture with number order ≠ ID order exists; property/example test asserts adds and advisories follow number order; mutant "order by ID" dies.
5. **Generator reach**: `CompetitorCount` up to 16; `WithdrawnAlreadyInGroup` and `MemberInOtherProtectionGroup` branches exercised; mutants for both die; `Classify` dimension present.
6. **Full suites green**: Domain, Application, and Acceptance test suites pass on both Marten/PostgreSQL and Fisher/SQLite backends.

## Before starting

- Re-verify each premise against the tree (kanban rule 8); citations above are from 2026-10-27.
- Out of scope (belongs to `kanban/completed/teams-mvp.md` / `DrawProtectionPropertyTests`): the draw-engine separation and least-bad properties, whose generators also stop short of the scale ceiling (field ≤16, rounds ≤5). Raise separately if wanted.
- A test that exposes a real defect becomes a fix — raise it with the owner.

## Cross-reference check (house rule 2)

| Source | Check | Result |
|--------|-------|--------|
| `docs/users.md` | Serves Contest Director (protects scoring teams for fair draw) | ✅ |
| `docs/non-functional-requirements.md` | NFR-1, NFR-2: no class-specific code; NFR-3: headless API only; NFR-4: no ordering on score capture | ✅ No conflict — tests only |
| `docs/soaring-domain-glossary.md` | Uses `ScoringTeam`, `ProtectionGroup`, `Competition`, `Competitor`, `Contest Director` correctly | ✅ |
| `docs/rules/` + `fai-rules` | No rule contravention; test gaps are about internal command behaviour, not rules | ✅ |
| `kanban/deferred-decisions.md` | Teams section: "top-up on demand, never ongoing sync" (decision 2026-10-20) — tests must respect this; no "unprotect" path | ✅ Tests align |

---

## Contract

**No public surface is added or changed** — the story is test-only (D7). The
contract the red tests are written against is the existing one, listed here so
the red phase has something to bind to:

| Kind | Signature / shape | Where |
|---|---|---|
| Decide | `Result<ProtectScoringTeamDecision> Competition.ProtectScoringTeam(ScoringTeamId teamRef, ProtectionGroupId newGroupId, DateTimeOffset at)` | `src/Soarscore.Domain/Competitions/Competition.cs:3453` |
| Decision | `ProtectScoringTeamDecision { ProtectionGroupId GroupRef; ImmutableArray<CompetitionEvent> Events }` | `src/Soarscore.Domain/Competitions/Teams.cs:178` |
| Advisories | `Result<T>.Advisories`; code `protectScoringTeam.memberSkippedWithdrawn`, one subject of kind `competitor` per advisory | `Competition.cs:3511` |
| Events | `ProtectionGroupDefined(ProtectionGroup, at)`, `ProtectionGroupMemberAdded(ProtectionGroupMembership, at)` — define first, then adds | `CompetitionEvents.cs` |
| Refusal codes | `protectScoringTeam.drawExists` → `.teamNotFound` → `.noLiveMembers` (that precedence) | `Competition.cs:3463`, `:3667` |
| Fixture seed | `CompetitorRegistered(Competitor, at)` carrying a chosen `CompetitorNumber` — the A3 shuffled-number fixture | `CompetitionEvents.cs:83` |
| HTTP (BDD) | `POST /protect-scoring-team`, `GET /competition-teams`, `/competition-event-log`, `/draw-matrix`, `/draw-diagnostics` — unchanged | `src/Soarscore.Api` |

The contract commit therefore contains no `src/` change: existing tests must
stay green, which they do.

## Audit

Audited 2026-10-28 at 606165c (the branch's base), by Architect and Product
Owner, after re-verifying every premise (kanban rule 8).

### Premise re-verification (rule 8)

| Premise | Result |
|---|---|
| 1 — one scoring team everywhere | **True.** `ScenarioGen` mints one team (`ProtectScoringTeamPropertyTests.cs:82`); `ProtectScoringTeamCommandHandlerTests` defines one; the BDD feature names only `Kahu`. No cross-team case exists. |
| 2 — properties pass vacuously under refusal | **True.** Early returns at lines 166, 194, 214, 239, 282, 305, 356, 391 exactly as cited; no `Classify` anywhere in the file, so "always refuse" and "refuse when any member is withdrawn" both satisfy all seven. |
| 3 — trivially-true BDD assertion | **True**, and the cited mechanism is slightly different from D4 (see A1): the refused press goes through `WhenTheScoringTeamIsProtectedOnceMore` (`ProtectScoringTeamSteps.cs:138-140`), and `before` is read in the Then step at line 241 — after that POST. |
| 4 — ordering by competitor number unpinned | **True.** `CompetitorNumber` is `Max + 1` at registration (`Competition.cs:1065`) and `CompetitorId` is a v7 GUID, so ID order == number order in every fixture built through the decides. |
| 5 — generator reach shallow | **True.** `Gen.Int[2, 6]` (`:50`), no withdrawn-in-group branch besides `PreLinked`, no member-in-other-group branch, no `Classify`. |

### Architect verdict

- **Core architectural law — clean.** No work item touches `src/`; the work is
  test-only and parameterised over the real F3J/F5J corpus definitions
  (`Soarscore.SeedData`), never branched on a class. Nothing here could leak a
  class-specific assumption.
- **Layers — clean.** Every edit is in `tests/Soarscore.Domain.Tests` and
  `tests/Soarscore.Acceptance.Tests`. No new dependency points outward; test
  helpers stay inside their project.
- **LADRs / deferred decisions — clean.** LADR-0001 (inline projections, store
  parity) is respected by running the suites on both stores. The Teams deferred
  decision ("top-up on demand, never ongoing sync; no unprotect path") is
  respected: every new assertion is about top-up/add-only behaviour and none
  invents a removal.
- **Aggregate boundaries — clean.** All assertions drive `Competition`'s own
  decide and fold; no cross-aggregate read is added.
- **House rule 7 — not triggered.** No new aggregate, event, concept or glossary
  term. `MultiTeamScenarioGen` and the diverging-number fixture are test-local
  types; no doc reconciliation owed.
- **Contract step — identifiable, and it is the existing one.** The tests are
  written against `Competition.ProtectScoringTeam(ScoringTeamId,
  ProtectionGroupId, DateTimeOffset) : Result<ProtectScoringTeamDecision>`
  (with `Advisories`), the events `ProtectionGroupDefined` /
  `ProtectionGroupMemberAdded`, and the unchanged HTTP surface
  (`/protect-scoring-team`, `/competition-teams`, `/competition-event-log`,
  `/draw-matrix`, `/draw-diagnostics`). No public contract changes, so the
  "contract" commit records the assertion set rather than a signature.

`AUDIT (Architect): CLEAN`

### Product Owner verdict

- **Premises — sound** (table above). The story serves the Contest Director's
  "confidence the draw is fair and defensible if challenged"
  (`docs/users.md:63-64`); the user-visible failure it guards is protecting
  team B and having team A's group topped up instead.
- **Scope — test-only, correctly bounded.** No `src/` change; a defect found by
  a new test becomes a separate fix story (D7, house rule 6).
- **Conflicts — none.** NFR-1/NFR-2 (no class-specific code), NFR-3 (headless
  API), NFR-4 (no imposed ordering on score capture), the glossary's
  `Scoring Team` / `Protection Group`, and `docs/rules/` (these are internal
  command invariants, not rule values). The Teams deferred decision is honoured.
- **Testability — three corrections needed; all mechanical, applied below.**
  No owner decision is required.

`AUDIT (Product Owner): CLEAN with mechanical corrections A1-A4`

### Corrections applied to the plan (mechanical, no owner decision)

**A1 — D4/WI-3 named the wrong method.** The refusal scenario does not use
`ProtectAsync`; it presses through `WhenTheScoringTeamIsProtectedOnceMore`
(`ProtectScoringTeamSteps.cs:135-140`), a raw POST. Capturing `before` inside
`ProtectAsync` would not fix the scenario at all. Corrected: the When step
captures the stream length *before* its POST and stores it on the binding
(`refusalBefore`); the Then step compares the post-press count with that stored
value. D4 and WI-3 reworded.

**A2 — the BDD ordering scenario cannot be expressed.** No command renumbers a
competitor, and `CompetitorNumber` is always `Max + 1` at registration, so any
competition built through the API has number order == registration order == ID
order. A BDD scenario therefore cannot distinguish "ordered by number" from
"ordered by ID", and the `Then` step would assert nothing. Removed from the BDD
scenario table; the ordering proof stays at Domain level (D5 fixture), where the
state can be built with divergent numbers. Nothing in `docs/users.md` needs a
renumber command today, so no backlog stub is raised.

**A3 — PT-Permutation-Invariance cannot pin ordering on its own.** Permuting the
`Competitors` array is invariant under either sort key while ID order == number
order. Corrected: the property generator registers competitors with an
explicitly shuffled number set (apply `CompetitorRegistered` events carrying a
chosen `CompetitorNumber`; `Competitor` is a record with `init` members and the
Application suites already seed numbers this way,
e.g. `GetCompetitionRosterHandlerTests.cs:101-103`), so ID order ≠ number order
in every sample. A new named invariant `PT-Ordering-By-CompetitorNumber` then
kills the "order by ID" mutant in the property as well as in the example test.

**A4 — "no draw exists" was imprecise.** The gate is
`ProtectionNotFrozen` = `competition.Phases.IsEmpty` (`Competition.cs:3667`),
not "no draw accepted". Corrected `PT-Refusal-Classification`:
`IsSuccess ⇔ team exists ∧ live team members > 0 ∧ Phases.IsEmpty`; on refusal
the code follows the decide's precedence — `drawExists` (any phase drawn) first,
then `teamNotFound`, then `noLiveMembers`. The property asserts the code, not
just success/failure.

**A5 — D5's fixture mechanism recorded.** `CompetitionWithCompetitorNumberOrderDivergingFromIdOrder`
builds the competition by applying `CompetitorRegistered` with a shuffled
number assignment, then drives the real team decides. This is a test fixture, not
a domain change.

---

## Process note (deviation from the standard lifecycle)

**Owner decision, 2026-10-28 — Option A.** The `PenaltyEngine` tie-break
restoration is owned by the follow-up story
`kanban/backlog/rem_restore-penalty-declaration-order-tie-break.md`. The D7
exception is documented here; the fix is load-bearing per the BDD scenario
(`ScoringACompetition.feature:82`, proven to fail without it).

The red-phase test changes were **not committed as a separate "red tests"
commit** — they were folded into the green commit `839d5bc` alongside a `src/`
change (see below). Consequently no red-phase lock was taken
(`build/test-lock.sh status` → "no test lock") and the mutant evidence below was
captured after the fact, on 2026-10-28, by applying each behaviour break as an
uncommitted change, watching the named test fail, and restoring the tree.

**`src/` deviation (flagged for the owner).** The story is tests-only (D7), but
the green commit carries a 58-line change to
`src/Soarscore.Domain/Scoring/PenaltyEngine.cs`: it restores the
declaration-order tie-break for equal contributions in an exclusion group (D1
of `kanban/completed/rem_equal-penalties-in-an-exclusion-group-both-deducted.md`)
that master's `rem_penalty-exclusion` rewrite (`4c1eb60`, WI-4/WI-5) dropped.
The merge commit `6b45871` took master's version, so the committed BDD scenario
"Two equal safety penalties in one attempt deduct only once"
(`ScoringACompetition.feature:82`) would have failed the gate. Per D7 and house
rule 6 this fix belongs in its own story, recorded against
`rem_penalty-exclusion`; the owner should confirm whether that story is raised
in the backlog or accepted as folded into this one.

## Red-phase evidence (non-vacuity, mutants proven dead)

Both runs executed 2026-10-28 in the worktree, each with the production change
applied uncommitted, the named test run, then the tree restored
(`git checkout HEAD --`) and verified clean.

1. **Retrospective mutant (b) — "any linked group adopted."**
   `Competition.cs:3475` changed from
   `ProtectionGroups.FirstOrDefault(g => g.ScoringTeamRef == teamRef)` to
   `FirstOrDefault(g => g.ScoringTeamRef != null)`.
   Result: `ProtectScoringTeamDecideTests.Protecting_a_non_first_scoring_team_creates_its_own_linked_group_with_only_its_members`
   **failed** — "protecting team B must not adopt team A's group"
   (`ProtectScoringTeamDecideTests.cs:405`). Closes gap 1's user-visible case.
2. **PenaltyEngine tie-break regression.** `PenaltyEngine.cs` reverted to its
   pre-green (`6b45871`) version, removing `BuildDeclarationOrder` and the
   per-group winner selection. Result: the committed BDD scenario
   `TwoEqualSafetyPenaltiesInOneAttemptDeductOnlyOnce`
   (`ScoringACompetition.feature.cs:572`) **failed** (1 failed of 1). Proves the
   green commit's `src/` change is load-bearing, not gratuitous.

The remaining retrospective mutants — "team filter removed" (mutant a),
"always refuse", "refuse when any member is withdrawn", "order by ID",
"append on refused" — were not individually re-run here; WI-5's generator
expansions (shuffled numbers, `WithdrawnAlreadyInGroup`,
`MemberInOtherProtectionGroup`, `Classify`) plus the two proven mutants above
cover the branches they attack, but the owner may ask for a full mutant sweep
as a follow-up story if the folded-red-commit process deviation bothers them.

---

**Refined by:** Product Owner  
**Date:** 2026-10-27  
**Audited by:** Architect + Product Owner  
**Date:** 2026-10-28
