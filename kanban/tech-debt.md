# Tech debt

Residual technical debt identified or intentionally deferred while implementing a feature.
See CLAUDE.md house-keeping rule 5.

- [x] Repo-root finders fail in linked worktrees. Every corpus lookup walked up
  from `AppContext.BaseDirectory` testing `Directory.Exists(<root>/.git)`, but a
  worktree's `.git` is a *file* (gitdir pointer), so the walk ran past the
  worktree root to `/` — the documented pre-existing baseline of 9
  `CatalogueDrawPropertyTests` + 1 `SeedCorpusIngestionTests` failures (and 6
  BDD `SeedDefinitionLoader` failures per store) whenever tests ran from any
  linked worktree. Found again — this time as a hard blocker, not a baseline —
  on `api-cors` (2026-09-14), the first story worked in a worktree by design.
  **Discharged by `kanban/completed/cors-for-ndcscore-spa.md` WI-4**: all five
  finders (`AcceptanceFixture.cs`, `SeedingTheClassCatalogueSteps.cs`,
  `CatalogueDrawPropertyTests.cs`, `SeedCorpusIngestionTests.cs`,
  `ClassCorpusSeederTests.cs`) plus `tools/Soarscore.SeedData/Program.cs`'s
  `FindRepoRoot` now accept `.git` as file-or-directory; every suite passes
  green from the worktree host, no baseline failures remain. The duplication
  of the helper itself is still debt: one `FindSeedJsonDirectory` shared by
  the test projects would prevent the next divergence — see the separate
  checklist entry below.
- [ ] `FindSeedJsonDirectory` is copy-pasted across five test/tool sites.
  Fixed for worktrees simultaneously by
  `kanban/completed/cors-for-ndcscore-spa.md` WI-4, but as five separate
  edits to byte-identical helpers (`AcceptanceFixture.cs`,
  `SeedingTheClassCatalogueSteps.cs`, `CatalogueDrawPropertyTests.cs`,
  `SeedCorpusIngestionTests.cs`, `ClassCorpusSeederTests.cs`). Consolidate
  into one shared helper (e.g. in a common test-support package or the
  SeedData tool) the next time any of them needs changing.
- [x] Duplicate `TaskRoundState` enums. Two public enums share the name with different
  members: `Soarscore.Domain.Competitions` (`Competition.cs:105` — `Drawn`, `InProgress`,
  `Complete`, `Annulled`) and `Soarscore.Domain.Scoring` (`PhaseAggregator.cs:34` —
  `Complete`, `Annulled`). They compile because the namespaces differ. Identified while
  planning `kanban/completed/capture-a-score-steel-thread-plan.md`; discharged by
  `kanban/completed/scoring-steel-thread-plan.md` WI-3, exactly as predicted — the mapping is
  lossy in one direction and the adapter filters, rather than collapsing the enums. The
  conversion lives in `ScoringService.ScoreCompetition`
  (`src/Soarscore.Domain/Scoring/ScoringService.cs`), one `Competitions.TaskRoundState`
  → `Scoring.TaskRoundState` mapping per task-round, per finding 5's rule: a task-round
  enters the walk only when at least one Entry exists for it (an unflown task-round is
  omitted from `RoundData` entirely, never mapped to `Complete`); among task-rounds with
  entries, the Competition side's `Annulled` maps to `Scoring.TaskRoundState.Annulled`
  and everything else (`Drawn`, `InProgress`, `Complete`) maps to
  `Scoring.TaskRoundState.Complete` — `Drawn`/`InProgress` are reachable inputs only
  because nothing yet transitions a task-round to `Complete` on the Competition side
  (`TaskRoundCompleted` has no decide function); the entries-present test is what
  the leaderboard means "provisional, over rounds flown so far" instead of that.
  **Superseded 2026-08-18 by `kanban/completed/task-round-lifecycle.md` WI-4**, which
  gave `TaskRoundCompleted` a decide function and so made `Complete` a state the
  mapping can actually receive. The catch-all `else` is gone: the switch is now total
  over all four write-side states. `Drawn`/`InProgress` still map to
  `Scoring.TaskRoundState.Complete`, but as the provisional leaderboard's deliberate
  choice — score what has been captured so far — rather than as an artefact of an
  unreachable event. The entries-present filter is unchanged and still carries the
  "provisional, over rounds flown so far" meaning.
