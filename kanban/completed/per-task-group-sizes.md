# Story — Per-task-round group sizes for multi-task draws (F3B)

**Status:** Completed · **Raised:** 2026-10-09

## Completion record (2026-10-09)

Lane: `backlog/` → `in-progress/` (c350f4d) → `completed/` (this commit).
No sub-agent fan-out: this environment exposes no sub-agent tool, so the
five WIs were implemented sequentially in dependency order
(WI-1 → WI-2/WI-4/WI-3 → WI-5), which satisfies the diagram trivially.
No new refusal-code prefixes, no force-push, no scope expansion.

**WI-1 — Command + handler + domain threading.** Done as specified:
- `DrawPhase.cs`: `TargetGroupSizes: IReadOnlyList<int?>?` arm + doc
  comment (boundary convention, round-major order, null-entry fallback,
  both-arms refusal); handler converts `?.ToImmutableArray()` beside
  `taskRefs` and threads both through.
- `Competition.cs`: `DrawPhase` and `ResolveSchedule` extended with
  `ImmutableArray<int?>? targetGroupSizes = null`; both-supplied refusal at
  the `ResolveSchedule` head, length check after task resolution, per-index
  entry-range check + `wantedForTaskRound` selection in the loop (replaces
  the two `targetGroupSize`-only reads). `PrescribeDraw` call site passes
  neither new argument — byte-identical path. Codes use the `{codePrefix}.`
  interpolation (the TaskRoundFound rule); `PrescribeDraw` never passes the
  array so it cannot trip them.
- Re-verify outcome: zero drift — every cited `path:line` held at
  implementation time (HEAD c350f4d = a148f53 + the lane-move commit only).

**WI-2 — Tests.** 19 new tests, all green:
- `tests/Soarscore.Domain.Tests/PerTaskGroupSizesDecideTests.cs` (11):
  per-task shaping, both-arms / count-mismatch (incl. empty array) /
  entry-invalid refusals, SHALL-breach atomic refusal naming
  `Round 1, task-round 3 ('C')`, SHOULD-breach warn-through with unchanged
  codes, scalar-apply-to-all, single-task array-vs-scalar shape equality,
  the R=2 round-major example
  (`[null,3,null,null,4,null]` → R1 A[6,6]/B[3,3,3,3]/C[12],
  R2 A[6,6]/B[4,4,4]/C[12]), and the named CsCheck invariant
  **`PerTaskRoundSizesShapeTheirOwnTaskRound`** (100 iterations, S pinned
  to two distinct non-null entries at positions 0–1).
- `tests/Soarscore.Application.Tests/.../DrawPhaseJsonTests.cs` (5):
  omitted → null, explicit-null → null, `[null]` → supplied one-element
  null list, `[]` → supplied empty list, round-major array binds per entry.
- `DrawPhaseHandlerTests.cs` (+3): array threads end-to-end with null
  entries, omitted list draws the blank shape, both-arms refusal threads.
- Non-vacuousness proof: a temporary neighbour-index mutation
  (`sizes[(k+1) % sizes.Length]`) failed 6 of the 11 decide tests
  (property + R=2 example + shaping/refusal examples); reverted, diff clean.

**WI-3 — API wiring + OpenAPI + auth.** No code change, as specified:
`/draw-phase` flows through `MapCommand` automatically;
`DrawPhase → OrganiserPolicy` untouched; no new route. Verified from a
running Testing/sqlite build: `/openapi/v1.json` `DrawPhase` schema carries
`targetGroupSizes` as null/array-of-nullable-int32 beside the existing arms.

**WI-4 — BDD.** New `PerTaskGroupSizes.feature` (one thin scenario: 1-round
F3B, Distance 3 + rest blank → A [6,6], B in 2s–3s, C [12]) +
`PerTaskGroupSizesSteps.cs`. New file justified as specified (no existing
feature owns generated per-task-sized draws). Green on sqlite (full-suite
run below includes it); `.feature.cs` is git-ignored build output.

