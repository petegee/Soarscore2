# Story — Expose the normalised-term breakdown per entry on the task-round result

**Raised:** 2026-11-12 (hand-over `ss_normalised-score-breakdown` from SoarscoreUI,
raised 2026-11-12 — owner: landing points missing from the entry card)
**Refined:** 2026-11-12
**Started:** 2026-11-12
**Red commit:** 2f25430

## What

Expose, per competitor entry, the points a class applies **after** normalising —
its `ScoreNormalised` terms — on the same result read that already carries the
pre-normalisation breakdown. Today `GET /task-round-result`
(`CompetitorTaskResultView`) carries `RawScore`, `PreNormalisationScore` and the
pre-normalisation `flights[].terms` (each `ScoreTermView` = term index, metric
ref, metric consumed, points), but nothing for the post-normalisation half.

The engine already evaluates every `ScoreNormalised` term for every selected
flight and folds each contribution into the running total; those individual
contributions are computed and then discarded. Carry them out of the engine and
project them additively, generically (every term, keyed by the metric each
consumes), in the same shape as the pre-normalisation terms.

Worked case: ALES 200 (NZMAA Section 5 Soaring, Oct 2024 Rev 3.0) task D adds
landing points after normalising. A pilot with a 1 m landing reads
`preNormalisationScore: 595` and `rawScore: 1050` (= 1000 normalised + 50
landing). The 50 is visible nowhere per value today — only folded into the total.
That 595 normalises to the 1000 anchor only because it is the group's best raw
(1000 × 595/595); the same card read against a longer flight in the group reads
1041.67, which is why the worked example names a group the landing pilot won.

## Why it matters

Serves the **Contest Director** and the **Pilot / Competitor** (`docs/users.md`
§2, §5) reading the results: the entry card shows each recorded value with the
points the engine awarded it, and a class that adds points after normalising
leaves a blank Points cell for that value. The CD cannot stand behind a result
they cannot itemise, and the pilot sees a landed mark with no award beside it.

The class's landing table turns a landing's band into points, and the engine
composes the terms (including the tape-composed lookup path). A client-side
band→points lookup is a second implementation of that class table: every
conditional branch, rounding mode, cap and gate a drift surface, with silent
disagreement against the engine as the failure mode. The engine awards, the
client renders. The raw and pre-normalisation terms already ship this way
(`kanban/completed/per-term-score-breakdown.md`); this completes the second term
list so both halves of a class's scoring are on the wire and the client never
re-derives either.