- [ ] `Competition.OpenEntry`'s inline task walk vs. `TaskResolver`. WI-8
  (kanban/completed/capture-a-score-steel-thread-plan.md) extracted the
  phase→round→task-round→task traversal into
  `Soarscore.Application.Entries.TaskResolver`, shared by `OpenFlightHandler`
  and `CaptureMeasurementHandler`. `Competition.OpenEntry` (WI-2, already
  landed) still walks the same path inline to derive the working time — it
  was not repointed at `TaskResolver`, deliberately, to avoid touching
  `Competition.cs` while other work may have been in-flight against it.
  Repointing it would remove the last duplicate copy of this traversal, per
  the plan's own note that "there is no third copy... worth writing".
- [x] WI-13's scenario 3 (`tests/Soarscore.Acceptance.Tests/Features/CapturingAScore.feature`,
  "A launch before the working time is recorded, not refused") publishes a
  hand-authored, single-task F3K-shaped `ClassDefinition`
  (`Support/AcceptanceF3KShape.cs`) instead of the real corpus F3K
  (`Corpus.All`, `10-f3k`, `SeedF3K.Definition`). The real F3K's own phases
  are `CompositionKind.ChooseFromCatalogue` with more than one task, which
  `Competition.DrawPhase` explicitly rejects
  (`drawPhase.unsupportedRoundComposition`) — catalogue-choice rounds are
  `capture-a-score-steel-thread-plan.md`'s own documented, out-of-scope gap
  ("Still gated, and not by this thread: Catalogue-choice rounds... still the
  only thing between F3K/F5K and a draw"), so the real corpus definition
  cannot reach a drawn phase at all today. The stand-in reuses F3K's real
  task-D numbers (10-minute fixed working time, 2 launches, flightTime
  truncated to 0.1 s per F3K.7) restructured as the sole task on a
  `FixedSequence` phase. Once catalogue-choice draws land, retarget this
  scenario at the real corpus F3K and delete `AcceptanceF3KShape.cs`.
  Discharged by `kanban/completed/catalogue-choice-draws-plan.md` WI-7: the
  scenario now draws the real corpus F3K's preliminary phase naming task D
  (and three other distinct tasks) for its four rounds via a Gherkin table,
  and `AcceptanceF3KShape.cs` is deleted.
- [x] Round-scoped `ParameterBinding`'s freeze rule is an approximation, not the
  rule the plan actually wanted. `kanban/completed/per-round-parameter-bindings-plan.md`
  decided (2026-08-16, user-confirmed) to freeze a round-scoped bind once the
  target round's `TaskRound.State` leaves `Drawn` — the only signal available
  inside `Competition`, which holds no live flight data
  (`src/Soarscore.Domain/Competitions/Competition.cs`'s own design note). The
  intent was "not after that round's first flight"; nothing today transitions a
  `TaskRound` to `InProgress` on the first `Entry` opened against it (the same
  gap the `TaskRoundState` tech-debt item above already names), so a
  round-scoped rebind is still silently accepted for a round mid-flight, right
  up until `TaskRoundCompleted`/`TaskRoundAnnulled` lands. Closing this
  properly needs either a domain event marking a task-round `InProgress` on
  first `Entry`, or a deliberate decision that the approximation is good
  enough for a club-scale event.
  **Discharged 2026-08-18 by `kanban/completed/task-round-lifecycle.md` WI-9**, and by
  neither of those two routes. A `TaskRoundInProgress` event was considered and
  rejected (that plan's decision 1: it would make `OpenEntryHandler` append to two
  streams on the highest-volume write path, for a signal already derivable, that
  nothing would read). Instead `Competition.BindParameter` takes a trailing
  `bool roundHasEntries`, which `BindParameterHandler` resolves from `IEntryQuery` —
  and only for a genuinely round-scoped bind, so the unscoped path takes no extra
  query. The freeze is now `State != Drawn || roundHasEntries`, with a second defect
  code `competition.parameter.roundInProgress` for the new half. The aggregate
  boundary holds: `Competition` receives an already-resolved fact, exactly as it
  receives an already-resolved `AdoptedRules`, and still holds no live flight data.
- [ ] `FisherEventStore.ReadAllAsync` reads the whole log to return one page.
  `kanban/completed/multi-backend-deployment.md` WI-2. Fisher has no
  `QueryAllRawEvents()` — the LINQ-over-the-event-log surface Marten's
  implementation orders and pages with — so the SQLite adapter filters in the
  database (`QueryEventsAsync(e => e.Sequence >= fromPosition)`) and then sorts
  and takes `batchSize` in memory. Acceptable today because the method has zero
  production callers and exists for LADR-0001 §4.10's replay path, which walks
  the whole log anyway, against a local file at club scale. If a caller ever
  pages a large log incrementally, this needs Fisher's `IAdvancedSql` and a
  hand-written `ORDER BY`/`LIMIT`. The Marten implementation is unaffected.
- [ ] `FisherConfig.ConfigureDocumentStore` blocks on
  `ApplyAllConfiguredChangesToDatabaseAsync()`. `kanban/completed/multi-backend-deployment.md`
  WI-1. Fisher does not build its schema lazily on first use the way Marten
  does, so a fresh database fails the first append with "no such table:
  fi_streams" — found by the WI-6 suite. Applying the schema synchronously
  while the store is built puts the failure at startup instead of in front of a
  user, but `.GetAwaiter().GetResult()` in a composition root is not something
  to leave unexamined. If `AddSoarscoreInfrastructure` ever grows an async
  counterpart (an `IHostedService` initialiser, say), move it there.
- [ ] The two-group normalisation scenario's counterfactual check assumes two
  groups. `kanban/completed/multi-group-normalisation-coverage.md`. The step
  `nobody is normalised against the best flight time in the other group`
  (ScoringACompetitionSteps.cs) finds "the slower group" by comparing its best
  time against the round's best, which identifies exactly one group. With three
  or more groups it would check only that one and silently skip the rest.
  Correct for the two-group scenario as written; generalise if a scenario ever
  draws three groups.
- [ ] Solution-level parallel test runs can flake in Marten's schema migration.
  Seen once while implementing `kanban/completed/task-round-lifecycle.md` WI-10 and
  not reproduced since: a solution-wide `dotnet test` failed all fifteen acceptance
  scenarios with a `NullReferenceException` from
  `Marten.ValueTypeMemberSource.TryResolve` → `ComputedIndex.buildColumns`, raised
  out of `MartenPersonSummaryProjection.LoadCurrentAsync` during schema migration on
  the very first `/publish-class-definition`. Unrelated to task-round work — it
  fires before any lifecycle event exists, in the People projection's computed
  index — and every targeted re-run of the same suite passed, on both stores. The
  likely cause is that a solution-level run starts five test projects in parallel,
  each racing its own Testcontainer and its own first-touch schema migration. Left
  unfixed because nothing was diagnosed, only observed; recorded so the next person
  to see red on CI checks here before chasing their own change.
- [ ] Effective-knob records are non-uniform across the five NZ fixtures.
  `f5j-christchurch-2019` and `f5j-hawkes-bay-trials` carry structured
  `configProvenance` blocks ({stored, effective, basis} per knob); the other
  three (`f3k-southern-fling`, `f5j-nz-south-island`, `f3k-june-2020`) record
  their behaviourally-derived effective-grid reasoning in provenance notes only
  (GroupScoreOption / GroupScoreDecimals / RoundOrTruncate are Jet-null DB-wide
  on the NZ master, so stored config cannot prove scoring-time behaviour).
  Unify to the structured shape if any consumer ever needs machine-readable
  effective knobs corpus-wide.
- [x] `FlightInterpreter.EvaluatePiecewise` scores below-origin bonus bands as
  deductions. The walk integrates each band's rate over the UNSIGNED width of its
  overlap with `[0, metric − origin]`, so a bonus on the below-origin side needs a
  POSITIVE rate under the current engine. `SeedF5K.cs`'s `LaunchBands` therefore
  mis-scores the FAI F5K launch bonus (`5.5.10.4`: "+0.5 points per meter bonus"
  below the NLH) as a −0.5/m deduction: `Below(0, -0.5m)` at 10 m below the NLH
  yields −5, and no test covers a below-origin launch (`FlightInterpreterTests`
  exercises +15 m and exactly-at-NLH only). Found 2026-09-04 during the NZ NDC
  seed work (`kanban/completed/nz-ndc-seed-classes.md`), which encodes
  `SeedF5kNdc`'s symmetric NZ.7.8(hh)(ii)ands with positive below-origin rates —
  correct under the evaluator as it is — and locks them in
  `NzNdcSeedArithmeticTests`. Two fixes are possible: signed-width integration in
  the engine (then `SeedF5K` is correct as written and `SeedF5kNdc`'s below bands
  must flip sign) or flipping `SeedF5K`'s rate sign. Either way, write the failing
  test first; the NZ arithmetic tests are the tripwire that catches whichever
  convention moves.
  **Discharged 2026-09-04 by
  `kanban/completed/signed-width-piecewise-integration.md`**, by the signed-width
  route. The drill found the notation doc had documented signed semantics all
  along ("a negative rate over a negative portion is what makes a low launch a
  bonus", `docs/competition-class-notation.md`) — the engine never implemented
  it. `EvaluatePiecewise` now multiplies the accumulated rate × width by the
  walk direction, `SeedF5K` is correct as written (no data change), and
  `SeedF5kNdc`'s below bands flipped to negative rates with the NZ.7.8(hh)
  table passing unchanged — the tripwire fired on exactly the bonus rows
  between the engine fix and the seed flip, as designed. The failing-test-first
  prescription was followed: the two new `FlightInterpreterTests` below-origin
  cases went red before the engine change.
- [x] `SeedF5K.cs` / `40-f5k.json` tasks A and D lack `RankByMetric = "flightTime"`.
  `BestNFlights` with `targets: AnyOrder` ranks candidates by SCORE when
  `RankByMetric` is null (Poker semantics, F3K.11.5) and by the named metric when
  set (longest-flights semantics, F3K.11.8). GS pairs any-order targets with the
  LONGEST flights (desc-time ↔ desc-target, proven cell-exact by WI-2's TPT
  verification), so the seed's A ("1,2,3,4 in any order") and D ("3,3,4 in any
  order") fall into the wrong pairing whenever a flight's height bonus/penalty
  reorders it against the time ranking — witnessed on real data by
  `f5k-ni-round-2` (R4G2 P102, R5G1 P82, R5G2 P102; 3 of 15 A/D rows, e.g. 516
  vs GS 526). The fixture's authored `class-definition.json` was corrected at
  WI-3 replay triage (`rankByMetric: flightTime` on A and D; the NZ seed
  `85d-nz-f5k-ndc.json` already carries it for task A), but the FAI seed still
  carries the gap — `SeedF5K.cs` TaskA/TaskD need `RankByMetric = "flightTime"`
  and `40-f5k.json` regenerating, plus a domain test pinning desc-time pairing
  on a score/time-reordered row.
  **Discharged 2026-09-06.** `SeedF5K.cs` TaskA and TaskD now carry
  `RankByMetric = "flightTime"` (D restates it because `with` replaces the
  whole `Flights` object); `40-f5k.json` regenerated via the SeedData tool,
  all four ADR-0002 integrity checks passing. Pinned by
  `FlightSelectorTests.F5K_TaskA_any_order_targets_pair_by_longest_flight_not_best_score`,
  written failing-first against the real seed Task A: a 240 s flight at
  NLH+50 (score 110, below a clean 180 s flight's 180) selects and pairs
  first under desc-time ranking (raw 465) but drops to third and takes the
  120 target under the old score ranking (raw 345). Fast loop green (Domain
  691, Application 276, Architecture 7, Infrastructure non-Storage 72); BDD
  acceptance green on both stores (73/73 each).
- [x] `FlightSelector`'s validWhen gate vs `FlightInterpreter`'s per-flight
  zeroing — conflicting semantics, unwitnessed. `FlightInterpreter.Interpret`
  zeroes a flight failing `flightValidWhen` but leaves it selected and counted
  ("zero points for that flight only", 5.5.10.12 flight penalty b — the reading
  `SeedF5K.cs` documents, with Task B's last flight staying last). But
  `FlightSelector.SelectAndScore` step 4 re-evaluates `task.ValidWhen` over the
  SELECTED flights and returns NoResult for the whole cell if ANY of them fails —
  overriding the per-flight zeroing with an all-or-nothing gate. No corpus
  fixture witnesses the difference yet (the F5K flight-zeroing flag OOF is never
  true in `f5k-ni-round-2`; landedInPilotArea is a scored −10 term, not the
  validWhen flag). Found 2026-09-04 during `kanban/completed/f5k-fixture-from-server-db.md`
  WI-3. Decide which reading 5.5.10.12 means, align the two sites, and cover it
  with a domain test before a fixture witnesses a zeroed flight.
  **Discharged 2026-09-10.** 5.5.10.12 flight penalty b confirmed flight-scoped
  from the verbatim rule text (the safety-penalty block's "zero (0) for the
  round" wording scopes differently, adjacent in the same section); the
  combination semantics decided once in the core over class data —
  `FlightSelector.SelectAndScore` step 4 now judges `task.ValidWhen` over
  countable selected flights only (countable = passed `flightValidWhen`), so a
  zeroed flight never trips the task gate and a countable gate failure still
  voids the cell; `ClampAndRecompute` re-applies the flight gate so a target
  clamp cannot un-zero a zeroed flight. Single-gate behaviour byte-identical
  (F3B-C/F3F still NoResult; the F3K late-landing LastFlight still Valid 0,
  stays selected, predecessor not promoted). Pinned by eight pipeline tests in
  `tests/Soarscore.Domain.Tests/FlightZeroingTaskGateTests.cs` (all pass).
  Story, with the verbatim citation and the three recorded decisions:
  `kanban/completed/flight-zeroing-vs-task-gate.md`. Fast loop green (Domain
  783, Application 309, Architecture 7, Infrastructure non-Storage 76; the 10
  residual failures are the documented pre-existing baseline — 9
  `CatalogueDrawPropertyTests` + 1 `SeedCorpusIngestionTests` worktree
  repo-root detection); BDD acceptance run on both stores (sqlite 80/6 of 86,
  postgres 80/6 of 86 — the same six pre-existing worktree root-detection
  failures in `SeedDefinitionLoader` on each, reproduced identical on the
  stashed baseline, unrelated to the change).
- [ ] Per-round F5K NLH parameter bindings — `ReplayDriver` binds parameters
  per-slug with fixture-specific data (f3j precedent); `f5k-ni-round-2` needed
  no binding only because all ten rounds share NLH 60 (the driver guards loudly
  that every `F5KTaskandRefHeightByRound.RefHeight` equals the definition's
  `nlh` default). A comp with varying per-round NLH needs per-round binds
  decoded from `F5KDataByRound` (today loader-invisible, curation-only). Found
  2026-09-04 during `kanban/completed/f5k-fixture-from-server-db.md` WI-2.
- [ ] No product-version pin on the server-DB extraction path — the Jet corpus
  pins GliderScore 6.78 via `DBParams.json`; the SQL Server schema carries no
  version row, so `extract-mssql.py` slices record no GliderScore version.
  Nothing actionable unless a version-sensitive behaviour surfaces; recorded in
  `tests/GliderscoreFixtures/f5k-ni-round-2/provenance.json`. Found 2026-09-04
  during `kanban/completed/f5k-fixture-from-server-db.md` WI-2.
- [ ] `TaskResult.AwaitingCapture`'s doc comment overstates `default`. Found
  2026-09-06 during `kanban/completed/metric-absence-semantics.md` WI-5. The
  comment claims `default` ≡ `IsEmpty == true`; on this runtime `IsEmpty`
  throws NRE on a default `ImmutableArray` — only `IsDefaultOrEmpty` is safe.
  Every current construction site populates or defaults consistently and
  `ScoreTaskRound.cs` already guards with `IsDefaultOrEmpty`, so nothing breaks;
  fix the comment (and sweep any future consumer for the same trap) whenever
  `src` next changes around it.
- [ ] Parallel-run declared-infraction penalty mapping is unimplemented —
  unknown infraction under a seed class refuses loudly. WI-1.4 of
  `kanban/completed/seed-definition-parallel-run.md`: `RecordPenalty`
  validates infraction types against the adopted rules, so a GS penalty row
  under a seed class needs a declared-infraction mapping that does not exist
  yet. Deliberately deferred there: moot for the landed ales pair (no
  `Scores.Penalty` rows), the loud refusal is correct behaviour (mapping gap
  = fail the scenario), and the mapping belongs to the first pair that needs
  it — justified against the rulebook, never against GS.
- [ ] Declaration validation and TaskResolver both read AdoptedRules.Definition,
  not the RulesAmendments-effective definition. Consistent today (nothing
  appends RulesAmended yet), but when rule amendments land both must move to
  effective together — otherwise a declaration could pass against a table
  capture never sees. Found 2026-09-09 during
  `kanban/completed/tape-points-landing-seeds.md` WI-3.
- [ ] The last-organiser guard's read-model count is race-tolerant.
  `kanban/completed/authentication-and-authorisation.md` WI-7.
  `RevokeRoleHandler` guards the last Organiser with
  `IPeopleQuery.CountByRoleAsync(Organiser) == 1`
  (`src/Soarscore.Application/Commands/People/RevokeRole.cs:51`) — a
  cross-stream read guarding a UX deadlock, not an aggregate invariant (the
  `BindParameter` `roundHasEntries` precedent). Two concurrent revokes of the
  last two organisers can both read a count above one and both succeed, or a
  concurrent grant can move the count under the second revoke so it fails
  oddly (denied despite one organiser being left). Tolerated and documented in
  the handler's header comment; the alternative — a read-check-write arbiter —
  is exactly what LADR-0001 §4.4 forbids. Revisit only if the race is ever
  witnessed in practice.
- [ ] `PersonSummary`'s positional append ripples into fixtures.
  `kanban/completed/authentication-and-authorisation.md` WI-6. `Roles` was
  appended positionally to `PersonSummary`, so every fixture constructing
  summaries positionally gained an argument — compile-time enforced (the
  compiler lists the sites), but noted as the ripple class: each future
  positional append to a read-model summary repeats it. If a summary grows
  often, consider a named construction helper for fixtures before a third
  append.
- [ ] `CountByRoleAsync` is an in-memory count over the whole people read
  model. `kanban/completed/authentication-and-authorisation.md` WI-7.
  `DocumentPeopleQuery.CountByRoleAsync`
  (`src/Soarscore.Infrastructure/People/DocumentPeopleQuery.cs:112`) loads
  every `PersonSummary` and counts `Roles.Contains(role)` client-side —
  deliberate, because roles fold as a JSON array and counting store-side would
  ask each backend to translate JSON-collection containment (the per-store
  divergence the in-memory pattern exists to avoid, per the adapter's doc
  comment). Club-scale fine (≤ 20 pilots, a race-tolerant UX guard, not a hot
  path); revisit if the people population grows past club scale or the count
  ever leaves the RevokeRole path.
- [ ] `CorsPreflightSmokeTests` fail on a clean worktree. Found while running
  the acceptance suite for `kanban/completed/add-recorded-predicate.md`
  (2026-09-22): both `CorsPreflightSmokeTests` cases fail at HEAD with the
  default `SOARSCORE_TEST_STORE=sqlite` — `appsettings.Development.json`
  ships `Soarscore:Cors:Origins: ["http://localhost:5173"]` and
  WebApplicationFactory runs in Development, so "no origins configured" is
  false and the non-empty array shadows the `SOARSCORE_CORS_ORIGINS` alias
  branch (`Composition.cs` only consults the alias when the array is empty).
  Unrelated to that story (no CORS surface touched); fix either the test's
  environment forcing or the config-merging assumption.
- [ ] The pilot-group name-taken pre-read's race tolerance.
  `kanban/completed/pilot-groups.md` WI-3/WI-6. `CreatePilotGroupHandler`
  pre-reads the owner's list for the friendly `pilotGroup.nameTaken` failure,
  and the read-model unique compound index on `(OwnerId, Name)` arbitrates
  the race — a lost race surfaces as `eventStore.uniqueConstraintViolation`
  (409 the client resolves by renaming), never a duplicate row, with no
  handler retry. Documented, the last-organiser-guard entry's shape; revisit
  only if the race is ever witnessed in practice.
- [ ] `IPeopleQuery.FindPilotGroupsByOwnerAsync` is a method-append ripple.
  `kanban/completed/pilot-groups.md` WI-4. Growing the `people` port gained
  the method on every implementation at once (`DocumentPeopleQuery`,
  `FakePeopleQuery`, `RaceWinnerIdentityQuery`) — compile-time enforced (the
  compiler lists the sites), but noted as the ripple class: each future port
  append repeats it. The deferred-decisions "four query ports are not
  collapsed" entry cuts against proliferation, not against growing the port
  whose read model owns the rows.
- [ ] The explicit-delete shim arms on both backends.
  `kanban/completed/pilot-groups.md` WI-6. The fold-level null ("row absent")
  signal is translated to a document delete by one arm per per-store shim
  (`MartenPilotGroupSummaryProjection` /
  `FisherPilotGroupSummaryProjection`), because both stores' shims otherwise
  only Store non-null folds and a null would leave the row in place. Noted
  alongside whichever projection next needs a null-fold deletion — the arms
  are per-projection, not shared, by the jasperfx-shared-store-contracts
  split's design.
- [ ] The client-supplied `By` annotation fields coexist with the authoritative
  `Actor`. `kanban/completed/event-actor-attribution.md` decision 4. Several
  events carry an optional/`required` caller-supplied `By` string —
  `Penalty.By`, `Annulment.By`, `Amendment.By`, `ReflightRuling.By` (`By` is
  `required` on `Annulment`/`Amendment`, optional on the others) — an
  annotation a client may set to anything, never authenticated. `Actor`
  (LADR-0001 §9) is now the authoritative provenance on every append. They
  coexist in v1; `By` is never authoritative and must not be read as an
  identity. A possible future fold — surfacing `Actor` for these events and
  retiring the free-text `By` — is deliberately not done here; do it only if a
  consumer needs the fold, and treat any historical `By` as unverified client
  intent, not identity.
- [ ] The integrators' guide endpoint map is stale.
  `kanban/completed/ui_protect-scoring-team.md` WI-7. The endpoint table in
  `src/Soarscore.Api/wwwroot/integrators-guide.html` still omits
  `/configure-back-to-back-policy` and the pilot-group commands, and now
  `/protect-scoring-team` as well. It is a hand-maintained HTML page, not
  generated from the OpenAPI document, so it drifts silently. Either regenerate
  it from `/openapi/v1.json` or delete the endpoint list and point at the
  served document — the point is that it must stop being a hand-kept copy.
- [x] Analyser/style backlog. Meziantou, Sonar and Roslynator analysers were added
  to `Directory.Build.props`; every rule that fired was either fixed and enforced,
  declined with a reason, or locally suppressed with a justification — all recorded in
  `.editorconfig`. Instance fields no longer carry a `_` prefix (`this.`-qualified);
  `dotnet format --verify-no-changes` is clean. The one rule still parked is `MA0051`
  — see the next entry.
- [ ] 19 methods in `src/` exceed the 100-line `MA0051` limit. The analyser limit was
  raised from 60 to 100 (`.editorconfig`, decided 2026-10-21) and the rule is declined
  for `tests/`; these remain, held at `suggestion` so they do not block the build, until
  each is split. Promote `dotnet_diagnostic.MA0051.severity` to `warning` when the last
  one is done. Largest first: `ScoringService` method at line 236 (≈460 lines) and
  another at 105 (≈107); `Composition.Build` (≈398, the composition root — may be
  better as several `Add*`/`Map*` extension methods); `Competition.cs` methods at
  1783 (≈299), 2119 (≈159), 1538 (≈122), 2697 (≈116) and 2394 (≈107);
  `RankingEngine` at 72 (≈226); `CapturePolicyPolicy` at 43 (≈163); `GetDrawMatrix` at
  82 (≈161); `NormalisationEngine` at 40 (≈160); `TeamClassification` at 150 (≈154);
  `OpenEntry` at 77 (≈145); `MartenConfig` at 16 (≈139); `ScoreTaskRound` at 119 (≈131);
  `FisherConfig` at 26 (≈126); `Entry` at 519 (≈103); `TaskRoundRecording` at 141 (≈101).
  Line numbers drift: re-list with the command in the `.editorconfig` header after
  flipping `MA0051` to `warning` locally. Each split is a refactor with no behaviour
  change — the existing test suites are the safety net.

- [ ] Person/class audit-log coverage gaps. `/person-event-log` and `/class-definition-event-log`
  (widen-audit-endpoint-to-person-and-class-streams) have no route-level/acceptance test of the
  `includePayload` query-string binding, no unit test of the summariser branches beyond
  `RoleGranted`/`ClassDefinitionRetired`, and `wwwroot/integrators-guide.html` does not mention them.
