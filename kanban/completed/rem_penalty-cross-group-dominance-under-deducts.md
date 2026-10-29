# Story — A group deducts less than its largest contribution when its winner loses another group

**Started:** 2026-10-28 · **Raised:** 2026-10-27 (discovered during architect audit of
`kanban/completed/rem_equal-penalties-in-an-exclusion-group-both-deducted.md`
at D4) · **Refined:** 2026-10-28

## What

A pre-existing boundary in the conjunctive exclusion rule. `PenaltyEngine.ResolveExclusion`
(`src/Soarscore.Domain/Scoring/PenaltyEngine.cs:247-312`) suppresses a penalty
definition only when it is the chosen winner in *every* exclusion group it
belongs to. A definition that is dominated in one group is therefore suppressed
from *all* of them — including a group where it was the largest — and that group
can be left with no survivor at all, deducting 0 instead of its largest
contribution.

Two shapes, both live at HEAD:

- **Strictly dominated** — a definition that belongs to several groups and is
  strictly dominated in *every* one of them is suppressed everywhere. Worked
  example (F3F-like geometry): Group A = {X, Y}; Group B = {X, Y, Z};
  accrued X = 100, Y = 100, Z = 500. X and Y are the max in A (100) but lose
  B strictly (Z = 500). Conjunctive rule: X and Y fail B → both suppressed.
  Group A has no survivor → A deducts 0. Total = 500 (Z only). The pilot is
  under-penalised by 100.
- **Tie-induced** — a definition that wins one group by tie-break and is the
  sole maximum in another gets suppressed (the other group's tie-break went to
  a different member), leaving the other group with no survivor, deducting 0
  despite its largest contribution. The tie fix in
  `rem_equal-penalties-in-an-exclusion-group-both-deducted.md` (D1) widens
  this shape: before it, tied members both survived, so no tie could suppress a
  group's other winner. *Dated correction 2026-10-28: the `EX-2` example was
  deleted with the EX-1..EX-5 properties (commit `4c1eb602`); WI-4's named
  example test exhibits the same pB×3 vs pC geometry — `overlapGroup`'s 300
  (pC) lost because pC loses the `tieGroup` tie.*

The engine is class-generic (core law, NFR-1/NFR-2): the question is not
whether a particular class is wrong, but whether the conjunctive "max in every
group" suppression rule itself is what the sport's rules require.

**Users served:** Contest Director (publishes results that must follow the
rulebook, `docs/users.md` §2 — "Trustworthy, final results they can lock,
publish and stand behind"), Scorer (records the raw infraction; the system
applies the penalty arithmetic — `docs/users.md` §3), Pilot (fair placings — a
missed deduction changes totals and can change places).

## Why it matters

A pilot with a genuine safety infraction in one group can walk away with zero
deduction for that group because the same infraction is dominated in another
group. In F3F geometry this is plausible: `person contact` (1000) sits in both
`contact` and `safetyMax`; if a larger infraction ever appeared in `contact`,
person contact would be strictly dominated there and lose `safetyMax` too —
leaving `safetyMax` with no survivor. Whether that is a *bug* or an *accepted
consequence of the group model* is the decision this story exists to take (D1).

## Before starting (kanban rule 8 — re-verify premises)

- `PenaltyEngine.ResolveExclusion` (`PenaltyEngine.cs:288-371` — *drifted from
  247-312 as of 2026-10-28, per-attempt story rewrite*) implements the
  conjunctive rule: a definition survives iff it is the chosen winner (max,
  tie-broken by declaration order) in every group it belongs to. `internal
  static`, called from both stages (`:97` raw, `:174` aggregate — *drifted from
  :88/:170*). **Verified 2026-10-28: semantics unchanged — conjunctive
  `ExclusionGroups.All(groupName => groupWinner[groupName].Equals(def))`.**
