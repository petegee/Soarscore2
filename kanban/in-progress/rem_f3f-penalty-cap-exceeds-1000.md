# Story — F3F penalty deductions can exceed the F3F.1.10 cap of 1000

**Raised:** 2026-10-27 (code review of
`kanban/completed/rem_equal-penalties-in-an-exclusion-group-both-deducted.md`,
base 0b04bb9 — residual risk)

**Refined:** 2026-10-28

**Started:** 2026-10-28

## What

`F3F.1.10` caps the total deduction at 1000: "only 1000 points will be
deducted" per the seed's reading. The engine's exclusion-group semantics
cannot express that cap once accrued crossings exceed 1000.

Worked example (seed values, `SeedF3F.cs:116-131`):
- `safetyPlaneCrossing` — 100 PerOccurrence, group `safetyMax`.
- `safetyAreaPersonContact` — 1000, groups `contact` + `safetyMax`.
- 11 crossings (accrued 1100) + person contact (1000): group `safetyMax`'s
  max is 1100 (crossings) → crossings survive → **1100 deducted**, while the
  rule says "only 1000 points will be deducted".

The exclusion-group "largest contribution survives" model caps at the largest
single accrued contribution — which grows without bound for PerOccurrence
definitions. A cap is a different concept (a ceiling on the total, not a
choice among members).

