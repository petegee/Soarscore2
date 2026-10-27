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
| D4 | BDD fix: in `ProtectScoringTeamSteps.ProtectAsync`, capture `before = await CompetitionEventCountAsync()` **before** the POST, not after. The existing `Press` record already carries `Before` and `After`; the When step must populate `Before` correctly. |
| D5 | Ordering fixture: add a `DecideTests` fixture (`CompetitionWithCompetitorNumberOrderDivergingFromIdOrder`) that registers competitors, then re-orders their `CompetitorNumber` via a helper so number order ≠ ID order. Use it for: (a) `ProtectionGroupMemberAdded` events are emitted in number order, (b) advisories are ordered by number. |
| D6 | Generator expansion: widen `ScenarioGen.CompetitorCount` to `Gen.Int[2, 16]` (scale ceiling is 65; 16 is the largest practical generator size that keeps CsCheck fast). Add `WithdrawnAlreadyInGroup` and `MemberInOtherProtectionGroup` branches. Add a `Classify("refused" | "succeeded")` dimension so properties assert the correct branch. |
| D7 | No `src/` changes. If any new test exposes a real defect, raise it with the owner (per house rule 6) — the defect becomes a separate fix story. |

## Test plan

**Test-first: yes** (D1). This is domain behaviour — the `ProtectScoringTeam` command's contract.

### Named invariants (property tests)

| Invariant | Description |
|-----------|-------------|
| `PT-CrossTeam-Isolation` | When multiple scoring teams exist, protecting team *T* creates/tops up *only* the protection group whose `ScoringTeamRef == T`, and that group receives *exactly* the live members of *T*. |
| `PT-Refusal-Classification` | `IsSuccess == (live team members > 0 && no draw exists && team exists)`. Refused presses produce zero events; succeeded presses produce ≥0 events (0 on clean no-op, ≥1 on define or top-up). |
| `PT-VirginGroup-ExactLiveMembers` | A virgin group (created by this press, no manual edit, no team departure since) holds *exactly* the live team members — no more, no fewer. |
| `PT-TopUp-OnlyAdds` | A later press on the same team only ever adds missing live members; never removes; never changes the group's name or link. |
| `PT-Name-Uniquifies` | The derived name is the base `"{TeamName} (team)"` if free, otherwise the smallest free integer suffix `"{TeamName} (team) N"` (case-insensitive). |
| `PT-Events-WellFormed` | Events are at most one `ProtectionGroupDefined` (first) followed by `ProtectionGroupMemberAdded` for each added member; all `GroupRef` equal the returned group; all competitors are live. |
| `PT-Advisories-ExactlyWithdrawnNonMembers` | Advisories are `protectScoringTeam.memberSkippedWithdrawn`, one per withdrawn team member not already in the group, ordered by competitor number. |
| `PT-Permutation-Invariance` | The decision (success/failure, group ref, events, advisories) is invariant under permuting the input arrays (memberships, groups, competitors). |
| `PT-WithdrawnAlreadyInGroup-NoAdvisoryNoise` | A withdrawn member already in the group produces no advisory and no event on re-press. |
| `PT-MemberInOtherProtectionGroup-StillAdded` | A team member who also belongs to a different protection group is still added to the team's linked group (many-to-many membership is allowed). |

### Scenarios (BDD — `tests/Soarscore.Acceptance.Tests/Features/ScoringTeams.feature`)

| Scenario title | User-facing behaviour |
|----------------|----------------------|
| `Protecting a non-first scoring team keeps only its members apart` | Cross-team isolation (D2) |
| `A refused press produces no events and leaves the competition unchanged` | Refusal classification (D3) |
| `Protection refused because draw exists does not append events` | BDD fix (D4) — this scenario already exists; its assertion must become non-trivial |
| `Added members and advisories are ordered by competitor number, not ID` | Ordering fixture (D5) |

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
| WI-3 | Fix BDD `ProtectAsync` to capture `before` event count *before* the POST. | `ProtectScoringTeamSteps.cs` |
| WI-4 | Add `CompetitionWithCompetitorNumberOrderDivergingFromIdOrder` fixture; add property/example test asserting adds and advisories are ordered by competitor number. | `ProtectScoringTeamPropertyTests.cs`, `ProtectScoringTeamDecideTests.cs`, `TeamsDecideTests.cs` (fixture helper) |
| WI-5 | Widen `ScenarioGen.CompetitorCount` to `[2, 16]`; add `WithdrawnAlreadyInGroup` and `MemberInOtherProtectionGroup` branches; verify mutants die. | `ProtectScoringTeamPropertyTests.cs` |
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

**Refined by:** Product Owner  
**Date:** 2026-10-27  
**Status:** Ready for `/start-story`
