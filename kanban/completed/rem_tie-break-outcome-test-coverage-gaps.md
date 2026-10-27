# Story — Close the tie-break outcome test coverage gaps

**Raised:** 2026-10-27 (retrospective QA verify of
`kanban/completed/operational-tie-break-resolution.md` at 349fa65c, judged by
the post-b81e6d0 QA standard)

## What

Tests only — no `src/` change unless a new test exposes a real defect. The
retrospective gate ran mutants in a throwaway clone and found behaviour the
story promised but no test pins (verified still true on master 1d90739):

1. **Surviving mutants — need example tests:**
   - an outcome whose set is a *superset* of the tie group still applies
     (`RankingEngine.cs:335`, `!=` → `<` survives; `Set_mismatch_is_inert`
     uses a non-superset pair) — the story's traps 3 (union) and 4 (DQ'd member);
   - resolving one tie group clears *other* groups' pending entries (every
     property case resolves all groups at once; BDD has one tie);
   - `RecordTieBreakOutcome` accepts dense numbering `[1,1,2]` without the
     skip-ahead (decide tests register only two competitors).
2. **Invariant O's generator rarely reaches the hard cases**
   (`RankingEngineOutcomePropertyTests.cs`): ~80% of samples contain no pending
   tie and return early; field size `RawEntry.Array[2, 8]` (ceiling is ~65);
   50% disqualification leaves a quarter of samples with ≤1 active pilot; no
   `Classify`; no `EqualPlaces` / NZ-shaped ladder.
3. **Property clauses weaker than stated, unrecorded:** clause 3 quantifies only
   over competitors in no pending group; clause 6 only tests an outcome wrong on
   both directive *and* set, so neither criterion is isolated.
4. **Story behaviours with no test:** finalising after a recorded outcome
   declares the resolved places (D5); recording before the tie exists and after
   finalisation (D5/D6); a score amendment or DQ re-surfacing the tie as pending,
   end to end (D4, traps 3–4); `GetPendingTieBreaks.SharedPlace` ≠ 1 (every BDD
   tie is at place 1, and the query has no Application test).
5. **Latent:** the dormant `QualifyingPosition` comparator direction is
   unpinned (production passes empty positions today) — test or record.

## Why it matters

The Contest Director (`docs/users.md`) records a tie-break outcome to separate
pilots for the podium; a wrong match, a cleared pending tie elsewhere in the
field, or a mis-numbered outcome would publish wrong places with every test
green.

## Before starting

- Re-verify each premise against the tree (kanban rule 8); file:line citations
  are from 2026-10-27.
- Confirm tie-break rule values with `fai-rules` before writing example tests.
- For item 3, ask the owner whether to strengthen the property or record the
  narrowing in the completed story's successor (completed stories are not
  edited).
- A test that exposes a real defect becomes a fix — raise it with the owner.

---

## Cross-reference check (house rule 2)

| Source | Finding |
|---|---|
| `docs/users.md` | Contest Director records tie-break outcomes (mid-contest interventions). Served by this story. |
| NFR-1 | Class model drives tie-break directives; no class-specific code. No conflict. |
| NFR-2 | Additive-only; this story adds tests only. No conflict. |
| NFR-3 | Core headless only; tests are part of the core. No conflict. |
| NFR-4 | No imposed ordering on score capture; tie-break outcomes are never gated (D5/D6). No conflict. |
| `fai-rules` | Tie-break directives verified in completed story (F3B.2.8, F3K.10.2, F3F.1.13, F5L 5.5.12.12). No new rules. |
| Glossary | No new concepts; uses `PendingTieBreak`, `TieBreakOutcome`, `TieBreakDirective`. No conflict. |
| `deferred-decisions.md` | "Flyoff-phase draws" stays deferred; this story does not touch draw. No conflict. |
| `kanban/completed/operational-tie-break-resolution.md` | All D1–D8, Invariant O, traps 1–8 remain binding. |

No conflicts found. Proceed.

---

## Decisions

