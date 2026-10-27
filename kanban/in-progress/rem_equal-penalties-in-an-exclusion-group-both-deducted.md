# Story — Deduct only one penalty when equal penalties share an exclusion group

**Started:** 2026-10-27 · **Raised:** 2026-10-27 (retrospective QA verify of
`kanban/completed/scoring-service-plan.md` at 3f85b182; reproduced by probe on
master c6d5c55) · **Refined:** 2026-10-27

## What

A bug. `PenaltyEngine.ResolveExclusion` suppresses a penalty in an exclusion
group only when its deduction is *strictly less* than the group's largest
(`src/Soarscore.Domain/Scoring/PenaltyEngine.cs:283`,
`info.TotalDeduction < max`). When two or more penalties in one group tie at
the largest, none is suppressed and every one of them is deducted. Both
pipeline stages share this path (`:85` raw, `:164` aggregate).

Fix: when contributions tie at a group's largest, exactly one survives. The
engine is class-generic (core law, NFR-1/NFR-2): the fix is in exclusion-group
semantics, and no seed class changes.

**Reach (re-verified 2026-10-27).** Every seed class with an exclusion group can
hit a tie:

| Class | Group | Tie that over-deducts today | Rule |
|---|---|---|---|
| F3K (`SeedF3K.cs:293-296`) | `safetyInfraction` | any two of the three 100s → 200 | `F3K.4.3`: only the highest applies |
| NZ F3K NDC (`SeedNzF3kNdc.cs:166-169`) | `safetyInfraction` | same as F3K → 200 | `F3K.4.3` |
| NZ F5K NDC (`SeedF5kNdc.cs:378-380`) | `safetyInfraction` | object + person-outside, 100 + 100 → 200 | `NZ.7.8(q)`: only the highest applies |
| F3J (`SeedF3J.cs:180-182`) | `safetyRules` | object + safety space not left, 300 + 300 → 600 | `F3J.2.4 c` (see D2) |
| F3F (`SeedF3F.cs:117-130`) | `safetyMax` | ten crossings (10 × 100) + person contact (1000) → 2000 | `F3F.1.10` per the seed's reading: "deducts 1000 and no more" |

**Correction to the stub (2026-10-27).** The stub asked the owner which tied
penalty survives, because the score breakdown or event log might name it. They
don't. `PenaltyApplication` and `RawPenaltyApplication`
(`ScoringResultTypes.cs:217-234`) carry only the total deduction and the
Disqualify flag, and exclusion groups admit only DeductPoints effects (adoption
check 16). The survivor among equals can't be seen from outside the engine, so
the choice is an implementation detail. It only has to be deterministic (D1).

## Why it matters

The Contest Director and Scorer (`docs/users.md` §2, §3) publish results that
must follow the rules. Today a pilot with two equal safety infractions in one
attempt loses double. In F3K that is 200 instead of 100, which changes totals
and can change places, in five seed classes including two NZ ones.

## Decisions (owner, 2026-10-27)

D1–D3 approved by the owner as written below.

- **D1 — Which tied penalty survives.** The first in the class definition's
  declaration order — a group-independent total order over definitions. This keeps
  the result deterministic and independent of recording order (the engine's
  existing "result does not depend on evaluation order" promise,
  `PenaltyEngine.cs:13-15`). It isn't visible to any user (see the correction
  above).
- **D2 — F3J "safety space not left" stays in the exclusion group.**
  `docs/rules/f3j.md` notes that whether `F3J.2.4 d` falls inside the
  single-penalty clause is a reading, not something the rule states. The seed
  already reads it that way; this story doesn't revisit it. The fix does change
  F3J's object + space-not-left case from 600 to 300, which is what that reading
  means. The owner confirmed the reading stands.
- **D3 — Scope stays per Entry.** The rules say "per flight attempt". The engine
  applies exclusion per Entry, because a recorded penalty carries no flight
  coordinate (`Shared.cs:41`, `ScoringService.cs:789-793` groups Flight- and
  Entry-scoped penalties by infraction type). That is a separate gap with its
  own story:
  `kanban/in-progress/rem_penalty-exclusion-is-per-entry-not-per-attempt.md`.
- **D4 — Pre-existing cross-group dominance hole.** A definition strictly
  dominated in every group it belongs to is suppressed from all of them, leaving
  a group with no survivor (e.g., X,Y ∈ {A,B} at 100; Z ∈ {B} at 500 → X,Y
  suppressed in B → A deducts 0). This is a separate pre-existing bug, not a tie
  bug. It has its own backlog stub:
  `kanban/backlog/rem_penalty-cross-group-dominance-under-deducts.md` (house
  rule 6). This story's scope stops at the tie fix.