**WI-5 — E2E checklist.** Ran live against Testing/sqlite
(`/tmp/opencode/e2e.db`, port 5199); captured as checked-in evidence at
`docs/verification/per-task-group-sizes-e2e.http` (+ generated
`docs/verification/publish-f3j-body.json` sibling, same precedent as
`publish-f3b-body.json`). Confirmed oracles:
- Blank: A[6,6]/B[3,3,3,3]/C[12] (hand-over oracle, unchanged).
- Per-task [null,3,null]: same shape (B 3 = B's class minimum); the
  [4,4,4] shaping proof is the R=2 leg.
- Scalar 8: every task-round one group of 12 (apply-to-all).
- Both-arms → `targetGroupSizesAndSizeBothSupplied`; length-2 array →
  `targetGroupSizesCountMismatch` (names 3 vs 2); entry 1 →
  `targetGroupSizesEntryInvalid` (names `Round 1, task-round 2 ('B')`).
- SHALL breach (C 3) → `groupBelowClassMinimum`, atomic, naming
  `Round 1, task-round 3 ('C')`.
- R=2 round-major: round-2 B [4,4,4] (broadcast misread would give
  [3,3,3,3]).
- Single-task regression: F3J blank [6,6]; 2-round [null,null] array →
  [6,6] per round.

**Test results (full runs, 2026-10-09):** `dotnet build` 0 warnings /
0 errors; Domain 1022/1022; Application 546/546; Architecture 19/19;
Acceptance 229/229 on sqlite AND 229/229 on postgres (incl. the new
PerTaskGroupSizes scenario; steel-thread + catalogue suites green on both
stores within those runs).

**Reconciliation:** `kanban/tech-debt.md` — nothing new to record (no
residual debt identified; the boundary helpers stay per-site, no new
duplication). `kanban/deferred-decisions.md` — no new entry: the
preliminary-only bound rides the existing flyoff-phase-draws deferral
(§Draw) and the multi-task-rounds decision (2026-10-08), both of which
stand unchanged.

**Re-verify note:** all `path:line` below re-verified against current HEAD
`a148f53` (which *is* the hand-over's observed commit — zero drift; every
cited line still holds, modulo the 1-line JSON stanza offsets noted).
UI hand-over: `/home/pete/Source/SoarscoreUI/kanban/blocked/ss_per-task-group-sizes.md`
("Hand-over to SoarScore2" section with verified facts, proposed arms (a)/(b),
design questions 1–4, acceptance).

## What

Accept per-task-round group shaping on `/draw-phase` for phases with
`TasksPerRound > 1`, so each of F3B's task-rounds (A Duration, B Distance,
C Speed) can be shaped from its own size while keeping the single-size
form working as today.