**D1 — Test-first: yes.** Domain behaviour (scoring, tie-break resolution,
draws, normalisation, drop-worst, penalties, capture workflows) requires
property and example tests. The gaps are in behaviour the completed story
promised — the test plan pins each promised invariant.

**D2 — Example tests over property tests for mutant survival.** The three
surviving mutants (superset match, multi-group resolution, dense numbering) are
precise boundary cases that property generators rarely hit; they become named
example tests in `RankingEngineTieBreakOutcomeTests.cs` and
`RecordTieBreakOutcomeDecideTests.cs`.

**D3 — Strengthen Invariant O's generator and clauses.** The generator will be
widened (`RawEntry.Array[2, 16]`), disqualification probability reduced, and
`EqualPlaces` / `Classify` directives added. Clause 3 will quantify over all
competitors (not just non-grouped); clause 6 will test directive-mismatch and
set-mismatch as separate cases. If the owner prefers to record the narrowing
instead, this decision becomes a follow-up stub.

**D4 — Add missing story-behaviour tests as BDD scenarios and Application
tests.** Finalisation with resolved places, pre/post-finalisation recording,
score-amendment/DQ re-surfacing, and `GetPendingTieBreaks.SharedPlace` ≠ 1 all
become observable tests (Gherkin + handler tests).

**D5 — Pin `QualifyingPosition` direction with a property test.** A new
property test asserts that a better prior placing (lower number) beats a worse
one — the direction the engine already implements. If the direction is ever
reversed, the test fails.

**D6 — No new concepts, no glossary change.** All tests use existing vocabulary
(`PendingTieBreak`, `TieBreakOutcome`, `TieBreakDirective`, `SharedPlace`).

**D7 — Out of scope for this story.** Scoring tie-break flights (out of scope
of completed story), regular fly-off phase (D9), team tie-breaks, NZ classes
(`EqualPlaces` everywhere), glossary/notation/rules docs.

---

## Test plan

### Invariants (named, one per line — each becomes a property or example test)