**Users served:** Contest Director (records safety penalties and publishes
results that must follow the rulebook, `docs/users.md` §2), Scorer (records
the raw infraction; the system applies caps — `docs/users.md` §3, "the system
applies the scoring rules — caps, bonus tables…"), Pilot (fair placings).

## Why it matters

A pilot with 11 safety-plane crossings loses 1100 points where the rulebook
caps the loss at 1000 — an over-deduction of 100 that changes totals and can
change places in the F3F seed class.

## Before starting (kanban rule 8 — re-verify premises)

- `PenaltyDefinition` (`src/Soarscore.Domain/PublishedClassDefinition/ClassDefinition.cs:90-122`)
  has no ceiling field today; `Accrual` (OncePerAttempt/PerOccurrence) and
  `ExclusionGroups` are the only penalty-shape data.
- `PenaltyEngine.Accrue` (`PenaltyEngine.cs:200-237`) computes
  `info.TotalDeduction` as `points × occurrenceCount` (PerOccurrence) or
  `points` (OncePerAttempt); `ResolveExclusion` (`:247-312`) keeps the largest
  accrued contribution per group.
- F3F seed (`tools/Soarscore.SeedData/SeedF3F.cs:114-132`) declares
  `safetyPlaneCrossing` (PerOccurrence, 100, group `safetyMax`),
  `safetyAreaObjectContact` (100, group `contact`),
  `safetyAreaPersonContact` (1000, groups `contact` + `safetyMax`).
- The per-attempt exclusion story is in progress
  (`kanban/completed/rem_penalty-exclusion-is-per-entry-not-per-attempt.md`):
  it splits Flight-scoped penalties by attempt. The cap must be applied to the
  accrued set the engine already receives, so it composes with either stage.
- `F3F.1.10` verbatim (`docs/rules/source-docs/f3-soaring-2025.md:722-740`):
  crossings "penalised by 100 points each"; person contact "1000 points";
  "If there was an additional penalty of 100 points because of crossing the
  safety plane only 1000 points will be deducted."

## Cross-reference check (house rule 2)

| Source | Check | Result |
|---|---|---|
| `docs/users.md` §2, §3 | Contest Director needs trustworthy penalty results; Scorer records raw infractions and the system applies caps | ✅ Served — cap is system-applied arithmetic, not capture interpretation |
| NFR-1 | All class variance in the class model, not core code | ✅ Cap is a field on `PenaltyDefinition` (class data); engine reads it generically |
| NFR-2 | Additive-only extension | ✅ New nullable field, default null (no cap); every existing definition unchanged; only F3F opts in |
| NFR-3 | Headless core, no UX | ✅ No UI or device assumption |
| NFR-4 | No imposed ordering on capture | ✅ Cap is arithmetic over recorded penalties; no temporal gate |
| `docs/rules/` (F3F.1.10) | "only 1000 points will be deducted" | ⚠️ Open — see Decision D1: scope of the cap (per attempt / per Entry / competition total) must be confirmed against the rule before modelling |
| Glossary "Penalty" | Penalty records the infraction; cost and application defined by class rules | ✅ Cap is part of "what it costs", defined by the class — consistent |
| `deferred-decisions.md` | No conflicting settled decision | ✅ Clean (searched "cap", "penalty") |
| `kanban/completed/rem_penalty-exclusion-is-per-entry-not-per-attempt.md` | Per-attempt exclusion splits penalty sets | ✅ Composes — cap applied in `Accrue` over whatever set it receives |

**No new domain concept needed for the glossary** — "cap" already exists in the
glossary (score terms carry caps). The new item is an attribute on
`PenaltyDefinition`, not a new concept. A structural change to the class model
still reconciles `docs/soaring-domain-class-diagram.md` (house rule 7).

## Decisions (owner, 2026-10-28)

D1 is an open question for the owner; D2–D5 are proposed defaults for the
architect/owner to confirm at `/start-story`.

- **D1 — Scope of the 1000 bound (OPEN, needs `fai-rules` ruling).** What does
  `F3F.1.10`'s "only 1000 points will be deducted" bound?
  - **Option A (recommended): per Entry (per round's penalty set).** The safety
    penalties are aggregate-stage deductions ("from the competitor's final
    score", `F3F.1.10`) recorded per round. The cap applies to the set of
    safety penalties recorded on one Entry/round: combined safety deduction ≤ 1000.
    A pilot with 11 crossings in one round loses 1000, not 1100; crossings in
    different rounds each cap independently. Matches how penalties already
    aggregate (per Entry today, per attempt once the in-progress story lands).
  - **Option B: per flight attempt.** The bound applies per attempt: 11 crossings
    on one attempt cap at 1000, but crossings spread across attempts each cap at
    1000. Requires the per-attempt story to land first and cap per attempt's
    accrued set.
  - **Option C: competition total.** All safety penalties across the whole
    competition for one pilot cap at 1000. Changes the meaning of "100 points
    each" more radically and is not what the clause's "in the round in which
    the penalty was applied" suggests.
  Recommendation: **A**, because the clause ties the deduction to a round's
  score sheet and the engine already aggregates per Entry. If the owner picks B,
  the in-progress per-attempt story must land first; the cap mechanism itself
  is unchanged (it caps whatever set `Accrue` receives).

- **D2 — Representation: a nullable `MaxDeduction` on `PenaltyDefinition`.**
  `decimal? MaxDeduction`, default null (no cap). When non-null, the
  definition's accrued `TotalDeduction` is clamped to it in `PenaltyEngine.Accrue`
  before exclusion-group comparison. Null leaves today's behaviour exactly. This
  is the "cap is data, not code" route (NFR-1/NFR-2): F3F sets
  `MaxDeduction = 1000` on `safetyPlaneCrossing`; no engine branch on F3F.

- **D3 — Per-definition, not per-group.** The cap lives on the definition whose
  accrued contribution can grow without bound (the PerOccurrence one). A group's
  surviving deduction is then the surviving member's capped contribution, so the
  group never exceeds the tightest cap among its members. This avoids a new
  group-level entity (the removed `PenaltyCatalogue` would have been needed) and
  keeps the change additive. Per-group caps would be a new concept needing
  owner approval; per-definition caps reuse the existing entity.

- **D4 — F3F opts in on `safetyPlaneCrossing` only.** `safetyAreaPersonContact`
  (1000) and `safetyAreaObjectContact` (100) are already bounded by their
  fixed points; only `safetyPlaneCrossing` is unbounded. Setting
  `MaxDeduction = 1000` on it makes 11 crossings score 1000. Seed JSON hash
  changes — expected, since the cap is data.

- **D5 — Cap applies to ungrouped definitions too.** A definition with no
  exclusion group still has `TotalDeduction ≤ MaxDeduction`. Consistent and
  harmless; keeps the rule "a definition's deduction never exceeds its cap"
  uniform. (If the owner wants caps only inside groups, restrict to grouped
  definitions — but that special-cases the common case.)

## Test plan

- **Test-first: yes.** This is penalty arithmetic (domain behaviour). The new
  tests must fail on master because of the missing cap, and pass after it.

- **Invariants** (CsCheck, `tests/Soarscore.Domain.Tests/PenaltyEnginePropertyTests.cs`
  and `PenaltyEngineTests.cs`):
  - **CAP-1 Per-definition cap:** for any `PenaltyDefinition` with
    `MaxDeduction = M`, its accrued `TotalDeduction` never exceeds M,
    regardless of occurrence count or accrual mode.
  - **CAP-2 Null cap = no cap:** when `MaxDeduction` is null, `TotalDeduction`
    equals today's value (occurrence count × points, or points). Existing
    behaviour is byte-identical.
  - **CAP-3 Group deduction bounded:** for an exclusion group whose members all
    declare `MaxDeduction`, the surviving deduction never exceeds the smallest
    declared cap among them.
  - **CAP-4 Cap does not change suppression:** capping a member's contribution
    does not by itself suppress another member; suppression still follows the
    largest *capped* contribution (EX-1/EX-1b semantics). Ties at the cap
    resolve by declaration order (D1 of the equal-penalties story).
  - **CAP-5 Order independence with caps:** the deduction does not depend on the
    order penalties were recorded.
  - **CAP-6 Stage parity with caps:** for the same recorded set, the raw stage's
    surviving deduction equals the aggregate stage's.
  - **CAP-7 Ungrouped capped deduction:** a definition with no exclusion group
    and `MaxDeduction = M` has `TotalDeduction ≤ M`.
  - **Generator:** add definitions with `MaxDeduction` set (including one below
    and one above a tie value), a PerOccurrence definition whose uncapped
    accrual exceeds its cap, and a group mixing capped and uncapped members.
    Make coverage visible with `Classify`.

- **Example tests** (`tests/Soarscore.Domain.Tests/PenaltyEngineTests.cs`, rule
  cited in each test name or comment):
  - F3F: 11 crossings + person contact → 1000 (`F3F.1.10`, D1 Option A).
  - F3F: 11 crossings alone → 1000 (capped, D4/D5).
  - F3F: 10 crossings + person contact → 1000 (tie at the cap, declaration
    order — already passing; regression guard).
  - F3F: 2 crossings + object contact + person contact → 1000 (person
    survives both groups).
  - Cap null: a PerOccurrence definition with 5 occurrences of 100 and no cap →
    500 (CAP-2 regression guard).

- **Scenarios** (`tests/Soarscore.Acceptance.Tests/Features/ScoringACompetition.feature`
  or a new `PenaltyCap.feature`, both stores):
  - "F3F safety penalties are capped at 1000 even with many crossings" — a
    competitor with 11 recorded safety-plane crossings and a person contact in
    one round loses 1000, not 1100, and the leaderboard reflects one cap.
  - "F3F crossings alone are capped at 1000" — 11 crossings in one round
    deduct 1000.

## Work items

- **WI-1** `fai-rules` ruling on D1 (scope of the 1000 bound) — confirm against
  `F3F.1.10` whether it is per attempt, per Entry, or competition total
  before modelling. **Blocks WI-2.**
- **WI-2** Design the cap representation with the architect: add
  `MaxDeduction` to `PenaltyDefinition`, settle per-definition vs per-group
  (D3) and any adoption check (positivity, null handling). Reconcile
  `docs/soaring-domain-class-diagram.md` (PenaltyDefinition) and
  `docs/competition-class-notation.md` (penalty line grammar, e.g.
  `maxDeduction <v>`) — structural change and docs are one change (house rule 7).
  Owner approval required before editing docs.
- **WI-3** Implement: `MaxDeduction` field on `PenaltyDefinition`; clamp in
  `PenaltyEngine.Accrue`; both stages pick it up through the shared path.
- **WI-4** Adoption validation: add a check that a populated `MaxDeduction` is
  strictly positive (zero/negative is a dead cap, check-19 precedent). Empty
  (null) is the no-cap default.
- **WI-5** Update F3F seed (`tools/Soarscore.SeedData/SeedF3F.cs`) to set
  `MaxDeduction = 1000` on `safetyPlaneCrossing` (D4). Regenerate seed JSON.
- **WI-6** Red tests (QA, author mode): CAP-1…CAP-7 properties, example tests
  and BDD scenarios above. Prove each fails on master for the right reason
  (over-deduction above the cap).
- **WI-7** Re-run the GliderScore replay scenarios on both stores; confirm no
  fixture changes total, or take a changed one to the owner (WI-3 of the
  equal-penalties story's precedent).

## Acceptance criteria

- The F3F worked example above scores 1000, not 1100 (through `/score-competition`
  on both stores, and in `PenaltyEngineTests`).
- CAP-1…CAP-7 pass, and the generator's `Classify` output shows capped cases
  being produced.
- The cap is class-generic data: setting `MaxDeduction` on a definition in
  another class needs no engine change (NFR-2) — demonstrated by the property
  tests using a non-F3F-shaped definition.
- All existing Domain/Application/Infrastructure/Acceptance tests pass on
  PostgreSQL and SQLite.
- GliderScore replay scenarios pass unchanged, or a changed one is taken to the
  owner (WI-7).
- `docs/soaring-domain-class-diagram.md` and
  `docs/competition-class-notation.md` reconcile the new field (house rule 7),
  with owner approval recorded.
- No other seed class definition changes (only F3F opts in).

## Owner decision on D1 (2026-10-28)

**The 1000-point cap binds per flight attempt — this is the story's Option B**
(the decision was taken on the substance "cap at 1000 per attempt"; the labels
in the decision prompt differed from the story's option labels, the substance
is what governs).

- The dependency named in Option B is satisfied: the per-attempt exclusion
  story (`kanban/completed/rem_penalty-exclusion-is-per-entry-not-per-attempt.md`)
  has landed on master, so penalties accrue per `FlightSequence` and the cap
  mechanism caps whatever set `Accrue` receives per attempt.
- D2–D5 remain as proposed defaults for the `/start-story` audits to confirm
  (nullable `MaxDeduction` on `PenaltyDefinition`, per-definition not
  per-group, F3F opts in on `safetyPlaneCrossing` only, cap applies to
  ungrouped definitions too).
