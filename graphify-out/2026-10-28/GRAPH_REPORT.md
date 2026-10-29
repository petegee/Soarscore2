# Graph Report - start-story-rem_protect-scoring-team-test-coverage-gaps  (2026-10-28)

## Corpus Check
- 1016 files · ~1,613,907 words
- Verdict: corpus is large enough that graph structure adds value.

## Summary
- 13381 nodes · 38448 edges · 621 communities (605 shown, 16 thin omitted)
- Extraction: 89% EXTRACTED · 11% INFERRED · 0% AMBIGUOUS · INFERRED: 4310 edges (avg confidence: 0.84)
- Token cost: 0 input · 0 output

## Graph Freshness
- Built from commit: `61a416fd`
- Run `git rev-parse HEAD` and compare to check if the graph is stale.
- Run `graphify update .` after code changes (no API cost).

## Community Hubs (Navigation)
- .SeedCompetitionWithProtectedPair
- Soarscore.Domain.PublishedClassDefinition
- PilotGroupsSteps
- ReflightingForAMissedRoundSteps
- Entry
- test_gsclient.py
- Work items
- Soarscore.Domain.Competitions
- CatalogueDrawPropertyTests
- LookupRow
- TaskDefinition
- Competition
- .SeedWired
- DropPolicy
- F5JChristchurchTapeReadingExamplesTests
- IStoreFixture
- ReadingATaskRoundsEntriesSteps
- CapturingAScoreSteps
- ExactDivergenceContractTests
- When
- .CheckLimits
- TapeLandingScaleProofTests
- ClassDefinition
- MeasuredValue
- PilotGroupSummary
- Soarscore.Application.Commands.Competitions
- EntryCapturePropertyTests
- RecordCompetitionPenaltyDecideTests
- ClosingACompetitionSteps
- .New
- GliderscoreFixture
- .CompetitionAdopting
- DeclareInstrumentsHandler
- .SeedEntryUnderF5K
- GrainMismatch
- ResolvedTask
- ReflightingAGroupSteps
- AcceptingTheDrawSteps
- ScoringACompetitionSteps
- AmendMeasurementDecideTests
- .Exact
- FlightOpened
- Plan — Capturing a score: the Entry write path and `entry_index`
- Plan — Scoring: de-orphaning the scoring engine
- PenaltyDefinition
- The Competition Class notation — draft spec
- FakeEntryQuery
- PrescribingADrawSteps
- Refined plan
- PilotGroupId
- RecordingAReflightRulingSteps
- PhaseDefinition
- B.4 DEFINITIONS OF EXPRESSIONS
- ScoringTeamsSteps
- 4. Binding class contract — deltas to `Steps/RecordingAGliderscoreFixtureSteps.cs`
- .Of
- CorpusReplayRegistry
- Scoring Service Build Plan
- CaptureMeasurement
- Plan (2026-09-07)
- Work items
- LandingTapeDeclaredScaleSteps
- .SeedPerson
- FakeCurrentUser
- Plan — Catalogue-choice draws: the CD picks each round's task
- .ResolveTask
- .DefinitionWith
- Story — Normalisation lower clamp (floor NormalisedScore at 0)
- Design decisions — settled here, do not relitigate
- PrescribeDrawDecideTests
- Work items
- .UndrawnF3J
- ParallelRunLedger.cs
- ScoreFloorTests
- Plan — The CD's choices: `BindParameter`
- Context
- Work items
- FakeEventStore
- .New
- FakePeopleQuery
- TaskRoundCompleted
- RankingEngineOutcomePropertyTests
- Work items
- GroupScoreView
- .ApplyAsync
- Story — Model tie-break policy as class data
- .Validate
- Core Principles
- .LoadAsync
- RC Soaring Competitions — Key Concepts
- Plan — Command-side steel thread: Person end-to-end
- DivergenceEntry
- Person
- FakeEventStore
- TeamClassificationPropertyTests
- Work items
- GetTaskRoundEntriesPropertyTests
- 5.5.10 F5K – RC THERMAL DURATION GLIDERS FOR MULTIPLE TASK COMPETITION WITH
- Work items
- Plan — The field: `RegisterCompetitor` and `WithdrawCompetitor`
- test_triage.py
- ReplayDriver
- .Fixture
- F3F.1 GENERAL RULES
- OidcPinnedUserInfoTests
- Plan — Class-definition adoption steel thread: `Validate()` and `PublishClassDefinition`
- Design decisions (settled here, cited from code)
- Story — Close the pilot-groups test coverage gaps
- Story — Entry-scoped point-deduction penalties are inert
- validate.py
- 6 F3L – RADIO CONTROLLED THERMAL GLIDERS RES
- 5.5.11 CLASS F5J – RC ELECTRIC POWERED THERMAL DURATION GLIDERS
- 5.5.12 CLASS F5L – RADIO CONTROLLED THERMAL GLIDERS RES WITH ELECTRIC MOTOR AND
- RegisterCompetitorHandler
- .Classify
- Work items
- LADR-0001 — Event store: PostgreSQL + Marten
- SECTION C - CIAM GENERAL RULES FOR INTERNATIONAL EVENTS
- C.15 ORGANISATION OF WORLD AND CONTINENTAL CHAMPIONSHIPS
- TapeDefinition
- Plan — Create-competition steel thread: `CreateCompetition`
- BindParameterHandler
- .Normalise
- 2. Findings
- DispatcherTests
- DrawPhase
- Rule map — topic × class
- SECTION A - CIAM INTERNAL REGULATIONS
- Design decisions — settled here, do not relitigate
- PostgresFixture
- Normalisation
- Story — Protect a scoring team in the draw (engine composite)
- Story — Ship on three stores: Fisher/SQLite, Marten/PostgreSQL, Polecat/SQL Server
- .BuildDrawnCompetition
- Refined plan
- CompetitorRegistered
- .SeedAsync
- .SeedScoredTeamCompetition
- TeamClassificationEngineTests
- .Accrue
- PersonRole
- Story — Operational tie-break resolution: record the outcome, re-rank
- F3G.1 GENERAL RULES
- Gliderscore Jet DB — Schema Analysis and Indicative Domain Mapping
- Story — Gliderscore golden-fixture pipeline
- FakeServiceProvider
- Pre-requisites (sub-agent dispatchable — gate WI-1–4)
- ReplaySteps
- triage.py
- FlagOrParam
- Build Performance Baseline & Optimization
- fai-rule.sh
- FinaliseDecideTests
- MultiTaskDrawPropertyTests
- Workflow
- ReadingScale
- PART 5 – TECHNICAL REGULATIONS FOR RADIO
- Plan
- Plan
- Story — Move the store adapters onto the JasperFx shared contracts
- Raw score
- TaskRoundRecordingPropertyTests
- GliderScore fixture extraction
- PhaseDrawn
- test_csvparse.py
- .ForPerson
- mine_catalogue.py
- Plan — Pilot Groups (organiser-scoped pilot subsets)
- Enumerations.cs
- CreateCompetition
- Soarscore.Application.Queries.CompetitionClasses
- .DrawnCompetitionAsync
- Soarscore — Users
- Drop-worst
- 4 Soaring (all Classes)
- ScoreTaskRoundHandlerTests
- FakeEventStore
- LADR-0002 — Competition Class definition: representation, ingestion and identity
- SeedF3K
- F5K — RC Electric Thermal Duration, Multiple-Task
- Story — Presence-gated flight validity (`IsRecorded` predicate)
- F3J — RC Thermal Duration Gliders
- C.16.2 Requirements for radio control
- C.2.1 First category events
- Then
- Plan
- Scoring Service — Open Design Issues
- Soarscore.Acceptance.Tests.csproj
- Soarscore.sln
- test_fetch_comp.py
- .SeedCompetition
- Soarscore.Infrastructure.Tests.csproj
- .DrawnCompetitionAsync
- Competition rules for RC soaring
- Competition Rules — Generally Applicable (all contest types)
- GsClient
- .BuildDrawnCompetition
- C.13 REQUIREMENTS FOR ORGANISATION OF INTERNATIONAL EVENTS
- C.21 CIAM TROPHIES
- C.5.1 Competitor
- Story — Event-actor attribution (who is on the immutable event log)
- 5.5.3 CLASS F5A – RC ELECTRIC POWERED GPS MOTOR GLIDERS (PROVISIONAL RULE)
- 5.5.4 CLASS F5B – RC ELECTRIC POWERED MULTI TASK GLIDERS
- CompositionGuardTests
- csvparse.py
- Story — Resolve FlightSelector's task gate vs FlightInterpreter's per-flight zeroing
- Entry-completeness indicator
- Plan
- Ranking & tie-breaks
- Deferred decisions
- Story — Close the tie-break outcome test coverage gaps
- Story — NZ NDC seed classes: X5J (Class O), F5J NDC, F5K NDC
- Comparison
- Compliance check
- BindIdentity
- test_mine_catalogue.py
- .Aggregate
- Dispatcher
- .SeedCompetition
- ProtectScoringTeamSteps
- Story — Paper-convention encodings: an entered 0 on landing scores zero; a flight that reaches the horn earns no landing
- Soarscore.Application.Queries.People
- C.18 SAFETY
- .SeedCompetition
- 5.5.1 GENERAL RULES
- FlightResultState
- Plan — Per-round parameter bindings
- Remove `Flight.LaunchAt`
- Precision & storage
- Plan
- Soarscore.Architecture.Tests.csproj
- .ScoreCompetition
- Soarscore.Application.Tests.csproj
- ResultTests
- AdditionalFullRound
- Soarscore.Domain.Tests.csproj
- RC Soaring — Aggregate Boundaries
- corpus.py
- .LoadAsync
- .Select
- .BuildDrawnCompetition
- f5j-christchurch-2019/ladder.py
- C.20 COMPLAINTS AND PROTESTS
- PhaseDrawPropertyTests
- ContactDetails
- 5.5.2 CONTEST RULES
- HttpRequestMessage
- Normalisation
- Soarscore.Api.csproj
- Soarscore.Infrastructure.csproj
- PerTaskGroupSizesDecideTests
- CompetitorId
- CapturePolicyState
- Story — Permitted scopes on PenaltyDefinition (adoption-time scope hardening)
- Story — Teams grain in the parallel-run comparison
- AssigningSpotsSteps
- Story — Ranking's secondary key: RawScore tie-break
- Story — F5J Christchurch parallel-run witness (the guaranteed divergence)
- Story — GliderScore webmine tool (read-only online comp acquisition)
- C# Refactoring (behavior-preserving)
- GroupSpotsPropertyTests
- LayerRuleTests
- LADR-0003 — Library choices
- Story — Close the scoring engine and steel-thread test coverage gaps
- NZ Class H — Thermal 2 Metre
- fetch_comp.py
- C.19.1 Penalties imposed by the Contest Director
- C.7 CONTEST OFFICIALS
- .BuildDrawnCompetition
- ComposedReadingScale
- Story — Coverage: normalisation is per group, not per round
- .PostAsync
- MSBuild anti-pattern catalog
- Story - The landing tape as a declared reading scale
- JasperFxEventStore
- ICurrentUser
- AuthAcceptanceFixture
- Work items
- PrescribeDrawPropertyTests
- AdoptedRules
- F3B.1 GENERAL RULES
- reflight-aggregate-destination.md
- ProtectScoringTeamCommandHandlerTests
- webmine/ — GliderScore online competition acquisition (read-only)
- .LoadCurrentAsync
- PenaltiesPerAttemptSteps
- Plan
- .Rank
- Story — Resolve GliderScore scoring arithmetic from source
- Findings
- .LoadAsync
- Work items
- Story — NZ F3K NDC seed class
- .BuildCompetition
- f5j-nz-south-island/ladder.py
- extract-mssql.py
- GliderScore fixture corpus index
- SigningInSteps
- .SeedFinalisableTeamCompetition
- Seed classes — the authoring source
- .Compose
- .Compare
- C.10 NUMBER OF MODELS ELIGIBLE FOR ENTRY
- C.15.6 Classification
- Plan
- GET /competition-event-log — read the event log for a competition
- MultiTaskDrawEventStoreTests
- Story — Seed-definition parallel run (corpus fixtures under the seed classes)
- 5.5.11.1 General Rules
- opencode.json
- Story — Tape-measure scale: a generic distance-marked instrument so every contest declares how landing was measured
- AuthSettings
- binlog-failure-analysis.md
- PrescribeDrawEventStoreTests
- Story — Smaller items
- .mcp.json
- graphify.js
- PilotGroupSummaryDocument
- RecordingAGliderscoreFixtureSteps
- .AppendScenarioAsync
- CompetitionId
- TieBreakDirective
- tech-debt.md
- PublishedClassDefinition
- Story — f3j-international parallel-run re-triage
- NZ Soaring — Generally Applicable Rules
- Story — Minimum score floor: a negative raw score records zero where the class states it
- F3K.11 DEFINITIONS OF TASKS
- CorpusCoverageTests
- TapeView
- Story — Turn-around cap and window-sum plausibility warnings (field readout)
- Story — Signed-width piecewise bands (the FAI F5K below-NLH bonus)
- .New
- OidcUserInfoProvider
- Story — webmine agent-skill wrapper
- NZMAA Flying Rules, Section 5: Soaring — October 2024 Rev 3.0 (extracted source text)
- AuthenticationEventStoreTests
- PenaltyEnginePropertyTests
- NZ Class N — ALES 123 Open (Altitude Limited Electric Soaring)
- .SeedOpenEntryWithFlight
- SystemClock
- .SeedCompetition
- GS ledger modes — strict/ledgered, per-entry disposition, corpus divergence report
- CapturePolicyPolicyTests
- NDC Scoresheet v3 cross-reference — Soarscore vs the scoring spreadsheet
- SeeingWhatIsRecordedSteps
- InterpretedFlight
- 1 Soaring General Rules
- IProjection
- Common Bottlenecks
- ClassAgnosticismTests
- B.1.2 Classification of model aircraft
- 00-general-rules.md
- Optimizing MSBuild Incremental Builds
- .ApplyAsync
- .DrawnF3BRound
- .All_seven_team_events_round_trip_through_the_real_store_and_replay_to_the_expected_state
- DrawAcceptanceDecideTests
- AnnulEntryHandler
- ClassDefinitionPublished
- F5J — RC Electric Powered Thermal Duration Gliders
- ScoringServicePropertyTests
- F5 Electric Soaring — Generally Applicable Rules
- .ClassHMetrics
- C# Expert
- RecordEntryPenaltyDecideTests
- Plan
- .BuildHost
- Decision
- Story — Seed the class corpus into a deployment at startup
- .TransformAsync
- TieBreakOutcome
- Fixture → seed parallel-run mapping
- Actor
- Plan
- Story — F5K fixture from the GliderScore server DB export
- AGENTS.md — Soarscore
- NZ Class M — ALES 200 (Altitude Limited Electric Soaring)
- .Apply
- .ActiveSlugs
- Story — Establish an executable GliderScore corpus manifest
- EntryModelBasedFoldTests
- MartenEventStore
- Diagnosing MSBuild Evaluation Performance
- NZ Class P — ALES Radian (or similar 2 m all-foam electric glider)
- .ScoreGroup
- .ApplyOpenFlightStep
- PersonSummary
- SqliteFixture
- CompetitionSummary
- PublishClassDefinition
- Story stub - f3j-international-flyoff parallel-run witness
- Story stub - F5J non-mandated instrument disclosure
- .CompareAsync
- 5 F3K – RADIO CONTROL HAND LAUNCH GLIDERS
- FakeEventStore
- ClassDefinitionSummary
- items
- Soarscore
- F3K — RC Hand-Launch Gliders
- Story — Extend complete result parity across the GliderScore corpus
- Story — F5J 5.5.11.1 h) iii: start height reset to "---" zeroes the flight (droppable, local rule)
- Story — F5K 5.5.10.13 ii: launch altitude not recorded ⇒ re-flight entitlement
- FakeClock
- FakeTransport
- .CompetitionAdopting
- SeedF5KNdc
- Story — Make accepted GliderScore differences precise and executable
- required
- corpus-registry.schema.json
- Story — Competition-grain score floor (5.5.11.12 n), and the FAI-class floor audit
- Story — Multi-task round draws (F3B), engine pair for SoarscoreUI `ss_multi-task-round-draws`
- CapturePolicyConfigured
- .New
- TapeDocument
- Story — CORS for the NdcScore companion SPA
- Story — Close the protect-scoring-team test coverage gaps
- F5JSeed75MGateTests
- Story — Close the authentication and authorisation test coverage gaps
- Round
- RoundingMode
- .AddSoarscoreInfrastructure
- Additional MSBuild anti-patterns
- Story — Make the F5K snapshot comparison complete
- Story — Per-term score breakdown on the wire (per-flight, generic)
- Story — Enforce the GliderScore corpus contract in CI
- RegistryReplay
- CompetitionModelBasedFoldTests
- .DefinitionWith
- F3J.10 SCORING
- FisherEventStore
- MSBuild extension points
- .GeneratedPair
- AllFlights
- Story — Per-task-round group sizes for multi-task draws (F3B)
- AuthPersona
- ExpectedVersion
- OpenFlight
- Soarscore.Application.csproj
- Story — Tape catalogue on the wire (seed + serve)
- .Empty_body_signs_in_exactly_like_an_empty_object
- DocumentCompetitionsQuery
- Story — Source an FAI-conformant F3K fixture (seed-definition parallel-run witness)
- ServingTheTapeCatalogueSteps
- SeedingTheClassCatalogueSteps
- DrawPhase
- OpKind
- .Every_mapped_command_and_query_resolves_its_handler_from_DI
- README.md
- Story — Auth0 client registration automation (Management API)
- _FormScanner
- Story — Invite email delivery (organiser invite → email)
- Story — Public read surface (per-query opt-outs from Authenticated)
- Story — Scoped read policies for integrations (per-client read scoping)
- Story — Self-service competitor actions (self-entry, self-withdrawal)
- Story — Token exchange federation (RFC 8693) for integrators' own IdPs
- Story — Unlink identity and account recovery
- .DecideForCompetitorMode
- Story — NZ Class H seed class: Thermal 2 Metre
- dotnet/skills Marketplace
- Story — Strengthen reconstructed GliderScore result oracles
- comparison
- ApiClient
- AcceptanceFixture
- Story — New capture-policy modes: CompetitorsOnly and OwnEntryOnly
- .Write
- DeclaredInstrument
- 7 New Zealand Electric Classes
- Soarscore.Api
- schemaVersion
- replay
- Story — Apply single-penalty exclusion per flight attempt, not per Entry
- Choosing a CopyToOutputDirectory Mode
- F3B — RC Multi-Task Gliders
- .LoadCurrentAsync
- 3 General definitions
- DrawingACatalogueChoicePhaseSteps
- .LoadCurrentAsync
- Story — UI prerequisite: competition roster read for non-organisers
- Story — UI prerequisite: CORS origins for SoarscoreUI
- Story — UI prerequisite: `POST /link-sign-in` accepts an empty body
- Story — UI prerequisite: production OIDC sign-in that works with a real Auth0 tenant
- Story — UI prerequisite: typed OpenAPI responses and strict numbers
- status
- Handover: draw group-size UX (`TargetGroupSize`)
- Story — Replay the F5K NI fixture under the canonical seed class
- Story — Witness exceptional F5J scoring with the South Island seed run
- Stub — christchurch teams method split (NbrForTeamScore≠3)
- Model
- TapeCatalogueHost
- evidenceLinks
- CapturePolicyMode
- DecideFlightModel
- Story — Secure automatic identity linking (email-ownership guard)
- properties
- Story — F3F penalty deductions can exceed the F3F.1.10 cap of 1000
- NzNdcSeedArithmeticTests
- Developer
- /start-story
- 4 F3J – RADIO CONTROLED THERMAL DURATION GLIDERS
- F5L — RC Electric Thermal Gliders, RES
- 5 New Zealand Thermal Class Rules
- MetricAbsenceSemanticsPropertyTests
- .Every_event_on_the_wire_carries_a_utc_recordedAt
- Story — Widen the audit endpoint to person and class streams
- F3J.8 LAUNCHING
- .SetUpAsync
- WithdrawCompetitorHandler
- Architect
- Techniques
- Story — Bulk register from a pilot group
- Story — Shared / club-visible pilot groups
- Blocked — GS 06 follow-up: independent result-report acquisition (5 NZ fixtures)
- Blocked — GS 11 follow-up: second Nbr=3 team-witness acquisition
- Blocked — GS 12 follow-up: OmitFromTeamScore=true witness acquisition
- MSBuild troubleshooting
- CapturePolicy
- .BuildDrawnCompetition
- Result
- .GetEntry_shows_amended_measurement_with_current_value_and_history
- AnnulEntryDecideTests
- Story — Internationalisation: multiple languages
- Story — Draw view and meeting-frequency matrix (draw fairness read)
- PersonId
- Story — Curate the second Nbr=3 team-standings witness
- GroupConstraint
- ScoringCorpusPropertyTests
- Story — OmitFromTeamScore=true witness fixture
- Story stub - Jerilderie-2010 tape witness (50-f3j parallel run)
- MeasuredKind
- test-lock.js
- Story — One read for a task-round's entries with their flights
- Code Reviewer
- /finish-story
- CaptureMeasurementDecideTests
- Analyzing MSBuild failures with binary logs
- Step 1: Establish a Performance Baseline
- Product Owner
- SeedNzF3KNdc
- Story — Deduct only one penalty when equal penalties share an exclusion group
- .Apply
- Story — Declare a metric's role in the class model, retiring the engine's `flightTime` name test
- .ApplyRounding
- End User
- Step 2: Artifacts Output Layout
- A recorded-at time on every event-log event
- 13. Findings F24–F27 — the NZ probe
- .ComputeGroupViews
- EventKind
- DrawAcceptancePropertyTests
- .RunPayoffCaptureScenarioAsync
- TestActor
- .SeedOneFlownEntry
- Working the board
- Generate binary logs
- QA
- PilotGroup
- Story — A group deducts less than its largest contribution when its winner loses another group
- CLAUDE.md
- TapeCorpus
- CorpusManifestEntry
- SeedF3J
- SeedF5K
- FindEntries
- BindParameterPropertyTests
- Soarscore.Application.Tests.Commands.Competitions
- RegistryParallelRun
- .EvaluateTerm
- TapeAmendmentDecideTests
- .GivenTheF3BClassIsPublishedAndAdoptedByACompetitionWithRegisteredCompetitors
- OpenFlightDecideTests
- ReflightSelectionPropertyTests
- .SeedEntryWithTwoFlightsAsync
- Corpus.cs
- .Every_task_round_entry_equals_its_single_entry_read_through_the_real_store
- .ApplyDrops
- F3B.2 RULES FOR MULTI-TASK CONTESTS
- .Apply
- .OpenSampleEntry
- ClassDefinitionValidationPropertyTests
- FakeClassLibraryQuery
- A.6 BUREAU
- .Find_resolves_the_whole_catalogue
- DocumentClassLibraryQuery
- Model
- 6 New Zealand Slope Soaring Classes
- fetch_catalogue
- F3J.11 FINAL CLASSIFICATION
- F3J.1 GENERAL RULES
- F3J.2 THE FLYING SITE
- Story — Restore the penalty declaration-order tie-break dropped by the per-attempt exclusion rewrite
- _documented_row
- PrescribeDrawJsonTests
- .Publishing_then_optionally_retiring_preserves_identity_fields_and_models_RetiredAt_correctly
- SeedF3B
- F3J.6 ORGANISATION OF THE FLYING
- F3J.13 ADVISORY INFORMATION
- F3J.9 LANDING
- FakeTransport
- test_picker_dedupe_first_wins_and_sort_ordering_property
- SeedNzMAles200
- SeedNzMNdc
- .Load

## God Nodes (most connected - your core abstractions)
1. `CompetitorId` - 382 edges
2. `CompetitionId` - 294 edges
3. `ClassDefinition` - 268 edges
4. `Soarscore.Domain.PublishedClassDefinition` - 267 edges
5. `Soarscore.Domain.Competitions` - 261 edges
6. `Soarscore.Domain.People` - 225 edges
7. `Result` - 190 edges
8. `Then` - 166 edges
9. `Soarscore.SeedData` - 164 edges
10. `Soarscore.Domain` - 141 edges

## Surprising Connections (you probably didn't know these)
- `FakePeopleQuery` --references--> `Provider`  [EXTRACTED]
  tests/Soarscore.Application.Tests/Common/People/TestDoubles.cs → src/Soarscore.Application/Auth/CurrentUser.cs
- `FakePeopleQuery` --references--> `Subject`  [EXTRACTED]
  tests/Soarscore.Application.Tests/Common/People/TestDoubles.cs → src/Soarscore.Application/Auth/CurrentUser.cs
- `Row` --references--> `CompetitorId`  [EXTRACTED]
  tests/Soarscore.Domain.Tests/TeamClassificationPropertyTests.cs → src/Soarscore.Domain/Competitions/Competition.cs
- `ResolvingATieBreakSteps` --references--> `Placing`  [EXTRACTED]
  tests/Soarscore.Acceptance.Tests/Steps/ResolvingATieBreakSteps.cs → src/Soarscore.Domain/Competitions/Competition.cs
- `MultiTaskDrawEventStoreTests` --references--> `TaskRef`  [EXTRACTED]
  tests/Soarscore.Infrastructure.Tests/MultiTaskDrawEventStoreTests.cs → src/Soarscore.Domain/Competitions/Competition.cs

## Import Cycles
- None detected.

## Communities (621 total, 16 thin omitted)

### Community 0 - ".SeedCompetitionWithProtectedPair"
Cohesion: 0.12
Nodes (24): CancellationToken, Competition, IEventStore, ImmutableArray, Task, DrawProtectionDiagnosticsView, DrawProtectionViolationView, GetDrawProtectionDiagnostics (+16 more)

### Community 1 - "Soarscore.Domain.PublishedClassDefinition"
Cohesion: 0.03
Nodes (12): Soarscore.Domain.Scoring, Soarscore.Domain.Tests, Soarscore.Application.Tests, Soarscore.Domain.People, Soarscore.Domain.Tests.Scoring, Soarscore.SeedData, Soarscore.Domain.Entries, Soarscore.Domain.PublishedClassDefinition (+4 more)

