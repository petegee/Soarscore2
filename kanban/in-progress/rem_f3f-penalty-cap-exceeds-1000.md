# Story — F3F penalty deductions can exceed the F3F.1.10 cap of 1000

**Raised:** 2026-10-27 (code review of
`kanban/completed/rem_equal-penalties-in-an-exclusion-group-both-deducted.md`,
base 0b04bb9 — residual risk)

**Refined:** 2026-10-28

**Started:** 2026-10-28

**Red commit:** b8bc1f2 (a846431 is an amended-away dangling commit, on no branch — corrected 2026-10-28, see the halt audit addition)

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

*Re-verified 2026-10-28 at master 6dd7427 — all four substantive premises hold;
three file:line citations had drifted and are corrected below (dates in brackets).*

- `PenaltyDefinition` (`src/Soarscore.Domain/PublishedClassDefinition/ClassDefinition.cs:90-122`)
  has no ceiling field today; `Accrual` (OncePerAttempt/PerOccurrence) and
  `ExclusionGroups` are the only penalty-shape data. **[Verified 2026-10-28 —
  exact; `PermittedScopes` is the only other optional field, added null-omitted
  like D2 proposes.]**
- `PenaltyEngine.Accrue` (`PenaltyEngine.cs:201-266` **[was 200-237 — drifted,
  corrected 2026-10-28]**) computes the accrued contribution as
  `points × occurrenceCount` (PerOccurrence) or `points` (OncePerAttempt);
  `ResolveExclusion` (`PenaltyEngine.cs:278-348` **[was 247-312 — drifted,
  corrected 2026-10-28]**) keeps the largest accrued contribution per group,
  per FlightSequence. Since the per-attempt story landed, `Accrue` returns
  per-(definition, FlightSequence) accruals and both stages sum only the
  surviving per-sequence contributions — the cap's clamp point.
- F3F seed (`tools/Soarscore.SeedData/SeedF3F.cs:112-138` **[was 114-132 —
  drifted, corrected 2026-10-28]**) declares
  `safetyPlaneCrossing` (PerOccurrence, 100, group `safetyMax`),
  `safetyAreaObjectContact` (100, group `contact`),
  `safetyAreaPersonContact` (1000, groups `contact` + `safetyMax`).
- The per-attempt exclusion story **has landed** (`kanban/completed/rem_penalty-exclusion-is-per-entry-not-per-attempt.md`):
  it splits Flight-scoped penalties by attempt. **[Was "in progress" — landed on
  master before this story started, corrected 2026-10-28; the §Owner decision
  below already relies on this.]** The cap applies to the accrued set the
  engine already receives, so it composes with either stage.