- **EX-1b — FALSE as of 2026-10-28 (dated correction, kanban rule 8):** the
  `EX-1b` tests and the whole `Classify`/`TieFixDefinitions` machinery were
  deleted by commit `4c1eb602` (the per-attempt story's test rewrite) and exist
  nowhere in the tree. What pins the rule today:
  `Exclusion_group_only_largest_survives` and
  `Exclusion_group_only_largest_survives_at_raw_stage`
  (`PenaltyEngineTests.cs:119, :318`) — single-group only; no overlapping-group
  property and no boundary-shape visibility exists. WI-4 must therefore pin
  CD-3 (the conjunctive rule itself) as well as the boundary shapes, and add
  the `Classify`-style visibility from scratch.
- Adoption check 16 (`CheckExclusionGroupsAreDeductOnly`,
  `src/Soarscore.Application/Commands/CompetitionClasses/ClassDefinitionValidation.cs:462`
  — *drifted from `Domain/PublishedClassDefinition:456-479`; the check moved to
  the Application layer*) requires every member of an exclusion group to be
  DeductPoints-only — so suppression never touches Zero* or Disqualify.
- `PenaltyDefinition.ExclusionGroups` (`ClassDefinition.cs:100` — *drifted
  from 90-100*) is an `ImmutableArray<string>`, modelling exclusion as pairwise
  rather than an equivalence class (F28).
- The per-attempt story (now `kanban/completed/`; it was in-progress when this
  story was written)
  splits penalty sets by attempt; this story's suppression runs over whatever
  accrued set the engine receives, so it composes with either stage.
- F3F seed (`tools/Soarscore.SeedData/SeedF3F.cs:114-132` — *verified
  2026-10-28: definitions at :116-129, content unchanged*) declares
  `safetyPlaneCrossing` (PerOccurrence, 100, group `safetyMax`),
  `safetyAreaObjectContact` (100, group `contact`), and
  `safetyAreaPersonContact` (1000, groups `contact` + `safetyMax`). The cap
  story (`kanban/completed/rem_f3f-penalty-cap-exceeds-1000.md`) may change the
  crossings' accrued value; if it lands, re-check the worked example's numbers.
- Rule text: F3K.4.3 ("only the highest applies", `docs/rules/f3k.md:57-59`),
  F3J.2.4 c (`docs/rules/f3j.md`), F3F.1.10 (source doc
  `docs/rules/source-docs/f3-soaring-2025.md:722-740`). None of these states
  cross-group behaviour; the group structure is the class's encoding of the rule
  (NFR-1).

## Cross-reference check (house rule 2)

| Source | Check | Result |
|---|---|---|
| `docs/users.md` §2, §3 | Contest Director needs trustworthy penalty results; Scorer records raw infractions, the system applies the arithmetic | ✅ Resolved by D1 (owner decision, 2026-10-28): under-penalisation in the dominance case is an accepted consequence of the group model, not a rule violation; the boundary stays pinned by tests (WI-4) |
| `docs/users.md` §4 (Pilot) | Fair placings | ✅ Resolved by D1 (owner decision, 2026-10-28): same accepted consequence; any future rule change goes through WI-6's rule-change story |
| NFR-1 | All class variance in the class model, not core code | ✅ The conjunctive rule is generic; if a fix is approved it must stay generic (no branch on class) |
| NFR-2 | Additive-only extension | ✅ If a fix lands, it is a change to exclusion semantics shared by all classes, not a per-class edit; existing definitions keep their shape |
| NFR-3 | Headless core, no UX | ✅ No UI or device assumption |
| NFR-4 | No imposed ordering on capture | ✅ Suppression is arithmetic over the recorded set; no temporal gate |
| `docs/rules/` (F3K.4.3, F3J.2.4 c, F3F.1.10) | "only the highest applies" within a group | ✅ `fai-rules` ruling recorded (2026-10-28, in Owner decision on D1): the rules are per-group — F3K.4.3 "only the highest penalty will be applied" constrains within an attempt, and none of F3K.4.3, F3J.2.4 c or F3F.1.10 states that a dominated penalty must still apply in its other group — so conjunctive suppression across groups is a consistent reading, not a rule violation |
| Glossary "Penalty" | Penalty records the infraction; cost and application defined by class rules | ✅ No new concept; "exclusion group" is already the class's term for competing penalties |
| `deferred-decisions.md` (Annulments and penalties) | No conflicting settled decision | ✅ Clean (searched "exclusion", "dominance", "conjunctive") |
| `kanban/completed/rem_penalty-exclusion-is-per-entry-not-per-attempt.md` | Per-attempt exclusion splits penalty sets | ✅ Composes — suppression runs over whatever accrued set it receives |
| `kanban/completed/rem_f3f-penalty-cap-exceeds-1000.md` | Cap may change crossings' accrued value | ⚠️ Interacts — re-verify the worked example if the cap lands first |

**No new domain concept needed** — "exclusion group", "suppression" and
"contribution" are already in the model and glossary. If the owner approves a
rule change that needs a new concept (e.g. a "group floor"), that lands as a
separate story with its own glossary/class-diagram reconciliation (house rule 7).

## Decisions (proposed — D1 open for the owner)

D1 is an open question for the owner; D2/D3 are only relevant if D1 chooses a
fix. D4 is a standing guard.

- **D1 — Accept the boundary, or change the rule (OPEN, needs `fai-rules`
  ruling + owner decision).** Does the product accept that a group may deduct 0
  when its largest contribution is dominated in another group, or does it want
  the suppression rule changed?
  - **Option A (recommended): accept the boundary as documented.** The
    conjunctive "max in every group" is the engine's consistent reading of
    "only the highest applies", and the rules only constrain within a single
    group — nothing in `docs/rules/` states that a dominated penalty must still
    apply in its other group. Under-penalisation in the dominance case is an
    accepted consequence of the group model, not a rule violation. The boundary
    stays pinned by the new example tests (WI-4) so any future
    change is visible. No engine change; no seed class change.
  - **Option B: change the rule.** Either (i) per-group independent winners with
    deduplication by penalty identity (each group deducts its own max unless
    that penalty is strictly dominated in *that same* group), or (ii) a "group
    floor" forcing every group to deduct at least its largest contribution.
    Both change totals and need architect review (the dedup/over-penalisation
    risk: a penalty could be deducted once via one group while a larger penalty
    in another group also deducts, double-counting the same infraction across
    groups). This does *not* ship in this story — it opens a separate backlog
    story (WI-5) so the replay impact and the rule interpretation are argued on
    their own terms.
  Recommendation: **A**, because the rules' wording is per-group and the engine's
  reading is internally consistent; changing it would need a rulebook clause
  that does not exist today, and would silently re-score existing fixtures. If
  the owner picks B, WI-2's `fai-rules` ruling must first state which shape
  (i) or (ii) the rule implies.

- **D2 — If Option B: which fix shape (only if D1 chooses B).** Per-group
  independent winners (i) vs group floor (ii). The architect must settle the
  dedup rule: a multi-group penalty that wins one group but loses another is
  deducted once via the group it wins, and the losing group's next candidate
  (if any) is *not* auto-promoted (otherwise the same infraction is counted
  twice). Settle before implementation; do not bundle into this story.

- **D3 — Documentation of the conjunctive semantics (only if Option A).** If
  the boundary is accepted, the conjunctive rule becomes a stated property of
  exclusion groups: `docs/competition-class-notation.md` (exclusion-group
  section) and `docs/soaring-domain-class-diagram.md` (PenaltyDefinition) gain
  one sentence each stating that a definition survives only if it is the chosen
  winner in *every* group it belongs to, and that a group left with no survivor
  deducts 0. Structural change and docs are one change (house rule 7); owner
  approval required before editing docs.

- **D4 — Standing guard.** Whatever D1 decides, `ResolveExclusion` stays
  single-pass and order-independent, and both stages keep sharing it. No
  per-class branching (core law, NFR-1).

## Test plan

- **Test-first: no on the default (Option A) path.** This story adds
  regression/documentation tests that pass on the current engine and records a
  decision; there is no production code change for them to go red against. The
  tie-bug red/green pin is WI-4's own example tests (this story) — *dated
  correction 2026-10-28: the `EX-1b` property from
  `rem_equal-penalties-in-an-exclusion-group-both-deducted.md` was deleted by
  commit `4c1eb602` and no longer exists in the tree.* **If the owner approves
  Option B, that work is a separate story and is test-first: yes** (new property
  + example tests fail on master because of the missing floor, pass after it).
- **Invariants** (CsCheck / example tests in
  `tests/Soarscore.Domain.Tests/PenaltyEngineTests.cs` and
  `PenaltyEnginePropertyTests.cs`):
  - **CD-1 Strictly dominated suppression:** a definition that is strictly
    dominated in every group it belongs to is suppressed from all of them; a
    group whose members are all suppressed deducts 0. Pinned by an example
    test using the worked example above (X = 100, Y = 100, Z = 500).
  - **CD-2 Tie-induced group hole:** a definition that wins one group by
    tie-break and is the sole maximum in another is suppressed, leaving the
    other group with no survivor and a 0 deduction despite its largest
    contribution. Exhibited by WI-4's named example test (the pB×3 vs pC
    geometry — the pre-existing `EX-2` example that first showed it was deleted
    by commit `4c1eb602`).
  - **CD-3 Conjunctive rule:** a definition survives iff it is the chosen
    winner (max, tie-broken by declaration order) in every group it belongs to
    — *dated correction 2026-10-28: the `ExpectedDeduction` oracle was deleted
    with the EX-1..EX-5 properties (commit `4c1eb602`) and no longer encodes
    this; WI-4 re-creates the pin directly.*
  - **CD-4 Stage parity:** raw and aggregate stages agree on the surviving set
    (modulo the D4 floor) for the boundary cases.
  - **CD-5 Order independence:** the deduction is independent of recording order
    for the boundary cases.
  - **Generator visibility:** *Amended 2026-10-28 (as built, see Contract):* the
    delivered design is a deterministic classifier pin, not a sampled label
    stream — a test-side classifier over recorded sets
    (`StrictlyDominatedHole`, `TieInducedHole`, `OverlappingGroupBoundary`,
    `None`) over a boundary-capable vocabulary, one sampled property asserting
    every classified case matches an independently re-derived deduction oracle,
    and one deterministic fact pinning the classifier's labels on hand-built
    boundary cases (no sampling flake). Nothing asserts the sampled stream
    contains both shapes; a vocabulary drift that made them unsampleable would
    fail the deterministic pin, not the sampler.