Nothing breaks at club scale without it — the totals are right; what is missing
is the per-value itemisation (the reason a landing's points appear at all).

## Decisions (owner, 2026-11-12)

**Track:** full — the change is in the Domain normalisation engine
(`NormalisationEngine.Normalise`) and grows a Domain result type (`GroupResult`),
and the story's core invariant — every surfaced point equals what the engine
itself awarded — earns a red-locked CsCheck property, exactly as its sibling
`kanban/completed/per-term-score-breakdown.md` carried.

1. **Granularity: per selected flight.** The engine evaluates `ScoreNormalised`
   terms per selected flight and the UI joins recorded values per flight, so
   per-flight mirrors the existing pre-normalisation `flights[].terms` — the
   grain the client already renders against.

2. **Wire shape: a separate field, not a marker.** Each `FlightScoreView` gains
   a `NormalisedTerms` array beside the existing `Terms`; pre-normalisation stays
   `terms`, post-normalisation is its own field. A client never switches on a
   phase flag, and existing clients ignore the addition (NFR-2).

3. **Metric naming: reuse the existing conditional-unwrapping.** The metric ref
   comes from `ScoreTermRefs.GetTermMetricRef` — the same unwrap the
   pre-normalisation projection uses — so the ALES landing term reports
   `metricRef: "landingDistance"`, and a `ConstantTerm` reports `null`. No
   landing or class special-case in the core (NFR-1).

4. **Sum relationship: document, do not promise.** `Normalise` adds the term
   points and then re-rounds the total if the task sets a rounding (and floors
   it at zero), so the per-term points need not sum exactly to the delta in
   `RawScore`. State the exact relationship in the carrier's doc comment rather
   than asserting a sum (the pre-normalisation breakdown's stance).

5. **Absence, never zero.** A gated-out term contributes its else-branch value —
   the engine's own evaluation, which may be zero — and is still surfaced; a
   `NoResult` entry (or a row the engine skipped) carries no normalised terms.
   Same stance as the pre-normalisation breakdown.

## Test plan

**Test-first: yes (full track).** QA writes and locks the CsCheck property and the
BDD scenarios against the contract before the Developer writes the green code.

### Invariants (named, one per line)

1. **`SurfacedPointsAreEngineAwards`** — For any resolved task and any group of
   task results, every surfaced per-flight normalised term's `Points` and
   `MetricConsumed` equal, exactly (decimal equality), the `TermContribution`
   `FlightInterpreter.EvaluateTerm` produces for that term against that flight's
   own metrics and instruments, evaluated with the same `declaredInstruments` and
   task metric-unit map `Normalise` built (a tape-path lookup composes from both).
   The value is carried, never re-derived, rounded, rescaled or recomposed.

2. **`CarrierKeysMatchResults`** — The carrier's key set equals
   `GroupResult.Results`' key set exactly (`Keys.SetEquals`), for every row
   including `NoResult`. The fail-loud `NormalisedTermScores[key]` indexer can
   therefore never miss.

3. **`CarrierFlightsMirrorSelection`** — Wherever the engine evaluated
   `ScoreNormalised` terms for a row, that key's per-flight array has exactly
   `Selection.Flights.Length` entries in `Selection.Flights` order; wherever it
   did not (`NoResult`; `winnerRaw == 0`; the `LowerIsBetter` raw-zero backstop;
   `task.Normalise is null`; empty `ScoreNormalised`), that key's array is empty.

4. **`NormalisedMetricRefIsTheSurfacedShape`** — For every term shape in
   `ScoreNormalised` (Rate, Lookup and Piecewise name their metric; `ConstantTerm`
   → `null`; a `ConditionalTerm` → its `Then` metric, the `Else` only as fallback
   when `Then` names none — `GetTermMetricRef` never reads a flight), the surfaced
   `MetricRef` equals `ScoreTermRefs.GetTermMetricRef(ScoreNormalised[termIndex])`.
   It is a function of the term definition alone, so a gated-out ALES landing
   still reports `landingDistance`. Asserted as example data per shape — not in
   the property, which would otherwise compare the function against itself — and
   never a class- or landing-specific value.

5. **`AbsenceNeverZero`** — A row for which the engine produced no normalised
   terms carries an empty array, never a synthesised `0`; a gated-out conditional
   term is surfaced with the engine's own contribution (which may be `0`), never
   dropped and never invented.

6. **`NoComputedNumberMoves`** — With the new field present, every `RawScore` and
   `PreNormalisationScore` is bit-identical to pre-story behaviour; the existing
   Domain suite and the GliderScore replay oracles prove no number changed.

### Scenarios

Feature file: `tests/Soarscore.Acceptance.Tests/Features/Scoring/normalised_term_breakdown.feature`
— a small new feature. No existing feature asserts a per-term breakdown (the
pre-normalisation half shipped with handler tests only), and the read-side
per-value detail does not belong buried in `ScoringACompetition.feature`'s
totals-and-leaderboard scenarios. The ALES 200 landing is the worked example.

- **A class that adds landing points after normalising shows them against the
  landing value** — ALES 200, a 1 m landing with the gates open, the pilot's
  595 s flight the group's best raw (so they are the winner anchoring the 1000):
  the flight carries a normalised term `metricRef "landingDistance"`,
  `metricConsumed 1`, `points 50`, beside `preNormalisationScore 595` and
  `rawScore 1050`; the landing appears only in `normalisedTerms`, never in
  `terms`.
- **A normalised term gated out shows the engine's own zero, never a missing
  value** — ALES 200, `touchedByCompetitor` true: the landing term is still
  surfaced, keyed by `landingDistance`, with the engine's own no-else
  contribution of `0`.
- **A no-result entry carries no normalised terms** — absence, never zero.
- **A class that adds nothing after normalising carries an empty normalised
  breakdown** — an F5J group (empty `ScoreNormalised`): every flight's
  `normalisedTerms` is empty and `rawScore` / `preNormalisationScore` are
  unchanged.

## Work items

- **WI-1 — Domain: carry the contributions out of `Normalise`.** Grow
  `GroupResult` (`src/Soarscore.Domain/Scoring/ScoringResultTypes.cs`) with
  `ImmutableDictionary<string, ImmutableArray<ImmutableArray<TermContribution>>>
  NormalisedTermScores` — per result key, per selected flight in
  `Selection.Flights` order, per `ScoreNormalised` position — mirroring
  `PreNormalisationScores`
  (`kanban/completed/pre-normalisation-score-view-field.md` D2/D3): a positional
  member with **no default value**, sitting after `PreNormalisationScores` and
  before the optional `IsAnnulled` (CS1737), so the two `Normalise` construction
  sites are the only writers and the compiler forces an explicit value. (A small
  named per-flight record is an acceptable equivalent for the inner array; each
  new comment is self-contained, no `kanban/` or `WI-n` pointer — `AGENTS.md`
  "Code comments".) Repopulate step 7 of `NormalisationEngine.Normalise`
  (`NormalisationEngine.cs:160-175`): carry each `contrib` — indexed by its
  `ScoreNormalised` position — instead of discarding it. Populate an entry for
  **every** `Results` key: the evaluated per-flight contributions where step 7
  ran, an empty array where it did not. The carrier reuses the existing
  `TermContribution` value object — no new domain concept. Its doc comment states
  the exact post-term rounding/flooring relationship to `RawScore` (decision 4).
  A flight zeroed by `flightValidWhen` stays selected
  (`FlightSelector.SelectAndScore` step 4), so step 7 evaluates its normalised
  terms too: such a flight carries empty pre-normalisation `Terms` but whatever
  normalised terms the engine evaluated — surface engine truth, never force
  symmetry. **Because WI-1 edits this file, also correct the two stale comments
  that this field's values sit beside:** `TaskResult.AwaitingCapture`'s doc
  (the open `tech-debt.md` item — `default` is not `IsEmpty`-safe on this
  runtime, only `IsDefaultOrEmpty` is) and `TermContribution.MetricConsumed`'s
  false "(0 for Constant/Conditional)" parenthetical (a conditional returns its
  taken branch's contribution, which may consume a metric).

- **WI-2 — Application: additive view field and projection.** Add
  `NormalisedTerms: ImmutableArray<ScoreTermView>` to `FlightScoreView`
  (`src/Soarscore.Application/Queries/Scoring/ScoreTaskRound.cs`, appended
  positional, no default — one construction site). In `MapGroupResult` /
  `ProjectFlights` (`:255-356`), project the row's carrier
  (`result.NormalisedTermScores[kv.Key]` — the fail-loud indexer, never
  `GetValueOrDefault`), attaching each term's `MetricRef` through
  `ScoreTermRefs.GetTermMetricRef` over the resolved `ScoreNormalised` list
  (resolve it once per task-round beside `Score`, `:208-217`). Values cross
  verbatim (`decimal` as-is; no rounding, formatting or arithmetic). No new
  route: `/task-round-result` widens additively.

- **WI-3 — Doc-comment reconciliation (house rule 7 / doc hygiene).** Remove the
  now-false "`ScoreNormalised` terms are out of scope" statements and describe
  the dual use: `ScoreTermView` (`:57-71`) describes one term's award on either
  list, `TermIndex` indexing the respective list; `FlightScoreView` (`:78-87`)
  documents `NormalisedTerms` and the sum relationship; `CompetitorTaskResultView`
  (`:23-55`) and the `NormalisationEngine` header
  (`NormalisationEngine.cs:1-9`) note the new carrier. Each rewritten comment is
  self-contained — no `kanban/`, `WI-n`, `file:line` or count (`AGENTS.md`, Code
  comments), overriding "match the neighbours". No `docs/` change: no new
  concept, and the glossary and class diagram already name Score Term and
  Normalisation.

- **WI-4 — Domain tests (red-locked).** CsCheck property for invariants 1–3 and 5:
  generate an arbitrary resolved task carrying `ScoreNormalised` terms and an
  arbitrary group of task results **whose Valid rows carry a non-empty
  `Selection` — selected flights with resolved metrics — alongside the
  `declaredInstruments` and task metric-unit map `Normalise` reads.** The
  existing `MakeTask`/`ValidResult` helpers build empty `ScoreNormalised` and an
  empty `Selection`, which would take the "did not evaluate" branch and make the
  property vacuous, so the generators must be extended to reach step 7. Run
  `Normalise`, and assert every surfaced contribution equals an
  independently-invoked `FlightInterpreter.EvaluateTerm` result — called with the
  same `declaredInstruments` and metric-unit map, or a tape-path lookup throws
  (the oracle; `InternalsVisibleTo` already covers `Soarscore.Domain.Tests`) —
  plus key-set equality. **The property asserts its own sample saw at least one
  row with a non-empty carrier**, so a generator that reaches no evaluated row
  fails rather than passes. Invariant 4 is example data per term shape, not a
  property. Example-based tests in
  `tests/Soarscore.Domain.Tests/NormalisationEngineTests.cs` for the branch
  endpoints: the ALES landing `50`; a gated-out term's engine zero; `NoResult`
  and all-zero-winner-guard rows empty; a pass-through task empty; a
  flight-gate-zeroed flight keeping its evaluated normalised terms beside its
  empty pre-normalisation `Terms`.

- **WI-5 — Application tests.** In
  `tests/Soarscore.Application.Tests/Queries/Scoring/ScoreTaskRoundHandlerTests.cs`
  (real pipeline, never a stubbed `ScoringService`): the ALES-shaped landing term
  surfaces per flight keyed by `metricRef`, a `NoResult` row is empty, and a
  camelCase serialisation pin shows the `normalisedTerms` array on each flight.

- **WI-6 — BDD scenarios.** The four titles above, with their step bindings,
  under `Features/Scoring/normalised_term_breakdown.feature`.

- **WI-7 — OpenAPI and gates.** `GET /openapi/v1.json` publishes the widened
  `FlightScoreView` schema (the `normalisedTerms` array); a check in the
  acceptance suite asserts it, in the shape of the existing
  `/openapi/v1.json` schema assertions. `tests/Soarscore.Architecture.Tests`
  (route shape, layers, class-agnosticism) stay green **unmodified**. **SoarscoreUI's
  `schema.d.ts` regeneration belongs to the UI story `ss_normalised-score-breakdown`,
  not this one.**

## Acceptance criteria

Observable through `GET /task-round-result`, `/openapi/v1.json` or a named test.

| # | Criterion | Verified by |
|---|-----------|-------------|
| AC-1 | ALES 200, a 1 m landing by the group's winner with the gates open: the flight carries a normalised term `metricRef "landingDistance"`, `metricConsumed 1`, `points 50`, beside `preNormalisationScore 595` and `rawScore 1050` (the literal 595/1050 is the BDD half; the handler test uses a synthetic ALES-shaped task so its numbers differ) | BDD scenario 1; `ScoreTaskRoundHandlerTests` |
| AC-2 | The two term lists are separate fields — the landing appears only in `normalisedTerms`, never in `terms`; no value is counted twice | BDD scenario 1 |
| AC-3 | Every surfaced point equals the exact `TermContribution.Points` the engine awarded (no re-derivation) | CsCheck `SurfacedPointsAreEngineAwards` |
| AC-4 | A gated-out term shows the engine's own `0` (never absent, never client-mapped); a `NoResult` row carries no normalised terms | BDD scenarios 2–3; CsCheck `AbsenceNeverZero`; Domain examples |
| AC-5 | No computed number moves — every `RawScore`/`PreNormalisationScore` and every GliderScore oracle cell is unchanged; full suite green on both stores | Domain suite + GliderScore replay oracles; `SOARSCORE_TEST_STORE` both |
| AC-6 | `GET /openapi/v1.json` publishes the widened `FlightScoreView` schema; no new route; route-shape and layer gates green unmodified | WI-7 acceptance check; `tests/Soarscore.Architecture.Tests` |
| AC-7 | No new domain concept, no glossary / class-diagram / `docs/` change | review: no `docs/` edit in the diff |

## Before starting

**Premises to re-verify (rule 8; traced 2026-11-12).**

- A task has two term lists on `ResolvedTask`: `Score` (pre-normalisation) and
  `ScoreNormalised` (post-normalisation)
  (`src/Soarscore.Domain/Scoring/ScoringResultTypes.cs:338-339`).
- `NormalisationEngine.Normalise` step 7
  (`src/Soarscore.Domain/Scoring/NormalisationEngine.cs:160-175`) evaluates every
  `ScoreNormalised` term for every selected flight through
  `FlightInterpreter.EvaluateTerm(...)` and adds each `contrib.Points` into the
  running `normalised` total — **discarding the per-term contributions**. That
  discarded data is what this story surfaces.
- `FlightInterpreter.EvaluateTerm` is `internal static` to Domain
  (`src/Soarscore.Domain/Scoring/FlightInterpreter.cs:115`), so the Application
  layer cannot call it; the contributions must be carried out of the engine. The
  precedent is `GroupResult.PreNormalisationScores`
  (`ScoringResultTypes.cs:148-176`), which `Normalise` already writes to, and its
  no-default / fail-loud-on-a-missing-key stance
  (`kanban/completed/pre-normalisation-score-view-field.md` D2–D4).
- `new GroupResult(` occurs exactly twice, both in `Normalise`
  (`NormalisationEngine.cs:73`, `:193`); `new FlightScoreView(` occurs once
  (`ScoreTaskRound.cs:332`) — so a required positional member on each is
  compile-enforced at every site.
- The pre-normalisation terms ship per flight: `CompetitorTaskResultView.Flights`
  of `FlightScoreView(Sequence, Terms)` and
  `ScoreTermView(TermIndex, MetricRef, MetricConsumed, Points)`
  (`src/Soarscore.Application/Queries/Scoring/ScoreTaskRound.cs:40-90`), projected
  in `ProjectFlights` / `ProjectTerms` (`:321-356`).
- ALES 200 seed: `Score` is one piecewise on `flightTime`; `ScoreNormalised` is a
  conditional (gated on `damagedAndNotSafelyFlyable` and `touchedByCompetitor`
  both false) whose `then` is a lookup on `landingDistance` — upTo 0→0, 1→50,
  2→45, … 10→5, else 0 (`tools/Soarscore.SeedData/SeedNzMAles200.cs:89-108`).
- Observed on the local engine, 2026-11-12, ALES 200 competition
  `01a1cc68-c9be-7f0b-b4aa-22f639eecdad`: a 1 m landing reads
  `preNormalisationScore: 595`, `rawScore: 1050`.

**Cross-reference (house rule 2) — no conflict found.**

- **NFR-1:** generic — every `ScoreNormalised` term, keyed by the metric it
  consumes; never a landing special-case, never a class-name check.
- **NFR-2:** additive on the existing views; empty (never null) for `NoResult`
  rows; existing clients ignore the addition byte-for-byte.
- **NFR-4:** read-only projection — no capture gating, no new command, no
  write-path change.
- **Glossary / house rule 7:** no new concept. This projects the existing
  `ScoreNormalised` term list through the existing `TermContribution` value
  object; "Score Term" and normalisation are already glossary and class-diagram
  terms. No glossary, `aggregate-roots.md` or class-diagram edit.
- **`docs/rules/` untouched:** the ALES landing table is already encoded in the
  seed from the rulebook; this only projects an award the engine already made, so
  no rulebook reading is required.
- **`kanban/deferred-decisions.md`:** contents table read; checked the Draw,
  Competition class model, Task-round lifecycle, Score capture and corrections,
  Annulments and penalties sections — no settled decision forbids or duplicates
  this. The pre-normalisation and discretionary-deduction entries concern raw
  arithmetic and final totals, not the term breakdown.

**Adjacent claims left alone (do not sweep).** `ScoringACompetitionSteps.cs:922`
carries an older comment about the view layer exposing only post-normalisation
scores; it is on a line this story does not touch, so it stays as-is — cleaning
it up is not this story's scope. The two `ScoringResultTypes.cs` comments the
audit flagged (`TaskResult.AwaitingCapture`'s `default` claim and
`TermContribution.MetricConsumed`'s "(0 for Constant/Conditional)") are *not*
left alone: WI-1 edits that file and the new field surfaces exactly those values,
so both are corrected in the same pass (see WI-1), discharging the
`tech-debt.md` item.

**Audit corrections (2026-11-12, plan-auditor).** Seven findings, all applied as
story-text precision; no decision or scope change: the carrier's exact
name/type is pinned in WI-1; the property generators must reach a non-empty
`Selection` and assert their own coverage; invariant 1's oracle passes the same
`declaredInstruments`/metric-unit map; invariant 4 is a per-shape metric-ref
contract (the "taken branch" gloss was wrong, and a property would have compared
the function against itself); the worked example and scenario 1 now say the
595 s flight is the group's best raw (the 1000 anchor); touched comments are
rewritten self-contained; and the two stale `ScoringResultTypes.cs` comments are
fixed rather than only recorded.

**Dependencies.**

- **Blocks** the SoarscoreUI blocked story `ss_normalised-score-breakdown` (the
  SoarscoreUI repo, read-only here): its entry card cannot render the
  post-normalisation award without this read, and must not re-derive it. That
  story owns the SoarscoreUI `schema.d.ts` regeneration; nothing in this story
  edits SoarscoreUI.
- **Siblings, neither blocking:** the completed pre-normalisation half
  (`kanban/completed/per-term-score-breakdown.md`) and the carrier precedent
  (`kanban/completed/pre-normalisation-score-view-field.md`).

## Gates (2026-11-12)

**Full gate — passed on the green work, 2440/2440.** Build clean;
`dotnet test --solution Soarscore.sln` 2440/2440 (PostgreSQL storage tests
included); BDD postgres 313/313; BDD sqlite 312/313 — the one failure is the
pre-existing `CorsPreflightSmokeTests` SQLite flake (`kanban/tech-debt.md`),
which passes in isolation and on postgres; `dotnet format --verify-no-changes`
clean; `build/check-inspections.sh` passed (22 findings, all baselined); locked
red tests unchanged since `2f25430`.

**Gates — code-reviewer `REVIEW: CLEAN` / `ACCEPT: YES`, QA `VERIFY: CLEAN`,
after their findings were fixed.** Three fixes landed at review: the WI-7
OpenAPI acceptance check was added (`TaskRoundResultOpenApiTests`), the
flight-alignment guard in `ProjectFlights` was made fail-loud so a length
divergence cannot silently blank a flight, and invariant 3's `LowerIsBetter`
raw-zero backstop gained an example test (`NormalisationEngineBackstopTests`).
The `tech-debt.md` `AwaitingCapture`-comment item this story discharged is
deleted.

**Red-phase note.** BDD scenario 4 ("a class that adds nothing after normalising")
passes at red by design: it asserts absence, which the contract's empty
placeholder also satisfied. It is a regression pin against the new code
synthesising normalised terms for such a class, not a red-capable test; the
positive red for that branch is the CsCheck property and the scenario's
non-empty pre-normalisation `terms` assertion.