Fixed shape (no open design left — implement as specified; settles the
hand-over's arms (a) vs (b) and design questions 1–4):

- New optional arm **`TargetGroupSizes: IReadOnlyList<int?>?`** on the
  `DrawPhase` command — arm **(a)**, the flat parallel array — one entry
  per resolved task-round, **round-major**
  (`roundIndex * tasksPerRound + taskIndex`), mirroring
  `minPerGroupByTaskRound` 1:1. A `null` entry falls back to that
  task-round's class minimum. An omitted list is today's behaviour.
- `TargetGroupSize` (scalar) **stays as apply-to-all shorthand**, including
  on multi-task phases (answers design Q2). Supplying **both** arms is
  refused — `drawPhase.targetGroupSizesAndSizeBothSupplied`.
- `TaskRefs`/task-round ordering is round-major
  (`roundIndex * tasksPerRound + taskIndex`), mirroring
  `minPerGroupByTaskRound` (`Competition.cs:1690-1691`, `PhaseDraw.cs:44-48`).

Why arm (a) over arm (b) (`{taskRef, size}[]` in definition order):

1. It mirrors the engine's own vector — `ResolveSchedule` already builds
   `minPerGroupByTaskRound` per task-round and `PhaseDraw.BuildGroups`
   already consumes one entry per task-round — so the new input needs **no
   translation layer and no new semantic**. Arm (b) would need task-code
   validation plus a broadcast-across-rounds rule (F3B `FixedSequence`
   repeats A/B/C every round, so 3 definition-order entries can only ever
   broadcast), both new semantics with no internal counterpart.
2. The flat array preserves the per-(round, task) expressiveness the
   machinery already has; a by-task map cannot vary round to round without
   a second extension.
3. `IReadOnlyList<int?>?` follows the boundary convention `DrawPhase.cs:13-21`
   documents (omitted `ImmutableArray<T>` deserialises to a throwing
   `default` struct; the nullable list keeps the omitted case a plain
   `null`, converted at the handler boundary — the `PrescribeDraw.cs:14-17`
   precedent cites the same convention).
4. `/prescribe-draw`'s `TaskRounds` nesting is a *prescription-shape*
   precedent (explicit per-task-round group membership), not a
   sizing-input precedent: `DrawPhase` takes a scalar `Rounds` count, not
   a rounds list, so there is no per-round structure to nest a map under —
   nesting would invent structure the command does not have.

## Why it matters

F3B is drawable, but only blank (class minima) or a single compromise size.
NZ practice shapes by task — Speed whole-field, Duration 4–5, Distance 2–3 —
and the rulebook minima differ per task precisely so the draws differ
(A Duration min 5, B Distance min 3, C Speed min 8 —
`tools/Soarscore.SeedData/json/20-f3b.json` stanzas at `:157`, `:344`,
`:414`; 1 line below the hand-over's cited `:156-159`/`:343-346`/`:413-416`,
same stanzas). With a scalar knob the organiser's choice is
refuse-or-distort on at least one task every time they touch it: typing 3
is SHALL-refused on Speed (min 8), typing 6 silently reshapes Distance
upward.

## GliderScore / prescribe-draw precedent (checked, not assumed)

- `POST /prescribe-draw` already models per-task-round groups
  (`PrescribedRound.TaskRounds`, `Competition.cs:471-489`) with
  per-task-round labels (`Round R, task-round T ('X')`, `:1455-1457`) and
  arm-mismatch refusals (`taskRoundsNotPermitted`, `taskRoundsRequired`,
  `taskRoundCountMismatch`, `:1413-1443`) — the refusal-code *style* this
  story copies (`drawPhase.*` prefix per command, the TaskRoundFound rule).
- Generation is the gap, not prescription: `Competition.DrawPhase`
  (`:1277-1334`) threads one `targetGroupSize` into `ResolveSchedule`
  (`:1628-1891`), which applies the same value on every task-round
  iteration (`:1769` operational path, `:1811-1851` grouped path).
- `PhaseDraw.BuildGroups` (`PhaseDraw.cs:51-117`) already shapes each entry
  independently (`groupCount = max(1, field.Length / minPerGroup)` per
  entry, `:98`) — only the input is scalar.

## Contract

### Command

```csharp
// src/Soarscore.Application/Commands/Competitions/DrawPhase.cs
public sealed record DrawPhase(
    CompetitionId CompetitionId,
    int Rounds,
    IReadOnlyList<string>? TaskRefs = null,
    int? TargetGroupSize = null,
    IReadOnlyList<int?>? TargetGroupSizes = null)
    : ICommand<CompetitionId>;
```

Handler converts `TargetGroupSizes` at the boundary
(`?.ToImmutableArray() ?? null` — null stays null; an *empty* supplied list
is a supplied list and hits the count check) beside the existing
`TaskRefs?.ToImmutableArray() ?? []` (`DrawPhase.cs:43`), and threads both
through to the decide function:

```csharp
// src/Soarscore.Domain/Competitions/Competition.cs
public Result<PhaseDrawn> DrawPhase(
    int rounds,
    ImmutableArray<string> taskRefs,
    DateTimeOffset at,
    int? targetGroupSize = null,
    ImmutableArray<int?>? targetGroupSizes = null)

internal Result<ResolvedSchedule> ResolveSchedule(
    int rounds,
    ImmutableArray<string> taskRefs,
    string codePrefix,
    int? targetGroupSize = null,
    ImmutableArray<int?>? targetGroupSizes = null)
```

`PrescribeDraw`'s `ResolveSchedule` call site (`:1389-1392`) passes neither
new argument — its path is byte-identical.

### Semantics (normative)

1. Both arms supplied (`TargetGroupSize` non-null **and** `TargetGroupSizes`
   non-null) → refuse the whole draw, atomic as today:
   `drawPhase.targetGroupSizesAndSizeBothSupplied`. Checked in
   `ResolveSchedule` head (beside the scalar `< 2` guard that stays in
   `DrawPhase` decide, `:1279-1283`), so `PrescribeDraw` (never passes the
   array) cannot trip it.
2. Length: a supplied array must satisfy
   `TargetGroupSizes.Length == resolvedTaskRefs.Length`
   (`rounds × tasksPerRound`; == `rounds` on single-task phases) →
   otherwise `drawPhase.targetGroupSizesCountMismatch`, naming expected vs
   supplied counts. Checked after task resolution, before the minima loop.
3. Range: a non-null entry `< 2` →
   `drawPhase.targetGroupSizesEntryInvalid`, naming the task-round label
   (`Round R, task-round T ('X')`, the `:1755-1757` label). Checked inside
   the loop, so the message carries the label. (Scalar `< 2` keeps its
   existing `drawPhase.targetGroupSizeInvalid`, `:1281-1282`.)
4. Effective size per task-round index `k`:
   `wanted = targetGroupSizes?[k] ?? targetGroupSize` — i.e. with the array
   supplied, a `null` entry falls back to that task-round's **class
   minimum** (never to the scalar; both-supplied is refused per 1). Every
   downstream SHALL/SHOULD evaluation (`:1769-1790` operational,
   `:1811-1853` grouped, blank-minimum `:1854-1874`) then runs unchanged
   against that task-round's effective size, with unchanged codes
   (`groupBelowClassMinimum`, `fieldTooSmall`, `targetGroupSizeTooLarge`,
   `operationalGroups`) and per-task-round labels. A SHALL breach on any
   task-round refuses the whole draw atomically, naming the task-round;
   SHOULD breaches warn per task-round (advisories + `PhaseDrawn.Warnings`,
   the WI-2 warn-through pattern).
5. Single-task phases unchanged: scalar works as today; a length-`rounds`
   array is accepted through the same uniform path (no phase-kind branch —
   NFR-1/NFR-2).
6. Flyoff interplay: **out of scope — preliminary-phase only**
   (design Q4). Flyoff-phase draws stay deferred (`deferred-decisions.md`
   §Draw); `ResolveSchedule`'s phase slot (`Phases.Length`) is untouched.
7. `/draw-matrix` and `/draw-diagnostics`: **no change** (design Q3).
   Groupings are already per task-round; the matrix counts what is drawn.
8. OpenAPI regenerates from the record shape via the repo's existing
   generation step; the new `targetGroupSizes` (null/array-of-nullable-int)
   property must appear, documented as round-major parallel to the resolved
   task-rounds, for the UI's generic renderers (UI part 2 sends one entry
   per task-round; blank-per-task = `null` entries).