### Community 2 - "PilotGroupsSteps"
Cohesion: 0.11
Nodes (13): AfterScenario, CompetitionId, Given, HttpResponseMessage, List, Task, PilotGroupsSteps, PeteToken (+5 more)

### Community 3 - "ReflightingForAMissedRoundSteps"
Cohesion: 0.13
Nodes (12): CompetitionId, Dictionary, EntryId, Given, Group, HttpClient, HttpResponseMessage, IReadOnlyList (+4 more)

### Community 4 - "Entry"
Cohesion: 0.06
Nodes (41): CaptureSlot, ISet, Entry, CompetitionRef, CompetitorRef, CountsForRoundOrdinal, Flights, GroupRef (+33 more)

### Community 5 - "test_gsclient.py"
Cohesion: 0.10
Nodes (36): _action_candidates(), _audit_plans(), check_common_audit_fields(), exact_sleep_factory(), execute_op(), FakeClock, FakeTransport, granular_sleep_factory() (+28 more)

### Community 6 - "Work items"
Cohesion: 0.09
Nodes (22): As built (2026-08-26), Before starting — all discharged, Decisions settled during planning (2026-08-26), Execution plan, Known traps (pre-answered by planning — verified against the tree), Out of scope (deferrals restated), Pipeline shape (one feature per fixture, shared machinery), Plan (+14 more)

### Community 7 - "Soarscore.Domain.Competitions"
Cohesion: 0.06
Nodes (10): Soarscore.Domain.Competitions, Soarscore.Application.Tests.Commands.Entries, Soarscore.Application.Tests.Common.Entries, Soarscore.Application.Auth, Soarscore.Application.Tests.Queries.Entries, Soarscore.Application.Common.Entries, Soarscore.Application.Queries.Entries, Soarscore.Domain (+2 more)

### Community 8 - "CatalogueDrawPropertyTests"
Cohesion: 0.13
Nodes (14): MinPerGroupByRound, Selection, Sizes, MinPerGroup, TaskCount, DateTimeOffset, Dictionary, Fact (+6 more)

### Community 9 - "LookupRow"
Cohesion: 0.04
Nodes (52): Bands, Rows, TargetAssignment, AnyOrder, InOrder, None, NumberOrParam, ImmutableArray (+44 more)

### Community 10 - "TaskDefinition"
Cohesion: 0.07
Nodes (42): TaskDefinition, Flights, FlightValidWhen, FloorAtZero, Group, Metrics, Name, Normalise (+34 more)

### Community 11 - "Competition"
Cohesion: 0.03
Nodes (62): DurationDays, OffsetDays, ResolvedSchedule, DateOnly, DateTimeOffset, Defect, Func, IEnumerable (+54 more)

### Community 12 - ".SeedWired"
Cohesion: 0.10
Nodes (31): CancellationToken, IEventStore, ImmutableArray, Task, CompetitionRosterEntry, CompetitionRosterView, GetCompetitionRoster, GetCompetitionRosterHandler (+23 more)

### Community 13 - "DropPolicy"
Cohesion: 0.15
Nodes (20): DropPolicy, ApplyWhenResultsAtLeast, ApplyWhenRoundsCompletedAtLeast, Dimension, DropCount, TieBreak, RoundData, TaskRoundData (+12 more)

### Community 14 - "F5JChristchurchTapeReadingExamplesTests"
Cohesion: 0.16
Nodes (17): FlownReading, Readings, CompetitionId, Competitor, EntryId, Fact, Group, HttpClient (+9 more)

### Community 15 - "IStoreFixture"
Cohesion: 0.09
Nodes (32): CancellationToken, IClock, IEventStore, ImmutableArray, Task, FinaliseCompetition, FinaliseCompetitionHandler, IEntryQuery (+24 more)

### Community 16 - "ReadingATaskRoundsEntriesSteps"
Cohesion: 0.15
Nodes (12): CompetitionId, Dictionary, EntryId, Given, HttpClient, HttpResponseMessage, JsonElement, List (+4 more)

### Community 17 - "CapturingAScoreSteps"
Cohesion: 0.07
Nodes (22): FlightTime, Competition, ImmutableArray, CompetitionView, CompetitionId, Competitor, Dictionary, EntryId (+14 more)

### Community 18 - "ExactDivergenceContractTests"
Cohesion: 0.09
Nodes (18): Missing, Fact, InlineData, InvalidOperationException, IReadOnlyList, JsonElement, List, Theory (+10 more)

### Community 19 - "When"
Cohesion: 0.10
Nodes (15): When, TieBreakOutcomePlacing, CompetitionId, Dictionary, EntryId, Given, Group, HttpClient (+7 more)

### Community 20 - ".CheckLimits"
Cohesion: 0.15
Nodes (9): IReadOnlyList, JsonSerializerOptions, List, ClassDefinitionIngestion, ClassDefinitionIngestionFixtures, Fact, ClassDefinitionIngestionPropertyTests, Fact (+1 more)

### Community 21 - "TapeLandingScaleProofTests"
Cohesion: 0.15
Nodes (8): DateTimeOffset, Dictionary, Fact, ImmutableArray, IReadOnlyList, LandingTable, TapeLandingScaleProofTests, F3JDefinition

### Community 22 - "ClassDefinition"
Cohesion: 0.07
Nodes (41): Path, Dictionary, HashSet, IEnumerable, ImmutableArray, List, Phase, Task (+33 more)

### Community 23 - "MeasuredValue"
Cohesion: 0.11
Nodes (27): Exception, Parameter, AllowedValues, BoundAt, DefaultValue, Description, Kind, Label (+19 more)

### Community 24 - "PilotGroupSummary"
Cohesion: 0.16
Nodes (21): CancellationToken, IReadOnlyList, Task, FindMyPilotGroups, FindMyPilotGroupsHandler, CancellationToken, IEventStore, IReadOnlyList (+13 more)

### Community 25 - "Soarscore.Application.Commands.Competitions"
Cohesion: 0.12
Nodes (11): Soarscore.Infrastructure.Tests, Soarscore.Application.Commands.Competitions, Soarscore.Application.Commands.Entries, Soarscore.Acceptance.Tests, Soarscore.Application.Commands.People, Soarscore.Acceptance.Tests.Support, Soarscore.Application.Queries.Competitions, Soarscore.Application.Queries.Scoring (+3 more)

### Community 26 - "EntryCapturePropertyTests"
Cohesion: 0.10
Nodes (21): DecideActual, DecideModel, FlagValue, MetricIndex, NumericValue, Pick, PlannedCapture, StepKind (+13 more)

### Community 27 - "RecordCompetitionPenaltyDecideTests"
Cohesion: 0.20
Nodes (7): Competitor, DateTimeOffset, Fact, Gen, Penalty, PenaltyScope, RecordCompetitionPenaltyDecideTests

### Community 28 - "ClosingACompetitionSteps"
Cohesion: 0.17
Nodes (12): CompetitionId, Dictionary, EntryId, Given, Group, HttpClient, HttpResponseMessage, List (+4 more)

### Community 29 - ".New"
Cohesion: 0.17
Nodes (10): Competitors, DateTimeOffset, Fact, GroupRef, ImmutableArray, InlineData, Round, RoundGroupRefs (+2 more)

### Community 30 - "GliderscoreFixture"
Cohesion: 0.18
Nodes (33): IReadOnlyDictionary, IReadOnlyList, CompetitionFile, CompetitionIdentity, CompetitionScoring, CompPilotRow, CompPilotsTable, DurFamilyRow (+25 more)

### Community 31 - ".CompetitionAdopting"
Cohesion: 0.15
Nodes (4): Fact, InlineData, Theory, PhaseDrawnDecideTests

### Community 32 - "DeclareInstrumentsHandler"
Cohesion: 0.17
Nodes (16): CancellationToken, IClock, IEventStore, Task, CorrectInstrumentDeclarationHandler, CancellationToken, IClock, IEventStore (+8 more)

### Community 33 - ".SeedEntryUnderF5K"
Cohesion: 0.09
Nodes (30): CancellationToken, IEventStore, Task, RecordEntryPenalty, RecordEntryPenaltyHandler, Penalty, By, CompetitorRef (+22 more)

### Community 34 - "GrainMismatch"
Cohesion: 0.08
Nodes (34): ConservationRow, DroppedCell, IEventStore, StandingsCompared, Competition, Dictionary, Entry, Func (+26 more)

### Community 35 - "ResolvedTask"
Cohesion: 0.07
Nodes (21): ExpectedRawScore, ScoreTermRefs, ResolvedTask, ImmutableArray, WindowPlausibility, Bindings, ClassDef, Fact (+13 more)

### Community 36 - "ReflightingAGroupSteps"
Cohesion: 0.15
Nodes (12): CompetitionId, Dictionary, EntryId, Given, Group, HttpClient, HttpResponseMessage, List (+4 more)

### Community 37 - "AcceptingTheDrawSteps"
Cohesion: 0.13
Nodes (10): CompetitionId, EntryId, Given, HttpClient, HttpResponseMessage, IReadOnlyList, List, Task (+2 more)

### Community 38 - "ScoringACompetitionSteps"
Cohesion: 0.12
Nodes (12): CompetitionId, Dictionary, EntryId, Given, Group, HttpClient, HttpResponseMessage, IReadOnlyList (+4 more)

### Community 39 - "AmendMeasurementDecideTests"
Cohesion: 0.16
Nodes (10): AmendmentFact, MeasurementDigest, DateTimeOffset, Fact, Gen, ImmutableArray, IReadOnlyList, AmendMeasurementDecideTests (+2 more)

### Community 40 - ".Exact"
Cohesion: 0.14
Nodes (24): CancellationToken, IClock, IEventStore, Task, AddProtectionGroupMemberHandler, CancellationToken, IClock, IEventStore (+16 more)

### Community 41 - "FlightOpened"
Cohesion: 0.05
Nodes (53): FlightPlan, DateTimeOffset, Defect, Func, ImmutableArray, Penalty, PenaltyRecorded, Result (+45 more)

### Community 42 - "Plan — Capturing a score: the Entry write path and `entry_index`"
Cohesion: 0.06
Nodes (32): Acceptance, Context, Dependency order, Finding 1 — `entry_index` cannot be built from the Entry events as they stand · **fixed here**, Finding 2 — `TimeWindow.End` cannot be stated under `UntilAllFlightsComplete` · **fixed here**, Finding 3 — `OpenFlight` must not gate on the working-time window · **scope removal**, Finding 4 — capture-time rounding · **decided: apply it**, Four findings that shape the scope (+24 more)

### Community 43 - "Plan — Scoring: de-orphaning the scoring engine"
Cohesion: 0.06
Nodes (32): Acceptance, Context, Dependency order, Finding 1 — `ScoreCompetition` is a shell, not a mis-typed method, Finding 2 — amendment resolution exists nowhere in the tree, Finding 3 — the engine speaks `string`, the domain speaks typed ids, Finding 4 — `RecordedPenalty` and `Penalty` do not have the same shape, Finding 5 — nothing ever marks a task-round `Complete`, so the leaderboard must derive its own field (+24 more)

### Community 44 - "PenaltyDefinition"
Cohesion: 0.15
Nodes (21): PenaltyScope, PenaltyDefinition, Accrual, Effects, ExclusionGroups, PermittedScopes, PenaltyEffectSpec, ImmutableArray (+13 more)

### Community 45 - "The Competition Class notation — draft spec"
Cohesion: 0.07
Nodes (27): 10. Findings F1–F15, 11. Findings F16–F21, 12. Findings F22–F23 — the F3F probe, 14. Finding F28 — the F3F re-check, 15. Findings F29–F30 — the model-sync pass, 16. Finding F31 — the recordedness predicate, 1. Three rules the notation obeys, 2. Shape (+19 more)

### Community 46 - "FakeEntryQuery"
Cohesion: 0.16
Nodes (26): CancellationToken, IClock, IEventStore, Task, OpenEntryHandler, EntrySummary, EntryOpened, DateTimeOffset (+18 more)

### Community 47 - "PrescribingADrawSteps"
Cohesion: 0.15
Nodes (13): CompetitionId, Given, HttpClient, HttpResponseMessage, IEnumerable, IReadOnlyList, List, Table (+5 more)

### Community 48 - "Refined plan"
Cohesion: 0.09
Nodes (21): API — `src/Soarscore.Api` (`Commands.cs` / `Queries.cs`, kebab-case), Application commands — `src/Soarscore.Application/Commands/Competitions/`, Application queries — derived in-handler from the Competition aggregate (no new read-model documents), Classification engine — new `src/Soarscore.Domain/Scoring/TeamClassification.cs`, Cross-reference (house rule 2 — done during refinement, 2026-09-02), Decide functions (`Competition.cs`, defect-chain style, own code prefixes), Decisions settled with the owner (2026-09-02), Domain model — all inside the Competition aggregate (+13 more)

### Community 49 - "PilotGroupId"
Cohesion: 0.05
Nodes (72): Fixture, CancellationToken, IClock, IEventStore, PersonId, Task, AddPilotGroupMember, AddPilotGroupMemberHandler (+64 more)

### Community 50 - "RecordingAReflightRulingSteps"
Cohesion: 0.15
Nodes (11): CompetitionId, EntryId, Given, Group, HttpClient, HttpResponseMessage, List, ProblemDetails (+3 more)

### Community 51 - "PhaseDefinition"
Cohesion: 0.06
Nodes (37): ImmutableArray, PhaseDefinition, Drops, Ordinal, Promotion, Rounds, Tasks, TieBreaks (+29 more)

### Community 52 - "B.4 DEFINITIONS OF EXPRESSIONS"
Cohesion: 0.07
Nodes (28): B.4.10 Hand launching, B.4.11 Helicopter, B.4.12 Hot-air balloon, B.4.13 Jet reaction motor, B.4.14 Landing, B.4.15 Loading, B.4.16 Motor glider, B.4.17 Multi-rotor (+20 more)

### Community 53 - "ScoringTeamsSteps"
Cohesion: 0.12
Nodes (19): CompetitorFinalScoreView, Contributes, StandingsSnapshot, CompetitionId, Competitor, Dictionary, EntryId, Given (+11 more)

### Community 54 - "4. Binding class contract — deltas to `Steps/RecordingAGliderscoreFixtureSteps.cs`"
Cohesion: 0.10
Nodes (19): 1. Ground truth established by planning, 2. Files, 3. The feature file, verbatim, 4. Binding class contract — deltas to `Steps/RecordingAGliderscoreFixtureSteps.cs`, 5. Work items, 6. Testing approach notes, 7. Scope guards and widening gates, Gherkin keyword trap (unchanged, still applies) (+11 more)

### Community 55 - ".Of"
Cohesion: 0.09
Nodes (10): IReadOnlyDictionary, PredicateEvaluator, ResolvedTiming, Fact, InlineData, Theory, BindParameterDecideTests, ArgumentException (+2 more)

### Community 56 - "CorpusReplayRegistry"
Cohesion: 0.13
Nodes (23): Lazy, ResolvedTables, Func, GroupNo, Instrument, IReadOnlyDictionary, IReadOnlyList, IReadOnlySet (+15 more)

### Community 57 - "Scoring Service Build Plan"
Cohesion: 0.07
Nodes (26): Dependency Graph, Design Rules Every Agent Must Uphold, File Layout, Issue Tracking, Open Issues, Overview, Parallelism Summary, Scoring Service Build Plan (+18 more)

### Community 58 - "CaptureMeasurement"
Cohesion: 0.11
Nodes (25): CancellationToken, IClock, IEventStore, Task, CaptureMeasurementHandler, CancellationToken, DateTimeOffset, ExpectedVersion (+17 more)

### Community 59 - "Plan (2026-09-07)"
Cohesion: 0.12
Nodes (15): 1. Ground truth established by planning, 2. Files, 3. The feature file, verbatim, 4. Binding class contract — `Steps/RecordingAGliderscoreFixtureSteps.cs`, 5. Work items, 6. Testing approach notes, 7. Scope guards and widening gates, Before starting (+7 more)

### Community 60 - "Work items"
Cohesion: 0.08
Nodes (25): 1. `TaskRoundState.InProgress` stays unreachable — but `TaskRoundReopened` is added, 2. Finalisation is competition-scope only this thread, Before starting — done, Out of scope — deliberately, Plan — Task-round lifecycle: `TaskRoundCompleted` / `TaskRoundReopened` / `TaskRoundAnnulled` / `Finalised`, Risks, The governing principle: the system does not order score capture, Three decisions taken up front (+17 more)

### Community 61 - "LandingTapeDeclaredScaleSteps"
Cohesion: 0.12
Nodes (13): CompetitionId, Dictionary, EntryId, Given, Group, HttpClient, HttpResponseMessage, ImmutableArray (+5 more)

### Community 62 - ".SeedPerson"
Cohesion: 0.19
Nodes (16): CancellationToken, IClock, IEventStore, PersonId, Task, RevokeRole, RevokeRoleHandler, DateTimeOffset (+8 more)

### Community 63 - "FakeCurrentUser"
Cohesion: 0.07
Nodes (44): ICommandPolicy, AuthzOutcome, CancellationToken, ICurrentUser, IServiceProvider, Task, AuthenticatedPolicy, AuthzOutcome (+36 more)

### Community 64 - "Plan — Catalogue-choice draws: the CD picks each round's task"
Cohesion: 0.08
Nodes (24): Acceptance, Appendix A — the deferred follow-on: per-round parameter bindings, Context, Dependency order, Governing documents, Out of scope (deliberately), Phase A — Domain, Phase B — Application (+16 more)

### Community 65 - ".ResolveTask"
Cohesion: 0.13
Nodes (15): HornCase, LandingTable, Metrics, Dictionary, Fact, Func, ImmutableArray, InlineData (+7 more)

### Community 66 - ".DefinitionWith"
Cohesion: 0.37
Nodes (4): DateTimeOffset, Fact, ImmutableArray, ShouldMinimaWarnTests

### Community 67 - "Story — Normalisation lower clamp (floor NormalisedScore at 0)"
Cohesion: 0.11
Nodes (18): As built (2026-08-28) — WI-1..WI-4 landed, WI-5 fast loop green, Context map (keep the implementer's window small), D1 — The clamp is uniform: every arrangement with a `Normalisation`, both directions, D2 — Rulebook position (cited): the clamp implements "negative → zero" at the normalised grain, D3 — Placement and exact form, D4 — Deliberately out of scope (do not "fix" here), Decisions settled during planning (do not relitigate), Ground truth — witness cell and expected post-change outcomes (+10 more)

### Community 68 - "Design decisions — settled here, do not relitigate"
Cohesion: 0.09
Nodes (22): Before starting, D1 — The composition formula and its row condition, D2 — Which flights: all of the entry's, guarded to be equivalent to the selection, D3 — Term source: the resolved task, per round, D4 — Metrics construction: decode, plus the intrinsic — do not call Interpret, D5 — The classification split dissolves; the mirror survives, re-anchored, D6 — Transitional parity gate, then delete (the prior story's proven pattern), D7 — Nothing outside `tests/` + `kanban/` (+14 more)

### Community 69 - "PrescribeDrawDecideTests"
Cohesion: 0.13
Nodes (16): Builder, IReadOnlyList, Message, PrescribedGroup, PrescribedRound, PrescribedTaskRound, Code, FakeEventStore (+8 more)

### Community 70 - "Work items"
Cohesion: 0.08
Nodes (23): Before starting — done, Decisions settled before planning (user, 2026-08-21), Findings from reading the tree, Out of scope — deliberately, Plan, Planner's calls — flag for veto when this plan is reviewed, Risks, Story — Reflights: `ReflightGroupAppended` (+15 more)

### Community 71 - ".UndrawnF3J"
Cohesion: 0.13
Nodes (8): Competitors, DateTimeOffset, Fact, ImmutableArray, InlineData, IReadOnlyList, Theory, TeamsDecideTests

### Community 72 - "ParallelRunLedger.cs"
Cohesion: 0.22
Nodes (9): JsonElement, JsonSerializerOptions, ParallelRunDeclaredInstrument, ParallelRunDerivedMetric, ParallelRunExcludedCell, ParallelRunLedgerLoader, ParallelRunMetricMapping, ParallelRunParameterBinding (+1 more)

### Community 73 - "ScoreFloorTests"
Cohesion: 0.13
Nodes (17): Refs, ImmutableDictionary, CompetitionResult, PendingTieBreaks, GroupResult, Warnings, DateTimeOffset, Dictionary (+9 more)

### Community 74 - "Plan — The CD's choices: `BindParameter`"
Cohesion: 0.09
Nodes (22): Acceptance, Context, Dependency order, Finding 1 — `ParameterBindingPoint.PerRound` is unrepresentable · **deferred**, Finding 2 — `Parameter.DefaultValue` is inert · **fixed here, see WI-2**, Governing documents, Out of scope (deliberately), Phase A — Domain (+14 more)

### Community 75 - "Context"
Cohesion: 0.09
Nodes (22): A model gap this plan closes before WI-1, not silently, Context, Dependency order, Governing documents, Out of scope (deliberately), Phase A — Domain, Phase B — Application, Phase C — Api and verification (+14 more)

### Community 76 - "Work items"
Cohesion: 0.06
Nodes (32): As built (2026-08-28), Before starting, D1 — Replay mechanics per fixture, D2 — Divergence citation register (new token N1), D3 — F5J class-definition authoring spec (comps 45, 135, 121), D4 — F3K class-definition authoring spec (comps 17, 54), D5 — ReplayDriver / ReplaySteps widening (WI-1, exhaustive; shared files), D6 — The G4 comparator-property step (new Then, shared file, WI-1) (+24 more)

### Community 77 - "FakeEventStore"
Cohesion: 0.06
Nodes (45): CancellationToken, IClock, IEventStore, Task, AssignScoringTeamMembershipHandler, CancellationToken, Task, CancellationToken (+37 more)

### Community 78 - ".New"
Cohesion: 0.08
Nodes (34): PeopleProjection, ClubAffiliation, ClubName, MembershipNumber, IdentityLink, DateTimeOffset, ClubAffiliationChanged, ContactDetailsChanged (+26 more)

### Community 79 - "FakePeopleQuery"
Cohesion: 0.11
Nodes (34): IReadOnlyList, AuthBootstrap, CancellationToken, Task, IUserInfoProvider, UserInfoLookupException, UserInfoResult, CancellationToken (+26 more)

### Community 80 - "TaskRoundCompleted"
Cohesion: 0.06
Nodes (37): closure, ClosureKind, minRounds, minTasks, outcomes, RoundOutcome, TaskRoundAnnulled, TaskRoundCompleted (+29 more)

### Community 81 - "RankingEngineOutcomePropertyTests"
Cohesion: 0.15
Nodes (21): Cut, Halt, OrderKey, Policy, Entry, ImmutableDictionary, ResolvedTieBreakOutcome, Strict (+13 more)

### Community 82 - "Work items"
Cohesion: 0.09
Nodes (21): Before starting — done, Decisions settled before planning (user, 2026-08-24), Findings from reading the tree, Out of scope — deliberately, Plan, Planner's calls — flag for veto when this plan is reviewed, Property-based invariants (named now, per CLAUDE.md), Reflight-scoring rulings (+13 more)

### Community 83 - "GroupScoreView"
Cohesion: 0.08
Nodes (30): CancellationToken, Entry, IEventStore, ImmutableArray, ImmutableDictionary, IReadOnlyDictionary, IReadOnlyList, Task (+22 more)

### Community 84 - ".ApplyAsync"
Cohesion: 0.27
Nodes (9): CancellationToken, IDocumentOperations, IDocumentSession, IEvent, IReadOnlyList, Task, CompetitionCompetitorRowProjection, FisherCompetitionCompetitorRowProjection (+1 more)

