# Tech debt

Residual technical debt identified or intentionally deferred while implementing a feature
(AGENTS.md house-keeping rule 5). Open items only: delete an item when it is discharged —
the discharging story and git history are the record.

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
- [ ] Effective-knob records are non-uniform across the five NZ fixtures.
  `f5j-christchurch-2019` and `f5j-hawkes-bay-trials` carry structured
  `configProvenance` blocks ({stored, effective, basis} per knob); the other
  three (`f3k-southern-fling`, `f5j-nz-south-island`, `f3k-june-2020`) record
  their behaviourally-derived effective-grid reasoning in provenance notes only
  (the stored GroupScoreOption / GroupScoreDecimals / RoundOrTruncate now read
  correctly from the corrected `Comps` extract, so the effective grid equals the
  stored one and the provenance notes only record how that was checked).
  Unify to the structured shape if any consumer ever needs machine-readable
  effective knobs corpus-wide.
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
  comment). Fine at club scale (≤ 65 pilots per competition, a race-tolerant UX
  guard, not a hot path); revisit if the people population grows past club scale
  or the count ever leaves the RevokeRole path.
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
- [ ] Analyser rule `ArrangeTrailingCommaInMultilineLists` unsettled. Rider's
  trailing-comma inspection fires on the multi-line `[.. xs.Select(..)]` spread in
  `tests/Soarscore.Acceptance.Tests/Steps/PenaltiesPerAttemptSteps.cs:114`
  (F3K task-remap fixture, `Tasks = [.. p.Tasks.Select(t => ...)]`). The shape is
  unsatisfiable by code change: adding the comma makes
  `ArrangeTrailingCommaInSinglelineLists` fire instead (the closing `]` sits on the
  last element's line, so Rider classifies it single-line). `.editorconfig`'s
  MA0007 comment (decided 2026-10-22) already records the owner's decision that
  "nobody writes" this comma on the spread shape and disables the duplicate
  analyzer; the Rider inspection remains on. Baseline holds the single finding;
  the owner settles whether the inspection should be disabled for this shape.
- [ ] Analyser rule `RedundantNameQualifier` unsettled. Rider flags the
  `Soarscore.SeedData.ScoreTerm.Rate` qualifier as redundant
  (`tests/Soarscore.Acceptance.Tests/Steps/PenaltiesPerAttemptSteps.cs:113`), but
  the compiler requires it: both `Soarscore.Domain.PublishedClassDefinition.ScoreTerm`
  (via `using Soarscore.Domain.PublishedClassDefinition`) and
  `Soarscore.SeedData.ScoreTerm` (via `using Soarscore.SeedData`) are in scope, and
  removing the qualifier fails with CS0104 ambiguity. A Rider/compiler contradiction;
  false positive. Baseline holds the finding; the owner settles whether a file-scoped
  suppression (alias or `.editorconfig` severity) is warranted.

- [ ] Person/class audit-log coverage gaps. `/person-event-log` and `/class-definition-event-log`
  (widen-audit-endpoint-to-person-and-class-streams) have no route-level/acceptance test of the
  `includePayload` query-string binding, no unit test of the summariser branches beyond
  `RoleGranted`/`ClassDefinitionRetired`, and `wwwroot/integrators-guide.html` does not mention them.
- [ ] `/task-round-entries` is one call, not one snapshot. `GetTaskRoundEntriesHandler`
  (`src/Soarscore.Application/Queries/Entries/GetTaskRoundEntries.cs`) reads
  `entry_index`, the Competition and each Entry stream (up to ~65) one at a
  time, each in its own store session, so a capture that commits mid-read can
  show on some Entries and not others. A true snapshot needs a port change
  (one session or transaction across the reads). Before a large event, also
  measure the load of many phones polling it every 15 s; parallel stream reads
  or one session are the levers. (`kanban/completed/ui_task-round-entries-read.md`
  finish-story review.)
- [ ] Marten race under parallel full-suite postgres runs. Three sightings
  (2026-10-30 pilot-groups red phase; 2026-11-02 `reflight-group-marker`
  finish-story; earlier during `task-round-lifecycle` WI-10): a full-solution
  `SOARSCORE_TEST_STORE=postgres` run, with all five test assemblies in parallel,
  fails ~5 draw-acceptance scenarios (once all 15) with `NullReferenceException`
  in `Marten.ValueTypeMemberSource.TryResolve` (via `ComputedIndex.buildColumns`
  during first-touch schema migration). The acceptance project alone passes, and
  the identical full run passes on re-run. Four CPU-loaded acceptance-only
  postgres runs did not reproduce it. Suspect: `StoreOptions.ValueTypes` is an
  unsynchronised `List<T>` that Marten appends to lazily per document type while
  `TryResolve` enumerates it; fix would be to build all document storage on one
  thread right after `DocumentStore.For` (as `FisherConfig` does), or a Marten
  upgrade. Unconfirmed.
  2026-11-03: the NRE reproduced in 1 of 8 full postgres runs (none in the five at
  HEAD, one in three after the sign-in fix in `LinkSignIn.cs`), same five draw
  scenarios, same stack. Eager schema apply via
  `store.Storage.ApplyAllConfiguredChangesToDatabaseAsync()` was tried and
  reverted: six ArchitectureTests composition checks then failed with connection
  refused, because the composition root now needs a live database.
  2026-11-04: the same five draw scenarios failed on the first full-solution run in
  two gates of `discretionary-penalties` (same stack); the immediate rerun passed
  both times.
  2026-12-08: the same five draw scenarios failed on the first full postgres run of the
  `repo-audit-hardening` gate (same stack); the immediate rerun passed 2811 of 2811.
  2026-12-18: the same five draw scenarios failed on the first full postgres run of the
  `prose-rules-as-tests-round-two` gate (same stack); the immediate rerun passed 3089 of 3089.
- [ ] Unidentified intermittent fast-loop failure. The first fast-loop run of `discretionary-penalties`' green step had one failing test that was not captured; the next six runs of the same suite passed. If it returns, capture the TRX output so the name is recorded.
- [ ] `ScoringServicePropertyTests` carries an unexplained `InfractionType!` null-forgiving operator in its GroupBy. It has been there since the `discretionary-penalties` contract (ac2792b) and is harmless for declared-only corpus data, but it should either be removed or given a reason.
- [ ] Scoring property and BDD coverage uses only the synthetic class and F3K. The NZ classes (for example `SeedNzHThermal2M`) reach the decide functions only, not the scoring path. Add one scoring property or BDD case per NZ class shape when the NZ scoring path is next changed.
- [ ] Penalty-list tie-break is not pinned by any test. `GetCompetitionPenaltiesHandlerTests` uses the fake store, which stamps each event by its index in its own stream, so no two penalties in one stream share an append time and the version tie-break never decides an order. Cover it with a store-backed test that appends two penalties in one batch, on both stores.
- [ ] `GetCompetitionPenaltiesHandlerTests` builds its expected rows with the same row-building code as the handler, so the property copies rather than checks reason and recorder. The single-case facts pin those fields with literal values; the property should assert them from the generated penalty.
- [ ] No fixture witnesses the F3B 630 s landing forfeit. Comp 3's longest flight is 613 s and comps 173 and 134 never pass 630 s, so the forfeit above 630 s is witnessed by no corpus fixture. A corpus F3B fixture with a Duration flight over 630 s would discharge it.
- [ ] No fixture witnesses a non-zero per-task drop (F3B.2.8). Comp 3 flew five full rounds plus Duration and Speed of round 6, so its drop removes only zeros, and comps 173 and 134 fly four rounds. A fixture with more than five full rounds, plus the discard-identity check in `kanban/backlog/gliderscore-multi-task-discard-identity.md`, would discharge it.
- [ ] No test shows what a tied final looks like for a class with a TieBreakFlyoff directive and no Flyoff phase (85e). It matters when the pairing story replays a real F3K competition.
- [ ] `gs_report.py` leaves parts of GliderScore's Overall Results code unported. The F3J/F5J fly-off tie resolution (`Resolve_FlyOff_Rank_If_Same_Scores`), the F3Q drop thresholds 6 to 10 (ported, never run on a fixture) and the report's per-install column switches (Country, Club, Percent and Raw Score are assumed on, as every held report shows) have no corpus comp to check them against. Add a fixture or a real report for each before relying on it.
- [ ] A re-flight is matched to its selected entry by score value. `ScoringService` picks the entry behind a collapsed re-flight cell by finding the candidate whose score equals `ReflightSelector.Select`'s value, preferring the non-Original, so an Original and a re-flight that tie on score can hand the undroppable marker to the wrong entry. Rare (a motor-restart zero only reaches a re-flight when the whole group is re-flown). Fix: have `Select` return which entry it chose.
- [ ] A listed undroppable infraction on one flight of a multi-flight task makes the whole cell undroppable even when the cell is not zero. Check 28 does not limit the list to single-flight tasks. Only the F5J variant uses the list today, and F5J has one flight per task.
- [ ] Five draw scenarios failed once in a full `dotnet test --solution` run with a
  Marten `NullReferenceException` in `ValueTypeMemberSource.TryResolve`
  (`StoreOptions.MemberFactory.cs`): "A rejected draw is redrawn after a latecomer
  registers, then accepted", "A CD sets the groups explicitly and accepts the prescribed
  draw", "Withdrawing a competitor after acceptance leaves the draw intact", "A CD reviews
  the drawn groups and accepts the draw" and "A rejected prescription is replaced by a
  corrected one, then accepted". Each passes alone on both stores and a second full run
  passed 2632 of 2632, so it looks like a startup race under parallel load. Find the
  shared static state and serialise it, or pin the Marten version that fixes it.
- [ ] Complexity caps sit above the analyser defaults. `.editorconfig` runs S3776,
  S1067, S134, S107, S104, CA1502, CA1505 and CA1506 at `warning` with day-one caps
  (`SonarLint.xml`, `CodeMetricsConfig.txt`), each the tightest value today's code
  passes. Lower a cap to its default once its offenders are fixed. Offenders over the
  default, with caps now: S3776 (default 15, cap 108) 31 methods in 24 files, worst
  `ScoringService.ScoreCompetition` 108, `RankingEngine.Rank` 85,
  `Competition.ResolveSchedule` 75, `TeamClassification` 42, `CapturePolicyPolicy` 34,
  plus the `tools/Soarscore.SeedData/Program.cs` top-level code at 17; S1067 (default 3,
  cap 5) 7 expressions, in `ScoringService.cs`, `Result.cs`, `TaskRoundRecording.cs`,
  `ReadingScale.cs`, `Person.cs`, `ScoreTaskRound.cs`, `PersonIdentityProjection.cs`;
  S134 (default 3, cap 7) 21 sites, deepest nesting 7 in
  `src/Soarscore.Application/Commands/CompetitionClasses/ClassDefinitionValidation.cs`;
  S107 (default 7, cap 10) `Competition.cs` 2129 (10), `Entry.cs` 519 (9),
  `Competition.cs` 1014 (9), `TaskRoundRecording.cs` 265 (9), `ScoringService.cs` 115
  (8), `IEntryQuery.cs` 31 (8); S104 (default 1000, cap 2262)
  `Competition.cs` alone; CA1502 (default 25, cap 49) `ScoreCompetition` 49,
  `Competition.ResolveSchedule` 37, `RankingEngine.Rank` 34, SeedData `Program` 29;
  CA1506 type (default 95, cap 149) `Competition` 149, SeedData `ClassDefinitionContext`
  107, `ScoringService` 106, `Composition` 97; CA1506 method (default 40, cap 91) nine
  methods led by `Composition.Build` 91, `EventLogSummariser.Summarise` 83,
  `ScoreCompetition` 82. CA1505 (floor 17) has no offenders against its default of 10.
  `tools/Soarscore.SeedData` is capped by the same numbers, not exempt: its worst values
  all sit within the `src/` caps, except its maintainability index of 17, which sets
  the CA1505 floor.
- [ ] A heavily protected draw can exceed the 10 s draw budget. Each retry at a higher
  protection budget restarts the phase search with the full 10-million-step allowance, so run time
  grows with the protection budget the draw ends up needing, and a round that runs out of steps
  can push the budget above the smallest one that works. Measured on 65 pilots over 16 rounds in a
  release build: a 20-pilot protection group in groups of 10 took 14.4 s; a 12-pilot group in
  groups of 10, 5.6 s; teams of 5, 0.8 to 2.1 s. Carry the halved allowance across protection
  retries, or cap the total steps per draw.
- [ ] Dummy draw and scoring are tested on a synthetic class and F5J only. Add one scoring-property run (or BDD row) on an NZ seed class to evidence that no code branches on the class when a group holds a dummy.
- [ ] CI never runs the GliderScore extract unit tests. The `gs-corpus-contract` job runs `validate.py` and the generated-file drift check but not `python3 -m unittest discover tests/GliderscoreFixtures/extract`, so the test that regenerates every committed oracle runs only by hand. Add the step to that job.
- [ ] Inspection gate logs missing libraries. Under `build/check-inspections.sh`, `jb inspectcode` fails to load `System.Composition.AttributedModel` and `Microsoft.Bcl.AsyncInterfaces` (10.0.0.x), so Roslyn code fixes and completion providers from the .NET and ASP.NET analyser packages (e.g. `SealInternalTypesFixer`) throw `ProviderInstantiation` errors and flood the output with stack traces. No analyser is among the failures seen; supply the libraries or silence the noise.
- [ ] The tape-measure composition test omits Class R. The `composers` list in `Tape_measure_composes_with_every_distance_table_and_refuses_the_unitless_metric` (`TapeLandingScaleProofTests.cs`) names neither `88-nz-r-eres2m` nor `89-nz-r-ndc`, and the F3B-side tape has no live assertion naming them either, although both tape headers say they compose.
- [ ] The `ales-sample-comp` Class M ledger cites superseded rule numbers. `ales-sample-comp/parallel-run/80-nz-m-ales200.json` still cites `NZ.3.12.*` refs in its notes and entries; the current rulebook numbers Class M `NZ.7.4`.
- [ ] Seed comments claim the NZ rules state no tie-break. SeedNzMAles200.cs, SeedNzF3kNdc.cs, SeedNzHThermal2m.cs and SeedX5j.cs say the rules state none anywhere; NZ.7.8(ee)(i) now gives Class Q one.
- [ ] The CI workflow has no top-level `permissions:` block. `.github/workflows/build-and-test.yml` gives every job except `codeql` the repository's default token permissions, which may include write. Adding `permissions: contents: read` at the top is the fix; the deploy job runs only on `master`, so check it still deploys.
- [ ] Check Dependabot's first pull requests after the security CI story merges. Dependabot runs only from the default branch, so `.github/dependabot.yml` (NuGet and GitHub Actions) cannot be seen working until then; confirm the PRs open and delete this item.
- [ ] Ranking property test is flaky. `RankingEnginePropertyTests.Placings_realise_the_stated_policy_ladder` failed once in CI on a random input: the expected placings had two pilots tied for 6th (C3 and C9) and the actual placings differed. The failing seed `bN0bOg1V2Vc5` came from CsCheck 4 and no longer reproduces the same input under CsCheck 5, so rerun the property many times to catch it again, then decide whether the engine's tie handling or the test's expected ladder is wrong.
- [ ] LADR-0003 promises checks the tree lacks. No CI licence step (nuget-license) and no `PublicAPI.Shipped.txt` baseline exist, and `Verify` is pinned but no project references it. Build them or amend the record.
- [ ] No legacy-snapshot test over the read-model documents. Only `CompetitionSummary`'s capture-policy mode is read from old-shaped JSON on both stores (`CapturePolicyStoredDocumentTests`); a checked-in snapshot of every read-model document type, read on both stores, would catch the next removed enum member or renamed field before a deployed database does.
- [ ] No post-deploy smoke of a signed-in read. A deploy is not checked against a copy of the deployed database, so a stored document the new code cannot read only shows up as a 500 in the UI. Add a staging step that runs `GET /competitions` as an Organiser against a database copy.
- [ ] Dead code in `PhaseAggregator`. The drop-by-round predicate `g.Sum(...) != 0 || g.Any()` (around line 134) is always true, since a non-empty group always satisfies `Any()`, so the sum test never decides anything. Remove the redundant half, or fix the predicate if it was meant to exclude rounds with no recorded score.
- [ ] Redundant flag in `ScoringService.Walk.cs`. `CollapseCandidates` ORs `destinationGroup.Any(c => c.Disqualified)` into the competitor's flags, but `CollectCandidates` already adds each candidate's disqualified flag as it collects. The second add is unreachable work; remove it.
- [ ] `FinaliseBelowMinimumPropertyTests.The_generator_reaches_every_class_of_case` may be
  flaky. It failed in some trial baseline runs of the mutation tool, when its random cases
  never produced "tasks unmet", and passed when repeated. The mutation tool aborts on a
  failing baseline, so a miss would fail the nightly run. Generate each class of case
  directly, or raise the sample size.
- [ ] Four class copies in `docs/verification/` are out of date: `publish-f3b-body.json`,
  `publish-f3j-body.json`, `publish-f5k-body.json` and `publish-nz-m-ales200-body.json`
  differ from their seeds in `tools/Soarscore.SeedData/json/`. The walkthroughs beside
  them publish these copies, so a re-run tests old class rules. Regenerating them edits
  `docs/`, so it needs the owner's approval.