## Test plan

- **Test-first: yes.** This is penalty arithmetic (domain behaviour). The new
  tests must fail on master because of the tie, and pass after the fix.
- **Invariants** (CsCheck, `tests/Soarscore.Domain.Tests/PenaltyEnginePropertyTests.cs`):
    - **EX-1 One deduction per group (single-group definitions):** for definitions
      that each belong to a single exclusion group, a group's surviving deduction
      equals its largest single accrued contribution. It is never a sum of
      members.
    - **EX-1b Overlapping groups: conjunctive max rule:** for definitions in
      multiple groups, a definition survives only if it is the maximum in every
      group it belongs to. The generator's `Classify` tags this case and its
      boundary (where a group's surviving deduction may be strictly less than its
      largest contribution) so the pre-existing boundary is visible.
    - **EX-2 Ties are neutral:** recording an extra penalty whose accrued
      contribution equals its group's current largest never changes the deduction.
    - **EX-3 Order independence:** the deduction doesn't depend on the order in
      which penalties were recorded.
    - **EX-4 Stage parity holds with ties:** for the same recorded set, the raw
      stage's surviving deduction equals the aggregate stage's. The existing
      property stays, and its generator now produces ties.
    - **EX-5 Ungrouped penalties are untouched:** a definition in no exclusion
      group always deducts its full accrued contribution.
    - **Generator:** the current definitions (50/180/500/320/125) can never tie.
      Add equal-valued definitions per group, a three-way tie, a
      PerOccurrence × n that equals a OncePerAttempt value, and a definition in two
      overlapping groups. Make the coverage visible with `Classify` (tie / no tie;
      group sizes; overlapping-group boundary).
- **Example tests** (`tests/Soarscore.Domain.Tests/PenaltyEngineTests.cs`, rule
  cited in each test name or comment, values from `fai-rules`):
    - F3K: object contact 100 + person outside 100 in one attempt → 100 (`F3K.4.3`).
    - F3K: person inside 300 + object 100 → 300 (`F3K.4.3`'s own example).
    - F3K: three 100s → 100.
    - NZ F5K NDC: object 100 + person outside 100 → 100 (`NZ.7.8(q)`).
    - F3J: object 300 + safety space not left 300 → 300 (`F3J.2.4 c`, per D2).
    - F3F: ten crossings + person contact → 1000 (`F3F.1.10`).
- **Scenarios** (`tests/Soarscore.Acceptance.Tests/Features/ScoringACompetition.feature`,
  both stores):
    - "Two equal safety penalties in one attempt deduct only once" — an F3K
      competitor penalised for an object contact and a person contact outside the
      safety area loses 100, not 200, and the leaderboard reflects it.

## Work items

- **WI-1** Red tests (QA, author mode): the EX-1…EX-5 properties with the
  extended generator, the example tests and the scenario above. Prove each fails
  on master for the right reason: over-deduction on a tie, not a compile or
  fixture fault.
  **Red commit:** cc35d2f
- **WI-2** Fix `PenaltyEngine.ResolveExclusion` so that among contributions tied
  at a group's largest, exactly one survives (D1). The single-pass,
  order-independent shape stays, and both stages pick up the fix through the
  shared path. Watch overlapping groups (F3F's person contact sits in both
  `contact` and `safetyMax`). If each group picks its tie-winner independently,
  two groups can each suppress the other's winner, leaving a tied group with no
  survivor and the pilot under-penalised. The F3F example test and the
  overlapping-group generator case must cover this. Put the tie-break design to
  the architect at `/start-story` (done: group-independent total order, D1).
  **Note:** the pre-existing cross-group dominance hole (D4) is out of scope.
- **WI-3** Re-run the GliderScore replay scenarios on both stores, and confirm
  no fixture changes total. If one does, stop and take it to the owner: that
  fixture would be recording a double deduction as GliderScore computed it.

## Acceptance criteria

- Scoring an F3K competition where one competitor has two 100-point safety
  penalties in one entry gives a total exactly 100 below the same competition
  without them, through `/score-competition` on both stores.
- Every example test above passes, each with its rule cited.
- EX-1…EX-5 pass, and the generator's `Classify` output shows ties being
  produced.
- All 13 GliderScore replay scenarios pass unchanged, or a changed one is
  taken to the owner (WI-3).
- No seed class definition and no `docs/` file changes.