### Community 85 - "Story — Model tie-break policy as class data"
Cohesion: 0.10
Nodes (19): Adoption checks 17–19 (the inventory grows by three), Decisions (pre-answered during flesh-out 2026-08-30; D1, D8, D10 and the, Engine design, Invariant T — the property, named here per CLAUDE.md (goes verbatim into, Known traps (pre-answered — do not reopen inside this story), Out of scope (restated for sign-off), Record (close-out 2026-08-30), Story invariant for sign-off (+11 more)

### Community 86 - ".Validate"
Cohesion: 0.14
Nodes (7): IReadOnlyList, AllOf, Children, SingleFlight, Fact, ClassDefinitionValidationTests, ClassDefinitionFixtures

### Community 87 - "Core Principles"
Cohesion: 0.10
Nodes (20): Access is strictly via an REST based API, Append only immutable log as state storage (Event Sourced), Commands and Queries only, Core-owned invariants, Core Principles, CQRS pattern to cleanly seperate Reads from Writes, Domain Driven Design, Functional-Like as a Core Princple (+12 more)

### Community 88 - ".LoadAsync"
Cohesion: 0.04
Nodes (69): ConcurrentDictionary, IQuery, IQueryHandler, JsonDerivedTypeAttribute, IReadOnlyList, WebApplication, QueryEndpoints, CancellationToken (+61 more)

### Community 89 - "RC Soaring Competitions — Key Concepts"
Cohesion: 0.06
Nodes (32): Assumed Value, Capture policy, Competition, Competition Class, Competitor, Contribution Eligibility, Draw, Entry (+24 more)

### Community 90 - "Plan — Command-side steel thread: Person end-to-end"
Cohesion: 0.10
Nodes (20): Context, Dependency order, Governing documents, Out of scope (deliberately), Phase A — Foundations, Phase B — The Application kernel, Phase C — Adapters, Plan — Command-side steel thread: Person end-to-end (+12 more)

### Community 91 - "DivergenceEntry"
Cohesion: 0.07
Nodes (20): Given, IReadOnlyList, Task, Then, When, HarnessSelfCheckSteps, Task, When (+12 more)

### Community 92 - "Person"
Cohesion: 0.09
Nodes (16): DateTimeOffset, Defect, ImmutableArray, ImmutableHashSet, Result, Person, Club, Contact (+8 more)

### Community 93 - "FakeEventStore"
Cohesion: 0.10
Nodes (26): Soarscore.Application.Tests.Common, IDomainEvent, Competition, Dictionary, Entries, Entry, Id, DateTimeOffset (+18 more)

### Community 94 - "TeamClassificationPropertyTests"
Cohesion: 0.15
Nodes (17): Memberships, Random, Row, Teams, Fact, Gen, IEnumerable, ImmutableArray (+9 more)

### Community 95 - "Work items"
Cohesion: 0.11
Nodes (18): Before starting, Decisions settled during planning (2026-08-25), Execution plan — how an agent (or agents) runs this, Findings from reading the tree (verified 2026-08-25), Out of scope (deferrals restated, untouched), Plan, Story — Prescribed-draw import capability, What (+10 more)

### Community 96 - "GetTaskRoundEntriesPropertyTests"
Cohesion: 0.07
Nodes (43): BuiltEntry, GenAmendment, GenMeasurement, IsNz, Placement, Shape, Annulment, Competition (+35 more)

### Community 97 - "5.5.10 F5K – RC THERMAL DURATION GLIDERS FOR MULTIPLE TASK COMPETITION WITH"
Cohesion: 0.10
Nodes (20): 5.5.10.10 Number of Model Aircraft, 5.5.10.11 Launch and Landing area (Pilots Area), 5.5.10.12 Penalty overview, 5.5.10.13 Reflight, 5.5.10.14 Preparation time, 5.5.10.15 Scoring, 5.5.10.16 Final score, 5.5.10.17 Resolution of a tie (+12 more)

### Community 98 - "Work items"
Cohesion: 0.10
Nodes (19): Before starting, Decisions settled during planning (2026-08-24), Execution plan — how an agent (or agents) runs this, Findings from reading the tree (re-verified 2026-08-24), Out of scope (deferrals restated, untouched), Plan, Story — Accepting or rejecting the draw, and redrawing, What (+11 more)

### Community 99 - "Plan — The field: `RegisterCompetitor` and `WithdrawCompetitor`"
Cohesion: 0.10
Nodes (19): Context, Dependency order, Governing documents, Out of scope (deliberately), Phase A — Domain, Phase B — Application, Phase C — Api and verification, Plan — The field: `RegisterCompetitor` and `WithdrawCompetitor` (+11 more)

### Community 100 - "test_triage.py"
Cohesion: 0.09
Nodes (30): assignments_of(), _convertible_record_sets(), _expected_assignment(), make_record(), composite, given, parametrize, settings (+22 more)

### Community 101 - "ReplayDriver"
Cohesion: 0.10
Nodes (28): Kept, ReflightRows, SlotCapture, ScoresRow, Dictionary, GroupNo, HttpClient, IEnumerable (+20 more)

### Community 102 - ".Fixture"
Cohesion: 0.21
Nodes (10): ActualResult, Dictionary, Fact, InlineData, InvalidOperationException, IReadOnlyList, List, Theory (+2 more)

### Community 103 - "F3F.1 GENERAL RULES"
Cohesion: 0.11
Nodes (19): F3F.1.10 Safety, F3F.1.11 Judging, F3F.1.12 Scoring, F3F.1.13 Classification, F3F.1.14 Team Classification, F3F.1.15 Organisation of the Contest, F3F.1.16 Changes, F3F.1.17 Weather Conditions and interruptions (+11 more)

### Community 104 - "OidcPinnedUserInfoTests"
Cohesion: 0.11
Nodes (21): IAsyncLifetime, StubUserInfo, ApiAsm, CancellationToken, Dictionary, Fact, Func, HttpClient (+13 more)

### Community 105 - "Plan — Class-definition adoption steel thread: `Validate()` and `PublishClassDefinition`"
Cohesion: 0.11
Nodes (18): Context, Dependency order, Governing documents, Out of scope (deliberately), Phase A — `Validate()` and ingestion limits, Phase B — `class_library` read model and the write path, Phase C — Api and end-to-end verification, Plan — Class-definition adoption steel thread: `Validate()` and `PublishClassDefinition` (+10 more)

### Community 106 - "Design decisions (settled here, cited from code)"
Cohesion: 0.08
Nodes (23): Before starting — resolved at scoping (2026-08-30), Cross-references checked (housekeeping rule 2), D-A1 — Aggregate-scoped Zero* acts at the task-round stage, through the existing raw-stage engine path, D-A2 — Anchoring: the Zero* record must name the task-round it zeroes, D-A3 — A Zero* record with no `TaskRound` coordinate cannot be anchored: refused at record time, refused loudly at score time, D-A4 — Mixed-effect definitions act in both stages; that is the rule, not a double-count, D-B1 — `ApplyRawPenalties` surfaces a Disqualify flag; the raw stage's return type grows, D-B2 — The flag is flag-only: no score change, OR-accumulated through the walk (+15 more)

### Community 107 - "Story — Close the pilot-groups test coverage gaps"
Cohesion: 0.09
Nodes (22): Acceptance criteria, Architect verdict, Audit (2026-10-28, /start-story at master 606165c), Before starting, Contract (2026-10-28), Cross-reference check (house rule 2), Decisions, Dependency order (+14 more)

### Community 108 - "Story — Entry-scoped point-deduction penalties are inert"
Cohesion: 0.10
Nodes (20): Cross-references checked (housekeeping rule 2), D1 — Stage follows recorded scope; effect picks the action within the stage, D2 — Accrual and exclusion-group semantics at the raw stage are identical to the aggregate stage, D3 — Ordering within one entry's penalty set: contribution, suppression, then zeroing dominance, D4 — Floor: a deducted HigherIsBetter raw never goes below zero, D5 — Existing fixtures and seed classes are unaffected byte-for-byte, D6 — Read-side tolerance unchanged, Decision (argued, per "to be argued in-story") (+12 more)

### Community 109 - "validate.py"
Cohesion: 0.09
Nodes (48): _as_int(), base_competition(), build_mini_corpus(), check_integrity(), check_registry_comparison_shape(), check_registry_entry(), check_registry_entry_refs(), check_registry_modes_shape() (+40 more)

### Community 110 - "6 F3L – RADIO CONTROLLED THERMAL GLIDERS RES"
Cohesion: 0.11
Nodes (18): 6 F3L – RADIO CONTROLLED THERMAL GLIDERS RES, F3L.10 Landing, F3L.11.1 Scoring of the Flight Time, F3L.11.2 Scoring of the Landing, F3L.11.3 Normalised Score, F3L.11 Scoring, F3L.12 Final Classification, F3L.1 General Rules (+10 more)

### Community 111 - "5.5.11 CLASS F5J – RC ELECTRIC POWERED THERMAL DURATION GLIDERS"
Cohesion: 0.11
Nodes (18): 5.5.11.10 Launching, 5.5.11.11 Landing, 5.5.11.12 Scoring, 5.5.11.13 Final Classification, 5.5.11.14.1 Organisational Requirements, 5.5.11.14.2 Timekeeper Responsibilities, 5.5.11.14 Advisory Information, 5.5.11.2 Competitors and Helpers (+10 more)

### Community 112 - "5.5.12 CLASS F5L – RADIO CONTROLLED THERMAL GLIDERS RES WITH ELECTRIC MOTOR AND"
Cohesion: 0.11
Nodes (18): 5.5.12.10 Landing, 5.5.12.11.1 Scoring of the Flight Time, 5.5.12.11.2 Scoring of the Landing, 5.5.12.11 Scoring, 5.5.12.12 Final Classification, 5.5.12.13 Additional Information, 5.5.12.1 General Rules, 5.5.12.2 Definition of a Radio-Controlled Glider (+10 more)

### Community 113 - "RegisterCompetitorHandler"
Cohesion: 0.13
Nodes (22): CancellationToken, IClock, IEventStore, Task, RegisterCompetitorHandler, CancellationToken, DateTimeOffset, ExpectedVersion (+14 more)

### Community 114 - ".Classify"
Cohesion: 0.07
Nodes (34): Member, HashSet, ImmutableArray, Result, Candidate, Member, TeamClassificationEngine, TeamClassificationResult (+26 more)

### Community 115 - "Work items"
Cohesion: 0.12
Nodes (15): Before starting, Decision — evidence-based triage refinement (2026-08-26, Pete approved), Story — Grow the Gliderscore fixture corpus, Survey of the export (2026-08-26), What, Why it matters, WI-1 — Refine validation rule 5 + index standing-skip wording, WI-2 — Commit the shared source export (+7 more)

### Community 116 - "LADR-0001 — Event store: PostgreSQL + Marten"
Cohesion: 0.08
Nodes (24): 1. Why Marten, 2. What we use, and what we deliberately do not, 3. Read models — the complete inventory, 4. Constraints that keep a SQLite adapter possible, 5. What a swap would actually cost, 6. When to revisit, 7. Not decided here, 8. Amendment, 2026-08-16 — the swap cost in §5 is wrong (+16 more)

### Community 117 - "SECTION C - CIAM GENERAL RULES FOR INTERNATIONAL EVENTS"
Cohesion: 0.12
Nodes (17): C.11.1 Class F - Model Aircraft, C.11.2 Class S - Space models, C.11 IDENTIFICATION MARKS, C.12 MODEL PROCESSING, C.14.1 Eligibility for World and Continental Championship, C.14.2 Maintaining championship status, C.14 CHAMPIONSHIP STATUS, C.17.1 Duration (+9 more)

### Community 118 - "C.15 ORGANISATION OF WORLD AND CONTINENTAL CHAMPIONSHIPS"
Cohesion: 0.12
Nodes (17): C.15.10 Multiple Classes (combined Championships – Cancellation of a class, C.15.1 CIAM championships naming policy, C.15.2.1 Class F (Model Aircraft), C.15.2.2 Class S (Space Models), C.15.2 Current World Championships, C.15.3 Offers to host a World or Continental Championship, C.15.4.1 Bulletin 0, C.15.4.2 Bulletin 1 (+9 more)

### Community 119 - "TapeDefinition"
Cohesion: 0.07
Nodes (26): ImmutableArray, SeedTapeMeasure, Definition, Marks, ImmutableArray, SeedTapeNzAlesM10M, Definition, Marks (+18 more)

### Community 120 - "Plan — Create-competition steel thread: `CreateCompetition`"
Cohesion: 0.12
Nodes (16): Context, Dependency order, Governing documents, Out of scope (deliberately), Phase A — `competitions` read model, Phase B — `CreateCompetition` write path, Phase C — Api and end-to-end verification, Plan — Create-competition steel thread: `CreateCompetition` (+8 more)

### Community 121 - "BindParameterHandler"
Cohesion: 0.15
Nodes (20): CancellationToken, IClock, IEventStore, Task, BindParameterHandler, AdoptedRules, CancellationToken, DateTimeOffset (+12 more)

### Community 122 - ".Normalise"
Cohesion: 0.23
Nodes (7): Rounding, Dictionary, ImmutableArray, ImmutableDictionary, NormalisationEngine, Fact, NormalisationEngineTests

### Community 123 - "2. Findings"
Cohesion: 0.15
Nodes (12): 1. Why, 2.1 Competition catalogue (public, easy), 2.2 What `eScoringInterface.exe` actually is, 2.3 Server API (recovered by decompiling GliderScore.exe 6.79 U5), 2.4 Download zip contents, 2.5 Caveats learned the hard way, 2. Findings, 3. Fit with the existing fixture pipeline (+4 more)

### Community 124 - "DispatcherTests"
Cohesion: 0.21
Nodes (14): CountLetters, Echo, CancellationToken, Dictionary, Fact, InvalidOperationException, Task, Type (+6 more)

### Community 125 - "DrawPhase"
Cohesion: 0.16
Nodes (19): CancellationToken, IClock, IEventStore, Task, DrawPhaseHandler, AdoptedRules, DateTimeOffset, Fact (+11 more)

### Community 126 - "Rule map — topic × class"
Cohesion: 0.12
Nodes (15): Contest shape, Contest shape, Cross-class NZ rules, Drop-worst, Flight points and landing bonus, Launch-height scoring (F5 only), Normalisation and rounding, NZ national classes (NZMAA Section 5: Soaring, October 2024 Rev 3.0) (+7 more)

### Community 127 - "SECTION A - CIAM INTERNAL REGULATIONS"
Cohesion: 0.06
Nodes (35): A.10.1 Requirements for proposals, A.10.2 Effective date of rule changes, A.10.3 Submission procedure, A.10 SUBMISSION OF PROPOSALS TO THE CIAM, A.11.1 Emergency safety rules, A.11.2 Emergency safety notices, A.11 EMERGENCY SAFETY RULES & NOTICES, A.12 AEROMODELLING FUND (+27 more)

### Community 128 - "Design decisions — settled here, do not relitigate"
Cohesion: 0.08
Nodes (23): As-built (2026-08-29), Before starting, D1 — Exact semantics of the exposed value, D2 — Placement: parallel map on `GroupResult`, not a second field on `TaskResult`, D3 — Population rules inside `NormalisationEngine.Normalise` (both branches), D4 — Fail-loud view mapping, D5 — API surface changes none, D6 — Harness grain-1 flips to HTTP where the authored class permits it (+15 more)

### Community 129 - "PostgresFixture"
Cohesion: 0.06
Nodes (35): PostgresBindParameterEventStoreTests, PostgresCatalogueDrawEventStoreTests, PostgresClassDefinitionEventStoreTests, PostgresCompetitionEventLogEventStoreTests, PostgresCompetitorEventStoreTests, PostgresDrawAcceptanceEventStoreTests, PostgresDrawPhaseEventStoreTests, PostgresEntryCaptureEventStoreTests (+27 more)

### Community 130 - "Normalisation"
Cohesion: 0.17
Nodes (15): NormalisationDirection, HigherIsBetter, LowerIsBetter, Normalisation, Direction, Round, WinnerScore, TaskResultState (+7 more)

### Community 131 - "Story — Protect a scoring team in the draw (engine composite)"
Cohesion: 0.06
Nodes (33): Acceptance, Advisory shape (the generalised carrier), Before starting, Citations that moved because this story changed the files, Corrections / additions from this re-verification (2026-10-20), Cross-reference (house rule 2), Decisions inherited from the UI story (settled with the owner, 2026-10-20), Delivery notes (2026-10-20) (+25 more)

### Community 132 - "Story — Ship on three stores: Fisher/SQLite, Marten/PostgreSQL, Polecat/SQL Server"
Cohesion: 0.13
Nodes (14): Also done, not in the original plan, Before starting, Deliberately not done, One thing deliberately left short of the story's title, Outcome — as built, 2026-08-16, Plan, Property-based testing, Scope of this pass — Fisher/SQLite only (+6 more)

### Community 133 - ".BuildDrawnCompetition"
Cohesion: 0.21
Nodes (11): TieBreakFlyoff, Competitors, DateTimeOffset, Fact, ImmutableArray, InlineData, Theory, TieBreakOutcome (+3 more)

### Community 134 - "Refined plan"
Cohesion: 0.13
Nodes (14): Before starting, Handoff notes (read this before any sub-agent task), Hunt log (WI-2A — 2026-09-03), Move 1 — f3j-international GS team-ladder oracle + comparison, Move 2 — Grow the corpus with team-bearing comps, Move 3 (2026-09-07) — rule-5 team framing amendment, Refined plan, Story — Team-parity fixtures: validate team results against GliderScore (+6 more)

### Community 135 - "CompetitorRegistered"
Cohesion: 0.13
Nodes (19): CompetitionCompetitorProjection, DateTimeOffset, CompetitionCompetitorRow, ParameterBinding, At, BoundValue, By, ParameterName (+11 more)

### Community 136 - ".SeedAsync"
Cohesion: 0.10
Nodes (25): EventStore, CancellationToken, IConfiguration, ILogger, IServiceScopeFactory, LoggerMessage, Task, ClassCorpusSeederHost (+17 more)

### Community 137 - ".SeedScoredTeamCompetition"
Cohesion: 0.16
Nodes (17): CancellationToken, IEventStore, ImmutableArray, Task, ScoreTeamStandings, ScoreTeamStandingsHandler, TeamStandingsView, AdoptedRules (+9 more)

### Community 138 - "TeamClassificationEngineTests"
Cohesion: 0.33
Nodes (6): TeamClassificationConfiguration, Enabled, Method, Fact, Result, TeamClassificationEngineTests

### Community 139 - ".Accrue"
Cohesion: 0.15
Nodes (16): AccruedInfo, Contributions, Def, FlightSequenceAccrual, FlightSequenceContributions, Dictionary, FlightSequence, HashSet (+8 more)

### Community 140 - "PersonRole"
Cohesion: 0.06
Nodes (32): ClaimsPrincipal, Actor, CancellationToken, IReadOnlyList, PersonId, SuppressMessage, Task, HttpCurrentUser (+24 more)

### Community 141 - "Story — Operational tie-break resolution: record the outcome, re-rank"
Cohesion: 0.08
Nodes (25): Command — `src/Soarscore.Application/Commands/Competitions/RecordTieBreakOutcome.cs` (new), Decisions, Design, Engine — `src/Soarscore.Domain/Scoring/RankingEngine.cs`, Event — `src/Soarscore.Domain/Competitions/CompetitionEvents.cs`, Fold + decide — `src/Soarscore.Domain/Competitions/Competition.cs`, Invariant O — the property, named here per CLAUDE.md (goes verbatim into the, Out of scope (+17 more)

### Community 142 - "F3G.1 GENERAL RULES"
Cohesion: 0.15
Nodes (13): F3G.1.10 Organisation of Contests, F3G.1.11 Safety Rules, F3G.1.12 Weather Conditions/Interruptions, F3G.1.1 Definition of a Radio-Controlled Glider with Electric Motor, F3G.1.2 Characteristics data of Radio-Controlled Gliders F3G, F3G.1.3 Technical equipment, F3G.1.4 General requirements, F3G.1.5 Competitors and Helpers (+5 more)

### Community 143 - "Gliderscore Jet DB — Schema Analysis and Indicative Domain Mapping"
Cohesion: 0.15
Nodes (12): 1. Table inventory, 2. Relationships, 3. Indicative mapping to the Soarscore domain, 4. Observations on `Scores`, 5. The structural lesson, 6. Concept gaps surfaced (require glossary approval — not silently added), Competition setup, Event-time records (+4 more)

### Community 144 - "Story — Gliderscore golden-fixture pipeline"
Cohesion: 0.15
Nodes (12): Before starting, Export format — resolved from source 2026-08-25, Ranking oracle — decided 2026-08-25 (hybrid), Sequencing, Story — Gliderscore golden-fixture pipeline, What, Why it matters, WI-1 — Extraction tool (+4 more)

### Community 145 - "FakeServiceProvider"
Cohesion: 0.12
Nodes (16): IClock, IServiceProvider, Type, DateTimeOffset, Dictionary, Type, FakeClock, UtcNow (+8 more)

### Community 146 - "Pre-requisites (sub-agent dispatchable — gate WI-1–4)"
Cohesion: 0.12
Nodes (15): As built 2026-08-27, Before starting, PRE-1 — Per-comp export: comp 45, 2019 F5J Christchurch (`f5j-christchurch-2019`), PRE-2 — Per-comp export: comp 135, F5J Hawkes Bay and Team Trials (`f5j-hawkes-bay-trials`), PRE-3 — Per-comp export: comp 17, Southern Fling (`f3k-southern-fling`), PRE-4 — Per-comp export: comp 121, NZ South Island F5J (`f5j-nz-south-island`), PRE-5 — Per-comp export: comp 54, 2020 June F3K (`f3k-june-2020`), Pre-requisites (sub-agent dispatchable — gate WI-1–4) (+7 more)

### Community 147 - "ReplaySteps"
Cohesion: 0.20
Nodes (6): GeneratedRegex, Regex, Table, Then, ReplaySteps, Fixture

### Community 148 - "triage.py"
Cohesion: 0.19
Nodes (18): _assignment_sort_key(), check_draw_completeness(), _common_fields(), convert_records(), _decode_duration_slots(), _decode_f3k_slots(), _decode_f5k_flights(), _decode_passthrough() (+10 more)

### Community 149 - "FlagOrParam"
Cohesion: 0.10
Nodes (19): JsonConverter, JsonSerializerOptions, ClassDefinitionHashing, JsonSerializerOptions, Utf8JsonReader, Utf8JsonWriter, DecimalAsStringConverter, SoarscoreEventJson (+11 more)

### Community 150 - "Build Performance Baseline & Optimization"
Cohesion: 0.09
Nodes (22): Benefits, Binary Log for All Investigations, Build Performance Baseline & Optimization, Enabling Deterministic Builds, Enabling Graph Build, Identifying Parallelism Bottlenecks, MaxCpuCount, Optimization Decision Tree (+14 more)

### Community 151 - "fai-rule.sh"
Cohesion: 0.39
Nodes (9): cmd_check_links(), cmd_find(), cmd_show(), cmd_toc(), die(), norm_ref(), fai-rule.sh script, volume_file() (+1 more)

### Community 152 - "FinaliseDecideTests"
Cohesion: 0.12
Nodes (12): DeclaredResult, Aggregate, CompetitorRef, Placing, Promoted, DateTimeOffset, Fact, ImmutableArray (+4 more)

### Community 153 - "MultiTaskDrawPropertyTests"
Cohesion: 0.18
Nodes (10): Groupings, DateTimeOffset, Dictionary, Fact, Field, Gen, IEnumerable, ImmutableArray (+2 more)

### Community 154 - "Workflow"
Cohesion: 0.10
Nodes (19): Common pitfalls, Inputs / Prerequisites, Prerequisites, Purpose, setup-local-sdk, Step 10 — Create team install scripts, Step 11 — Verify SDK resolution, Step 12 — Summarize and explain cleanup (+11 more)

### Community 155 - "ReadingScale"
Cohesion: 0.16
Nodes (8): ReadingScale, Marks, OffScaleReading, ReadingSet, Unit, ScaleMark, InvalidOperationException, TapeMapping

### Community 156 - "PART 5 – TECHNICAL REGULATIONS FOR RADIO"
Cohesion: 0.17
Nodes (12): 5.5.7.1 Definition, 5.5.7.2 Course Layout and Organisation, 5.5.7.3 Scoring, 5.5.7 F5E – RC SOLAR POWERED MOTOR GLIDERS (PROVISIONAL), 5.5.8.1 Model Aircraft Specifications:, 5.5.8 F5F – RC 6 CELL ELECTRIC POWERED MOTOR GLIDERS (PROVISIONAL), 5.5.9.1 Definition, 5.5.9.2 Model Aircraft Specifications: (+4 more)

### Community 157 - "Plan"
Cohesion: 0.17
Nodes (11): Amend a captured measurement, Before starting, Decisions settled before planning (user, 2026-08-18), Findings from reading the tree, Out of scope, Plan, Property-based invariants (CsCheck), Separation of duty — the open design question (+3 more)

### Community 158 - "Plan"
Cohesion: 0.17
Nodes (11): Before starting, Decisions settled before planning (user, 2026-08-21), Findings from reading the tree, Implementation notes (deviations from the plan as written), Out of scope, Plan, Property-based invariants (CsCheck), Story — The second Entry thread (annul and penalise) (+3 more)

### Community 159 - "Story — Move the store adapters onto the JasperFx shared contracts"
Cohesion: 0.17
Nodes (11): Also done, not in the original plan, Before starting, Decision — `ReadAllAsync` stays, as a per-store method, Outcome — as built, 2026-08-16, Plan, Property-based testing, Story — Move the store adapters onto the JasperFx shared contracts, Two collisions worth knowing about (+3 more)

### Community 160 - "Raw score"
Cohesion: 0.17
Nodes (12): Duration time→points curve (`GetTimeScore` Case 1, `Scoring_MOD.vb:645–673`), F3K (`CalcRawScoreF3K`, `Scoring_MOD.vb:1467–1887`), F5K four-flights-in-four-columns packing and height bonus, Landing distance → points (`GetLandingBonus`, `Scoring_MOD.vb:726–803`), Per-family raw-score formulas (`Update_RawScore`, `Scoring_MOD.vb:137–244`; branch on `drv("TaskNo")` at :162), Raw score, Score pipeline and persistence, Unresolved (+4 more)

### Community 161 - "TaskRoundRecordingPropertyTests"
Cohesion: 0.10
Nodes (27): GenEntry, GenFlight, Noise, PlacedEntry, Shape, Competition, DateTimeOffset, Entry (+19 more)

### Community 162 - "GliderScore fixture extraction"
Cohesion: 0.08
Nodes (24): Adding a fixture, Deterministic row order, Differential gate result, GliderScore fixture extraction, How the corpus is consumed, Index contract (rule 5), Limitations, NZ master caveat and opt-in tolerant mode (+16 more)

### Community 163 - "PhaseDrawn"
Cohesion: 0.06
Nodes (45): DateTimeOffset, Guid, ImmutableArray, IReadOnlyList, Penalty, ReflightRuling, Round, TieBreakOutcome (+37 more)

### Community 164 - "test_csvparse.py"
Cohesion: 0.10
Nodes (22): assert_record_typed_equal(), _corrupted_documents(), default_line(), document(), _download_records(), composite, given, parametrize (+14 more)

### Community 165 - ".ForPerson"
Cohesion: 0.24
Nodes (7): Dictionary, Given, HttpResponseMessage, Task, Then, When, RolesSteps

### Community 166 - "mine_catalogue.py"
Cohesion: 0.14
Nodes (21): collect_comps(), is_comp_id_value(), locate_comp_select(), main(), make_arg_parser(), mine_catalogue(), option_to_comp(), parse_comps() (+13 more)

### Community 167 - "Plan — Pilot Groups (organiser-scoped pilot subsets)"
Cohesion: 0.08
Nodes (23): Context, Dependency order, Gate G0 — Glossary approval for `Pilot Group` (no code), Gate G0′ — Read-model siting decision (no code), Governing documents, Invariants this thread is really about, Out of scope (deliberately), Phase A — Domain (+15 more)

### Community 168 - "Enumerations.cs"
Cohesion: 0.07
Nodes (28): CapScope, PerFlight, PerTask, CompositionKind, ChooseFromCatalogue, FixedSequence, DropDimension, ByRound (+20 more)

### Community 169 - "CreateCompetition"
Cohesion: 0.11
Nodes (33): Hash, IClassFixture, SystemCurrentUser, Actor, Email, EmailVerified, IsAuthenticated, Name (+25 more)

### Community 170 - "Soarscore.Application.Queries.CompetitionClasses"
Cohesion: 0.08
Nodes (7): Soarscore.Application.Tests.Common.CompetitionClasses, Soarscore.Application.Tests.Commands.CompetitionClasses, Soarscore.Application.Common.CompetitionClasses, Soarscore.Application.Tests.Seeding, Soarscore.Application.Queries.CompetitionClasses, Soarscore.Application.Tests.Queries.CompetitionClasses, Soarscore.Application.Tests.Queries.Scoring

### Community 171 - ".DrawnCompetitionAsync"
Cohesion: 0.23
Nodes (11): CancellationToken, IClock, IEventStore, Task, RecordReflightRulingHandler, CancellationToken, Fact, List (+3 more)

### Community 172 - "Soarscore — Users"
Cohesion: 0.18
Nodes (10): 1. Organiser, 2. Contest Director, 3. Scorer, 5. Pilot / Competitor, Direct users, Indirect users, Multiple "Hats" Rule, Purpose (+2 more)

### Community 173 - "Drop-worst"
Cohesion: 0.18
Nodes (11): 1. Configuration source (Comps table), 2. `DropScoreOption` decode and gating, 3. Staged activation — how many drops at R rounds flown, 4. Selection basis (task-driven vs round-driven), 5. Tie-breaking among equal drop candidates — deterministic, 6. Marking and exclusion, 7. Re-flights, 8. F3K-gated variant (`f3kRecord`) (+3 more)

### Community 174 - "4 Soaring (all Classes)"
Cohesion: 0.11
Nodes (18): 4.10 Timing, 4.11 Landing, 4.12 Precision Landings for Gliding events, 4.13 Precision Landings for Electric Events, 4.14 Contests, 4.15 NZ Classes, 4.16 FAI Classes, 4.17 Altitude Limiters (+10 more)

### Community 175 - "ScoreTaskRoundHandlerTests"
Cohesion: 0.20
Nodes (14): Competitors, Competition, DateTimeOffset, Fact, FakeEventStore, Group, GroupRef, ImmutableArray (+6 more)

### Community 176 - "FakeEventStore"
Cohesion: 0.12
Nodes (21): IEventStore, FakeEventStore, People, Store, CancellationToken, Dictionary, ExpectedVersion, Guid (+13 more)

### Community 177 - "LADR-0002 — Competition Class definition: representation, ingestion and identity"
Cohesion: 0.20
Nodes (9): 1. Users POST definitions, 2. Authoring: C# records, not a fluent DSL, 3. No notation parser in the core, 4. Ingestion — one path, 5. Identity: content hash, not versions, 6. Transcribing `seed-data/*.class`, 7. Citations are not in the model — decided, rejected, Decision (+1 more)

### Community 178 - "SeedF3K"
Cohesion: 0.10
Nodes (19): ImmutableArray, SeedF3K, Catalogue, Definition, FlightMetrics, TaskA, TaskB, TaskC (+11 more)

### Community 179 - "F5K — RC Electric Thermal Duration, Multiple-Task"
Cohesion: 0.20
Nodes (10): 1. Pilot assignment to groups (the draw), 2. Data the timer / helper collects, 3. Group score (`5.5.10.15`), 4. Round score, 5. Final classification (`5.5.10.16–10.18`), 6. Re-flights (`5.5.10.13`), F5K — RC Electric Thermal Duration, Multiple-Task, Nominal Launch Height (NLH) and launch points (`5.5.10.3–10.4`) (+2 more)

### Community 180 - "Story — Presence-gated flight validity (`IsRecorded` predicate)"
Cohesion: 0.11
Nodes (17): As-built results (2026-09-22), Glossary, House-keeping, Plan, Settled decisions (2026-09-22, Pete), Story — Presence-gated flight validity (`IsRecorded` predicate), Tests (WI-5 discipline — summary), Verification (+9 more)

### Community 181 - "F3J — RC Thermal Duration Gliders"
Cohesion: 0.22
Nodes (9): 1. Pilot assignment to groups (the draw), 2. Data the timer / helper collects, 3. Group score (`F3J.10.10–10.11`), 4. Round score, 5. Final classification (`F3J.3.1`, `F3J.11`), 6. Re-flights (`F3J.4`, `F3J.5.2`), F3J — RC Thermal Duration Gliders, Penalty schedule (+1 more)

### Community 182 - "C.16.2 Requirements for radio control"
Cohesion: 0.20
Nodes (10): C.16.1 General requirements, C.16.2.1 Flight area, C.16.2.2 Transmitter pound, C.16.2.3 Spread spectrum transmitters, C.16.2.4 AM/FM transmitters, C.16.2.5 Detection of radio interference, C.16.2.6 Starting order, C.16.2.7 Other requirements (+2 more)

### Community 183 - "C.2.1 First category events"
Cohesion: 0.20
Nodes (10): C.2.1.1 World Championships, C.2.1.2 Continental Championships, C.2.1.3 World Air Games and World Games, C.2.1 First category events, C.2.2.1 Open International, C.2.2.2 International Series, C.2.2.3 World Cup, C.2.2 Second category events (+2 more)

### Community 184 - "Then"
Cohesion: 0.12
Nodes (4): ImmutableArray, CompetitionScoreView, UndefinedRequiresRuling, Then

### Community 185 - "Plan"
Cohesion: 0.20
Nodes (9): As built (2026-08-24), Decisions settled during planning (2026-08-24), Findings from reading the tree, Flights within an Entry can be recorded out of order, Out of scope, Plan, What, Why it matters (+1 more)

### Community 186 - "Scoring Service — Open Design Issues"
Cohesion: 0.20
Nodes (9): Issue #1: `CapScope.PerTask` — flight interpreter / flight selector interaction, Issue #2: `validWhen` evaluation semantics, Issue #3: `BestNFlights` AnyOrder target pairing algorithm, Issue #4: Measurement amendment resolution — where does it live?, Issue #5: `minValidResults` and group annulment — whose job?, Issue #6: `validWhen` and flight selection — what ordering?, Issue #7: `ResolvedTask` type placement, Issue #8: `ByTask` drop dimension — exact algorithm (+1 more)

### Community 187 - "Soarscore.Acceptance.Tests.csproj"
Cohesion: 0.18
Nodes (10): Microsoft.AspNetCore.Mvc.Testing, Reqnroll.xunit.v3, $(SoarscoreTargetFramework), AwesomeAssertions, Microsoft.IdentityModel.JsonWebTokens, Microsoft.NET.Test.Sdk, Testcontainers.PostgreSql, xunit.runner.visualstudio (+2 more)

### Community 188 - "Soarscore.sln"
Cohesion: 0.22
Nodes (4): $(SoarscoreTargetFramework), Microsoft.NET.Sdk, $(SoarscoreTargetFramework), Microsoft.NET.Sdk

### Community 189 - "test_fetch_comp.py"
Cohesion: 0.18
Nodes (35): boolean_token_csv_bytes(), check_urls(), csv_member_name(), duration_csv_bytes(), fetch(), fixture_csv_bytes(), make_client(), make_zip_bytes() (+27 more)

### Community 190 - ".SeedCompetition"
Cohesion: 0.18
Nodes (17): CancellationToken, IEventStore, Task, RecordCompetitionPenalty, RecordCompetitionPenaltyHandler, CancellationToken, DateTimeOffset, ExpectedVersion (+9 more)

### Community 191 - "Soarscore.Infrastructure.Tests.csproj"
Cohesion: 0.20
Nodes (9): $(SoarscoreTargetFramework), AwesomeAssertions, Fisher, Marten, Microsoft.NET.Test.Sdk, Testcontainers.PostgreSql, xunit.runner.visualstudio, xunit.v3 (+1 more)

### Community 192 - ".DrawnCompetitionAsync"
Cohesion: 0.21
Nodes (12): CancellationToken, IClock, IEventStore, Task, RecordTieBreakOutcomeHandler, CancellationToken, Competition, Fact (+4 more)

### Community 193 - "Competition rules for RC soaring"
Cohesion: 0.22
Nodes (8): Auditing a change for compliance, Competition rules for RC soaring, Invariants — **FAI classes only**, Never `Read` a file in `source-docs/`, Retrieval ladder — stop at the first rung that answers the question, Rules → architecture, Rules for working with this corpus, The corpus

### Community 194 - "Competition Rules — Generally Applicable (all contest types)"
Cohesion: 0.22
Nodes (9): 1. Pilot assignment to groups (the draw), 2. Data the timer / helper collects, 3. Group score (normalisation), 4. Round score, 5. Final classification (common), 6. Penalties (common), 7. Re-flights (common pattern), Competition Rules — Generally Applicable (all contest types) (+1 more)

### Community 195 - "GsClient"
Cohesion: 0.13
Nodes (12): classify_action(), GsClient, Exception, Read-only, rate-limited, auditable client for gliderscore.com., True iff action is exactly a read-only allowlisted ACTION (case-sensitive)., Raised for any attempt outside the read-only allowlist., Wraps OS/HTTP-level transport failures (never an allowlist refusal)., Default transport: one urllib.request round trip per request dict. (+4 more)

### Community 196 - ".BuildDrawnCompetition"
Cohesion: 0.23
Nodes (9): Competitors, DateTimeOffset, Fact, ImmutableArray, InlineData, ReflightRuling, TaskRoundCoordinate, Theory (+1 more)

### Community 197 - "C.13 REQUIREMENTS FOR ORGANISATION OF INTERNATIONAL EVENTS"
Cohesion: 0.22
Nodes (9): C.13.1 Organisation, C.13.2 Local rules, C.13.3 Number of entries, C.13.4 Entry forms, C.13.5 Junior classification in an Open International, C.13.6 Female classification in an Open International, C.13.7 Results of international events, C.13.8 Fuel (+1 more)

### Community 198 - "C.21 CIAM TROPHIES"
Cohesion: 0.22
Nodes (9): C.21.1 Registration of CIAM trophies, C.21.2 Acceptance of CIAM trophies, C.21.3 Award of CIAM trophies, C.21.4 CIAM trophies report forms, C.21.5 Championship trophies, C.21.6 World Cup trophies, C.21.7 Responsibilities of the holder of a CIAM trophy, C.21.8 Loss of a CIAM trophy (+1 more)

### Community 199 - "C.5.1 Competitor"
Cohesion: 0.22
Nodes (9): C.5.1.1 Age of participants for Junior World or Continental Championships, C.5.1.2 Builder of the model, C.5.1.3 Competitor's proxy and substitution of team members, C.5.1.4 Anti-Doping Policy for Competitors, C.5.1 Competitor, C.5.2 Team manager, C.5.3 National team for World and Continental Championships, C.5.4 Competitor Invitation Procedure Phases (+1 more)

### Community 200 - "Story — Event-actor attribution (who is on the immutable event log)"
Cohesion: 0.06
Nodes (30): Acceptance criteria (whole story), Appendix A — production `AppendAsync` sites to stamp (WI-3), Appendix B — read call sites to adapt (WI-4), Appendix C — house-rule-2 cross-references checked (2026-10-19), Before starting, Completion note (2026-10-19), Decision (settled 2026-10-19, owner-confirmed), Design (implementation-grade) (+22 more)

### Community 201 - "5.5.3 CLASS F5A – RC ELECTRIC POWERED GPS MOTOR GLIDERS (PROVISIONAL RULE)"
Cohesion: 0.22
Nodes (9): 5.5.3.1 Definition, 5.5.3.2 Energy Management, 5.5.3.3 Course Layout, 5.5.3.4 Launching, 5.5.3.5 Distance Task, 5.5.3.6 Landing Task, 5.5.3.7 Contest organisation, 5.5.3.8 Scoring (+1 more)

### Community 202 - "5.5.4 CLASS F5B – RC ELECTRIC POWERED MULTI TASK GLIDERS"
Cohesion: 0.22
Nodes (9): 5.5.4.1 Definition, 5.5.4.2 Course Layout and Organisation, 5.5.4.3 F5B Contest Site Layout, 5.5.4.4 Scoring, 5.5.4.5 Launching, 5.5.4.6 Distance Task, 5.5.4.7 Duration and Landing Task, 5.5.4.8 Site (+1 more)

### Community 203 - "CompositionGuardTests"
Cohesion: 0.29
Nodes (5): IOptionsMonitor, Fact, InvalidOperationException, JwtBearerOptions, CompositionGuardTests

### Community 204 - "csvparse.py"
Cohesion: 0.16
Nodes (17): _convert(), CsvParseError, DownloadRecord, parse_csv(), parse_field(), parse_line(), A download CSV line/document violates the wire contract., One wire row with every field strictly typed (order = wire order). (+9 more)

### Community 205 - "Story — Resolve FlightSelector's task gate vs FlightInterpreter's per-flight zeroing"
Cohesion: 0.13
Nodes (14): (a) Verbatim rule — flight penalty b is flight-scoped; the SeedF5K encoding stands, Acceptance, As-built (2026-09-10), (b) Combination semantics — the task gate judges countable flights only, Before starting, (c) BestN interplay — a zeroed flight ranks by score 0: confirmed intended, Finding for WI-2/WI-3 — ClampAndRecompute can un-zero a flight, House-rule 2 cross-reference (+6 more)

### Community 206 - "Entry-completeness indicator"
Cohesion: 0.12
Nodes (17): As built, Before starting, Before starting — done, Design constraints, Entry-completeness indicator, Not blocked by, and does not block, What, Why it cannot simply be derived — the reason this is an indicator, not a state (+9 more)

### Community 207 - "Plan"
Cohesion: 0.13
Nodes (15): Before starting, Decisions — user-confirmed 2026-08-21, Plan, Stop storing `Entry.WorkingTime`, Sub-agent split, What, What a removal must not break, Why it matters (+7 more)

### Community 208 - "Ranking & tie-breaks"
Cohesion: 0.22
Nodes (9): Fly-off / preliminary-final override (note), `HiddenRanking` vs displayed `Rank`, Percent column, Ranking & tie-breaks, Sanity check vs sample comp (ALES, `/tmp/opencode/gs_data.json`), Sort-key spec (primary ladder), Team / Comp-Series / By-Task (note), THE LADDER — ordered comparisons (+1 more)

### Community 209 - "Deferred decisions"
Cohesion: 0.15
Nodes (12): Annulments and penalties, Authentication and authorisation, Competition class model, Decisions that have since been taken up, Deferred decisions, Draw, Event store, GliderScore replay harness (+4 more)

### Community 210 - "Story — Close the tie-break outcome test coverage gaps"
Cohesion: 0.10
Nodes (19): Acceptance criteria, Before starting, Cross-reference check (house rule 2), Decisions, Gherkin scenario titles (feature file under `tests/Soarscore.Acceptance.Tests/Features/ResolvingATieBreak.feature`), Invariants (named, one per line — each becomes a property or example test), Out of scope (reaffirmed from completed story), Story — Close the tie-break outcome test coverage gaps (+11 more)

### Community 211 - "Story — NZ NDC seed classes: X5J (Class O), F5J NDC, F5K NDC"
Cohesion: 0.20
Nodes (9): Before starting / cross-references (house rule 2), Completion note (2026-09-04), Interpretations made (no ruling requested; Pete may veto any), Plan, Related finding (out of scope here, filed in tech-debt), Rulebook defects found (left as written; NZMAA's to fix), Story — NZ NDC seed classes: X5J (Class O), F5J NDC, F5K NDC, What (+1 more)

### Community 212 - "Comparison"
Cohesion: 0.12
Nodes (15): ScoreTerm, Predicate, Comparator, EqualTo, GreaterOrEqual, GreaterThan, LessOrEqual, LessThan (+7 more)

### Community 213 - "Compliance check"
Cohesion: 0.25
Nodes (7): 1. Scope the check, 2. Pull the rules, 3. Verify numbers against source, 4. Check it against the architectural law, 5. Check it against the rest of the corpus, 6. Report, Compliance check

### Community 214 - "BindIdentity"
Cohesion: 0.21
Nodes (15): CancellationToken, IClock, IEventStore, PersonId, Task, BindIdentity, BindIdentityHandler, DateTimeOffset (+7 more)

### Community 215 - "test_mine_catalogue.py"
Cohesion: 0.25
Nodes (11): build_page(), fake_sleep(), FakeClock, make_harness(), option(), read_audit_lines(), test_all_flow_posts_generic_webforms_postback_and_audits_both_ops(), test_duplicate_option_values_keep_first_occurrence() (+3 more)

### Community 216 - ".Aggregate"
Cohesion: 0.31
Nodes (5): IReadOnlyDictionary, Dictionary, Fact, ImmutableArray, PhaseAggregatorTests

### Community 217 - "Dispatcher"
Cohesion: 0.17
Nodes (18): IServiceProvider, Dispatcher, GroupSpot, CancellationToken, Fact, PersonId, Task, DrawAcceptanceEventStoreTests (+10 more)

### Community 218 - ".SeedCompetition"
Cohesion: 0.17
Nodes (19): CancellationToken, IEventStore, ImmutableArray, Task, DrawMatrixDistributionEntry, DrawMatrixEntryView, DrawMatrixGroupView, DrawMatrixPilotView (+11 more)

### Community 219 - "ProtectScoringTeamSteps"
Cohesion: 0.13
Nodes (12): Press, CompetitionId, Dictionary, Given, HttpClient, HttpResponseMessage, IReadOnlyList, List (+4 more)

### Community 220 - "Story — Paper-convention encodings: an entered 0 on landing scores zero; a flight that reaches the horn earns no landing"
Cohesion: 0.17
Nodes (11): Alternative homes considered and set aside, As built (2026-09-28, accepted to completed 2026-09-29 — commit pending), Before starting, Cross-reference (house rule 2), Design questions to settle, NdcScore's part once it lands, Plan, Story — Paper-convention encodings: an entered 0 on landing scores zero; a flight that reaches the horn earns no landing (+3 more)

### Community 221 - "Soarscore.Application.Queries.People"
Cohesion: 0.04
Nodes (35): Alias, Soarscore.Infrastructure.Competitions, Soarscore.Acceptance.Tests.Tapes, Soarscore.Application.Seeding, Soarscore.Application.Tests.Tapes, Soarscore.Infrastructure.CompetitionClasses, Soarscore.Application.Tests.Auth, Soarscore.Infrastructure.People (+27 more)

### Community 222 - "C.18 SAFETY"
Cohesion: 0.25
Nodes (8): C.18.1 Premise, C.18.2 Competence, C.18.3 Prohibited, C.18.4 Other requirements, C.18.5 Pre-flight checks, C.18.6 After launch of the model, C.18.7 Flying sites, C.18 SAFETY

### Community 223 - ".SeedCompetition"
Cohesion: 0.30
Nodes (9): Seeded, DateTimeOffset, Fact, FakeEventStore, ImmutableArray, IReadOnlyList, Task, GetTaskRoundEntriesHandlerTests (+1 more)

### Community 224 - "5.5.1 GENERAL RULES"
Cohesion: 0.25
Nodes (8): 5.5.1.1 Definition of Electric Powered Motor Gliders, 5.5.1.2 Builder of the Model Aircraft, 5.5.1.3 General Characteristics of RC Electric Powered Motor Gliders F5, 5.5.1.4 Energy Limiter/Logger, 5.5.1.5 Procedure for Limiter and Logger Checking, 5.5.1.6 Number of Model Aircraft, 5.5.1.7 Competitor and Helper, 5.5.1 GENERAL RULES

### Community 225 - "FlightResultState"
Cohesion: 0.50
Nodes (4): FlightResultState, NoResult, Pending, Valid

### Community 226 - "Plan — Per-round parameter bindings"
Cohesion: 0.25
Nodes (7): Before starting, Plan — Per-round parameter bindings, Shape, as far as the prior thread's design settled it, The freeze rule — decided, What, Why it matters, Work items — as built

### Community 227 - "Remove `Flight.LaunchAt`"
Cohesion: 0.25
Nodes (7): Before starting, Blast radius, Remove `Flight.LaunchAt`, What, What was done, What was left alone, Why it matters

### Community 228 - "Precision & storage"
Cohesion: 0.25
Nodes (8): 1. `RoundNumber(Nbr As Double, Decs As Integer) As Double` — `GlobalFunctions_MOD.vb:3116-3134`, 2. `TruncateNumber(Nbr As Double, Decs As Integer) As Double` — `GlobalFunctions_MOD.vb:3155-3176`, 3. `Decs` range, 4. Stage-by-stage storage map (acceptance gate), 5. Config plumbing, 6. Comparator recommendation, Precision & storage, Unresolved

### Community 229 - "Plan"
Cohesion: 0.25
Nodes (8): Execution waves for sub-agents, Plan, WI-1 — RawScore composition, per task family, WI-2 — NormalisedScore: the group-score matrix, WI-3 — Precision, rounding, and storage map, WI-4 — Drop-worst: activation schedule and algorithm, WI-5 — Final ranking, tie-breaks, percent, fly-offs, WI-6 — Reconciliation gate and consolidation

### Community 230 - "Soarscore.Architecture.Tests.csproj"
Cohesion: 0.25
Nodes (7): TngTech.ArchUnitNET.xUnitV3, $(SoarscoreTargetFramework), AwesomeAssertions, Microsoft.NET.Test.Sdk, xunit.runner.visualstudio, xunit.v3, Microsoft.NET.Sdk

### Community 231 - ".ScoreCompetition"
Cohesion: 0.21
Nodes (15): ReflightRuling, At, By, CompetitorRef, Reason, Selection, TaskRound, TaskRoundCoordinate (+7 more)

### Community 232 - "Soarscore.Application.Tests.csproj"
Cohesion: 0.25
Nodes (7): $(SoarscoreTargetFramework), AwesomeAssertions, CsCheck, Microsoft.NET.Test.Sdk, xunit.runner.visualstudio, xunit.v3, Microsoft.NET.Sdk

### Community 233 - "ResultTests"
Cohesion: 0.33
Nodes (3): Fact, InvalidOperationException, ResultTests

### Community 234 - "AdditionalFullRound"
Cohesion: 0.44
Nodes (4): AdditionalFullRound, Fact, ImmutableArray, RankingEngineTieBreakOutcomeTests

### Community 235 - "Soarscore.Domain.Tests.csproj"
Cohesion: 0.25
Nodes (7): $(SoarscoreTargetFramework), AwesomeAssertions, CsCheck, Microsoft.NET.Test.Sdk, xunit.runner.visualstudio, xunit.v3, Microsoft.NET.Sdk

### Community 236 - "RC Soaring — Aggregate Boundaries"
Cohesion: 0.25
Nodes (8): 1. CompetitionClass — the rulebook library, 2. Person — a registered person, 3. Competition — the event structure, field and schedule, 4. Entry — the live flying record, 5. PilotGroup — an organiser's working set, RC Soaring — Aggregate Boundaries, Scoring is cross-aggregate (not a root), Why there are five roots, not four

### Community 237 - "corpus.py"
Cohesion: 0.12
Nodes (34): build_mini_tree(), drawn_rounds(), fail(), generated_texts(), load_json(), main(), measure_fixture(), measure_pair_ledger() (+26 more)

### Community 238 - ".LoadAsync"
Cohesion: 0.23
Nodes (9): CancellationToken, Task, DirectoryNotFoundException, Fact, InlineData, InvalidOperationException, Task, Theory (+1 more)

### Community 239 - ".Select"
Cohesion: 0.13
Nodes (14): CountsFor, Role, ReflightSelection, BetterOf, NotPermitted, Replacement, IReadOnlyList, Result (+6 more)

### Community 240 - ".BuildDrawnCompetition"
Cohesion: 0.19
Nodes (7): Competitors, DateTimeOffset, Fact, ImmutableArray, InlineData, Theory, AppendReflightGroupDecideTests

### Community 241 - "f5j-christchurch-2019/ladder.py"
Cohesion: 0.38
Nodes (6): get_time_in_seconds(), load(), main(), GlobalFunctions_MOD.vb:3116-3134 RoundNumber, VB Int floors toward -inf., Scoring_MOD.vb:626-631 GetTimeInSeconds, Fix() truncates toward zero., round_number()

### Community 242 - "C.20 COMPLAINTS AND PROTESTS"
Cohesion: 0.29
Nodes (7): C.20.1.1 Complaints prior to an event, C.20.1.2 Complaints during an event, C.20.1 Complaints, C.20.2 Protests, C.20.3 Time limit for lodging protests, C.20.4 Appeals, C.20 COMPLAINTS AND PROTESTS

### Community 243 - "PhaseDrawPropertyTests"
Cohesion: 0.22
Nodes (9): MinPerTaskRound, Dictionary, Fact, Field, Gen, IEnumerable, ImmutableArray, MinPerGroup (+1 more)

### Community 244 - "ContactDetails"
Cohesion: 0.07
Nodes (37): Round2GroupRef, CancellationToken, IClock, IEventStore, Task, AppendReflightGroupHandler, CancellationToken, IClock (+29 more)

### Community 245 - "5.5.2 CONTEST RULES"
Cohesion: 0.29
Nodes (7): 5.5.2.1 Definition of an Official Flight, 5.5.2.2 Cancelling of a Flight and Disqualification, 5.5.2.3 Organisation of the Contest, 5.5.2.4 Organisation of Starts, 5.5.2.5 Processing of Energy Limiters, 5.5.2.6 Judging, 5.5.2 CONTEST RULES

### Community 246 - "HttpRequestMessage"
Cohesion: 0.20
Nodes (12): DbPath, Factory, HttpRequestMessage, Key, ApiAsm, Fact, IWebHostBuilder, Task (+4 more)

### Community 247 - "Normalisation"
Cohesion: 0.29
Nodes (7): Decision matrix — `GroupScoreOption` × task family × `varFltDednIdx`, Names and configuration plumbing, Normalisation, Re-run paths (who recomputes normalised scores), Shape of `Update_GroupScores` (`Scoring_MOD.vb:247-486`), Unresolved, Validation gate — sample comp reproduced from the matrix

### Community 248 - "Soarscore.Api.csproj"
Cohesion: 0.29
Nodes (6): Microsoft.AspNetCore.Authentication.JwtBearer, Microsoft.AspNetCore.OpenApi, Swashbuckle.AspNetCore.SwaggerUI, Microsoft.NET.Sdk.Web, $(SoarscoreTargetFramework), Microsoft.IdentityModel.JsonWebTokens

### Community 249 - "Soarscore.Infrastructure.csproj"
Cohesion: 0.29
Nodes (6): Microsoft.Data.Sqlite, Npgsql, $(SoarscoreTargetFramework), Fisher, Marten, Microsoft.NET.Sdk

### Community 250 - "PerTaskGroupSizesDecideTests"
Cohesion: 0.20
Nodes (8): C, DateTimeOffset, Fact, Field, Gen, ImmutableArray, Rounds, PerTaskGroupSizesDecideTests

### Community 251 - "CompetitorId"
Cohesion: 0.08
Nodes (29): BigSecond, MaxPairwise, MaxRoundViolations, PairCount, Remaining, CompetitorId, Dictionary, HashSet (+21 more)

### Community 252 - "CapturePolicyState"
Cohesion: 0.10
Nodes (20): IDictionary, HttpResponseMessage, List, Task, Then, When, TaskRoundEntriesAccessSteps, CompetitionId (+12 more)

### Community 253 - "Story — Permitted scopes on PenaltyDefinition (adoption-time scope hardening)"
Cohesion: 0.11
Nodes (17): Before starting, D-1 — Field shape: `PenaltyScope[]?`, exactly as approved, D-2 — Check placement and precedence: scope refusal outranks payload completeness, D-3 — Adoption check 20 rejects only the empty list; no effect×scope cross-check, D-4 — Read path untouched; engine, views, handlers: zero edits, D-5 — Seeds and fixtures untouched, Design decisions (settled here, cited from code), Out of scope (+9 more)

### Community 254 - "Story — Teams grain in the parallel-run comparison"
Cohesion: 0.10
Nodes (20): Acceptance criteria, Before starting, Completion (2026-10-03), Current delivery contract, Implementation outline, Plan, Prior detailed proposal (2026-09-13; revalidate against the contract above), Requirements and verification (+12 more)

### Community 255 - "AssigningSpotsSteps"
Cohesion: 0.14
Nodes (13): EntryId, HttpClient, HttpResponseMessage, IReadOnlyList, List, Task, AssigningSpotsSteps, Client (+5 more)

### Community 256 - "Story — Ranking's secondary key: RawScore tie-break"
Cohesion: 0.13
Nodes (14): As built (2026-08-29), Decisions (settled during planning 2026-08-28; D1 gets Pete's sign-off at WI-0), Engine design (the entire `src/` change), Known traps (pre-answered — do not reopen inside this story), Out of scope (restated for sign-off), Story invariant for sign-off, Story — Ranking's secondary key: RawScore tie-break, What (+6 more)

### Community 257 - "Story — F5J Christchurch parallel-run witness (the guaranteed divergence)"
Cohesion: 0.11
Nodes (18): Before starting, Blocker (2026-09-10 — parks the story; WI-3 measured-first run), Cross-story contract — `kanban/in-progress/tape-points-landing-seeds.md`, Plan, Scope guards and standing constraints, Settled decisions (2026-09-07, Pete; decision 2 rewritten 2026-09-08), Story — F5J Christchurch parallel-run witness (the guaranteed divergence), Testing approach (+10 more)

### Community 258 - "Story — GliderScore webmine tool (read-only online comp acquisition)"
Cohesion: 0.20
Nodes (9): As built (2026-08-27), Before starting, Confidentiality, Open questions carried forward, Plan, Story — GliderScore webmine tool (read-only online comp acquisition), Validation of the mining approach (source cross-reference, 2026-08-26), What (+1 more)

### Community 259 - "C# Refactoring (behavior-preserving)"
Cohesion: 0.11
Nodes (16): C# refactoring operation catalog (detail), Contents, "Modernize" is defined by the repo's analyzer config, not personal taste, Operation catalog, C# Refactoring (behavior-preserving), Consolidate toward the existing source of truth, Cross-boundary hazards (only when it touches a boundary), Decisions that change the edit (+8 more)

### Community 260 - "GroupSpotsPropertyTests"
Cohesion: 0.13
Nodes (16): OpKind, Ops, SpotBase, DateTimeOffset, Fact, FieldSize, Gen, Group (+8 more)

### Community 261 - "LayerRuleTests"
Cohesion: 0.47
Nodes (3): Architecture, Fact, LayerRuleTests

### Community 262 - "LADR-0003 — Library choices"
Cohesion: 0.33
Nodes (5): Choices, Closed — `System.Text.Json` and the class-definition hierarchy, Deliberately not used, LADR-0003 — Library choices, Open

### Community 263 - "Story — Close the scoring engine and steel-thread test coverage gaps"
Cohesion: 0.14
Nodes (13): Acceptance criteria, Architect, Audit (2026-10-28, master 606165c), Before starting, Decisions (owner, 2026-10-27), Owner decisions (2026-10-28), Problems for the owner, Product Owner (+5 more)

### Community 264 - "NZ Class H — Thermal 2 Metre"
Cohesion: 0.13
Nodes (16): 1. The format — one contest window, five self-scheduled flights, 2. The model and launching, 3. Data the timer collects, 4. Scoring per flight (`NZ.5.5(e)`), 5. Score (`NZ.5.5(e)(iv)`), 6. Rounds, 7. Re-flights, 8. What is not stated (+8 more)

### Community 265 - "fetch_comp.py"
Cohesion: 0.31
Nodes (9): _emitter(), _excerpt(), fetch_competition(), main(), _perform_fetch(), _ProtocolAbort, Exception, Run the four-step sequence plus WI-4 conversion for one CompID. Returns the… (+1 more)

### Community 266 - "C.19.1 Penalties imposed by the Contest Director"
Cohesion: 0.33
Nodes (6): C.19.1.1 Range of penalties imposed by the Contest Director with the consent of the FAI Jury, C.19.1.2 Information and publication, C.19.1 Penalties imposed by the Contest Director, C.19.2.1 Types of penalties imposed by CIAM Bureau, C.19.2 Penalties imposed by CIAM Bureau, C.19 PENALTIES

### Community 267 - "C.7 CONTEST OFFICIALS"
Cohesion: 0.33
Nodes (6): C.7.1 FAI Jury, C.7.2 FAI Jury at World and Continental Championships & WAG, C.7.3 FAI Jury at Open International, C.7.4 World Cup Board, C.7.5 Contest officials, C.7 CONTEST OFFICIALS

### Community 268 - ".BuildDrawnCompetition"
Cohesion: 0.19
Nodes (9): Competitors, DateTimeOffset, Fact, IEnumerable, ImmutableArray, InlineData, IReadOnlyList, Theory (+1 more)

### Community 269 - "ComposedReadingScale"
Cohesion: 0.32
Nodes (6): ImmutableArray, Result, ComposedReadingScale, Awards, ReadingAward, TapeComposition

### Community 270 - "Story — Coverage: normalisation is per group, not per round"
Cohesion: 0.33
Nodes (5): As built — notes, Deferred, Story — Coverage: normalisation is per group, not per round, What, Why it mattered

### Community 271 - ".PostAsync"
Cohesion: 0.16
Nodes (7): CompetitionId, EntryId, Given, Task, CapturePolicySteps, Pete, Guid

### Community 272 - "MSBuild anti-pattern catalog"
Cohesion: 0.12
Nodes (16): AP-01: Exec for operations with built-in tasks, AP-02: Unquoted string comparisons, AP-03: Hardcoded absolute paths, AP-04: Restating SDK defaults, AP-05: Redundant file lists in SDK-style projects, AP-06: Package DLL HintPaths instead of package references, AP-07: Build-only packages exposed to consumers, AP-08: Copy-pasted shared properties (+8 more)

### Community 273 - "Story - The landing tape as a declared reading scale"
Cohesion: 0.09
Nodes (22): Code anchors (re-verify before implementation), Cross-story contract, Field evidence for decision 8 (2026-09-10, from the f3j-international parallel run), Implementation boundaries, Jerilderie evidence retained from the first plan, New domain concept - approved in principle, wording for review, Owner decisions (2026-09-08, superseding the earlier set), Owner follow-ups (2026-09-09, on branch `docs/tape-reading-scale-wording`) (+14 more)

### Community 274 - "JasperFxEventStore"
Cohesion: 0.16
Nodes (12): CancellationToken, Exception, Guid, IDocumentReadOperations, IDocumentSessionFactory, IDocumentSessionOperations, IEvent, IEventStoreOperations (+4 more)

### Community 275 - "ICurrentUser"
Cohesion: 0.05
Nodes (54): Handler, SpyRegisterPersonHandler, RequestCaller, User, CancellationToken, IServiceProvider, Task, AuthorizationPipeline (+46 more)

### Community 276 - "AuthAcceptanceFixture"
Cohesion: 0.12
Nodes (16): Program, AfterTestRun, ApiAsm, Dictionary, HttpClient, IReadOnlyList, IWebHostBuilder, PostgreSqlContainer (+8 more)

### Community 277 - "Work items"
Cohesion: 0.10
Nodes (19): Decisions settled during planning (2026-08-31, owner-confirmed), Execution plan — how an agent with sub-agents runs this, Findings from reading the tree (verified 2026-08-31), Out of scope (deferrals restated, untouched), Plan, Rules check (fai-rules, 2026-08-31), Story — Lane/spot assignment for drawn groups, What (+11 more)

### Community 278 - "PrescribeDrawPropertyTests"
Cohesion: 0.17
Nodes (14): Mutation, DateTimeOffset, Fact, IReadOnlyList, Rounds, Mutation, DeleteMember, DuplicateMember (+6 more)

### Community 279 - "AdoptedRules"
Cohesion: 0.08
Nodes (22): AdoptedRules, AdoptedAt, Definition, SourceClassId, SourceVersion, GroupRef, DateTimeOffset, Fact (+14 more)

### Community 280 - "F3B.1 GENERAL RULES"
Cohesion: 0.17
Nodes (12): F3B.1.10 Safety Rules, F3B.1.11 Weather Conditions / Interruptions, F3B.1.1 Definition of a Radio-Controlled Glider, F3B.1.2 Prefabrication of F3B Model Aircraft, F3B.1.3 Characteristics of Radio-Controlled Gliders F3B, F3B.1.4 Competitors and Helpers, F3B.1.5 Definition of an Attempt, F3B.1.6 Definition of the Official Flight (+4 more)

### Community 281 - "reflight-aggregate-destination.md"
Cohesion: 0.09
Nodes (22): As built (2026-08-28), Before starting — all settled, Decisions settled during planning (owner, 2026-08-28 — do not relitigate), Dispatch model, Doc amendments (approved 2026-08-28 — apply verbatim in WI-5), Execution plan, Known traps (pre-answered), Out of scope — deliberately (+14 more)

### Community 282 - "ProtectScoringTeamCommandHandlerTests"
Cohesion: 0.23
Nodes (12): CancellationToken, DateTimeOffset, ExpectedVersion, Fact, FakeEventStore, Guid, IReadOnlyList, RecordedEvent (+4 more)

### Community 283 - "webmine/ — GliderScore online competition acquisition (read-only)"
Cohesion: 0.25
Nodes (7): Etiquette and volumes, Layout, Permission state, Pipeline position, Usage, webmine/ — GliderScore online competition acquisition (read-only), Wire-format facts worth remembering (cited, not re-derived)

### Community 284 - ".LoadCurrentAsync"
Cohesion: 0.22
Nodes (12): IJasperFxProjection, CancellationToken, Guid, IDocumentOperations, IDocumentSession, IEvent, IReadOnlyList, Task (+4 more)

### Community 285 - "PenaltiesPerAttemptSteps"
Cohesion: 0.10
Nodes (14): CompetitionId, Dictionary, EntryId, GeneratedRegex, Given, HttpClient, HttpResponseMessage, ImmutableArray (+6 more)

### Community 286 - "Plan"
Cohesion: 0.14
Nodes (13): Before starting, Gate inventory (verified against the tree 2026-09-10; cite before relying), Plan, SHOULD-vs-shall classification (via the `fai-rules` skill; verbatim verbs), Story stub — SHOULD-level minima warn, don't refuse, Warning-carriage design (recommended; alternatives rejected below), What, Why it matters (+5 more)

### Community 287 - ".Rank"
Cohesion: 0.27
Nodes (6): BestDroppedScore, ImmutableArray, TieBreakContext, Display, Fact, RankingEngineTests

### Community 288 - "Story — Resolve GliderScore scoring arithmetic from source"
Cohesion: 0.40
Nodes (4): Before starting, Story — Resolve GliderScore scoring arithmetic from source, What, Why it matters

### Community 289 - "Findings"
Cohesion: 0.40
Nodes (5): Divergences from FAI/NZ rules, Findings, Formula narrative (consolidated), Handoff notes, Reconciliation result

### Community 290 - ".LoadAsync"
Cohesion: 0.07
Nodes (44): PersonId, ISelfPersonCommand, PersonRef, CancellationToken, IClock, IEventStore, PersonId, Task (+36 more)

### Community 291 - "Work items"
Cohesion: 0.09
Nodes (22): Authentication & authorisation, Before starting, Cross-checks (house-keeping rule 2), Design decisions (D1–D12), Glossary-and-diagram-amendments (proposed text for WI-1 approval), Per-command policy table, Plan, Shape of the change (+14 more)

### Community 292 - "Story — NZ F3K NDC seed class"
Cohesion: 0.22
Nodes (8): Before starting (residual items for the builder), Build plan (WI-1 .. WI-4), Completion note (2026-08-30), Rulebook findings (verified against the corpus this session), Rulings (2026-08-30 — Pete; these supersede the story's earlier, Story — NZ F3K NDC seed class, What, Why it matters

### Community 293 - ".BuildCompetition"
Cohesion: 0.18
Nodes (14): RoundOrdinal, TaskCode, Competitors, DateTimeOffset, Dictionary, Fact, GroupByRound, ImmutableArray (+6 more)

### Community 294 - "f5j-nz-south-island/ladder.py"
Cohesion: 0.27
Nodes (11): build_notes(), decode_packed_mmss(), frac(), half_up(), height_penalty(), load(), main(), problems() (+3 more)

### Community 295 - "extract-mssql.py"
Cohesion: 0.06
Nodes (54): Decimal, encode(), extract_table(), _install_tolerant_parser_patch(), load_recovered_texts(), main(), merge_recovered_texts(), apply_redaction() (+46 more)

### Community 296 - "GliderScore fixture corpus index"
Cohesion: 0.29
Nodes (6): Column migration (GS 04 Step 5), Competitions, Complete-result oracle coverage (GS 02, 2026-10-01), Diversity wanted, GliderScore fixture corpus index, Standing skip reasons

### Community 297 - "SigningInSteps"
Cohesion: 0.16
Nodes (12): LinkSignInView, PersonIdView, Given, Guid, HttpResponseMessage, PersonId, Task, Then (+4 more)

### Community 298 - ".SeedFinalisableTeamCompetition"
Cohesion: 0.09
Nodes (21): CancellationToken, IEventStore, Task, Version, EntryLoader, CancellationToken, Entry, IEventStore (+13 more)

### Community 299 - "Seed classes — the authoring source"
Cohesion: 0.33
Nodes (5): Checking for drift, How the notation maps, Running it, Seed classes — the authoring source, Status of the transcription

### Community 300 - ".Compose"
Cohesion: 0.22
Nodes (5): Lookup, Fact, IReadOnlyList, TapeCompositionTests, Unit

### Community 301 - ".Compare"
Cohesion: 0.24
Nodes (8): Dictionary, Fact, IEnumerable, InlineData, IReadOnlyList, List, Theory, SnapshotResultParityTests

### Community 302 - "C.10 NUMBER OF MODELS ELIGIBLE FOR ENTRY"
Cohesion: 0.50
Nodes (4): C.10.1 Class F - Model aircraft, C.10.2 Class S - Space models, C.10.3 General requirements, C.10 NUMBER OF MODELS ELIGIBLE FOR ENTRY

### Community 303 - "C.15.6 Classification"
Cohesion: 0.50
Nodes (4): C.15.6.1 Individual classification, C.15.6.2 National team classification, C.15.6.3 Overall classification in multiple contest categories, C.15.6 Classification

### Community 304 - "Plan"
Cohesion: 0.13
Nodes (14): Plan, Settled decisions (2026-09-06, Pete), Story — Metric absence semantics (assumed values + pending results), The general rule: tolerance to missing/incomplete data, Verification, What, Why it matters, WI-1 — Model + engine (`src/Soarscore.Domain`) (+6 more)

### Community 305 - "GET /competition-event-log — read the event log for a competition"
Cohesion: 0.15
Nodes (12): Before starting, Built as (2026-09-11), Cross-references, GET /competition-event-log — read the event log for a competition, Plan, Status, What, Why it matters (+4 more)

### Community 306 - "MultiTaskDrawEventStoreTests"
Cohesion: 0.26
Nodes (8): CancellationToken, Fact, IReadOnlyList, List, Round, Task, MultiTaskDrawEventStoreTests, Ct

### Community 307 - "Story — Seed-definition parallel run (corpus fixtures under the seed classes)"
Cohesion: 0.13
Nodes (14): As built (2026-09-06), Before starting (standing constraints), Plan, Property-based testing assessment, Settled decisions (2026-09-06, Pete), Story — Seed-definition parallel run (corpus fixtures under the seed classes), The load-bearing mechanism: seed metrics the foil never recorded, What (+6 more)

### Community 308 - "5.5.11.1 General Rules"
Cohesion: 0.50
Nodes (4): 5.5.11.1.1 Definition of a Radio Controlled Glider with Electric Motor, 5.5.11.1.2 Prefabrication of the Model Aircraft, 5.5.11.1.3 Characteristics of Radio Controlled Gliders with electric motor and altimeter/motor run, 5.5.11.1 General Rules

### Community 310 - "Story — Tape-measure scale: a generic distance-marked instrument so every contest declares how landing was measured"
Cohesion: 0.33
Nodes (5): Before starting, Plan sketch (grows here), Story — Tape-measure scale: a generic distance-marked instrument so every contest declares how landing was measured, What, Why it matters

### Community 311 - "AuthSettings"
Cohesion: 0.10
Nodes (22): IConfiguration, IReadOnlyList, List, AuthMode, Mock, None, Oidc, AuthSettings (+14 more)

### Community 313 - "PrescribeDrawEventStoreTests"
Cohesion: 0.38
Nodes (6): CancellationToken, Fact, IReadOnlyList, Task, PrescribeDrawEventStoreTests, Ct

### Community 317 - "PilotGroupSummaryDocument"
Cohesion: 0.20
Nodes (12): CancellationToken, Guid, IDocumentOperations, IDocumentSession, IEvent, IReadOnlyList, List, Task (+4 more)

### Community 318 - "RecordingAGliderscoreFixtureSteps"
Cohesion: 0.13
Nodes (17): EnteredRow, CompetitionId, Dictionary, EntryId, GeneratedRegex, Given, GroupNo, HashSet (+9 more)

### Community 319 - ".AppendScenarioAsync"
Cohesion: 0.10
Nodes (33): Alice, Bob, EntryOne, EntryTwo, First, Second, CancellationToken, IEventStore (+25 more)

### Community 320 - "CompetitionId"
Cohesion: 0.03
Nodes (124): ClassCorpusSeederHost, ConfigurationManager, ICommand, ICommandHandler, IHttpMaxRequestBodySizeFeature, IParsable, WebApplication, CommandEndpoints (+116 more)

### Community 321 - "TieBreakDirective"
Cohesion: 0.12
Nodes (21): ClassificationRounds, EqualPlaces, QualifyingPosition, SourcePhaseOrdinal, TieBreakDirective, UndefinedRequiresRuling, List, RankingEngine (+13 more)

### Community 323 - "PublishedClassDefinition"
Cohesion: 0.14
Nodes (12): CancellationToken, IEventStore, Task, ClassDefinitionLoader, DateTimeOffset, Guid, PublishedClassDefinition, ContentHash (+4 more)

### Community 324 - "Story — f3j-international parallel-run re-triage"
Cohesion: 0.14
Nodes (13): Before starting, Plan, Scope guards and standing constraints, Settled decisions (2026-09-10, proposed — owner may veto any before WI-1), Story — f3j-international parallel-run re-triage, Testing approach, Verified ground truth (2026-09-10, planning simulation — re-verify counts at curation), What (+5 more)

### Community 325 - "NZ Soaring — Generally Applicable Rules"
Cohesion: 0.25
Nodes (8): 1. Scope and the FAI classes, 2. Official flight and repeat attempts (`NZ.3.6`, `NZ.3.7`), 3. Landing (`NZ.4.11`–`NZ.4.13`), 4. Contests (`NZ.4.14`), 5. Altitude limiters (`NZ.4.17`), 6. What this rulebook does not state, NZ Soaring — Generally Applicable Rules, Source references

### Community 326 - "Story — Minimum score floor: a negative raw score records zero where the class states it"
Cohesion: 0.17
Nodes (11): Alternative homes considered and set aside, As built (2026-09-27), Before starting, Cross-reference (house rule 2), Design questions to settle, NdcScore's part once it lands, Plan, Story — Minimum score floor: a negative raw score records zero where the class states it (+3 more)

### Community 327 - "F3K.11 DEFINITIONS OF TASKS"
Cohesion: 0.13
Nodes (15): F3K.11.10 Task J (Three last flights), F3K.11.11 Task K (Increasing time by 30 seconds, “Big Ladder”), F3K.11.12 Task L (One flight), F3K.11.13 Fly-off Task M (Increasing time by 2 minutes “Huge Ladder”), F3K.11.14 Task N (Best flight), F3K.11.1 Task A (Last flight), F3K.11.2 Task B (Next to last and last flight), F3K.11.3 Task C (All up, last down) (+7 more)

### Community 328 - "CorpusCoverageTests"
Cohesion: 0.24
Nodes (7): Seed, Slug, Fact, GeneratedRegex, HashSet, Regex, CorpusCoverageTests

### Community 330 - "TapeView"
Cohesion: 0.20
Nodes (13): CancellationToken, Task, GetTape, GetTapeHandler, IReadOnlyList, ITapeCatalogue, All, TapeCatalogue (+5 more)

### Community 331 - "Story — Turn-around cap and window-sum plausibility warnings (field readout)"
Cohesion: 0.13
Nodes (14): Alternative homes considered and set aside, Before starting, Cross-reference (house rule 2), NdcScore's part once it lands, Plan, Story — Turn-around cap and window-sum plausibility warnings (field readout), Verified facts (traced 2026-09-30), What (+6 more)

### Community 332 - "Story — Signed-width piecewise bands (the FAI F5K below-NLH bonus)"
Cohesion: 0.29
Nodes (6): Blast-radius audit (all 12 `T.Piecewise` call sites), Completion note (2026-09-04), Plan, Story — Signed-width piecewise bands (the FAI F5K below-NLH bonus), What, Why it matters

### Community 333 - ".New"
Cohesion: 0.06
Nodes (37): Drawn, MultiTeamScenario, Scenario, ProtectionGroupDefined, ProtectionGroupMemberAdded, Guid, IFormatProvider, ScoringTeamId (+29 more)

### Community 334 - "OidcUserInfoProvider"
Cohesion: 0.20
Nodes (8): Soarscore.Infrastructure.Auth, CallerAccessToken, Token, CancellationToken, HttpClient, Task, OidcUserInfoOptions, OidcUserInfoProvider

### Community 335 - "Story — webmine agent-skill wrapper"
Cohesion: 0.40
Nodes (4): Before starting, Story — webmine agent-skill wrapper, What, Why it matters

### Community 336 - "NZMAA Flying Rules, Section 5: Soaring — October 2024 Rev 3.0 (extracted source text)"
Cohesion: 0.29
Nodes (7): 2.1 F3F – RC Slope Soaring Gliders, 2.2 F3K – RC Hand Launch Gliders, 2.3 FAI F3K NDC Tasks, 2.4 F5J – RC Electric powered Thermal Duration Gliders, 2.5 F5K – RC Electric Powered Hand Launch Gliders, 2 NDC Rules for FAI Events, NZMAA Flying Rules, Section 5: Soaring — October 2024 Rev 3.0 (extracted source text)

### Community 337 - "AuthenticationEventStoreTests"
Cohesion: 0.32
Nodes (7): DateTimeOffset, Fact, PersonId, Task, AuthenticationEventStoreTests, PostgresAuthenticationEventStoreTests, SqliteAuthenticationEventStoreTests

### Community 338 - "PenaltyEnginePropertyTests"
Cohesion: 0.22
Nodes (8): PenaltyAccrual, OncePerAttempt, PerOccurrence, Count, Fact, Gen, ImmutableArray, PenaltyEnginePropertyTests

### Community 339 - "NZ Class N — ALES 123 Open (Altitude Limited Electric Soaring)"
Cohesion: 0.20
Nodes (10): 1. Pilot assignment to groups (the draw), 2. Launch (`NZ.7.5(e)`, `(g)`, `(h)`), 3. Data the timer / helper collects, 4. The task (`NZ.7.5(d)`), 5. Score (`NZ.7.5(j)`), 6. Rounds, 7. Re-flights (`NZ.7.5(i)`), 8. What is not stated (+2 more)

### Community 340 - ".SeedOpenEntryWithFlight"
Cohesion: 0.17
Nodes (14): CancellationToken, Task, CancellationToken, DateTimeOffset, ExpectedVersion, Fact, FakeEventStore, Guid (+6 more)

### Community 341 - "SystemClock"
Cohesion: 0.11
Nodes (28): CancellationToken, IEventStore, Task, GetCompetition, GetCompetitionHandler, DateTimeOffset, SystemClock, UtcNow (+20 more)

### Community 342 - ".SeedCompetition"
Cohesion: 0.22
Nodes (11): DateTimeOffset, Fact, FakeEventStore, Guid, InlineData, List, People, Store (+3 more)

### Community 343 - "GS ledger modes — strict/ledgered, per-entry disposition, corpus divergence report"
Cohesion: 0.25
Nodes (7): As built, Before starting, Decisions, GS ledger modes — strict/ledgered, per-entry disposition, corpus divergence report, Plan, What, Why it matters

### Community 344 - "CapturePolicyPolicyTests"
Cohesion: 0.17
Nodes (14): AuthzOutcome, CancellationToken, ICurrentUser, IServiceProvider, Task, CapturePolicyPolicy, DateTimeOffset, CompetitorLookup (+6 more)

### Community 345 - "NDC Scoresheet v3 cross-reference — Soarscore vs the scoring spreadsheet"
Cohesion: 0.17
Nodes (11): ALES 123 (Class N) — sheets 1 and 2 vs `SeedNzNAles123`, ALES Radian (Class P) — sheet 5 vs `SeedNzPRadian`, Cross-cutting findings, F3K (NDC) — sheet 8 vs `SeedNzF3kNdc`, F5J (NDC) — sheet 7 vs `SeedF5jNdc`, Headline finding, NDC Scoresheet v3 cross-reference — Soarscore vs the scoring spreadsheet, Per-class findings (+3 more)

### Community 346 - "SeeingWhatIsRecordedSteps"
Cohesion: 0.20
Nodes (8): CompetitionId, EntryId, Given, HttpClient, List, Task, SeeingWhatIsRecordedSteps, Client

### Community 347 - "InterpretedFlight"
Cohesion: 0.16
Nodes (12): Dictionary, ImmutableArray, IReadOnlyDictionary, FlightSelector, IReadOnlyDictionary, FlightResult, InterpretedFlight, Metrics (+4 more)

### Community 348 - "1 Soaring General Rules"
Cohesion: 0.22
Nodes (9): 1.1 Preface, 1.2 F3J – RC Thermal Gliders, 1.3 F3B – RC Multitask Gliders, 1.4 F5B – RC Electric powered Motor Gliders, 1.5 F3F – RC Slope Soaring Gliders, 1.6 F3K – RC Hand Launch Gliders, 1.7 F5J – RC Electric powered Thermal Duration Gliders, 1.8 F5K – RC Electric powered Hand Launch Gliders (+1 more)

### Community 349 - "IProjection"
Cohesion: 0.13
Nodes (16): IProjection, PersonIdentityProjection, IDocumentOperations, IDocumentSession, ClassDefinitionSummaryProjection, FisherClassDefinitionSummaryProjection, MartenClassDefinitionSummaryProjection, DocumentStore (+8 more)

### Community 350 - "Common Bottlenecks"
Cohesion: 0.14
Nodes (14): 1. ResolveAssemblyReference (RAR) Slowness, 2. Roslyn Analyzers and Source Generators, 3. Serialization Bottlenecks (Single-threaded Targets), 4. Excessive File I/O (Copy Tasks), 5. Evaluation Overhead, 6. NuGet Restore in Build, 7. Large Project Count and Graph Shape, Common Bottlenecks (+6 more)

### Community 351 - "ClassAgnosticismTests"
Cohesion: 0.27
Nodes (5): Fact, GeneratedRegex, IEnumerable, Regex, ClassAgnosticismTests

### Community 352 - "B.1.2 Classification of model aircraft"
Cohesion: 0.11
Nodes (19): B.1.1 General definition, B.1.2.1 Category F1 - Free Flight, B.1.2.2 Category F2 - Control Line Flight, B.1.2.3 Category F3 - Radio Controlled Flight, B.1.2.4 Category F4 - Scale Model Aircraft, B.1.2.5 Category F5 - Radio Control Electric Powered Aircraft, B.1.2.6 Category F7 - Radio Controlled Aerostats, B.1.2.7 Category F9 - Drone Sports (+11 more)

### Community 353 - "00-general-rules.md"
Cohesion: 0.08
Nodes (23): 1. Pilot assignment to groups (the draw), 2. Data the timer / helper collects, 3. Group score, 4. Round & final score, 5. Re-flights, F3 Soaring — Generally Applicable Rules, Source references, CIAM General Rules — 2026 Edition (extracted source text) (+15 more)

### Community 354 - "Optimizing MSBuild Incremental Builds"
Cohesion: 0.14
Nodes (14): Additional Diagnostic Techniques, Common Fixes, Common Mistakes to Avoid, Diagnosing "Why Did This Rebuild?", FileWrites and Clean Build, How MSBuild Incremental Build Works, Making Custom Targets Incremental, Optimizing MSBuild Incremental Builds (+6 more)

### Community 355 - ".ApplyAsync"
Cohesion: 0.33
Nodes (5): CancellationToken, IEvent, IReadOnlyList, PersonId, Task

### Community 356 - ".DrawnF3BRound"
Cohesion: 0.20
Nodes (10): TaskRoundState, Annulled, Complete, Drawn, InProgress, DateTimeOffset, Fact, Field (+2 more)

### Community 357 - ".All_seven_team_events_round_trip_through_the_real_store_and_replay_to_the_expected_state"
Cohesion: 0.08
Nodes (32): DeclaredTeamContributor, CompetitorRef, Placing, Score, DeclaredTeamResult, BestIndividualPlacing, Contributors, Name (+24 more)

### Community 358 - "DrawAcceptanceDecideTests"
Cohesion: 0.20
Nodes (7): CompetitorRef, DateTimeOffset, Fact, GroupRef, InlineData, Theory, DrawAcceptanceDecideTests

### Community 359 - "AnnulEntryHandler"
Cohesion: 0.16
Nodes (17): CancellationToken, IClock, IEventStore, Task, AnnulEntryHandler, CancellationToken, DateTimeOffset, ExpectedVersion (+9 more)

### Community 360 - "ClassDefinitionPublished"
Cohesion: 0.23
Nodes (9): IDomainEvent, DateTimeOffset, ClassDefinitionEvent, ClassDefinitionPublished, ClassDefinitionRetired, Fact, ClassDefinitionEventJsonTests, Fact (+1 more)

### Community 361 - "F5J — RC Electric Powered Thermal Duration Gliders"
Cohesion: 0.25
Nodes (8): 1. Pilot assignment to groups (the draw), 2. Data the timer / helper collects, 3. Group score (`5.5.11.12`), 4. Round score, 5. Final classification (`5.5.11.13`), 6. Re-flights (`5.5.11.6`), F5J — RC Electric Powered Thermal Duration Gliders, Source references

### Community 362 - "ScoringServicePropertyTests"
Cohesion: 0.13
Nodes (15): Scope, InfractionType, SubjectIndex, Competitors, DateTimeOffset, Dictionary, Entries, Fact (+7 more)

### Community 363 - "F5 Electric Soaring — Generally Applicable Rules"
Cohesion: 0.29
Nodes (7): 1. Pilot assignment to groups (the draw), 2. Data the timer / helper collects, 3. Group score, 4. Round & final score, 5. Re-flights, F5 Electric Soaring — Generally Applicable Rules, Source references

### Community 364 - ".ClassHMetrics"
Cohesion: 0.36
Nodes (5): Dictionary, Fact, InlineData, Theory, NzClassHSeedArithmeticTests

### Community 365 - "C# Expert"
Cohesion: 0.15
Nodes (12): Boundaries and Failure Handling, C# Expert, Installed but not discovered, Observable Completion Criteria, Purpose, Routing Contract, Step 1: Classify the Prompt, Step 2: Detect the Solution Type (+4 more)

### Community 366 - "RecordEntryPenaltyDecideTests"
Cohesion: 0.25
Nodes (5): Fact, Gen, ImmutableArray, Penalty, RecordEntryPenaltyDecideTests

### Community 367 - "Plan"
Cohesion: 0.15
Nodes (12): Before starting, Execution notes, Plan, Settled decisions (2026-09-07, proposed — owner may veto any before WI-1), Shared material (every WI applies it verbatim so rows are uniform), Story — Corpus-wide fixture→seed parallel-run mapping table, What, Why it matters (+4 more)

### Community 368 - ".BuildHost"
Cohesion: 0.31
Nodes (8): Catalogue, Host, Dictionary, Fact, InvalidOperationException, IServiceScopeFactory, Task, TapeCatalogueHostTests

### Community 369 - "Decision"
Cohesion: 0.13
Nodes (14): Actor attribution is deferred (D6), Auth0 is the identity provider, Auth modes and the Production guard (D8), Bootstrap of the first organiser (D3), Capture policy is competition configuration (D10), Compliance mapping, Consequences, Context (+6 more)

### Community 370 - "Story — Seed the class corpus into a deployment at startup"
Cohesion: 0.29
Nodes (6): Design notes (settled while raising), Plan (as built), Story — Seed the class corpus into a deployment at startup, Verification, What, Why it matters

### Community 371 - ".TransformAsync"
Cohesion: 0.25
Nodes (6): IOpenApiDocumentTransformer, OpenApiDocument, OpenApiDocumentTransformerContext, CancellationToken, Task, BearerSecurityScheme

### Community 372 - "TieBreakOutcome"
Cohesion: 0.22
Nodes (9): DateTimeOffset, ImmutableArray, TieBreakOutcome, At, By, Directive, PhaseOrdinal, Placings (+1 more)

### Community 373 - "Fixture → seed parallel-run mapping"
Cohesion: 0.18
Nodes (10): Citations (closed set), Closed vocabularies, Evidence bar, Fixture → seed parallel-run mapping, Fixture-to-seed coverage (generated, GS 04 Step 4), Pairs, Row schema, Runnability gates (+2 more)

### Community 374 - "Actor"
Cohesion: 0.10
Nodes (22): PersonId, Actor, Anonymous, System, ActorKind, Anonymous, Machine, Person (+14 more)

### Community 375 - "Plan"
Cohesion: 0.17
Nodes (11): Consistency findings (settled 2026-09-13, user decision), House-keeping, Plan, Story — CI authoring-drift guard for the seed corpus, What, Why it matters, WI-1 — Emitter hardening (`tools/Soarscore.SeedData/Program.cs`), WI-2 — Check the corpus in (+3 more)

### Community 376 - "Story — F5K fixture from the GliderScore server DB export"
Cohesion: 0.29
Nodes (6): As built (2026-09-04), Before starting, Plan, Story — F5K fixture from the GliderScore server DB export, What, Why it matters

### Community 377 - "AGENTS.md — Soarscore"
Cohesion: 0.20
Nodes (10): AGENTS.md — Soarscore, Core architectural law: Competition Class model vs. core system, House-keeping rules, Key constraints, Pointers, Repository map, Skills and subagents, Talking to the owner (+2 more)

### Community 378 - "NZ Class M — ALES 200 (Altitude Limited Electric Soaring)"
Cohesion: 0.18
Nodes (11): 1. Pilot assignment to groups (the draw), 2. Launch (`NZ.7.4(b)`), 3. Data the timer / helper collects, 4. The task (`NZ.7.4(b)(vi)`, `(vii)`, `(xiii)`, `(xiv)`), 5. Group score (`NZ.7.4(d)`), 6. Round and final score, 7. Re-flights (`NZ.7.4(f)(xii)`), 8. NDC format (`NZ.7.4(h)`) — a different scoring pipeline (+3 more)

### Community 379 - ".Apply"
Cohesion: 0.30
Nodes (5): PersonIdentityProjection, PersonIdentityRow, ArgumentException, Fact, PersonIdentityProjectionTests

### Community 380 - ".ActiveSlugs"
Cohesion: 0.19
Nodes (7): IndexRow, Given, IReadOnlyList, JsonSerializerOptions, List, FixtureLoader, IndexRow

### Community 381 - "Story — Establish an executable GliderScore corpus manifest"
Cohesion: 0.17
Nodes (11): Acceptance criteria, Before starting, Completion, Debt reconciliation, Implementation outline, Old-to-new field record, Proof (existing behaviour, all active modes), Story — Establish an executable GliderScore corpus manifest (+3 more)

### Community 382 - "EntryModelBasedFoldTests"
Cohesion: 0.09
Nodes (21): FlightModel, MeasurementModel, model, Fact, Gen, GenOperation, IEnumerable, List (+13 more)

### Community 383 - "MartenEventStore"
Cohesion: 0.16
Nodes (9): PostgresException, Exception, Guid, IDocumentReadOperations, IDocumentSessionOperations, IDocumentStore, IEventStoreOperations, IQueryEventStore (+1 more)

### Community 384 - "Diagnosing MSBuild Evaluation Performance"
Cohesion: 0.15
Nodes (13): Confirm the Problem Before Changing Anything, Diagnosing Evaluation Performance, Diagnosing MSBuild Evaluation Performance, Expensive Glob Patterns, Import Chain Analysis, MSBuild Evaluation Phases, Multiple Evaluations, Optimization Checklist (+5 more)

### Community 385 - "NZ Class P — ALES Radian (or similar 2 m all-foam electric glider)"
Cohesion: 0.18
Nodes (11): 1. Pilot assignment to groups (the draw) — **and the open problem**, 2. Launch (`NZ.7.7(e)(iv)`, `(vi)`, `(vii)`), 3. Data the timer / helper collects, 4. The task (`NZ.7.7(e)(iii)`), 5. Score (`NZ.7.7(e)(ix)`), 6. Rounds, 7. Re-flights (`NZ.7.7(e)(viii)`), 8. A defect in the rule text — `NZ.7.7(e)(x)` (+3 more)

### Community 386 - ".ScoreGroup"
Cohesion: 0.09
Nodes (22): Competition, TaskResolver, ImmutableArray, ImmutableDictionary, IReadOnlyDictionary, Penalty, Result, TaskRoundCoordinate (+14 more)

### Community 388 - "PersonSummary"
Cohesion: 0.07
Nodes (41): IHostedService, CancellationToken, ILogger, IServiceScopeFactory, LoggerMessage, PersonId, SuppressMessage, Task (+33 more)

### Community 389 - "SqliteFixture"
Cohesion: 0.05
Nodes (40): SqliteBindParameterEventStoreTests, SqliteCatalogueDrawEventStoreTests, SqliteClassDefinitionEventStoreTests, SqliteCompetitionEventLogEventStoreTests, SqliteCompetitorEventStoreTests, SqliteDrawAcceptanceEventStoreTests, SqliteDrawPhaseEventStoreTests, SqliteEntryCaptureEventStoreTests (+32 more)

### Community 390 - "CompetitionSummary"
Cohesion: 0.22
Nodes (15): PersonRef, CompetitionRef, DateOnly, CompetitionSummary, CancellationToken, DateOnly, IReadOnlyList, Task (+7 more)

### Community 391 - "PublishClassDefinition"
Cohesion: 0.11
Nodes (28): CancellationToken, IClock, IEventStore, Task, PublishClassDefinition, PublishClassDefinitionHandler, Guid, ClassDefinitionStreamId (+20 more)

### Community 392 - "Story stub - f3j-international-flyoff parallel-run witness"
Cohesion: 0.40
Nodes (4): Before starting, Story stub - f3j-international-flyoff parallel-run witness, What, Why it matters

### Community 393 - "Story stub - F5J non-mandated instrument disclosure"
Cohesion: 0.33
Nodes (5): Before starting, Decided (2026-09-09, interim), Story stub - F5J non-mandated instrument disclosure, What, Why it matters

### Community 394 - ".CompareAsync"
Cohesion: 0.10
Nodes (21): Compared, OracleCount, Task, Then, When, ParallelRunSteps, HashSet, HttpClient (+13 more)

### Community 395 - "5 F3K – RADIO CONTROL HAND LAUNCH GLIDERS"
Cohesion: 0.05
Nodes (38): 5 F3K – RADIO CONTROL HAND LAUNCH GLIDERS, F3K.10.1 Final score, F3K.10.2 Resolution of a tie, F3K.10.3 Fly-off, F3K.10.4 Team Classification, F3K.10 SCORING, F3K.1.1 Timekeepers, F3K.1.2 Helper (+30 more)

### Community 396 - "FakeEventStore"
Cohesion: 0.26
Nodes (10): CancellationToken, ExpectedVersion, Guid, IReadOnlyDictionary, IReadOnlyList, List, RecordedEvent, Task (+2 more)

### Community 397 - "ClassDefinitionSummary"
Cohesion: 0.20
Nodes (12): DateTimeOffset, Guid, ClassDefinitionSummary, CancellationToken, IReadOnlyList, Task, FindClassDefinitions, FindClassDefinitionsHandler (+4 more)

### Community 398 - "items"
Cohesion: 0.33
Nodes (7): items, additionalProperties, type, items, minItems, type, modes

### Community 399 - "Soarscore"
Cohesion: 0.13
Nodes (15): 1. Create — `/product-owner new <title>`, 2. Flesh out — `/product-owner refine <story>`, 3. Implement — `/start-story <story>`, 4. Sign off — `/finish-story <story>`, Also, Building and testing, Design in brief, Docker (+7 more)

### Community 400 - "F3K — RC Hand-Launch Gliders"
Cohesion: 0.18
Nodes (10): 1. Pilot assignment to groups (the draw), 2. Data the timer / helper collects, 3. Group score (`F3K.9.1`), 4. Round score, 5. Final classification (`F3K.10`), 6. Re-flights (`F3K.9.6`, `F3K.4.2`, `F3K.2.4`), F3K — RC Hand-Launch Gliders, Penalty schedule (+2 more)

### Community 401 - "Story — Extend complete result parity across the GliderScore corpus"
Cohesion: 0.20
Nodes (9): Acceptance criteria, Before starting, Boundaries and completion, Completion (2026-10-01), Implementation outline, Story — Extend complete result parity across the GliderScore corpus, Verification, What (+1 more)

### Community 402 - "Story — F5J 5.5.11.1 h) iii: start height reset to "---" zeroes the flight (droppable, local rule)"
Cohesion: 0.40
Nodes (4): Before starting, Story — F5J 5.5.11.1 h) iii: start height reset to "---" zeroes the flight (droppable, local rule), What, Why it matters

### Community 403 - "Story — F5K 5.5.10.13 ii: launch altitude not recorded ⇒ re-flight entitlement"
Cohesion: 0.40
Nodes (4): Before starting, Story — F5K 5.5.10.13 ii: launch altitude not recorded ⇒ re-flight entitlement, What, Why it matters

### Community 406 - ".CompetitionAdopting"
Cohesion: 0.27
Nodes (6): DateTimeOffset, Fact, ImmutableArray, InlineData, Theory, BackToBackWarnTests

### Community 407 - "SeedF5KNdc"
Cohesion: 0.14
Nodes (11): ImmutableArray, SeedF5KNdc, Catalogue, Definition, FlightMetrics, FlightValidWhen, LaunchAdjustment, TaskA (+3 more)

### Community 408 - "Story — Make accepted GliderScore differences precise and executable"
Cohesion: 0.20
Nodes (9): Acceptance criteria, Before starting, Boundaries and follow-up, Completion (2026-10-01), Implementation outline, Story — Make accepted GliderScore differences precise and executable, Verification, What (+1 more)

### Community 409 - "required"
Cohesion: 0.20
Nodes (10): comparison, evidenceLinks, mode, modes, oracleRef, replay, slug, sourceRef (+2 more)

### Community 410 - "corpus-registry.schema.json"
Cohesion: 0.20
Nodes (9): entries, schemaVersion, additionalProperties, description, $id, required, $schema, title (+1 more)

### Community 411 - "Story — Competition-grain score floor (5.5.11.12 n), and the FAI-class floor audit"
Cohesion: 0.15
Nodes (12): Alternative homes considered and set aside, As built, Before starting, Cross-reference (house rule 2), Design questions to settle, NdcScore's part once it lands, Owner rework note (2026-09-30, after the As-built below), Plan (+4 more)

### Community 412 - "Story — Multi-task round draws (F3B), engine pair for SoarscoreUI `ss_multi-task-round-draws`"
Cohesion: 0.14
Nodes (13): Acceptance, Alternatives considered and set aside, Before starting, Cross-reference (house rule 2), Deviations and decisions made during implementation, Follow-up (not this story), Implementation record (2026-10-09), Plan (+5 more)

### Community 413 - "CapturePolicyConfigured"
Cohesion: 0.12
Nodes (14): Action, CompetitionProjection, CapturePolicyConfigured, Fact, CompetitionProjectionTests, DateTimeOffset, Fact, InlineData (+6 more)

### Community 414 - ".New"
Cohesion: 0.05
Nodes (58): EventKind, FieldOp, phaseCount, roundsPerPhase, Competition, DateOnly, Group, CompetitionCreated (+50 more)

### Community 415 - "TapeDocument"
Cohesion: 0.16
Nodes (10): ImmutableArray, JsonSerializerOptions, TapeDocument, Marks, Name, OffTapeReading, Unit, TapeIngestion (+2 more)

### Community 416 - "Story — CORS for the NdcScore companion SPA"
Cohesion: 0.29
Nodes (6): Before starting, Plan — as built, Story — CORS for the NdcScore companion SPA, Verification, What, Why it matters

### Community 417 - "Story — Close the protect-scoring-team test coverage gaps"
Cohesion: 0.09
Nodes (21): Acceptance criteria, Architect verdict, Audit, Before starting, Contract, Corrections applied to the plan (mechanical, no owner decision), Cross-reference check (house rule 2), Decisions (+13 more)

### Community 418 - "F5JSeed75MGateTests"
Cohesion: 0.35
Nodes (5): Dictionary, Fact, InlineData, Theory, F5JSeed75MGateTests

### Community 419 - "Story — Close the authentication and authorisation test coverage gaps"
Cohesion: 0.11
Nodes (17): Acceptance Criteria, Before starting (updated), Cross-checks (house-keeping rule 2), D1 — Item 4 (provider case normalisation) is fixed **in this story** as a `src/` change, D2 — The inert top-level `"Auth"` block in `appsettings.json` is **deleted**, D3 — Test-first is **yes** for all items, D4 — The `Parallelism.cs` assembly-wide serialisation is **replaced with per-collection serialisation**, Decisions (owner, 2026-10-27) (+9 more)

### Community 420 - "Round"
Cohesion: 0.13
Nodes (14): ImmutableArray, ImmutableDictionary, PairwiseCoOccurrence, PairwiseCoOccurrenceEntry, Round, IsCompleteOrAnnulled, IsFullyFlown, Ordinal (+6 more)

### Community 421 - "RoundingMode"
Cohesion: 0.29
Nodes (5): RoundingMode, Ceiling, HalfUp, Truncate, Metric

### Community 422 - ".AddSoarscoreInfrastructure"
Cohesion: 0.13
Nodes (13): IServiceCollection, DateTimeOffset, IClock, UtcNow, IDocumentSessionFactory, DocumentEntryQuery, IConfiguration, IDocumentSessionFactory (+5 more)

### Community 423 - "Additional MSBuild anti-patterns"
Cohesion: 0.18
Nodes (11): Additional MSBuild anti-patterns, AP-16: Exec for string or path operations, AP-17: Updating an item before it exists, AP-18: Apparently redundant transitive project references, AP-19: Side effects during evaluation, AP-20: Platform-specific Exec without a platform contract, AP-21: An early property condition reads TargetFramework too soon, AP-22: Project instances with path-neutral global properties (+3 more)

### Community 424 - "Story — Make the F5K snapshot comparison complete"
Cohesion: 0.22
Nodes (8): Acceptance criteria, Before starting, Completion, Implementation outline, Story — Make the F5K snapshot comparison complete, Verification, What, Why it matters

### Community 425 - "Story — Per-term score breakdown on the wire (per-flight, generic)"
Cohesion: 0.17
Nodes (11): Acceptance, Alternative homes considered and set aside, Before starting, Cross-reference (house rule 2), Design questions — settled (owner, 2026-09-29), NdcScore's part once it lands, Plan, Story — Per-term score breakdown on the wire (per-flight, generic) (+3 more)

### Community 426 - "Story — Enforce the GliderScore corpus contract in CI"
Cohesion: 0.22
Nodes (8): Acceptance criteria, Before starting, Completion (2026-10-03), Implementation outline, Story — Enforce the GliderScore corpus contract in CI, Verification and completion, What, Why it matters

### Community 427 - "RegistryReplay"
Cohesion: 0.17
Nodes (12): RegistryEntry, RegistryMode, RegistryParallelRun, RegistryReplay, RegistryRoundBind, RegistrySlot, RegistrySyntheticSlots, List (+4 more)

### Community 428 - "CompetitionModelBasedFoldTests"
Cohesion: 0.19
Nodes (9): actual, Actual, Model, Fact, Gen, GenOperation, Actual, Value (+1 more)

### Community 429 - ".DefinitionWith"
Cohesion: 0.19
Nodes (10): DateTimeOffset, Fact, ImmutableArray, IReadOnlyList, List, Shape, BelowMinimum, Singleton (+2 more)

### Community 430 - "F3J.10 SCORING"
Cohesion: 0.17
Nodes (12): F3J.10.10 Group Winner, F3J.10.11 Corrected Score, F3J.10.1 Flight Timing, F3J.10.2 Flight Time Recording, F3J.10.3 Overflying of the Working Time, F3J.10.4 Long Overflying, F3J.10.5 Landing Evaluation, F3J.10.6 Landing distance Measuring (+4 more)

### Community 431 - "FisherEventStore"
Cohesion: 0.16
Nodes (9): SqliteException, Exception, Guid, IDocumentReadOperations, IDocumentSessionOperations, IDocumentStore, IEventStoreOperations, IQueryEventStore (+1 more)

### Community 432 - "MSBuild extension points"
Cohesion: 0.18
Nodes (11): Creating your own extension point, CustomBefore / CustomAfter hooks, Directory.Build discovery, Forwarding chain, Import gating and control properties, Import guard pattern, MSBuild extension points, NuGet package build extension layout (+3 more)

### Community 433 - ".GeneratedPair"
Cohesion: 0.29
Nodes (6): Tape, Rows, Fact, ImmutableArray, IReadOnlyList, TapeCompositionPropertyTests

### Community 434 - "AllFlights"
Cohesion: 0.28
Nodes (3): AllFlights, Fact, FlightZeroingTaskGateTests

### Community 435 - "Story — Per-task-round group sizes for multi-task draws (F3B)"
Cohesion: 0.17
Nodes (11): Command, Completion record (2026-10-09), Constraints (binding), Contract, Dependency order, GliderScore / prescribe-draw precedent (checked, not assumed), Semantics (normative), Story — Per-task-round group sizes for multi-task draws (F3B) (+3 more)

### Community 436 - "AuthPersona"
Cohesion: 0.23
Nodes (5): Task, IntegrationsSteps, AuthActors, AuthPersona, TestJwt

### Community 437 - "ExpectedVersion"
Cohesion: 0.17
Nodes (12): ExpectedVersion, Any, IsAny, IsExact, IsNoStream, NoStream, Version, Kind (+4 more)

### Community 438 - "OpenFlight"
Cohesion: 0.25
Nodes (12): CancellationToken, IClock, IEventStore, Task, OpenFlightHandler, DateTimeOffset, Fact, FakeEventStore (+4 more)

### Community 440 - "Story — Tape catalogue on the wire (seed + serve)"
Cohesion: 0.17
Nodes (11): Acceptance, Alternatives considered and set aside, Before starting, Cross-reference (house rule 2), Follow-up (not this story), Plan, Recommendation — Option A (read-only), not Option B, Story — Tape catalogue on the wire (seed + serve) (+3 more)

### Community 441 - ".Empty_body_signs_in_exactly_like_an_empty_object"
Cohesion: 0.39
Nodes (5): HttpContent, Fact, HttpResponseMessage, Task, LinkSignInEmptyBodyTests

### Community 442 - "DocumentCompetitionsQuery"
Cohesion: 0.33
Nodes (6): CancellationToken, DateOnly, IDocumentSessionFactory, IReadOnlyList, Task, DocumentCompetitionsQuery

### Community 443 - "Story — Source an FAI-conformant F3K fixture (seed-definition parallel-run witness)"
Cohesion: 0.18
Nodes (10): Acceptance criteria, Before starting, Current delivery contract, Hunt state (2026-10-03 — no suitable source acquirable in-session; pair left unrunnable), Hunt state addendum (2026-10-03 — public-artifact triage; no outreach sent, nothing committed), Original discovery and acquisition proposal (2026-08-29), Requirements and verification, Story — Source an FAI-conformant F3K fixture (seed-definition parallel-run witness) (+2 more)

### Community 444 - "ServingTheTapeCatalogueSteps"
Cohesion: 0.27
Nodes (6): Given, IReadOnlyList, Task, Then, When, ServingTheTapeCatalogueSteps

### Community 445 - "SeedingTheClassCatalogueSteps"
Cohesion: 0.36
Nodes (4): Given, IReadOnlyList, Task, SeedingTheClassCatalogueSteps

### Community 446 - "DrawPhase"
Cohesion: 0.42
Nodes (5): IReadOnlyList, DrawPhase, Fact, JsonSerializerOptions, DrawPhaseJsonTests

### Community 447 - "OpKind"
Cohesion: 0.17
Nodes (12): OpKind, AnnulRound, EmptyList, InvalidSpot, MissingMember, RepeatedCompetitor, RepeatedSpot, UnknownCompetitor (+4 more)

### Community 448 - ".Every_mapped_command_and_query_resolves_its_handler_from_DI"
Cohesion: 0.33
Nodes (5): Fact, MethodInfo, RouteEndpoint, Type, HandlerRegistrationTests

### Community 449 - "README.md"
Cohesion: 0.11
Nodes (12): NFR-1 — One centralised, flexible competition class model, NFR-2 — Additive-only extensibility for new competition types, NFR-3 — Core System Only, NFR-4 — No imposed ordering on score capture, Scope amendment (2026-09-02, owner-approved) — teams in MVP software scope, Soarscore — Non-Functional Requirements, 1. The competition spine, 2. Competition Class — structure (+4 more)

### Community 450 - "Story — Auth0 client registration automation (Management API)"
Cohesion: 0.40
Nodes (4): Before starting, Story — Auth0 client registration automation (Management API), What, Why it matters

### Community 451 - "_FormScanner"
Cohesion: 0.18
Nodes (7): HTMLParser, extract_form_fields(), _FormScanner, Parse every form field (input/textarea/select, hidden included) from html., Reused-surface wrapper (WI-4): name -> current-value for every form field., Collects form fields and selects-with-options from a WebForms page., scan_form()

### Community 452 - "Story — Invite email delivery (organiser invite → email)"
Cohesion: 0.40
Nodes (4): Before starting, Story — Invite email delivery (organiser invite → email), What, Why it matters

### Community 453 - "Story — Public read surface (per-query opt-outs from Authenticated)"
Cohesion: 0.40
Nodes (4): Before starting, Story — Public read surface (per-query opt-outs from Authenticated), What, Why it matters

### Community 454 - "Story — Scoped read policies for integrations (per-client read scoping)"
Cohesion: 0.40
Nodes (4): Before starting, Story — Scoped read policies for integrations (per-client read scoping), What, Why it matters

### Community 455 - "Story — Self-service competitor actions (self-entry, self-withdrawal)"
Cohesion: 0.40
Nodes (4): Before starting, Story — Self-service competitor actions (self-entry, self-withdrawal), What, Why it matters

### Community 456 - "Story — Token exchange federation (RFC 8693) for integrators' own IdPs"
Cohesion: 0.40
Nodes (4): Before starting, Story — Token exchange federation (RFC 8693) for integrators' own IdPs, What, Why it matters

### Community 457 - "Story — Unlink identity and account recovery"
Cohesion: 0.40
Nodes (4): Before starting, Story — Unlink identity and account recovery, What, Why it matters

### Community 458 - ".DecideForCompetitorMode"
Cohesion: 0.19
Nodes (10): CaptureMeasurement, DateTimeOffset, Dictionary, Fact, IReadOnlyList, Message, PersonId, Type (+2 more)

### Community 459 - "Story — NZ Class H seed class: Thermal 2 Metre"
Cohesion: 0.22
Nodes (8): Completion note (2026-09-27), Out of scope / follow-ups, Owner decisions (2026-09-27 — Pete; in-session Q&A), Plan, Story — NZ Class H seed class: Thermal 2 Metre, The model mapping, What, Why it matters

### Community 460 - "dotnet/skills Marketplace"
Cohesion: 0.20
Nodes (9): Codex CLI, Common Exact Skill Routes, Copilot CLI and Claude Code, Cursor, dotnet/skills Marketplace, Individual Skill Fallback, Marketplace Identity, Plugin Catalog (+1 more)

### Community 461 - "Story — Strengthen reconstructed GliderScore result oracles"
Cohesion: 0.20
Nodes (9): Acceptance criteria, Acquisition checklist, Acquisition pass 2026-10-04 (in-session, no fixture changes), Before starting, Completion, Per-report delivery, Story — Strengthen reconstructed GliderScore result oracles, What (+1 more)

### Community 462 - "comparison"
Cohesion: 0.29
Nodes (7): grains, additionalProperties, properties, required, type, comparison, grains

### Community 464 - "ApiClient"
Cohesion: 0.22
Nodes (10): Warnings, HttpClient, HttpResponseMessage, IReadOnlyList, JsonSerializerOptions, Task, Uri, Value (+2 more)

### Community 465 - "AcceptanceFixture"
Cohesion: 0.13
Nodes (15): BeforeTestRun, AfterTestRun, ApiAsm, HttpClient, IWebHostBuilder, PostgreSqlContainer, SemaphoreSlim, ServiceProvider (+7 more)

### Community 466 - "Story — New capture-policy modes: CompetitorsOnly and OwnEntryOnly"
Cohesion: 0.18
Nodes (10): Acceptance, Alternatives considered and set aside, Before starting, Decisions (settled 2026-10-08, implement as stated), Follow-up (not this story), Plan, Story — New capture-policy modes: CompetitorsOnly and OwnEntryOnly, Verified facts (traced 2026-10-07/08 at `9cab0e1`; re-verify before code) (+2 more)

### Community 467 - ".Write"
Cohesion: 0.29
Nodes (4): AfterTestRun, SuppressMessage, CorpusDivergenceReport, CorpusDivergenceReportHook

### Community 468 - "DeclaredInstrument"
Cohesion: 0.06
Nodes (38): Round, Competitor, CompetitorNumber, Id, PersonRef, RegisteredAt, WithdrawnAt, DeclaredInstrument (+30 more)

### Community 469 - "7 New Zealand Electric Classes"
Cohesion: 0.20
Nodes (10): 7.1 Class E – 7 X 7 Thermal Electric Duration, 7.2 Class E2 – Thermal Electric Duration Precision Gliders, 7.3 Speed 400 Pylon Racing – Provisional Rules, 7.4 Class M – ALES 200 (Altitude Limited Electric Soaring), 7.5 Class N – ALES Open (Altitude Limited Electric Soaring), 7.6 Class O – X5J Unlimited, 7.7 Class P – ALES Radian (or similar 2m All Foam Electric Glider), 7.8 Class Q – NZ F5K (Hand Launch Electric Glider) (+2 more)

### Community 470 - "Soarscore.Api"
Cohesion: 0.11
Nodes (14): Soarscore.Api, Soarscore.ArchitectureTests, Fact, MethodInfo, RouteEndpoint, PolicyTableTotalityTests, Fact, HttpMethodMetadata (+6 more)

### Community 471 - "schemaVersion"
Cohesion: 0.29
Nodes (7): type, properties, entries, schemaVersion, const, description, type

### Community 472 - "replay"
Cohesion: 0.29
Nodes (7): parallelRun, replay, roundParameterBinds, syntheticSlots, additionalProperties, properties, type

### Community 473 - "Story — Apply single-penalty exclusion per flight attempt, not per Entry"
Cohesion: 0.17
Nodes (11): Acceptance criteria, Before starting (kanban rule 8 — re-verify premises), Cross-reference check (house rule 2), Decisions, Gherkin scenario titles (feature file:, Invariants (named, one per line), Story — Apply single-penalty exclusion per flight attempt, not per Entry, Test plan (+3 more)

### Community 474 - "Choosing a CopyToOutputDirectory Mode"
Cohesion: 0.22
Nodes (9): Choosing a CopyToOutputDirectory Mode, Globally Softening `Always` with `$(SkipUnchangedFilesOnCopyAlways)`, How the Modes Flow Through the Build, `IfDifferent`: Copy When Different, in Either Direction, Overview, Quick Decision Guide, Verify the Choice, Version Requirement (+1 more)

### Community 475 - "F3B — RC Multi-Task Gliders"
Cohesion: 0.22
Nodes (9): 1. Pilot assignment to groups (the draw), 2. Data the timer / helper collects, 3. Group score — three partial scores (`F3B.2.6`), 4. Round score (`F3B.2.7`), 5. Final classification (`F3B.2.8`), 6. Re-flights (`F3B.1.5`, `F3B.1.11`), F3B — RC Multi-Task Gliders, Penalty schedule (+1 more)

### Community 476 - ".LoadCurrentAsync"
Cohesion: 0.26
Nodes (10): CancellationToken, Guid, IDocumentOperations, IDocumentSession, IEvent, IReadOnlyList, Task, CompetitionSummaryProjection (+2 more)

### Community 477 - "3 General definitions"
Cohesion: 0.22
Nodes (9): 3.1 Definitions, 3.2 Characteristics, 3.3 Radio Control Transmitter, 3.4 Number of Models, Ownership and Operation, 3.5 Ballasting, 3.6 Official Flight, 3.7 Flight Annulment, 3.8 Transmitter Control (+1 more)

### Community 478 - "DrawingACatalogueChoicePhaseSteps"
Cohesion: 0.18
Nodes (12): CompetitionId, Given, HttpClient, HttpResponseMessage, List, ProblemDetails, Table, Task (+4 more)

### Community 479 - ".LoadCurrentAsync"
Cohesion: 0.26
Nodes (10): CancellationToken, Guid, IDocumentOperations, IDocumentSession, IEvent, IReadOnlyList, Task, FisherPersonSummaryProjection (+2 more)

### Community 480 - "Story — UI prerequisite: competition roster read for non-organisers"
Cohesion: 0.33
Nodes (5): Acceptance, Before starting, Story — UI prerequisite: competition roster read for non-organisers, What, Why it matters

### Community 481 - "Story — UI prerequisite: CORS origins for SoarscoreUI"
Cohesion: 0.33
Nodes (5): Acceptance, Before starting, Story — UI prerequisite: CORS origins for SoarscoreUI, What, Why it matters

### Community 482 - "Story — UI prerequisite: `POST /link-sign-in` accepts an empty body"
Cohesion: 0.33
Nodes (5): Acceptance, Before starting, Story — UI prerequisite: `POST /link-sign-in` accepts an empty body, What, Why it matters

### Community 483 - "Story — UI prerequisite: production OIDC sign-in that works with a real Auth0 tenant"
Cohesion: 0.29
Nodes (6): Acceptance, Before starting, Completion, Story — UI prerequisite: production OIDC sign-in that works with a real Auth0 tenant, What, Why it matters

### Community 484 - "Story — UI prerequisite: typed OpenAPI responses and strict numbers"
Cohesion: 0.33
Nodes (5): Acceptance, Before starting, Story — UI prerequisite: typed OpenAPI responses and strict numbers, What, Why it matters

### Community 485 - "status"
Cohesion: 0.33
Nodes (6): active, skipped, status, description, enum, type

### Community 486 - "Handover: draw group-size UX (`TargetGroupSize`)"
Cohesion: 0.22
Nodes (8): 1. What the backend now does, 2. Response contract (already in force, no change), 3. When to show the control, and with what default, 4. Codes the UI must handle, 5. Suggested UX flow (draw screen), 6. Worked examples (use as acceptance checks), 7. Pointers, Handover: draw group-size UX (`TargetGroupSize`)

### Community 487 - "Story — Replay the F5K NI fixture under the canonical seed class"
Cohesion: 0.22
Nodes (8): Acceptance criteria, Before starting, Completion (2026-10-03), Implementation outline, Story — Replay the F5K NI fixture under the canonical seed class, Verification and completion, What, Why it matters

### Community 488 - "Story — Witness exceptional F5J scoring with the South Island seed run"
Cohesion: 0.22
Nodes (8): Acceptance criteria, Before starting, Completion (2026-10-04), Implementation outline, Story — Witness exceptional F5J scoring with the South Island seed run, Verification and completion, What, Why it matters

### Community 489 - "Stub — christchurch teams method split (NbrForTeamScore≠3)"
Cohesion: 0.40
Nodes (4): Scope, Stub — christchurch teams method split (NbrForTeamScore≠3), What, Why it matters

### Community 490 - "Model"
Cohesion: 0.25
Nodes (8): CompetitorModel, List, Model, Competitors, FinalisationCount, ParameterBindingCount, PenaltyCount, RulesAmendmentCount

### Community 491 - "TapeCatalogueHost"
Cohesion: 0.32
Nodes (7): CancellationToken, IConfiguration, ILogger, IServiceScopeFactory, LoggerMessage, Task, TapeCatalogueHost

### Community 492 - "evidenceLinks"
Cohesion: 0.50
Nodes (4): description, items, type, evidenceLinks

### Community 493 - "CapturePolicyMode"
Cohesion: 0.19
Nodes (11): CapturePolicyMode, AllowList, AnyRegisteredPerson, CompetitorsOnly, OrganisersOnly, OwnEntryOnly, DateTimeOffset, Fact (+3 more)

### Community 494 - "DecideFlightModel"
Cohesion: 0.32
Nodes (7): DecideFlightModel, List, DecideFlightModel, Measurements, Sequence, DecideModel, Flights

### Community 495 - "Story — Secure automatic identity linking (email-ownership guard)"
Cohesion: 0.33
Nodes (5): Before starting, Completion note (2026-10-19) — closed stale, no code changes, Story — Secure automatic identity linking (email-ownership guard), What, Why it matters

### Community 496 - "properties"
Cohesion: 0.20
Nodes (10): properties, description, type, oracleRef, slug, sourceRef, description, type (+2 more)

### Community 497 - "Story — F3F penalty deductions can exceed the F3F.1.10 cap of 1000"
Cohesion: 0.18
Nodes (10): Acceptance criteria, Before starting (kanban rule 8 — re-verify premises), Cross-reference check (house rule 2), Decisions (owner, 2026-10-28), Owner decision on D1 (2026-10-28), Story — F3F penalty deductions can exceed the F3F.1.10 cap of 1000, Test plan, What (+2 more)

### Community 498 - "NzNdcSeedArithmeticTests"
Cohesion: 0.26
Nodes (5): Dictionary, Fact, InlineData, Theory, NzNdcSeedArithmeticTests

### Community 499 - "Developer"
Cohesion: 0.25
Nodes (7): Analyser and suppression discipline, Before you say "done", Developer, How to work, Test-first stories: the red tests are locked, Testing rules, Things analysers cannot see — check them yourself

### Community 500 - "/start-story"
Cohesion: 0.25
Nodes (7): 1. Take the story, 2. Audit — do not write code until both are clean, 3. Branch on the Test plan, 4. Contract (subagent **developer**), 5. Red (subagent **qa**, author mode), 6. Green (subagent **developer**), /start-story

### Community 501 - "4 F3J – RADIO CONTROLED THERMAL DURATION GLIDERS"
Cohesion: 0.22
Nodes (9): 4 F3J – RADIO CONTROLED THERMAL DURATION GLIDERS, F3J.12 WEATHER CONDITIONS AND INTERRUPTIONS, F3J.3.1 Rounds and Attempts, F3J.3 CONTEST FLIGHTS, F3J.4 RE-FLIGHTS, F3J.5.1 Judging, F3J.5.2 Neutralisation of a flight group, F3J.5 CANCELLATION OF A FLIGHT AND/OR DISQUALIFICATION (+1 more)

### Community 502 - "F5L — RC Electric Thermal Gliders, RES"
Cohesion: 0.25
Nodes (8): 1. Pilot assignment to groups (the draw), 2. Data the timer / helper collects, 3. Group score (`5.5.12.11`), 4. Round score, 5. Final classification (`5.5.12.12`), 6. Re-flights (`5.5.12.9`), F5L — RC Electric Thermal Gliders, RES, Source references

### Community 503 - "5 New Zealand Thermal Class Rules"
Cohesion: 0.25
Nodes (8): 5.1 Class A - 6 Minute Thermal Duration, 5.2 Class B – 10 Minute Thermal Duration, 5.3 Class C – Premier Thermal Duration, 5.4 Class D – Thermal Formula 500, 5.5 Class H – New Zealand Thermal 2 Metre Rules, 5.6 Class J – Thermal 2,4,6,8,10., 5.7 Class K – Thermal R.E.S (Rudder, Elevator, Spoiler), 5 New Zealand Thermal Class Rules

### Community 504 - "MetricAbsenceSemanticsPropertyTests"
Cohesion: 0.19
Nodes (8): Class, Task, Fact, Gen, Metric, Value, AbsenceShape, MetricAbsenceSemanticsPropertyTests

### Community 505 - ".Every_event_on_the_wire_carries_a_utc_recordedAt"
Cohesion: 0.25
Nodes (7): CompetitionId, Fact, InlineData, Task, Theory, CompetitionEventLogRecordedAtTests, Pete

### Community 506 - "Story — Widen the audit endpoint to person and class streams"
Cohesion: 0.33
Nodes (5): Before starting, Outcome (2026-10-21), Story — Widen the audit endpoint to person and class streams, What, Why it matters

### Community 507 - "F3J.8 LAUNCHING"
Cohesion: 0.25
Nodes (8): F3J.8.1 Start Direction, F3J.8.2 Launching, F3J.8.3 Launching Procedure, F3J.8.4 Launching Area, F3J.8.5 Launching Device, F3J.8.6 Early Start, F3J.8.7 Towlines, F3J.8 LAUNCHING

### Community 508 - ".SetUpAsync"
Cohesion: 0.41
Nodes (6): Fact, Group, List, SuppressMessage, Task, TaskRoundRecordingEventStoreTests

### Community 509 - "WithdrawCompetitorHandler"
Cohesion: 0.22
Nodes (11): CancellationToken, IClock, IEventStore, Task, WithdrawCompetitorHandler, DateTimeOffset, Fact, FakeEventStore (+3 more)

### Community 510 - "Architect"
Cohesion: 0.29
Nodes (6): Architect, Constraints that shape designs, Decision records and shape docs, Layer and store rules, The law you enforce above all, When auditing a story (the /start-story gate)

### Community 511 - "Techniques"
Cohesion: 0.29
Nodes (7): Audit the Dependency Graph, Build-Order-Only References, Disable Transitive Project References, Prevent Transitive Asset Flow, Remove Redundant Transitive References, Step 4: Dependency Graph Trimming, Techniques

### Community 512 - "Story — Bulk register from a pilot group"
Cohesion: 0.40
Nodes (4): Before starting, Story — Bulk register from a pilot group, What, Why it matters

### Community 513 - "Story — Shared / club-visible pilot groups"
Cohesion: 0.40
Nodes (4): Before starting, Story — Shared / club-visible pilot groups, What, Why it matters

### Community 514 - "Blocked — GS 06 follow-up: independent result-report acquisition (5 NZ fixtures)"
Cohesion: 0.40
Nodes (4): Acceptance, Blocked — GS 06 follow-up: independent result-report acquisition (5 NZ fixtures), Scope, Unblock routes (in order)

### Community 515 - "Blocked — GS 11 follow-up: second Nbr=3 team-witness acquisition"
Cohesion: 0.40
Nodes (4): Acceptance, Blocked — GS 11 follow-up: second Nbr=3 team-witness acquisition, Scope, Unblock routes (in order)

### Community 516 - "Blocked — GS 12 follow-up: OmitFromTeamScore=true witness acquisition"
Cohesion: 0.40
Nodes (4): Acceptance, Blocked — GS 12 follow-up: OmitFromTeamScore=true witness acquisition, Scope, Unblock routes (in order)

### Community 517 - "MSBuild troubleshooting"
Cohesion: 0.29
Nodes (7): 1. Troubleshoot build issues, 2. Diagnose and improve build performance, 3. Review build authoring, Completion, MSBuild troubleshooting, Shared evidence and safety, Start with the task and evidence

### Community 518 - "CapturePolicy"
Cohesion: 0.15
Nodes (12): CancellationToken, DateOnly, IReadOnlyList, Task, ICompetitionsQuery, IReadOnlyList, CapturePolicy, CancellationToken (+4 more)

### Community 519 - ".BuildDrawnCompetition"
Cohesion: 0.31
Nodes (7): DateTimeOffset, Fact, Func, Group, ImmutableArray, NormalisationGroupIsolationPropertyTests, World

### Community 520 - "Result"
Cohesion: 0.05
Nodes (46): IEndpointRouteBuilder, IEquatable, IResult, RouteHandlerBuilder, EndpointRouteBuilderExtensions, CancellationToken, Task, Type (+38 more)

### Community 521 - ".GetEntry_shows_amended_measurement_with_current_value_and_history"
Cohesion: 0.33
Nodes (9): CancellationToken, IEventStore, Task, GetEntry, GetEntryHandler, DateTimeOffset, Fact, Task (+1 more)

### Community 522 - "AnnulEntryDecideTests"
Cohesion: 0.25
Nodes (7): Annulment, DateTimeOffset, Fact, Gen, ImmutableArray, AnnulEntryDecideTests, Fact

### Community 523 - "Story — Internationalisation: multiple languages"
Cohesion: 0.40
Nodes (4): Before starting, Story — Internationalisation: multiple languages, What, Why it matters

### Community 524 - "Story — Draw view and meeting-frequency matrix (draw fairness read)"
Cohesion: 0.15
Nodes (12): Constraints (binding), Contract, Dependency order, GliderScore precedent (checked, not assumed), Query, Response, Semantics (normative), Story — Draw view and meeting-frequency matrix (draw fairness read) (+4 more)

### Community 525 - "PersonId"
Cohesion: 0.14
Nodes (13): Guid, IFormatProvider, PersonId, LinkSignInView, LinkSignInView, IReadOnlyList, WhoAmIView, IReadOnlyList (+5 more)

### Community 526 - "Story — Curate the second Nbr=3 team-standings witness"
Cohesion: 0.29
Nodes (6): Before starting, Delivery and acceptance (2026-10-01 refinement), Hunt state (2026-10-04 — no acquirable second witness; acquisition pending), Story — Curate the second Nbr=3 team-standings witness, What, Why it matters

### Community 527 - "GroupConstraint"
Cohesion: 0.30
Nodes (7): GroupConstraint, MinEnforcement, MinValidResults, Dictionary, Fact, ImmutableArray, GroupConstraintHardnessTests

### Community 528 - "ScoringCorpusPropertyTests"
Cohesion: 0.25
Nodes (7): DateTimeOffset, Fact, ImmutableArray, ImmutableDictionary, Name, Value, ScoringCorpusPropertyTests

### Community 529 - "Story — OmitFromTeamScore=true witness fixture"
Cohesion: 0.29
Nodes (6): Before starting, Delivery and acceptance (2026-10-01 refinement), Hunt state (2026-10-04 — no witness; acquisition pending), Story — OmitFromTeamScore=true witness fixture, What, Why it matters

### Community 530 - "Story stub - Jerilderie-2010 tape witness (50-f3j parallel run)"
Cohesion: 0.29
Nodes (6): Before starting, Delivery and acceptance (2026-10-01 refinement), Progress 2026-10-04 — non-gated work complete, pair still unrunnable (owner gate holds), Story stub - Jerilderie-2010 tape witness (50-f3j parallel run), What, Why it matters

### Community 531 - "MeasuredKind"
Cohesion: 0.29
Nodes (3): MeasuredKind, Flag, Number

### Community 532 - "test-lock.js"
Cohesion: 0.48
Nodes (6): EDIT_TOOLS, guard(), lockedPaths(), server(), setup(), targets()

### Community 533 - "Story — One read for a task-round's entries with their flights"
Cohesion: 0.22
Nodes (8): Acceptance criteria, Before starting, Decisions (owner, 2026-10-26), Story — One read for a task-round's entries with their flights, Test plan, What, Why it matters, Work items

### Community 534 - "Code Reviewer"
Cohesion: 0.33
Nodes (5): Also run, Checklist, in priority order, Code Reviewer, Report, Scope

### Community 535 - "/finish-story"
Cohesion: 0.33
Nodes (5): 1. Preconditions, 2. Gates — in parallel, 3. Every finding is fixed or recorded, 4. Close, /finish-story

### Community 536 - "CaptureMeasurementDecideTests"
Cohesion: 0.32
Nodes (3): Fact, ImmutableArray, CaptureMeasurementDecideTests

### Community 537 - "Analyzing MSBuild failures with binary logs"
Cohesion: 0.33
Nodes (6): Analyzing MSBuild failures with binary logs, Before analysis, Find independent causes, Inspect the replayed text, Replay a binary log, Verify and report

### Community 538 - "Step 1: Establish a Performance Baseline"
Cohesion: 0.33
Nodes (6): Cold Build (First Build), No-Op Build (Nothing Changed), Recording Baselines, Step 1: Establish a Performance Baseline, Warm Build (Incremental Build), What Good Looks Like

### Community 539 - "Product Owner"
Cohesion: 0.33
Nodes (5): Product Owner, Sources of truth (read the relevant part, not the whole file), When accepting a finished story (the /finish-story gate), When auditing a story (the /start-story gate), When writing or refining a story

### Community 540 - "SeedNzF3KNdc"
Cohesion: 0.22
Nodes (8): ImmutableArray, SeedNzF3KNdc, Definition, FlightMetrics, TaskB, TaskD, TaskG, TaskH

### Community 541 - "Story — Deduct only one penalty when equal penalties share an exclusion group"
Cohesion: 0.22
Nodes (8): Acceptance criteria, Close-out (2026-10-27/28, /finish-story), Decisions (owner, 2026-10-27), Story — Deduct only one penalty when equal penalties share an exclusion group, Test plan, What, Why it matters, Work items

### Community 542 - ".Apply"
Cohesion: 0.19
Nodes (8): ClassDefinitionProjection, CancellationToken, IEvent, IReadOnlyList, Task, ArgumentException, Fact, ClassDefinitionProjectionTests

### Community 543 - "Story — Declare a metric's role in the class model, retiring the engine's `flightTime` name test"
Cohesion: 0.40
Nodes (4): Before starting, Story — Declare a metric's role in the class model, retiring the engine's `flightTime` name test, What, Why it matters

### Community 545 - "End User"
Cohesion: 0.40
Nodes (4): End User, Report, The cast, Walk the contest day

### Community 546 - "Step 2: Artifacts Output Layout"
Cohesion: 0.40
Nodes (5): Before vs After, Benefits, Customizing, Enabling Artifacts Output, Step 2: Artifacts Output Layout

### Community 547 - "A recorded-at time on every event-log event"
Cohesion: 0.33
Nodes (5): A recorded-at time on every event-log event, Before starting, What, Why it matters, Work items

### Community 548 - "13. Findings F24–F27 — the NZ probe"
Cohesion: 0.40
Nodes (5): 13. Findings F24–F27 — the NZ probe, Left open, What held, Why F24 is the one that matters, Why F25 could not be worked around

### Community 549 - ".ComputeGroupViews"
Cohesion: 0.20
Nodes (12): Competition, Entry, Group, ImmutableArray, IReadOnlyDictionary, IReadOnlySet, EntryGapsView, FlightGapsView (+4 more)

### Community 550 - "EventKind"
Cohesion: 0.40
Nodes (5): EventKind, Annul, AppendGroup, Complete, Reopen

### Community 551 - "DrawAcceptancePropertyTests"
Cohesion: 0.12
Nodes (17): DrawOp, Op, DateTimeOffset, Gen, List, DrawAcceptancePropertyTests, DrawOp, Accept (+9 more)

### Community 552 - ".RunPayoffCaptureScenarioAsync"
Cohesion: 0.41
Nodes (4): Fact, PersonId, Task, EntryCaptureEventStoreTests

### Community 553 - "TestActor"
Cohesion: 0.40
Nodes (4): Actor, TestActor, CurrentUser, Value

### Community 554 - ".SeedOneFlownEntry"
Cohesion: 0.24
Nodes (8): CompetitorRef, DateTimeOffset, EntryQuery, Fact, FakeEventStore, GroupRef, Store, TaskRoundRecordingHandlerTests

### Community 555 - "Working the board"
Cohesion: 0.50
Nodes (3): Rules, Story template, Working the board

### Community 556 - "Generate binary logs"
Cohesion: 0.50
Nodes (4): Generate binary logs, Preserve the operation, Privacy and retention, Verify the artifact, including on failure

### Community 557 - "QA"
Cohesion: 0.50
Nodes (3): Author mode (red phase), QA, Verify mode (/finish-story)

### Community 558 - "PilotGroup"
Cohesion: 0.05
Nodes (46): SuppressMessage, PilotGroupProjection, DateTimeOffset, Defect, ImmutableArray, IReadOnlyList, Result, PilotGroup (+38 more)

### Community 559 - "Story — A group deducts less than its largest contribution when its winner loses another group"
Cohesion: 0.18
Nodes (10): Acceptance criteria, Before starting (kanban rule 8 — re-verify premises), Cross-reference check (house rule 2), Decisions (proposed — D1 open for the owner), Owner decision on D1 (2026-10-28), Story — A group deducts less than its largest contribution when its winner loses another group, Test plan, What (+2 more)

### Community 575 - "TapeCorpus"
Cohesion: 0.50
Nodes (4): ImmutableArray, SeedTape, TapeCorpus, All

### Community 576 - "CorpusManifestEntry"
Cohesion: 0.60
Nodes (3): RegistryDocument, CorpusManifestEntry, CorpusManifestMode

### Community 577 - "SeedF3J"
Cohesion: 0.12
Nodes (13): ImmutableArray, SeedF3J, Definition, FlightMetrics, FlyoffTaskD, LandingRows, TaskD, ImmutableArray (+5 more)

### Community 578 - "SeedF5K"
Cohesion: 0.13
Nodes (15): ImmutableArray, SeedF5K, Catalogue, Definition, FlightMetrics, LaunchAltitude, LaunchBands, LaunchPenaltyOnlyBands (+7 more)

### Community 579 - "FindEntries"
Cohesion: 0.42
Nodes (8): CancellationToken, IReadOnlyList, Task, FindEntries, FindEntriesHandler, Fact, Task, FindEntriesHandlerTests

### Community 580 - "BindParameterPropertyTests"
Cohesion: 0.27
Nodes (4): DateTimeOffset, Fact, Ref, BindParameterPropertyTests

### Community 581 - "Soarscore.Application.Tests.Commands.Competitions"
Cohesion: 0.09
Nodes (5): Soarscore.Application.Tests.Common.Competitions, Soarscore.Application.Tests.Queries.Competitions, Soarscore.Application.Tests.Commands.Competitions, FutureEvent, FutureEventBase

### Community 582 - "RegistryParallelRun"
Cohesion: 0.50
Nodes (4): RegistryLandingInstrument, RegistryScoredWindow, RegistrySkipBinds, RegistryParallelRun

### Community 583 - ".EvaluateTerm"
Cohesion: 0.47
Nodes (5): ImmutableArray, IReadOnlyDictionary, FlightInterpreter, Intrinsic, TermContribution

### Community 584 - "TapeAmendmentDecideTests"
Cohesion: 0.37
Nodes (3): Fact, ImmutableArray, TapeAmendmentDecideTests

### Community 585 - ".GivenTheF3BClassIsPublishedAndAdoptedByACompetitionWithRegisteredCompetitors"
Cohesion: 0.23
Nodes (9): CompetitionId, Given, HttpClient, Table, Task, Then, When, PerTaskGroupSizesSteps (+1 more)

### Community 587 - "ReflightSelectionPropertyTests"
Cohesion: 0.29
Nodes (4): DateTimeOffset, Fact, ImmutableArray, ReflightSelectionPropertyTests

### Community 588 - ".SeedEntryWithTwoFlightsAsync"
Cohesion: 0.50
Nodes (3): Fact, Task, InstrumentDeclarationEventStoreTests

### Community 589 - "Corpus.cs"
Cohesion: 0.50
Nodes (4): ImmutableArray, Corpus, All, SeedClass

### Community 590 - ".Every_task_round_entry_equals_its_single_entry_read_through_the_real_store"
Cohesion: 0.29
Nodes (7): CancellationToken, Fact, Task, PostgresTaskRoundEntriesEventStoreTests, SqliteTaskRoundEntriesEventStoreTests, TaskRoundEntriesEventStoreTests, Ct

### Community 591 - ".ApplyDrops"
Cohesion: 0.38
Nodes (8): aggregate, dropped, DropTieBreak, Earliest, Latest, ImmutableArray, List, PhaseAggregator

### Community 592 - "F3B.2 RULES FOR MULTI-TASK CONTESTS"
Cohesion: 0.18
Nodes (11): F3B.2.10 Site, F3B.2.1 Definition, F3B.2.2 Launching, F3B.2.3 Task A - Duration, F3B.2.4 Task B - Distance, F3B.2.5 Task C - Speed, F3B.2.6 Partial Scores, F3B.2.7 Total Score (+3 more)

### Community 593 - ".Apply"
Cohesion: 0.40
Nodes (4): EntryProjection, DateTimeOffset, Fact, EntryProjectionTests

### Community 595 - "ClassDefinitionValidationPropertyTests"
Cohesion: 0.28
Nodes (6): ExpectedCode, Definition, Fact, Func, Gen, ClassDefinitionValidationPropertyTests

### Community 596 - "FakeClassLibraryQuery"
Cohesion: 0.44
Nodes (5): FakeClassLibraryQuery, Dispatcher, Fact, Task, FindClassDefinitionsTests

### Community 597 - "A.6 BUREAU"
Cohesion: 0.29
Nodes (7): A.6.1 Composition, A.6.2 Term of office and election, A.6.3 Resignation, A.6.4 Suspension and Dismissal, A.6.5 Competence, A.6.6 Bureau Meeting Minutes, A.6 BUREAU

### Community 598 - ".Find_resolves_the_whole_catalogue"
Cohesion: 0.52
Nodes (5): CancellationToken, IReadOnlyList, Task, FindTapes, FindTapesHandler

### Community 599 - "DocumentClassLibraryQuery"
Cohesion: 0.38
Nodes (5): CancellationToken, IDocumentSessionFactory, IReadOnlyList, Task, DocumentClassLibraryQuery

### Community 600 - "Model"
Cohesion: 0.29
Nodes (7): HashSet, Model, Assigned, Drawn, Groups, Live, Withdrawn

### Community 601 - "6 New Zealand Slope Soaring Classes"
Cohesion: 0.33
Nodes (6): 6.1 Definition, 6.2 Class F – Slope Soaring – Closed Circuit Distance, 6.3 Class G1 and G2 – Slope Soaring – Pylon Racing, 6.4 Class G3 – Slope Soaring Combat, 6.5 Class L – Dynamic Soaring Speed – Provisional rules, 6 New Zealand Slope Soaring Classes

### Community 602 - "fetch_catalogue"
Cohesion: 0.33
Nodes (6): build_range_postback(), fetch_catalogue(), find_range_select(), Name of the ONE select whose option texts include "All competitions", else…, Generic WebForms postback triggering the range change. Every scanned field is…, Return the OnLineScores.aspx HTML for the requested range through the safety…

### Community 605 - "F3J.11 FINAL CLASSIFICATION"
Cohesion: 0.40
Nodes (5): F3J.11.2 Fly-off Working Time, F3J.11.3 Fly-off Scoring, F3J.11.4 Final Placing, F3J.11.5 Ranking for International Team Classification, F3J.11 FINAL CLASSIFICATION

### Community 606 - "F3J.1 GENERAL RULES"
Cohesion: 0.40
Nodes (5): F3J.1.1 Definition of a Radio-Controlled Glider, F3J.1.2 Prefabrication of the Model aircraft, F3J.1.3 Characteristics of Radio-Controlled Gliders, F3J.1.4 Competitors and Helpers, F3J.1 GENERAL RULES

### Community 607 - "F3J.2 THE FLYING SITE"
Cohesion: 0.40
Nodes (5): F3J.2.1 Site Surface, F3J.2.2 Site Marking, F3J.2.3 Landing Spots, F3J.2.4 Safety Rules, F3J.2 THE FLYING SITE

### Community 608 - "Story — Restore the penalty declaration-order tie-break dropped by the per-attempt exclusion rewrite"
Cohesion: 0.40
Nodes (4): Before starting, Story — Restore the penalty declaration-order tie-break dropped by the per-attempt exclusion rewrite, What, Why it matters

### Community 609 - "_documented_row"
Cohesion: 0.40
Nodes (5): _documented_row(), _picker_scenarios(), composite, One picker row built from documented parts, plus the parts themselves., Unique-value option lists, some duplicated, shuffled into a document order.

### Community 610 - "PrescribeDrawJsonTests"
Cohesion: 0.50
Nodes (3): Fact, JsonSerializerOptions, PrescribeDrawJsonTests

### Community 611 - ".Publishing_then_optionally_retiring_preserves_identity_fields_and_models_RetiredAt_correctly"
Cohesion: 0.40
Nodes (4): DateTimeOffset, Fact, Gen, ClassDefinitionProjectionPropertyTests

### Community 612 - "SeedF3B"
Cohesion: 0.40
Nodes (5): SeedF3B, Definition, TaskA, TaskB, TaskC

### Community 613 - "F3J.6 ORGANISATION OF THE FLYING"
Cohesion: 0.50
Nodes (4): F3J.12.1 for details., F3J.6.1 Rounds and Groups, F3J.6.2 Flying in Groups, F3J.6 ORGANISATION OF THE FLYING

### Community 614 - "F3J.13 ADVISORY INFORMATION"
Cohesion: 0.50
Nodes (4): F3J.13.1 Organisational Requirements, F3J.13.2 Time-keeper Duties, F3J.13.3 Groups, F3J.13 ADVISORY INFORMATION

### Community 615 - "F3J.9 LANDING"
Cohesion: 0.50
Nodes (4): F3J.9.1 Landing SCircle, F3J.9.2 Timekeeper Position, F3J.9.3 Model Retrrieving, F3J.9 LANDING

### Community 617 - "test_picker_dedupe_first_wins_and_sort_ordering_property"
Cohesion: 0.67
Nodes (4): given, settings, test_documented_option_format_round_trip(), test_picker_dedupe_first_wins_and_sort_ordering_property()

### Community 618 - "SeedNzMAles200"
Cohesion: 0.50
Nodes (3): SeedNzMAles200, Definition, TaskD

### Community 619 - "SeedNzMNdc"
Cohesion: 0.50
Nodes (3): SeedNzMNdc, Definition, TaskD

## Knowledge Gaps
- **3415 isolated node(s):** `context7`, `rider`, `$schema`, `SHELL_TOOLS`, `EDIT_TOOLS` (+3410 more)
  These have ≤1 connection - possible missing edges or undocumented components.
- **16 thin communities (<3 nodes) omitted from report** — run `graphify query` to explore isolated nodes.

## Suggested Questions
_Questions this graph is uniquely positioned to answer:_

- **Why does `ClassDefinition` connect `ClassDefinition` to `PilotGroupsSteps`, `ReflightingForAMissedRoundSteps`, `Entry`, `CatalogueDrawPropertyTests`, `LookupRow`, `TaskDefinition`, `Competition`, `IStoreFixture`, `CapturingAScoreSteps`, `.CheckLimits`, `TapeLandingScaleProofTests`, `MeasuredValue`, `RecordCompetitionPenaltyDecideTests`, `ClosingACompetitionSteps`, `.New`, `GliderscoreFixture`, `.Apply`, `DeclareInstrumentsHandler`, `.SeedEntryUnderF5K`, `.CompetitionAdopting`, `ResolvedTask`, `ReflightingAGroupSteps`, `AcceptingTheDrawSteps`, `ScoringACompetitionSteps`, `DrawAcceptancePropertyTests`, `.RunPayoffCaptureScenarioAsync`, `FlightOpened`, `.SeedOneFlownEntry`, `PenaltyDefinition`, `FakeEntryQuery`, `RecordingAReflightRulingSteps`, `PhaseDefinition`, `ScoringTeamsSteps`, `.Of`, `CaptureMeasurement`, `LandingTapeDeclaredScaleSteps`, `SeedF3J`, `.DefinitionWith`, `SeedF5K`, `BindParameterPropertyTests`, `PrescribeDrawDecideTests`, `.UndrawnF3J`, `ScoreFloorTests`, `.SeedEntryWithTwoFlightsAsync`, `FakeEventStore`, `.Every_task_round_entry_equals_its_single_entry_read_through_the_real_store`, `Corpus.cs`, `GroupScoreView`, `ClassDefinitionValidationPropertyTests`, `.Validate`, `.LoadAsync`, `GetTaskRoundEntriesPropertyTests`, `.Publishing_then_optionally_retiring_preserves_identity_fields_and_models_RetiredAt_correctly`, `SeedF3B`, `ReplayDriver`, `SeedNzMAles200`, `SeedNzMNdc`, `.Load`, `RegisterCompetitorHandler`, `BindParameterHandler`, `DrawPhase`, `.BuildDrawnCompetition`, `.SeedAsync`, `FinaliseDecideTests`, `MultiTaskDrawPropertyTests`, `SeedNzF3KNdc`, `PhaseDrawn`, `Enumerations.cs`, `CreateCompetition`, `.DrawnCompetitionAsync`, `ScoreTaskRoundHandlerTests`, `SeedF3K`, `.SeedCompetition`, `.DrawnCompetitionAsync`, `.BuildDrawnCompetition`, `Dispatcher`, `ProtectScoringTeamSteps`, `.ScoreCompetition`, `.BuildDrawnCompetition`, `ContactDetails`, `PerTaskGroupSizesDecideTests`, `GroupSpotsPropertyTests`, `.PostAsync`, `PrescribeDrawPropertyTests`, `AdoptedRules`, `PenaltiesPerAttemptSteps`, `MultiTaskDrawEventStoreTests`, `PrescribeDrawEventStoreTests`, `CompetitionId`, `PublishedClassDefinition`, `AuthenticationEventStoreTests`, `.SeedOpenEntryWithFlight`, `SystemClock`, `SeeingWhatIsRecordedSteps`, `.All_seven_team_events_round_trip_through_the_real_store_and_replay_to_the_expected_state`, `DrawAcceptanceDecideTests`, `ClassDefinitionPublished`, `ScoringServicePropertyTests`, `.ScoreGroup`, `PublishClassDefinition`, `.CompareAsync`, `.CompetitionAdopting`, `SeedF5KNdc`, `CapturePolicyConfigured`, `.New`, `CompetitionModelBasedFoldTests`, `.DefinitionWith`, `OpenFlight`, `SeedingTheClassCatalogueSteps`, `DeclaredInstrument`, `CapturePolicyMode`, `MetricAbsenceSemanticsPropertyTests`, `.SetUpAsync`, `WithdrawCompetitorHandler`?**
  _High betweenness centrality (0.090) - this node is a cross-community bridge._
- **Why does `CompetitorId` connect `CompetitorId` to `.SeedCompetitionWithProtectedPair`, `ReflightingForAMissedRoundSteps`, `Entry`, `.BuildDrawnCompetition`, `CatalogueDrawPropertyTests`, `AnnulEntryDecideTests`, `Competition`, `.SeedWired`, `TaskDefinition`, `F5JChristchurchTapeReadingExamplesTests`, `IStoreFixture`, `ReadingATaskRoundsEntriesSteps`, `CapturingAScoreSteps`, `When`, `CaptureMeasurementDecideTests`, `EntryCapturePropertyTests`, `RecordCompetitionPenaltyDecideTests`, `ClosingACompetitionSteps`, `.New`, `.SeedEntryUnderF5K`, `GrainMismatch`, `ResolvedTask`, `ReflightingAGroupSteps`, `.ComputeGroupViews`, `AcceptingTheDrawSteps`, `ScoringACompetitionSteps`, `.Exact`, `FlightOpened`, `.SeedOneFlownEntry`, `AmendMeasurementDecideTests`, `.RunPayoffCaptureScenarioAsync`, `FakeEntryQuery`, `PrescribingADrawSteps`, `RecordingAReflightRulingSteps`, `ScoringTeamsSteps`, `LandingTapeDeclaredScaleSteps`, `.DefinitionWith`, `FindEntries`, `PrescribeDrawDecideTests`, `.UndrawnF3J`, `TapeAmendmentDecideTests`, `.GivenTheF3BClassIsPublishedAndAdoptedByACompetitionWithRegisteredCompetitors`, `OpenFlightDecideTests`, `ReflightSelectionPropertyTests`, `ScoreFloorTests`, `FakeEventStore`, `.Every_task_round_entry_equals_its_single_entry_read_through_the_real_store`, `TaskRoundCompleted`, `GroupScoreView`, `.ApplyAsync`, `.LoadAsync`, `Model`, `FakeEventStore`, `TeamClassificationPropertyTests`, `GetTaskRoundEntriesPropertyTests`, `ReplayDriver`, `RegisterCompetitorHandler`, `.Classify`, `DrawPhase`, `.BuildDrawnCompetition`, `CompetitorRegistered`, `.SeedScoredTeamCompetition`, `TeamClassificationEngineTests`, `FinaliseDecideTests`, `MultiTaskDrawPropertyTests`, `TaskRoundRecordingPropertyTests`, `PhaseDrawn`, `.DrawnCompetitionAsync`, `ScoreTaskRoundHandlerTests`, `.SeedCompetition`, `.DrawnCompetitionAsync`, `.BuildDrawnCompetition`, `Dispatcher`, `.SeedCompetition`, `ProtectScoringTeamSteps`, `.SeedCompetition`, `.ScoreCompetition`, `.BuildDrawnCompetition`, `PhaseDrawPropertyTests`, `ContactDetails`, `CapturePolicyState`, `AssigningSpotsSteps`, `GroupSpotsPropertyTests`, `.BuildDrawnCompetition`, `.PostAsync`, `PrescribeDrawPropertyTests`, `AdoptedRules`, `ProtectScoringTeamCommandHandlerTests`, `PenaltiesPerAttemptSteps`, `.BuildCompetition`, `.SeedFinalisableTeamCompetition`, `MultiTaskDrawEventStoreTests`, `PrescribeDrawEventStoreTests`, `RecordingAGliderscoreFixtureSteps`, `.AppendScenarioAsync`, `CompetitionId`, `.New`, `SystemClock`, `CapturePolicyPolicyTests`, `SeeingWhatIsRecordedSteps`, `.DrawnF3BRound`, `.All_seven_team_events_round_trip_through_the_real_store_and_replay_to_the_expected_state`, `DrawAcceptanceDecideTests`, `ScoringServicePropertyTests`, `RecordEntryPenaltyDecideTests`, `.ScoreGroup`, `.New`, `Round`, `.DefinitionWith`, `.DecideForCompetitorMode`, `DeclaredInstrument`, `DrawingACatalogueChoicePhaseSteps`, `.SetUpAsync`, `WithdrawCompetitorHandler`?**
  _High betweenness centrality (0.073) - this node is a cross-community bridge._
- **Why does `CompetitionId` connect `CompetitionId` to `.SeedCompetitionWithProtectedPair`, `WithdrawCompetitorHandler`, `Entry`, `CompetitionSummary`, `CompetitorRegistered`, `CapturePolicy`, `.SeedScoredTeamCompetition`, `AnnulEntryDecideTests`, `Competition`, `.SeedWired`, `IStoreFixture`, `AdoptedRules`, `CaptureMeasurementDecideTests`, `ProtectScoringTeamCommandHandlerTests`, `EntryCapturePropertyTests`, `.New`, `DeclareInstrumentsHandler`, `GrainMismatch`, `AmendMeasurementDecideTests`, `.Exact`, `CreateCompetition`, `.SeedFinalisableTeamCompetition`, `.DrawnCompetitionAsync`, `FlightOpened`, `.SeedOneFlownEntry`, `FakeEntryQuery`, `ScoreTaskRoundHandlerTests`, `.RunPayoffCaptureScenarioAsync`, `MultiTaskDrawEventStoreTests`, `PrescribeDrawEventStoreTests`, `DocumentCompetitionsQuery`, `CaptureMeasurement`, `.SeedCompetition`, `DrawPhase`, `.DrawnCompetitionAsync`, `.AppendScenarioAsync`, `FindEntries`, `PrescribeDrawDecideTests`, `TapeAmendmentDecideTests`, `.DecideForCompetitorMode`, `OpenFlightDecideTests`, `.SeedEntryWithTwoFlightsAsync`, `FakeEventStore`, `.Every_task_round_entry_equals_its_single_entry_read_through_the_real_store`, `GroupScoreView`, `DeclaredInstrument`, `SystemClock`, `.ApplyAsync`, `.SeedCompetition`, `.LoadAsync`, `CapturePolicyPolicyTests`, `.SeedCompetition`, `Dispatcher`, `.LoadCurrentAsync`, `FakeEventStore`, `.SeedCompetition`, `GetTaskRoundEntriesPropertyTests`, `ReplayDriver`, `RecordEntryPenaltyDecideTests`, `RegisterCompetitorHandler`, `ContactDetails`, `BindParameterHandler`, `.SetUpAsync`, `DrawPhase`?**
  _High betweenness centrality (0.036) - this node is a cross-community bridge._
- **Are the 2 inferred relationships involving `CompetitionId` (e.g. with `.ApplyAsync()` and `.LoadCurrentAsync()`) actually correct?**
  _`CompetitionId` has 2 INFERRED edges - model-reasoned connections that need verification._
- **What connects `context7`, `rider`, `$schema` to the rest of the system?**
  _3415 weakly-connected nodes found - possible documentation gaps or missing edges._
- **Should `.SeedCompetitionWithProtectedPair` be split into smaller, more focused modules?**
  _Cohesion score 0.11561561561561562 - nodes in this community are weakly interconnected._
- **Should `Soarscore.Domain.PublishedClassDefinition` be split into smaller, more focused modules?**
  _Cohesion score 0.03344889573703133 - nodes in this community are weakly interconnected._