- **Scenarios:** none added at the acceptance level by this story. The
  boundary is an engine-level semantic, pinned by the domain tests above
  (WI-4). Adding a BDD scenario that asserts "a group deducts 0" would enshrine
  a possibly-unwanted behaviour as user-facing; if the owner approves Option B,
  the rule-change story adds its own scenario then. If the owner wants the
  boundary surfaced to the Contest Director (e.g. as a warning on the results),
  that is a separate read-side story, not this one.

## Work items

- **WI-1** (already done, reference only) — *dated correction 2026-10-28: the
  `EX-1b` property this item cites was deleted by commit `4c1eb602`; the
  conjunctive behaviour and `Classify` visibility are now pinned by this
  story's own WI-4 tests.* No new work; cited as the evidence for D1.
- **WI-2** `fai-rules` ruling on D1: confirm against F3K.4.3, F3J.2.4 c and
  F3F.1.10 whether the rules require a group to always deduct its largest
  contribution, or whether conjunctive suppression across groups is the intended
  reading. Record the ruling (or "silent — needs clarification") here. **Blocks
  WI-3.**
- **WI-3** Owner decision on D1 (WI-2's ruling in hand): accept the boundary
  (Option A) or open a rule-change story (Option B). Record the decision and
  date in this file. **Blocks WI-4 / WI-5.**
- **WI-4** If Option A: add the named example tests for the strictly-dominated
  and tie-induced shapes in `PenaltyEngineTests.cs` (CD-1, CD-2), with the
  rule cited in each test name or comment; add CD-4/CD-5 coverage and the
  `Classify` visibility (CD-1/CD-2 labels) in `PenaltyEnginePropertyTests.cs`.
  No engine change; no seed class change.
- **WI-5** If Option A: reconcile docs (D3) — one sentence each in
  `docs/competition-class-notation.md` and `docs/soaring-domain-class-diagram.md`
  stating the conjunctive semantics. Owner approval required before editing docs
  (house rules 4, 7); commit as one change with WI-4.
- **WI-6** If Option B: do *not* implement here. Open a new backlog stub
  (`rem_penalty-cross-group-dominance-rule-change.md`) carrying D2's design
  question, the architect review, the property (test-first: yes), the
  implementation, and the replay re-run. This story closes as "decision taken:
  open rule-change story" and is moved to `completed/`.
- **WI-7** Re-run the GliderScore replay scenarios on both stores (PostgreSQL
  and SQLite) to confirm no fixture total changes (expected: none on either
  path, since this story changes no arithmetic). If one changes, stop and take
  it to the owner.

## Acceptance criteria

- WI-2's `fai-rules` ruling is recorded in this file (a sentence, with the
  rule refs it rests on, or "silent — needs clarification").