## Work items

**WI-1 — Command + handler + domain threading.**
- `src/Soarscore.Application/Commands/Competitions/DrawPhase.cs`: add
  `TargetGroupSizes` to the record + doc comment (boundary convention,
  round-major order, null-entry fallback, both-arms refusal); handler
  converts and threads through (`DrawPhase.cs:43-44` beside `taskRefs`).
- `src/Soarscore.Domain/Competitions/Competition.cs`: extend `DrawPhase`
  (`:1277`) and `ResolveSchedule` (`:1628`) signatures; both-supplied
  refusal, length check, per-index entry-range check + effective-size
  selection in the `:1751-1880` loop (`wanted` replaces the two
  `targetGroupSize`-only reads at `:1769` and `:1811`).
- No new domain concepts (Draw/Phase/Round/TaskRound/Group already cover
  this — glossary approval not needed).

**WI-2 — Tests.**
- Domain decide tests (extend
  `tests/Soarscore.Domain.Tests/PhaseDrawnDecideTests.cs` or the F3B-shaped
  multi-task decide file the `ss_multi-task-round-draws` story added —
  verify name at implementation time; seed `SeedF3B.Definition`,
  12-pilot field): Distance 3 + Speed null → B in 2s–3s, C one group, A at
  class minimum; both-arms → `targetGroupSizesAndSizeBothSupplied`;
  wrong-length → `targetGroupSizesCountMismatch`; entry 1 →
  `targetGroupSizesEntryInvalid` naming the task-round; SHALL breach on one
  task-round refuses atomically naming it; SHOULD-breach warns per
  task-round with unchanged codes; scalar shorthand still applies-to-all;
  single-task draws byte-identical.