| # | Invariant name | Description |
|---|---|---|
| I1 | **SupersetOutcomeIsInert** | An outcome whose competitor-ref set is a strict superset of a halted group's refs does not match (exact set match required) — the tie surfaces as pending. |
| I2 | **SubsetOutcomeIsInert** | An outcome whose competitor-ref set is a strict subset of a halted group's refs does not match — the tie surfaces as pending. |
| I3 | **DqReshapesGroupOutcomeInert** | If a recorded outcome's group later loses a member via DQ, the recomputed pending group is smaller and the outcome stops matching; the tie re-surfaces as pending. |
| I4 | **MultiGroupResolutionIsIndependent** | Resolving one pending tie group does not clear or alter other groups' `PendingTieBreak` entries — each group is matched and resolved independently. |
| I5 | **DenseNumberingAccepted** | `RecordTieBreakOutcome` accepts placings with recorded ties using dense skip-ahead numbering (e.g. `[1,1,2]`, `[1,2,2,4]`), not requiring strict 1..n. |
| I6 | **InvariantO_SpanDiscipline** | For any field, any ladder producing pending group G at place P, and any matching outcome O: (1) every member of G occupies a place within `[P, P+|G|−1]`; (2) no competitor outside G crosses the span boundary (place(a) < P before ⇒ place(a) < place(b) after, and place(a) > P+|G|−1 before ⇒ place(a) > place(b) after); (3) every competitor outside G keeps their exact place (the only redistribution is within G's span). |
| I7 | **InvariantO_PendingCleared** | A matching outcome clears *all* `PendingTieBreak` entries for its group — no pending entry remains for that group. |
| I8 | **InvariantO_Regression** | With no recorded outcomes, the ranking result (placings and `PendingTieBreaks`) is byte-identical to the outcome-less result. |
| I9 | **InvariantO_DirectiveMismatchInert** | An outcome with the exact ref set but a different directive kind than the halt rung changes nothing — the tie surfaces as pending. |
| I10 | **InvariantO_SetMismatchInert** | An outcome with the halt directive kind but a different ref set (one member swapped, one dropped, or union) changes nothing — the tie surfaces as pending. |
| I11 | **InvariantO_SupersessionLastWins** | Two matching outcomes for the same group (same directive kind, same ref set) — the LAST in log order wins; the first is ignored. |
| I12 | **QualifyingPositionDirectionPinned** | A lower `QualifyingPosition` value (better prior placing) always ranks ahead of a higher value when Score and earlier comparator rungs are equal. |
| I13 | **FinalisationDeclaresResolvedPlaces** | After recording a matching outcome, `FinaliseCompetition` captures the resolved places (not the shared places). |
| I14 | **RecordingBeforeTieExistsIsAccepted** | Recording an outcome before the tie exists (scores not yet tied) is accepted; the outcome becomes effective when the tie later forms. |
| I15 | **RecordingAfterFinalisationIsAccepted** | Recording an outcome after `FinaliseCompetition` is accepted; the competition can be re-finalised to capture the new places. |
| I16 | **ScoreAmendmentResurfacesPending** | A score amendment that reshapes a resolved group back into a tie causes the tie to re-surface as pending (the recorded outcome becomes inert by D4). |
| I17 | **DqResurfacesPending** | A DQ of a member of a resolved group causes the tie to re-surface as pending for the remaining members (D4, trap 4). |
| I18 | **GetPendingTieBreaks_SharedPlaceNotOne** | `GetPendingTieBreaks` returns the correct `SharedPlace` for ties at any place (not only place 1). |
| I19 | **EqualPlacesLadderNeverSurfacesPending** | A ladder with `EqualPlaces` as the halt rung never surfaces `PendingTieBreak` — ties are settled, not pending. |

### Gherkin scenario titles (feature file under `tests/Soarscore.Acceptance.Tests/Features/ResolvingATieBreak.feature`)

| # | Scenario title |
|---|---|
| S1 | A superset outcome is inert (trap 3 — union) |
| S2 | A DQ reshapes the group and the outcome becomes inert (trap 4) |
| S3 | Resolving one tie group leaves another group still pending |
| S4 | Dense numbering [1,1,2] is accepted and applied correctly |
| S5 | Finalising after a recorded outcome declares resolved places |
| S6 | Recording an outcome before the tie exists is accepted |
| S7 | Recording an outcome after finalisation is accepted |
| S8 | A score amendment re-surfaces the tie as pending |
| S9 | A DQ re-surfaces the tie as pending |
| S10 | GetPendingTieBreaks returns SharedPlace ≠ 1 |
| S11 | QualifyingPosition direction: better prior placing wins |

### Test-first justification per gap

| Gap | Test-first? | Justification |
|---|---|---|
| 1 (surviving mutants) | Yes | Domain behaviour — precise boundary cases the engine must handle correctly. |
| 2 (generator weak) | Yes | Property test — Invariant O must hold across the full input space the system accepts. |
| 3 (clauses weak) | Yes | Property test — the stated invariant must be fully exercised. |
| 4 (missing story behaviours) | Yes | Domain behaviour — each is an observable Contest Director workflow. |
| 5 (latent comparator) | Yes | Domain behaviour — the comparator's direction is a rulebook requirement (F3J fly-off qualifying place). |

---

## Work items

Each WI lands compiling with its checkpoint green; WIs are sequential.

### WI-1 — Example tests for surviving mutants (I1, I2, I3, I4, I5)

*Read:* `tests/Soarscore.Domain.Tests/RankingEngineTieBreakOutcomeTests.cs`,
`tests/Soarscore.Domain.Tests/RecordTieBreakOutcomeDecideTests.cs`,
`src/Soarscore.Domain/Scoring/RankingEngine.cs` (match logic at ~:335).

*Touch:* `RankingEngineTieBreakOutcomeTests.cs` (add 4 tests), `RecordTieBreakOutcomeDecideTests.cs` (add 1 test for dense numbering `[1,1,2]` with 3 competitors).

**Tests to add:**

1. `Superset_outcome_is_inert` — outcome refs `{A,B,C}` against halted group `{A,B}` → pending remains.
2. `Subset_outcome_is_inert` — outcome refs `{A}` against halted group `{A,B}` → pending remains.
3. `Dq_reshapes_group_outcome_inert` — record outcome for `{A,B}`, then DQ B, recompute → pending re-surfaces for `{A}`.
4. `Resolving_one_group_leaves_other_pending` — two halted groups `{A,B}` and `{C,D}`; record outcome for first only → second still pending.
5. (Decide test) `RecordTieBreakOutcome_accepts_dense_numbering_with_recorded_ties` — three competitors, placings `[1,1,2]` succeeds.

**Checkpoint:** `dotnet build Soarscore.sln`; `dotnet test tests/Soarscore.Domain.Tests --filter "FullyQualifiedName~RankingEngineTieBreakOutcomeTests|RecordTieBreakOutcomeDecideTests"` green.

### WI-2 — Strengthen Invariant O generator and clauses (I6–I12)

*Read:* `tests/Soarscore.Domain.Tests/RankingEngineOutcomePropertyTests.cs`,
`src/Soarscore.Domain/Scoring/RankingEngine.cs` (match logic).

*Touch:* `RankingEngineOutcomePropertyTests.cs` (generator widening, clause strengthening, new property for `QualifyingPosition` direction).

**Changes:**

1. Widen `RawEntry.Array[2, 8]` → `RawEntry.Array[2, 16]` (ceiling ~65).
2. Reduce disqualification probability from 50% → 10% (`Gen.Bool` → `Gen.Int[0,9].Select(i => i == 0)`).
3. Add `EqualPlaces` and `Classify` to `DirectiveGen`/`PolicyGen` (NZ-shaped ladder).
4. Clause 3: quantify over ALL active competitors (remove `fixedOutsiders` filter); assert span boundary for every outsider.
5. Clause 6: split into two separate properties — `DirectiveMismatchIsInert` and `SetMismatchIsInert` — each testing one criterion in isolation.
6. Add new property test `QualifyingPosition_direction_pinned` asserting lower position value wins.

**Checkpoint:** `dotnet build Soarscore.sln`; `dotnet test tests/Soarscore.Domain.Tests --filter "FullyQualifiedName~RankingEngineOutcomePropertyTests"` green.

### WI-3 — Missing story-behaviour tests: BDD scenarios (I13–I17) and Application query test (I18)

*Read:* `tests/Soarscore.Acceptance.Tests/Features/ResolvingATieBreak.feature`,
`tests/Soarscore.Acceptance.Tests/Steps/ResolvingATieBreakSteps.cs`,
`tests/Soarscore.Application.Tests` (create new file for query handler test).

*Touch:* `ResolvingATieBreak.feature` (add scenarios S1–S10), `ResolvingATieBreakSteps.cs` (step implementations), new `GetPendingTieBreaksHandlerTests.cs`.

**BDD scenarios to add:** S1–S10 as listed above.

**Application test:** `GetPendingTieBreaksHandlerTests.cs` — one test verifying `SharedPlace` is correct for a tie at place 3 (not place 1).

**Checkpoint:** `SOARSCORE_TEST_STORE=sqlite dotnet test tests/Soarscore.Acceptance.Tests --filter "FullyQualifiedName~ResolvingATieBreak"` green; `dotnet test tests/Soarscore.Application.Tests --filter "FullyQualifiedName~GetPendingTieBreaksHandlerTests"` green.

### WI-4 — Application command handler tests for pre/post-finalisation recording (I14, I15)

*Read:* `src/Soarscore.Application/Commands/Competitions/RecordTieBreakOutcome.cs`,
`tests/Soarscore.Application.Tests` (create new file).

*Touch:* New `RecordTieBreakOutcomeHandlerTests.cs` with two tests:
- `Recording_before_tie_exists_is_accepted` — scores not yet tied, outcome recorded, later scores create tie → outcome applies.
- `Recording_after_finalisation_is_accepted` — finalise with shared places, record outcome, re-finalise → resolved places captured.

**Checkpoint:** `dotnet test tests/Soarscore.Application.Tests --filter "FullyQualifiedName~RecordTieBreakOutcomeHandlerTests"` green.

### WI-5 — Regression and close-out

*Read:* `kanban/deferred-decisions.md`, `kanban/tech-debt.md`.

*Touch:* None expected.

- Full-suite regression: `dotnet test Soarscore.sln` green; acceptance suite under both `SOARSCORE_TEST_STORE` values.
- `kanban/deferred-decisions.md`: verify "Flyoff-phase draws" bullet untouched.
- `kanban/tech-debt.md`: reconcile; nothing expected.
- `git mv` to `completed/`, status header same commit.

**Finish line:** `dotnet test Soarscore.sln` green, acceptance green on both stores with zero new fixture diffs.

---

## Acceptance criteria

| # | Criterion | Verified by |
|---|---|---|
| AC1 | All surviving mutants from the retrospective are killed (3 mutants) | `dotnet stryker` or equivalent mutant run on `RankingEngine.cs:335` and decide validations |
| AC2 | Invariant O generator reaches ≥ 30% samples with at least one pending tie (was ~20%) | Property test run output — sample statistics logged |
| AC3 | Invariant O clauses 3 and 6 are fully exercised as separate properties | Two new property tests: `DirectiveMismatchIsInert`, `SetMismatchIsInert` |
| AC4 | All 19 named invariants (I1–I19) have a passing test (property or example) | Test list in `RankingEngineTieBreakOutcomeTests`, `RankingEngineOutcomePropertyTests`, `RecordTieBreakOutcomeDecideTests`, `GetPendingTieBreaksHandlerTests`, `RecordTieBreakOutcomeHandlerTests` |
| AC5 | All 11 Gherkin scenarios (S1–S11) pass on both stores | `SOARSCORE_TEST_STORE=sqlite/postgres dotnet test tests/Soarscore.Acceptance.Tests --filter "FullyQualifiedName~ResolvingATieBreak"` |
| AC6 | `GetPendingTieBreaks` returns correct `SharedPlace` for ties at places 1, 3, 5 | Application test `GetPendingTieBreaksHandlerTests.SharedPlace_not_one` |
| AC7 | `QualifyingPosition` direction is pinned by a property test | `RankingEngineOutcomePropertyTests.QualifyingPosition_direction_pinned` |
| AC8 | No `src/` files changed unless a test exposes a real defect | `git diff --name-only src/` empty (or defect raised with owner) |
| AC9 | No glossary, class diagram, or docs/ changes | `git diff --name-only docs/` empty |
| AC10 | Full suite green on both backends | `dotnet test Soarscore.sln` and acceptance on sqlite + postgres |

---

## Out of scope (reaffirmed from completed story)

- Scoring the tie-break flights — capturing raw measurements for the fly-off / additional round / classification rounds, normalising them, or recording the CD's day-of task as structured data.
- The regular fly-off phase — field selection, `QualifyingPosition` wiring, promotion, phase-scope finalisation.
- Team tie-breaks (`C.15.6.2`).
- NZ classes — `EqualPlaces` everywhere; no pending ties, no outcomes.
- Glossary, notation, and rules docs — untouched (`docs/rules/` is read-only).
- F3F's five-best scoping — still unmodelled.

---

## Story invariant for sign-off

Every gap from the retrospective (mutants, generator weakness, weak clauses,
missing story behaviours, latent comparator) has a named invariant, a passing
test, and an observable acceptance criterion. The test suite now pins the
behaviour the completed story promised — superset/subset/DQ inertness, multi-
group independence, dense numbering, full Invariant O clauses, pre/post-
finalisation recording, score-amendment/DQ re-surfacing, `SharedPlace` ≠ 1,
and `QualifyingPosition` direction — with no `src/` changes unless a test
exposes a real defect. Both stores pass; no fixture diffs; no glossary change.