- WI-3's owner decision is recorded in this file with a date (Option A or
  Option B), and the file's status reflects it.
- If Option A: CD-1…CD-5 are satisfied, with the new example tests passing and
  citing their rule, and the `Classify` output visibly producing both boundary
  shapes. All existing Domain/Application/Infrastructure/Acceptance tests pass
  on PostgreSQL and SQLite.
- If Option A: no seed class definition changes; docs changes (WI-5) present
  only with owner approval recorded.
- If Option B: this story closes with a pointer to the new rule-change stub
  (WI-6), and no code changes land under this story's name.
- GliderScore replay scenarios pass unchanged on both stores (WI-7), or a
  changed one is taken to the owner.

## Owner decision on D1 (2026-10-28)

**Option A — accept the boundary as documented** (the decision was taken on the
substance "only the highest penalty applies; a group whose largest contribution
is dominated in another group deducts 0", which is this story's Option A).

- No engine change, no seed class change. Under-penalisation in the dominance
  case is an accepted consequence of the group model, not a rule violation
  (`F3K.4.3`: "only the highest penalty will be applied" — the rules constrain
  within an attempt, and nothing states a dominated penalty must still apply in
  its other group).
- The boundary stays pinned by `EX-1b` and the new example tests (WI-4) so any
  future change is visible. D2/D3 (a rule change) are moot; D4 (standing
  guard) still applies.
  *Dated correction 2026-10-28: the `EX-1b` pin was deleted by commit
  `4c1eb602` — the pin is WI-4's example tests alone.*

## Audit (2026-10-28)

### Architect (audit mode)

Checked against the core law (no class-specific code in the core), the layer
rules, LADR-0001…0004 and the aggregate boundaries:

- **Core law — clean.** Option A is test-only: WI-4 adds regression/visibility
  tests for a *generic* engine behaviour (conjunctive exclusion suppression)
  using synthetic definitions, not F3F/F3K shapes; no work item adds or edits
  class-specific code, and WI-4 explicitly forbids a seed class change.
- **Layer rules — clean.** All new tests sit in `tests/Soarscore.Domain.Tests/`
  (`PenaltyEngineTests.cs`, `PenaltyEnginePropertyTests.cs`); the code under
  test is `src/Soarscore.Domain/Scoring/PenaltyEngine.cs`. Domain.Tests
  references Domain only; no dependency points outward.
- **LADRs — clean.** No store, representation or auth change. WI-5's docs
  sentence is moot under the owner's D1 decision (2026-10-28), which records
  tests as the pin and no docs change — so nothing touches `docs/` (house
  rules 3, 4, 7 satisfied by not editing).
- **Aggregate boundaries — clean.** No new aggregate, event or glossary
  concept; "exclusion group" and "suppression" already exist in the model. No
  house-rule-7 reconciliation needed.
- **Contract step — identifiable.** See **## Contract (2026-10-28)** below:
  the test surface is the existing engine API; no public command, query, event
  or handler changes.

AUDIT: CLEAN

### Product owner (audit mode)

- **Premises (kanban rule 8) — 2 problems, both mechanical, corrected above
  with dated notes (2026-10-28):**
  1. The `EX-1b` property the story cites as the existing pin
     (`EX1b_OverlappingGroups_conjunctive_max_rule` +
     `EX1b_Classify_ties_and_overlapping_group_boundary_are_produced_by_the_generator`)
     **no longer exists** — the per-flight-attempt story
     (`kanban/completed/rem_penalty-exclusion-is-per-entry-not-per-attempt.md`,
     commit `4c1eb602`) deleted the whole `TieFixDefinitions`/`Classify` block
     from `PenaltyEnginePropertyTests.cs` and nothing replaced it. What pins
     the rule today is single-group only
     (`Exclusion_group_only_largest_survives`, `PenaltyEngineTests.cs:119`,
     and its raw-stage variant `:318`); no overlapping-group property or
     boundary-shape visibility exists. Correction: WI-4 re-creates the pin
     from scratch — the conjunctive rule itself (CD-3) and both boundary
     shapes (CD-1, CD-2), plus stage parity (CD-4) and order independence
     (CD-5) on the boundary cases. The owner's D1 decision is unaffected in
     substance: the boundary is pinned by the new tests alone.
  2. Line/path drift: `ResolveExclusion` is now `PenaltyEngine.cs:288-371`
     (was 247-312), called at `:97` and `:174` (was `:88`/`:170`);
     `CheckExclusionGroupsAreDeductOnly` now lives in
     `src/Soarscore.Application/Commands/CompetitionClasses/ClassDefinitionValidation.cs:462`
     (the story cited `Domain/PublishedClassDefinition/ClassDefinitionValidation.cs:456-479`
     — the check moved to the Application layer);
     `PenaltyDefinition.ExclusionGroups` is `ClassDefinition.cs:100` (an
     `ImmutableArray<string>`); the F3F seed's three safety definitions are at
     `SeedF3F.cs:116-129` (content unchanged — crossings 100 each, so the
     worked example's numbers stand). Rule text verified: `F3K.4.3` at
     `docs/rules/f3k.md:57-59`, `F3J.2.4 c` at `docs/rules/f3j.md:69`, and the
     F3F source doc at `docs/rules/source-docs/f3-soaring-2025.md:722-740`.
- **Scope — clean.** The live work items (WI-4 tests, WI-7 replay re-run)
  trace to the What/Why; WI-5 and WI-6 are moot under Option A as decided
  (recorded in the owner decision above). Nothing is scope creep.
- **Conflicts — clean.** No conflict with `docs/users.md` (§2/§3/§4 as the
  story cites), the NFRs, `docs/rules/` (the rules are per-group and say
  nothing about cross-group behaviour), the glossary (no new concept), or
  `kanban/deferred-decisions.md` (nothing settled on exclusion-group
  suppression).
- **Test plan — testable.** CD-1…CD-5 are each expressible as an example or
  property test against the engine's deduction totals and raw-stage results;
  the boundary-shape generator visibility is expressible as a test-side
  classification over recorded sets (the story's `Classify` machinery was
  deleted with EX-1b, so WI-4 rebuilds it). The test-first call ("no on the
  Option A path") is justified — this is a coverage story; the red phase
  proves non-vacuity by mutation instead.

AUDIT: PROBLEMS (2) — both mechanical premise-drift corrections, applied with
dated notes; no new owner decision beyond D1 is required.

## Contract (2026-10-28)

Test-only story (Option A). No production code changes. The tests are written
against the existing engine surface:

| Surface | Signature | Where |
|---|---|---|
| Aggregate stage | `PenaltyEngine.ApplyAggregatePenalties(decimal rawScore, ImmutableArray<RecordedPenalty> penalties, ImmutableArray<PenaltyDefinition> definitions)` → aggregate result with `.Deduction` | `src/Soarscore.Domain/Scoring/PenaltyEngine.cs` |
| Raw stage | `PenaltyEngine.ApplyRawPenalties(TaskResult result, ImmutableArray<RecordedPenalty> penalties, ImmutableArray<PenaltyDefinition> definitions)` → `RawPenaltyApplication` with `.Result` | same |
| Recorded input | `RecordedPenalty(string InfractionType, int? FlightSequence, int OccurrenceCount)` | `src/Soarscore.Domain/Scoring/ScoringResultTypes.cs` |
| Class model | `PenaltyDefinition { InfractionType, Accrual, ExclusionGroups, Effects }` | `src/Soarscore.Domain/PublishedClassDefinition/ClassDefinition.cs` |

`PenaltyEngine.ResolveExclusion` stays `internal` — the tests exercise it only
through the two public entry points above, whose deduction totals fully
determine the surviving set.

New tests (WI-4), all asserting existing behaviour (no src change expected):

- `PenaltyEngineTests.cs` — CD-1
  `Strictly_dominated_definition_is_suppressed_from_all_groups_leaving_its_other_group_at_zero`
  (the worked example: X=100, Y=100, Z=500; groups A={X,Y}, B={X,Y,Z};
  deduction 500 — group A's largest contribution lost); CD-2
  `Tie_induced_group_hole_deducts_zero_despite_its_largest_contribution`
  (tieGroup + overlapGroup geometry; the holed group's 300 is explicitly
  absent from the total); CD-3
  `Conjunctive_rule_member_must_win_every_group_or_is_suppressed_everywhere`
  (both directions: suppressed-from-both, and the declaration-order tie-break
  direction); CD-4 `Raw_and_aggregate_stages_agree_on_the_boundary_cases`;
  CD-5 `Boundary_case_deduction_is_invariant_under_recording_order`.
- `PenaltyEnginePropertyTests.cs` — a test-side classifier over recorded sets
  (`StrictlyDominatedHole`, `TieInducedHole`, `OverlappingGroupBoundary`,
  `None`) over a boundary-capable vocabulary; one sampled property asserting
  every classified case matches an independently re-derived deduction oracle,
  and one deterministic fact pinning the classifier's labels on hand-built
  boundary cases (no sampling flake — mirrors the tie-fix story's final fix).

## Red phase (2026-10-28 — QA author mode, mutation-proofed)

Coverage story (Option A): the behaviour already exists, so red is proven by
mutation — break the pinned behaviour in `src/`, watch the test fail on its
assertion, restore. Each mutation was applied with `sed`, built
(`dotnet build tests/Soarscore.Domain.Tests`), run
(`tests/Soarscore.Domain.Tests/bin/Debug/net10.0/Soarscore.Domain.Tests -class "*PenaltyEngine*"`),
then reverted (`git checkout`). Baseline before/after every mutation: **29
tests, 0 failed**.

Tests written (all pass against the unmutated engine — they pin existing
behaviour):

- `PenaltyEngineTests.cs` — 5 new facts: CD-1
  `Strictly_dominated_definition_is_suppressed_from_all_groups_leaving_its_other_group_at_zero`
  (worked example, 500); CD-2
  `Tie_induced_group_hole_deducts_zero_despite_its_largest_contribution`
  (300); CD-3
  `Conjunctive_rule_member_must_win_every_group_or_is_suppressed_everywhere`
  (3 directions: 500 / 300 / 700); CD-4
  `Raw_and_aggregate_stages_agree_on_the_boundary_cases` (parity on all three
  fixtures); CD-5
  `Boundary_case_deduction_is_invariant_under_recording_order` (all
  permutations, both stages).
- `PenaltyEnginePropertyTests.cs` — `P_BoundaryOracle_engine_deduction_matches_the_conjunctive_oracle_on_every_case`
  (sampled, hole-labelled cases asserted strictly less than all accrued) +
  `Classify_boundary_generator_produces_both_hole_shapes_and_the_overlap_boundary`
  (deterministic labels: `OverlappingGroupBoundary` + `StrictlyDominatedHole`,
  `OverlappingGroupBoundary` + `TieInducedHole`, plain overlap ×2).

Mutations (line numbers in `src/Soarscore.Domain/Scoring/PenaltyEngine.cs`
at the unmutated tree):

| # | Mutation | Failed | Reason |
|---|---|---|---|
| M1 | `:363` conjunctive `All` → `Any` (win any one group instead of every group) | 6 | CD-1, CD-2, CD-3, CD-5, `P_BoundaryOracle`, `Classify_boundary…` — the suppressed definition survives, holes fill, totals rise |
| M2 | `:346` tie-break `OrderBy` → `OrderByDescending` (later-declared wins ties) | 2 | CD-3 direction (c) (700 → 400: `late` takes tieGroup then loses overlapPair, `early` suppressed), CD-5 |
| M3 | `:346` delete the `OrderBy` tie-break (recording-order tie-break) | 2 | CD-3, CD-5 — winner depends on recorded-set order |
| M4 | `:136` raw-stage summing inverted: `.Where(kv => surviving.Contains(kv.Key))` → `!surviving.Contains` | 9 | CD-4, CD-5 plus the existing raw-stage suite (`P_RawSymmetry`, `Exclusion_group_only_largest_survives_at_raw_stage`, …) — the raw stage charges exactly the wrong set |
| M5 | `:179` aggregate-stage summing inverted: `surviving.Contains` → `!surviving.Contains` | 14 | CD-1, CD-3, CD-4, CD-5, `P_BoundaryOracle`, `Classify_boundary…` plus the existing aggregate suite — every aggregate total inverts |

Non-mutation attempts recorded for the record:

- Deleting `:136` outright (raw stage "charge everything") does **not**
  compile — `surviving` becomes an unused local and S1481 is a build error in
  this tree — so a first attempt at M4 silently ran a stale binary and
  reported Mutation 3's failures; the clean-build result (0 failed) exposed
  the stale binary. M4 was re-proven with the compilable inversion above.
  Lesson: verify `[FAIL]` output *and* the build line before trusting a run.

QA: GAPS (0) — every named invariant (CD-1…CD-5) is pinned by at least one
mutation that fails on its assertion; both property tests are caught by M1 and
M5.

## Green phase (2026-10-28)

Commit `3ba5baa` is **empty by design**: this is a coverage story (Option A —
the behaviour already exists), so the red-phase tests passed against the
unmutated engine with no `src/` change to make. Recorded here so the phase
history reads as intentional, not as a missed step.

## Merge note (2026-10-28)

Merged master (`15643ce`, which carries the completed
`rem_f3f-penalty-cap-exceeds-1000` story) into this branch; merge commit
`87cc73b`. The branch made zero `src/` changes, so `PenaltyEngine.cs`
auto-merged cleanly: master's `MaxDeduction` clamp + the f3f-cap story's
restored declaration-order tie-break (WI-8) + this story's boundary behaviour,
exactly as both stories' rulings require.

Hand-resolved conflicts:

- `tests/Soarscore.Domain.Tests/PenaltyEnginePropertyTests.cs` — kept both
  sides: this story's CD-1…CD-5 boundary/declaration-order tests AND master's
  CAP-1…CAP-7 cap-clamp tests. 1005 lines, no test lost.
- `tests/Soarscore.Domain.Tests/PenaltyEngineTests.cs` — same treatment:
  cross-group dominance tests + master's F3F.1.10 cap tests (11-crossings,
  tie-at-cap by declaration order, `MaxDeduction null` guard). 922 lines.
- `kanban/completed/rem_penalty-cross-group-dominance-under-deducts.md` —
  kept the deletion from `kanban/backlog/`; the story file lives in kanban/completed/. Its
  citation of the cap story was updated from the stale backlog path to
  `kanban/completed/rem_f3f-penalty-cap-exceeds-1000.md`.

Gates after the merge, before the merge commit: build 0 warnings/errors; full
suite 2287 passed / 0 failed (default store); `dotnet format --verify-no-changes`
passed; `build/check-citations.sh` passed; `build/check-inspections.sh`
passed (24 findings, all baselined — including two recorded false positives:
`ArrangeTrailingCommaInMultilineLists` on `PenaltiesPerAttemptSteps.cs:114`,
which is unsatisfiable, and a compiler-required `RedundantNameQualifier` on
line 113). Postgres store re-run after the merge (`SOARSCORE_TEST_STORE=postgres`):
2287 passed / 0 failed — both backends now green on the merged tree.

### Finish-story gates — 2026-10-29 (post-merge, commit 6cc9b0a)

Full gate re-run on the merged tree: build 0 warnings/errors; SQLite 2287/2287;
postgres 2287/2287; format clean; citations passed; inspections passed
(24 findings, all baselined).

**Test-lock: FAILING, additions-only, expected from the merge.**
`build/test-lock.sh check` reports differences in the locked red-phase files
(`PenaltyEnginePropertyTests.cs`, `PenaltyEngineTests.cs`) against the red
commit 52677c8. Checked at 49a9568 (pre-merge): 0 differing lines — the lock
held through the green phase. The current diff is **804 insertions, 0
deletions**: every changed line comes from merge 87cc73b bringing in master's
cap tests into the same files. The story's own tests are byte-identical to the
red record; no locked test was weakened. test-lock cannot express "merge
additions are fine", so the check stays red until either the lock is re-cut on
the merged tree or the guard learns merges. → Owner decision.

**Code review (applied by general agent):**

- **CR-1 (P3, cannot fix under the lock):** comment hygiene in the story's
  added test code. Several comments in the locked test files reference the
  story file, story-internal `CD-n` invariant labels, or the decision history
  ("owner decision Option A, 2026-10-28", "mirrors the tie-fix story's final
  fix") — AGENTS.md requires self-contained, forward-facing comments with no
  story pointers. ~14 locations across `PenaltyEnginePropertyTests.cs` and
  `PenaltyEngineTests.cs`. Cannot be fixed: the test-lock guard refuses edits
  to locked red-phase tests ("only they approve `build/test-lock.sh unlock`").
  → Owner decision: approve an unlock to clean the comments, or accept them
  as-is.
- **CR-2 (informational):** the merge resolved master's test lines with
  mechanical style normalisations (`(int?)null` → `null`, verbatim attribute
  → regular attribute). Semantics identical, suite green. No action.
- **CR-3 (no finding):** no suppressions added. The inspection baseline gains
  are master's cap-story false positives, already documented there.
- Core law and layer rules: clean. Test-only story — Domain.Tests only, no
  `src/` changes beyond the merge.

**QA verify (applied by general agent): PASS with CR-1 caveat.** Every named
invariant in the Test plan exists as a test and passes on both stores. Mutation
M1 (conjunctive `All` → `Any` in `ResolveExclusion`, `PenaltyEngine.cs:376` on
the merged tree) was re-applied and reverted: it fails 11 `*PenaltyEngine*`
tests on the merged tree (6 at the red-phase record; the extra failures are
master's cap tests, which also depend on the conjunctive rule) — non-vacuity
re-proven on the larger suite. Coverage is real, not nominal.

Three P3 story-file hygiene items from the earlier review were verified fixed:
contract table `RecordedPenalty` path (matches
`ScoringResultTypes.cs`), stale EX-1b/EX-2 refs (all carry dated corrections),
and the test-plan generator wording ("as built (see Contract)").