- Application handler tests
  (`tests/Soarscore.Application.Tests/Commands/Competitions/DrawPhaseHandlerTests.cs`
  + `DrawPhasePropertyTests.cs` FakeEventStore pattern): array threads
  end-to-end incl. null entries and omitted list.
- Named CsCheck invariant — **`PerTaskRoundSizesShapeTheirOwnTaskRound`**:
  for any field size N ≥ 2, rounds R ≥ 1, tasksPerRound T ≥ 1, class minima
  vector M and valid sizes vector S (each entry null or ≥ 2 and ≥ the
  SHALL minimum), the draw emits exactly R×T task-rounds and each
  task-round k is partitioned into `max(1, N / effective_k)` groups with
  integer division (fewest-groups count follows the field via *that
  task-round's* effective size `effective_k = S[k] ?? M[k]`), every group
  of size ≥ 2. This is the property example tests cannot pin (they fix
  N/R/T); it fails if any index reads its neighbour's size. (The
  pairing-minimisation kernel stays covered by `PhaseDrawPropertyTests`;
  this WI pins the size-vector plumbing, not the pairing.) The generator
  MUST vary S across k (at least two distinct non-null entries in every
  generated vector with R×T > 1) so a neighbour-index read is visible as
  a failure rather than masked by a uniform vector.
- Round-major order example (R=2, T=3, N=12): sizes
  `[null, 3, null, null, 4, null]` — i.e. round 1 (A blank, B 3, C blank)
  vs round 2 (A blank, B 4, C blank) — must yield round 1 task-rounds
  A [6,6], B [3,3,3,3], C [12] and round 2 task-rounds A [6,6],
  B [4,4,4] (via effective 4: `max(1, 12/4)` = 3 groups by integer
  division), C [12]. A definition-order (by-task broadcast) misread would
  apply index 1's entry (3) to round 2's B task-round and yield
  [3,3,3,3], failing the [4,4,4] shape; likewise an off-by-one neighbour
  read at index 4 lands on null (class minimum 3) and fails. This example
  pins `roundIndex * tasksPerRound + taskIndex` ordering where the R=1
  examples above cannot (R=1 makes round-major == definition order).