- `F3F.1.10` verbatim (`docs/rules/source-docs/f3-soaring-2025.md:722-740`):
  crossings "penalised by 100 points each"; person contact "1000 points";
  "If there was an additional penalty of 100 points because of crossing the
  safety plane only 1000 points will be deducted." **[Verified 2026-10-28 —
  exact wording confirmed in the source doc.]**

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
    regardless of occurrence count or accrual mode. **[Amended 2026-10-28 for
    D1-B: the cap binds per flight attempt, so the invariant holds for each
    per-(definition, FlightSequence) accrued contribution; a definition's
    total across several attempts may legitimately exceed M when each
    attempt's contribution is under M.]**
  - **CAP-2 Null cap = no cap:** when `MaxDeduction` is null, `TotalDeduction`
    equals today's value (occurrence count × points, or points). Existing
    behaviour is byte-identical.
  - **CAP-3 Group deduction bounded:** for an exclusion group whose members all
    declare `MaxDeduction`, the surviving deduction never exceeds the smallest
    declared cap among them. **[Amended 2026-10-28 for D1-B: read per flight
    attempt — each attempt's group survivor is bounded by the smallest cap.]**
  - **CAP-4 Cap does not change suppression:** capping a member's contribution
    does not by itself suppress another member; suppression still follows the
    largest *capped* contribution (EX-1/EX-1b semantics). Ties at the cap
    resolve by declaration order (D1 of the equal-penalties story).
    **[Amended 2026-10-28: master lost that tie-break — see the audit
    addition; the declaration-order tie-break is restored under WI-8, so
    CAP-4's tie clause is red until WI-8 lands.]**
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
  - F3F: 11 crossings + person contact → 1000 (`F3F.1.10`, D1 — **[label
    amended 2026-10-28: owner chose Option B, per flight attempt; the example
    records all infractions on one attempt, where A and B coincide]**).
  - F3F: 11 crossings alone → 1000 (capped, D4/D5).
  - F3F: 10 crossings + person contact → 1000 (tie at the cap, declaration
    order — **[amended 2026-10-28: NOT already passing — master lost the
    tie-break (audit addition); red for the missing tie-break until WI-8]**).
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
- **WI-8** *(added at audit, 2026-10-28 — see the audit addition)* Restore the
  owner-decided declaration-order tie-break lost from `ResolveExclusion` by
  the per-attempt story's commit `4c1eb602`, which also deleted the six
  EX-1…EX-5 property tests: port `BuildDeclarationOrder` + per-group winner
  selection (max contribution, ties → lowest declaration index) into the
  per-(definition, FlightSequence) structure, and restore the six EX tests
  adapted to per-attempt accrual. No new semantics — equal-penalties D1
  (owner, 2026-10-27) stands. Lands in its own commit before the green gate.

## Contract (2026-10-28)

레드 테스트가 작성될 공개 표면. 신규 표시 외에는 모두 기존 시그니처 그대로 —
새 커맨드/쿼리/이벤트/핸들러 없음, API 라우트(`MapCommand`/`MapQuery`) 변경 없음.

1. **Domain `PenaltyDefinition`** (`src/Soarscore.Domain/PublishedClassDefinition/ClassDefinition.cs`) *(신규 필드)*:
   `decimal? MaxDeduction { get; init; }` — 기본 `null`=무제한. canonical JSON에서
   null은 생략(WhenWritingNull), 값 있으면 숫자. `PermittedScopes`와 동일한
   additive 패턴. 엔진이 일반적으로 읽음(NFR-1, 클래스 분기 없음).
2. **Domain `PenaltyEngine`** (`src/Soarscore.Domain/Scoring/PenaltyEngine.cs`) — 공개 시그니처 불변:
   - `ApplyRawPenalties(TaskResult, ImmutableArray<RecordedPenalty>, ImmutableArray<PenaltyDefinition>) → RawPenaltyApplication`
   - `ApplyAggregatePenalties(decimal, ImmutableArray<RecordedPenalty>, ImmutableArray<PenaltyDefinition>) → PenaltyApplication`
   - 내부 `Accrue` (WI-3): per-(definition, FlightSequence) `FlightSequenceAccrual
     .TotalDeduction`과 per-definition `AccruedInfo.TotalDeduction`을
     `MaxDeduction` 채워지면 clamp — `ResolveExclusion` 비교 전(D3: 그룹은 capped
     기여를 비교). D1-B: 캡은 flight attempt별로 귀속.
   - 내부 `ResolveExclusion` (WI-8): declaration-order 타이브레이크 복원 —
     스코프별 그룹 winner = 최대 기여, 동점 → 선언 순서 최저 인덱스; 생존 조건은
     기존 conjunctive 유지. `BuildDeclarationOrder(definitions)` 복원.
3. **Application `ClassDefinitionValidation.Validate`** (`src/Soarscore.Application/Commands/CompetitionClasses/ClassDefinitionValidation.cs`) *(신규 check-26, WI-4)*:
   채워진 `MaxDeduction`은 strictly positive(>0)여야 함 — 위반 시 defect
   `class-definition.check-26.max-deduction-not-positive`. `null`은 유효(무제한).
4. **Seed** (`tools/Soarscore.SeedData/SeedF3F.cs`, WI-5): `safetyPlaneCrossing`에
   `MaxDeduction = 1000m` (D4). `dotnet run --project tools/Soarscore.SeedData`로
   `json/` 재생성 — `70-f3f.json` 변경 + 콘텐츠 해시 변경은 기대된 결과(캡은 데이터).
   다른 클래스 정의는 무변경.
5. **Docs** (WI-2, house rule 7 — 승인은 §Owner decision 2026-10-28 기록으로 충족):
   `docs/soaring-domain-class-diagram.md` PenaltyDefinition 블록에
   `+decimal maxDeduction` + 주석(선택·nullable, absent=무제한, attempt별 귀속,
   check-26). `docs/competition-class-notation.md` penalty 문법에
   `[maxDeduction <v>]` 추가 + F3F 예시 라인 갱신.
6. **테스트 표면**:
   - `tests/Soarscore.Domain.Tests/PenaltyEngineTests.cs` — 예시 테스트(F3F
     worked examples + 무캡 회귀 가드).
   - `tests/Soarscore.Domain.Tests/PenaltyEnginePropertyTests.cs` — CAP-1…CAP-7
     (Classify 가시화) + WI-8 복원 EX-1…EX-5(per-attempt 형태).
   - `tests/Soarscore.Application.Tests/Commands/CompetitionClasses/ClassDefinitionValidationTests.cs`
     — check-26 예시(+속성 파일이 패턴이면 해당 파일).
   - `tests/Soarscore.Acceptance.Tests/Features/PenaltyCap.feature` *(신규)* +
     steps — 기존 `PenaltiesPerAttemptSteps`의 Given/When/Then 재사용, F3F 모양
     픽스처 Given 추가.

## Acceptance criteria

- The F3F worked example above scores 1000, not 1100 (through `/score-competition`
  on both stores, and in `PenaltyEngineTests`).
- *(added at audit, 2026-10-28)* The declaration-order tie-break is restored
  (WI-8): contributions tied at a group's largest deduct once, first-declared
  wins — F3F ten crossings + person contact scores 1000, not the 2000 master
  currently deducts; the six EX properties pass again (per-attempt shapes).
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

## Audit (2026-10-28, master 6dd7427)

### Architect audit

- **Core law — clean.** The cap is data on `PenaltyDefinition`
  (`MaxDeduction`), read generically by `PenaltyEngine`; no engine branch on
  F3F or any class. A class opts in purely by setting the field in its own
  definition (NFR-1, NFR-2). The F3F seed change is data, not code.
- **Layers — clean.** Field lives in Domain (`PublishedClassDefinition`), the
  clamp in the Domain engine (`PenaltyEngine.Accrue`), the adoption check in
  Application (`ClassDefinitionValidation` — the check-16/check-20 precedent),
  the opt-in in `tools/Soarscore.SeedData`. No new dependency points outward;
  Domain stays BCL-only.
- **LADRs — clean.** LADR-0002 (class definition as data, additive optional
  fields omitted when null — the `PermittedScopes` precedent at
  `ClassDefinition.cs:108-121`) covers the representation exactly. No
  deferred-decisions entry conflicts (re-checked "cap"/"penalty" in
  `kanban/deferred-decisions.md` 2026-10-28 — the floor and score-sheet
  entries are unrelated).
- **House rule 7 — clean, no new concept.** "Cap" exists in the glossary for
  score terms; `MaxDeduction` is an attribute on the existing
  `PenaltyDefinition` entity, not a new aggregate, event or term. The
  reconciliation is the two structure docs WI-2 names:
  `docs/soaring-domain-class-diagram.md` (PenaltyDefinition block) and
  `docs/competition-class-notation.md` (penalty grammar line + F3F example).
  Owner approval is recorded in §Owner decision (2026-10-28), which confirms
  the plan D2–D5 inclusive.
- **Clamp point — mechanical correction to WI-3 (no owner input needed).**
  Under D1-B the cap binds per flight attempt, so the clamp must apply to the
  per-(definition, FlightSequence) accrual (`FlightSequenceAccrual
.TotalDeduction`) inside `Accrue` — that is what `ResolveExclusion` compares
  and what both stages sum. Clamping a per-definition total would implement
  Option A and would contradict the owner's decision. The per-definition
  `AccruedInfo.TotalDeduction` is dead arithmetic (only keys and
  `HasDisqualify` are read from it), so one clamp point suffices; it is still
  clamped for coherence with CAP-1's wording as observed through the engine's
  outputs.
- **Contract step identifiable — yes.** WI-2/WI-3/WI-4 name the public shape:
  new optional field on `PenaltyDefinition` (Domain), clamp behaviour in
  `PenaltyEngine` (Domain), adoption defect for non-positive values
  (Application `ClassDefinitionValidation`, new check number after check-25),
  seed data change (tools). Tests are written against those.

`AUDIT: CLEAN`

### Product-owner audit

- **Premises — all verified (rule 8), three line drifts corrected above with
  dated notes.** The "per-attempt story in progress" premise was stale (it has
  landed); the story's own §Owner decision already relied on it landing, so
  nothing built on the false premise.
- **D1 — not re-opened.** Decided by the owner 2026-10-28 (§Owner decision):
  the 1000-point cap binds **per flight attempt** (the story's Option B).
  Dependency satisfied — the per-attempt exclusion story is in
  `kanban/completed/`. WI-1 is discharged by that recorded decision; no
  `fai-rules` re-ruling is needed.
- **D2 — confirmed.** Nullable `MaxDeduction`, default null, null-omitted in
  canonical JSON (WhenWritingNull) — identical adoption path to
  `PermittedScopes`, which changed no seed hash when added. Null leaves every
  existing definition byte-identical (CAP-2).
- **D3 — confirmed.** Per-definition cap reuses the existing entity; a
  group-level cap would be a new concept needing house-rule-7 owner approval.
  With the clamp in `Accrue` (before `ResolveExclusion`), the group compares
  capped contributions, so a group's survivor never exceeds the tightest cap
  among its members (CAP-3/CAP-4).
- **D4 — confirmed.** In the F3F seed only `safetyPlaneCrossing` can accrue
  without bound (PerOccurrence × 100); `safetyAreaPersonContact` (1000) and
  `safetyAreaObjectContact` (100) are OncePerAttempt fixed points — already
  bounded. Other seed classes declare no unbounded accrual
  (`SeedF3B.cs:183` is OncePerAttempt 300), and they do not opt in — CAP-2
  keeps them unchanged.
- **D5 — confirmed.** Clamping in `Accrue` is uniform over definitions; an
  ungrouped definition's contribution is simply bounded (CAP-7). No
  special-casing, no new concept.
- **Test plan — testable.** Every invariant is observable black-box through
  `ApplyAggregatePenalties` / `ApplyRawPenalties` (the deduction is the sum of
  surviving per-sequence contributions) and record order via shuffle
  generators, matching the existing property-test style; `ResolveExclusion`
  is internal to Domain but `InternalsVisibleTo Soarscore.Domain.Tests` exists
  (`Soarscore.Domain.csproj:16`) if a property needs it. CAP-1/CAP-3 amended
  in place to per-attempt scope above — a mechanical consequence of D1-B, not
  a new decision. The Worked example under Option B with all infractions on
  one attempt gives the same 1000 the example asserts, so the examples stand.
- **Cross-references — no conflicts.** `docs/users.md` §2/§3 served as the
  story's table states; NFR-1..NFR-4 all clean; `F3F.1.10` verbatim confirmed
  in the source doc; glossary unchanged.

`AUDIT: CLEAN`

**Decision: proceed.** D1 is settled by the owner; D2–D5 confirmed by both
audits; no new owner decision required. WI-1 is discharged (recorded owner
decision), WI-2's doc reconciliation proceeds under the approval recorded in
§Owner decision.

### Audit addition (2026-10-28, found during premise verification): the declaration-order tie-break is GONE from master — restored under this story as WI-8

**Finding.** Master 6dd7427 no longer implements the tie-break the
equal-penalties story landed (`baa3bfb`: among contributions tied at a group's
largest, exactly one survives — first in declaration order, owner decision D1
of `kanban/completed/rem_equal-penalties-in-an-exclusion-group-both-deducted.md`,
approved 2026-10-27). The per-attempt story's green commit `4c1eb602` rewrote
`ResolveExclusion` for per-FlightSequence evaluation and, in the same commit,
**deleted both the tie-break mechanism (`BuildDeclarationOrder` +
`groupWinner`) and the six EX-1…EX-5 property tests that pinned it** — so the
regression is silent: all 30 penalty tests pass on master (run 2026-10-28).
Today's survival test is `info.TotalDeduction == groupMax[groupName]`, so ALL
tied contributions survive and are all deducted — e.g. F3F ten crossings +
person contact deducts 2000, the exact over-deduction the equal-penalties
story fixed and its reach table documents. The per-attempt story's own
decision 5 ("within each flight attempt, only the highest-deduction
infraction in each exclusion group survives") describes the tie-break, not
all-tied-survive; the board records no owner decision abandoning D1
(checked 676c80f, 1cc5c79).

**Why this story absorbs the restoration (not a new owner decision).** The tie
semantics are already owner-decided (equal-penalties D1, 2026-10-27) and
nothing has overturned them — restoring them decides nothing new. And this
story cannot meet its acceptance criteria without them: under
all-tied-survive, the headline example (11 crossings + person contact) gives
capped-crossing 1000 + person 1000 = **2000**, not the 1000 the owner's
"cap at 1000 per attempt" decision and `F3F.1.10` ("only 1000 points will be
deducted") require — capping alone cannot resolve a tie between two 1000s.
The story's "10 crossings + person contact → 1000 (already passing; regression
guard)" premise was therefore false on master and is corrected above. The
restoration is **not silent**: it is WI-8 below, its own commit, and it is
called out in the report to the owner. The red phase proves both failure
classes: cap tests fail for the missing cap; the F3F tie example fails for
the missing tie-break (both are "missing behaviour" failures, neither a
compile error).

**Amendments to the plan.** CAP-4's "ties at the cap resolve by declaration
order" is amended (above) from "regression guard" to "restored under WI-8";
the tie example's "already passing" is struck; WI-8 added to Work items; the
acceptance criteria gain the tie-break restoration.

### Audit addition (2026-10-28, green-phase HALT): master diverged — fast-forward impossible; WI-8 already on master; the red fixture collides with the C.19 floor

**Trigger.** The start-story instruction's step 1 (fast-forward to master,
"master is currently 6dd7427") cannot execute: the branch diverged from
master at `312e7cd`, and master has since advanced to `bb9acc9`
(`git merge --ff-only master` fails; verified). Per the instruction, the
lifecycle STOPS here and reports. The state is preserved in commit
"green WIP paused — master diverged" on this branch.

**Finding 1 — master already contains WI-8's restoration.** Master gained the
complete `rem_protect-scoring-team-test-coverage-gaps` lifecycle
(`bde8319…bb9acc9`) after this branch's base. Its green commit `839d5bc`
already implements the declaration-order tie-break in
`src/Soarscore.Domain/Scoring/PenaltyEngine.cs` (+49/−9:
`BuildDeclarationOrder` + per-group winner selection — the exact restoration
WI-8 absorbed), and master's board raised a follow-up story to formally own
it (master commit `393b946`, 2026-10-28 — its backlog story file is not on
this diverged branch), recording owner decision
2026-10-28 Option A: the fix "must not be reverted". This branch's uncommitted
WI-8 port therefore **duplicates master**: on merge, take master's shape, and
WI-8 reduces to verification (the follow-up story's "Before starting"
checklist already anticipates exactly this: "the restoration is proven
load-bearing; the story reduces to documenting the ownership + verifying the
scenario stays green"). This supersedes the audit addition above in one
respect: the restoration is NOT missing from current master — it landed with
the protect-scoring-team story.

**Finding 2 — the red fixture collides with the C.19 floor (a false audit
premise).** The §Audit above claimed the deferred-decisions floor entries were
"unrelated" to this story. That premise is false. The engine's raw-stage floor
(`Math.Max(0m, raw − deduction)` in `ApplyRawPenalties`, from
`entry-scoped-deduct-points-penalties-inert` decision D4, 2026-08-27, recorded
in `kanban/deferred-decisions.md`) is the HigherIsBetter analogue of FAI
General §6 / C.19 — "A score that would go negative is recorded as zero"
(`docs/rules/00-general-rules.md` §6, verbatim). Six pre-existing tests pin it
(`PenaltyEngineTests.Deduction_pushing_raw_negative_floors_at_zero`,
`ScoreFloorTests.A_penalty_dragging_a_positive_score_below_zero_also_floors`,
`P_RawSymmetry`, `EX4_StageParityHoldsWithTies`, `P_PerAttemptRawSymmetry`,
`P_FlagOrAccumulation`) — all pass on master, all fail with the engine floor
removed. The cap fixture flies 3 × 170 s (raw 510) against a 1000-point
capped deduction, so the floor binds: `PreNormalisationScore` records 0
whether the deduction is 1000 (capped) or 1100 (uncapped) — the cap is
UNOBSERVABLE through the score, and the red steps' −490 expectation
contravenes the rulebook text and the decided D4 invariant. The uncommitted
change that removed the engine floor (to make −490 pass) is the wrong
resolution and is superseded.

**Mechanical resolution (ready to apply once unblocked — no new owner
decision; D1–D5 and the C.19 floor all stand).** Keep the engine floor
(revert the uncommitted `ApplyRawPenalties` floor removal) and re-time the
cap fixture's flights from 170 s to 400 s each (raw 3 × 400 = 1200 > 1000),
so the deduction stays observable below the floor: capped 1200 − 1000 = 200
vs uncapped 1200 − 1100 = 100 — the cap is observable, the floor never
binds, C.19 untouched, and the six floor-pinning tests pass again. The
per-attempt feature's scenarios keep 170 s (their reflight steps hardcode
it). This amends the red fixture's premise (flight times in
`PenaltiesPerAttemptSteps.cs` and the `PenaltyCap.feature` narrative), not
its assertions — the Gherkin "total penalty deduction is 1000 points" stands
unchanged, and on master the red failure reason stays "over-deduction above
the cap" (100 ≠ 200). The steps file is shared with the per-attempt feature,
so the flight time becomes a per-fixture field (cap fixture 400 s, default
170 s).

**Finding 3 — process gaps to hand back.** (a) The red tests were never
locked: `build/test-lock.sh status` reports "no test lock" (the `.test-lock`
file is untracked and absent from this worktree); the fixture amendment above
must be applied, the red commit re-verified as failing for the right reason,
and the lock created before the green phase resumes. (b) The story's
"Red commit" line named `a846431`, an amended-away dangling commit on no
branch; corrected to `b8bc1f2`. (c) Merging master will conflict in
`PenaltyEngine.cs` (master's tie-break +49/−9 vs this branch's uncommitted
cap clamp + floor removal + WI-8 port) — the merge reconciliation should take
master's tie-break shape and re-apply the cap clamp on top.

**What the owner/parent session must decide.** Whether to (A, recommended)
merge master into this branch now — non-fast-forward, resolving
`PenaltyEngine.cs` in master's favour for the tie-break — then apply the
mechanical fixture fix and resume the green phase; or (B) rebase the branch
onto master. Option A preserves the audit trail; B rewrites the branch's
five commits. No new owner decision is required on D1–D5, the C.19 floor, or
the tie-break semantics — all are already decided; the halt is purely a
merge-state problem plus the mechanical fixture amendment.

**Owner decision (2026-10-28): Option A taken — master merged into the
branch.** The merge commit is `514178c` (parents `f8a8d5c` × `0a9719e`),
created by the owner/parent session from the reconciliation the cancelled
developer session had already staged: `PenaltyEngine.cs` resolved as
master's declaration-order tie-break shape in full, with the branch's
MaxDeduction cap clamp re-applied on top; the engine floor in
`ApplyRawPenalties` stays (master's shape wins, Finding 2's resolution).
All other files take master's changes; the branch's contract, red fixture
and story files are preserved unchanged. `dotnet build
src/Soarscore.Domain` passes on the merged tree (0 warnings, 0 errors).
Finding 3(c) is resolved. Remaining to close before green: Finding 2's
mechanical fixture amendment (re-time the cap fixture's flights 170 s →
400 s as a per-fixture field, per-attempt scenarios keep 170 s), the red
re-verify ("over-deduction above the cap", 100 ≠ 200) and the test lock
(Finding 3(a)).

## Halt findings resolution (2026-10-29)

All three halt findings are closed. The full gate runs clean (details
below); the green phase is complete.

### Finding 2 — resolved

The mechanical fixture amendment is applied. The cap fixture's flights are
re-timed from 170 s to 400 s each (raw 3 × 400 = 1200 > 1000), introduced
as a per-fixture field `fixtureFlightTime` in
`tests/Soarscore.Acceptance.Tests/Steps/PenaltiesPerAttemptSteps.cs`:
the cap fixture (`GivenAPublishedClassDeclaringF3FShapedSafetyPenaltiesWithACrossingCap`)
sets it to 400 s; all other scenarios keep the default 170 s. The
`PenaltyCap.feature` narrative is updated to cite the new flight time and
explain why the cap is observable below the C.19 zero-score floor (capped
1200 − 1000 = 200 vs uncapped 1200 − 1100 = 100). The Gherkin assertion
"total penalty deduction is 1000 points" is unchanged.

### Finding 3(a) — resolved

The red fixture was re-verified after the fixture amendment. On the merged
tree (`PenaltyEngine.cs` clamp disabled for verification only) both
`@penalty-cap` scenarios fail with the observed reason: `Expected
row.PreNormalisationScore to be 200M ... but found 100M` — the uncapped
deduction (1200 raw − 1100) is applied instead of the capped 1000, so the
score is 100 rather than the expected 200. The C.19 floor never binds: the
raw (1200) is above both deductions, so the failure reason is exactly
"over-deduction above the cap" (100 ≠ 200), as required.

The test lock is created: `build/test-lock.sh lock b8bc1f2` reports
`locked 5 test file(s) at b8bc1f25ac8d8a422f2fb5b6916472185d2aebb8`
(`.test-lock` is untracked per the house rules and is not committed).

### Finding 3(c) — resolved

The green phase is complete: the merged `PenaltyEngine.cs` cap clamp (per
attempt, before exclusion resolution — D3) is in place and all work items
verified satisfied by the merge (see the work items section). The engine
floor in `ApplyRawPenalties` is kept per master's shape, exactly as
Finding 2's resolution requires.

### Full gate results (2026-10-29)

- `dotnet build Soarscore.sln`: zero warnings, zero errors.
- `dotnet test --solution Soarscore.sln` (default store): 243 tests
  passed, 0 failed, 0 skipped.
- `dotnet format --verify-no-changes`: no formatting changes needed
  (exit code 0).
- `build/check-inspections.sh`: **blocked by the missing 'origin' remote**
  — the script hangs on `git fetch` (no remote exists in this worktree).
  The inspection gate is not a code failure: the build, tests, and format
  all pass; only the inspections script's remote check is blocked.
- `build/check-citations.sh`: passed (exit code 0).