- Command JSON round-trip (`DrawPhase` record deserialisation — the pitfall
  zone for the nullable-list arm, record-level decide tests bypass JSON):
  omitted `targetGroupSizes` → null (today's behaviour); explicit-null
  `targetGroupSizes: null` → null (same as omitted); `[null]` on a 1-round
  single-task phase → supplied one-element null list (length-checked, falls
  back to the class minimum — NOT the same as omitted); `[]` is a supplied
  list and hits the count check. Pins the `DrawPhase.cs:13-21` boundary
  convention against a null-conflation regression.

**WI-3 — API wiring + OpenAPI + auth.**
- No new route: `src/Soarscore.Api/Commands/Commands.cs:37` maps
  `/draw-phase` already (POST-only via `MapCommand`); the record change
  flows through automatically. `src/Soarscore.Api/Composition.cs:145`
  registration unchanged.
- `src/Soarscore.Application/Auth/CommandPolicyTable.cs:56`:
  `DrawPhase → OrganiserPolicy` already — no change (this story is not the
  per-query opt-out decision; `PolicyTableTotalityTests` + route-shape
  reflection tests cover the wiring automatically).
- No checked-in spec exists and none is regenerated: OpenAPI is
  runtime-generated via `MapOpenApi()`. Verify `targetGroupSizes` appears
  with the documented wire shape (WI-1 doc comment is the source of truth
  for the UI's generic renderers) by fetching `/openapi/v1.json` from the
  running build — per the `ss_multi-task-round-draws.md:157,186`
  precedent (`PrescribedRound.taskRounds` was verified that way, not via
  a spec file or regen script).

**WI-4 — BDD/Gherkin: one thin per-task-draw scenario.**
- Organiser-shapes-F3B-draw is a user-facing workflow, so BDD is routine,
  not optional (`CLAUDE.md` Testing approach). Add one thin Gherkin
  scenario — organiser draws 1-round F3B with Distance 3 + Speed
  blank/whole-field → B in 2s–3s, C one group, A at class minimum — to a
  new `tests/Soarscore.Acceptance.Tests/Features/PerTaskGroupSizes.feature`.
- A new file is justified because neither draw-path feature fits:
  `DrawingACatalogueChoicePhase.feature` covers catalogue-choice task
  naming (F3K/F5K `ChooseFromCatalogue` — the wrong axis; F3B is
  `FixedSequence` with no task choice), `PrescribingADraw.feature` covers
  the explicit-prescription path (not generation), and
  `AcceptingTheDraw.feature` covers the F5J accept/redraw lifecycle (not
  sizing). (Correction: an earlier draft of this WI claimed no acceptance
  feature file owns draw-generation — that premise was false;
  `DrawingACatalogueChoicePhase.feature` is draw-generation and
  `PrescribingADraw.feature` is the draw path. The point that stands is
  narrower: none owns *generated per-task-sized* draws, hence the new
  file.)

**WI-5 — E2E verification checklist** (running API + PostgreSQL, seed
  `20-f3b.json` class, 12 competitors):
- Blank draw unchanged: A [6,6], B [3,3,3,3], C [12] (the hand-over's
  §Blocking-note oracle).
- Per-task draw (e.g. A null, B 3, C null): B in 2s–3s, C stays one group,
  A at class minimum; per-task-round warnings surface with unchanged codes.
- Scalar shorthand still applies-to-all on the multi-task phase; both arms
  → `targetGroupSizesAndSizeBothSupplied`; length 2 array on a 1-round F3B
  phase → `targetGroupSizesCountMismatch`; entry 1 →
  `targetGroupSizesEntryInvalid`.
- SHALL breach on one task-round (e.g. C 3 < min 8) refuses atomically,
  naming `Round 1, task-round 3 ('C')`.
- Regression: single-task draws unchanged; steel-thread + catalogue suites
  green on both stores. Record the run in the story on completion.
- Capture the WI-5 verification run as checked-in evidence at
  `docs/verification/per-task-group-sizes-e2e.http`, following the
  established precedent (`docs/verification/multi-task-draw-e2e.http`,
  itself per `catalogue-choice-draw-e2e.http` / `bind-parameter-e2e.http`):
  publish F3B → create → register 12 → blank draw oracle → per-task draw
  (A null, B 3, C null) → both-arms / count-mismatch / entry-invalid
  refusals → SHALL-breach atomic refusal — each with the run's actual
  responses, not a manual checklist alone. (House-keeping rules 3–4
  restrict transient/agents'-own additions to `/docs`; this capture is
  framed as verification evidence under the multi-task precedent, living
  alongside it in `docs/verification/`.)

## Dependency order

```
WI-1 ── first
WI-2 ── needs WI-1
WI-3 ── needs WI-1 (independent of WI-2, parallelisable)
WI-4 ── needs WI-1 (thin acceptance scenario; lands with or after WI-2)
WI-5 last (needs WI-1 + WI-3)
```

## Constraints (binding)

- Class-agnostic derivation only (NFR-1/NFR-2): no branch on class, task
  code, or task count beyond the generic `tasksPerRound` axis; F3B appears
  in tests/fixtures only (`20-f3b.json`), never in `src`.
- One Draw sends one `/draw-phase` (architectural law 5 — the hand-over's
  §Blocking note): no send-per-task workaround, client or server.
- GET/POST-only route shape (`MapCommand` POST) + ArchUnitNET layer guards;
  no new read model, no new event, no projection change (`PhaseDrawn`
  carries per-task-round groups already).
- No new glossary concepts (`docs/soaring-domain-glossary.md` approval
  required for anything new — none needed).
- No `/docs` edits (house-keeping rules 3–4); rulebook minima stay
  rulebook-faithful (`docs/rules/` read-only, rule 1).
- On completion: reconcile `kanban/tech-debt.md` + `kanban/deferred-decisions.md`
  (house-keeping rules 2/5 — checked pre-write 2026-10-09: no conflicts;
  flyoff deferral and multi-task-rounds decision both stand and bound §6/§8
  of the semantics above). Do not move this file between lanes in this
  planning edit.
