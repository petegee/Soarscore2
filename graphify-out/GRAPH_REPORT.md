# Graph Report - SoarScore2  (2026-10-19)

## Corpus Check
- 932 files · ~1,511,275 words
- Verdict: corpus is large enough that graph structure adds value.

## Summary
- 12258 nodes · 35641 edges · 559 communities (546 shown, 13 thin omitted)
- Extraction: 89% EXTRACTED · 11% INFERRED · 0% AMBIGUOUS · INFERRED: 3981 edges (avg confidence: 0.84)
- Token cost: 0 input · 0 output

## Graph Freshness
- Built from commit: `70b9c290`
- Run `git rev-parse HEAD` and compare to check if the graph is stale.
- Run `graphify update .` after code changes (no API cost).

## Community Hubs (Navigation)
- Entry
- Soarscore.Domain.PublishedClassDefinition
- Soarscore.Application.Tests.Shared.Competitions
- ReflightingForAMissedRoundSteps
- .OpenEntry
- test_gsclient.py
- Work items
- Soarscore.Domain
- CatalogueDrawPropertyTests
- NumberOrParam
- Competitor
- Competition
- .SeedWired
- .Aggregate
- F5JChristchurchTapeReadingExamplesTests
- .Of
- DeclaredTeamResult
- When
- ExactDivergenceContractTests
- ResolvingATieBreakSteps
- .CheckLimits
- TapeLandingScaleProofTests
- ClassDefinition
- Parameter
- Soarscore.Application.Queries.People
- Soarscore.Application.Queries.Competitions
- EntryCapturePropertyTests
- RecordCompetitionPenaltyDecideTests
- ClosingACompetitionSteps
- .New
- FixtureModels.cs
- CaptureMeasurement
- DeclareInstrumentsHandler
- ResolvedTask
- GrainMismatch
- AuthSettings
- ReflightingAGroupSteps
- AcceptingTheDrawSteps
- Then
- AmendMeasurementDecideTests
- ICommandHandler
- ProtectedPair
- Plan — Capturing a score: the Entry write path and `entry_index`
- Plan — Scoring: de-orphaning the scoring engine
- PenaltyDefinition
- The Competition Class notation — draft spec
- EntrySummary
- .ScoreCompetition
- Refined plan
- PilotGroupId
- RecordingAReflightRulingSteps
- CompetitorId
- B.4 DEFINITIONS OF EXPRESSIONS
- ScoringTeamsSteps
- 4. Binding class contract — deltas to `Steps/RecordingAGliderscoreFixtureSteps.cs`
- .ResolveTask
- CorpusReplayRegistry
- Scoring Service Build Plan
- .Handler
- Plan (2026-09-07)
- Work items
- LandingTapeDeclaredScaleSteps
- .SeedPerson
- FakeCurrentUser
- Plan — Catalogue-choice draws: the CD picks each round's task
- DrawProtectionPropertyTests
- TaskDefinition
- Story — Normalisation lower clamp (floor NormalisedScore at 0)
- Design decisions — settled here, do not relitigate
- PrescribingADrawSteps
- Work items
- TeamsDecideTests
- .CompetitionAdopting
- PilotGroup
- Plan — The CD's choices: `BindParameter`
- Context
- Work items
- .LoadAsync
- .ScoreGroup
- ImmutableArray
- TaskRoundCompleted
- RankingEngineOutcomePropertyTests
- Work items
- GroupScoreView
- SystemClock
- Story — Model tie-break policy as class data
- .Validate
- Core Principles
- ContactDetails
- RC Soaring Competitions — Key Concepts
- Plan — Command-side steel thread: Person end-to-end
- DivergenceEntry
- PersonDecideTests
- PrescribeDrawDecideTests
- .New
- Work items
- DrawAcceptanceDecideTests
- 5.5.10 F5K – RC THERMAL DURATION GLIDERS FOR MULTIPLE TASK COMPETITION WITH
- Work items
- Plan — The field: `RegisterCompetitor` and `WithdrawCompetitor`
- test_triage.py
- GliderscoreFixture
- .Fixture
- F3F.1 GENERAL RULES
- OidcPinnedUserInfoTests
- Plan — Class-definition adoption steel thread: `Validate()` and `PublishClassDefinition`
- Design decisions (settled here, cited from code)
- CompetitionId
- Story — Entry-scoped point-deduction penalties are inert
- validate.py
- 6 F3L – RADIO CONTROLLED THERMAL GLIDERS RES
- 5.5.11 CLASS F5J – RC ELECTRIC POWERED THERMAL DURATION GLIDERS
- 5.5.12 CLASS F5L – RADIO CONTROLLED THERMAL GLIDERS RES WITH ELECTRIC MOTOR AND
- Result
- .Classify
- Work items
- LADR-0001 — Event store: PostgreSQL + Marten
- SECTION C - CIAM GENERAL RULES FOR INTERNATIONAL EVENTS
- C.15 ORGANISATION OF WORLD AND CONTINENTAL CHAMPIONSHIPS
- TapeDefinition
- Plan — Create-competition steel thread: `CreateCompetition`
- Person
- .Normalise
- 2. Findings
- Dispatcher
- .EnsurePersonAsync
- Rule map — topic × class
- SECTION A - CIAM INTERNAL REGULATIONS
- Design decisions — settled here, do not relitigate
- RoleGranted
- AllFlights
- .SeedCompetition
- Story — Ship on three stores: Fisher/SQLite, Marten/PostgreSQL, Polecat/SQL Server
- .BuildDrawnCompetition
- Refined plan
- FakePeopleQuery
- .SeedAsync
- FakeEventStore
- TeamClassificationEngineTests
- .LoadCurrentAsync
- GetCompetition
- Story — Operational tie-break resolution: record the outcome, re-rank
- F3G.1 GENERAL RULES
- Gliderscore Jet DB — Schema Analysis and Indicative Domain Mapping
- Story — Gliderscore golden-fixture pipeline
- PersonRegistered
- Pre-requisites (sub-agent dispatchable — gate WI-1–4)
- ReplaySteps
- triage.py
- ReadingScale
- CLAUDE.md — Soarscore
- fai-rule.sh
- FinaliseDecideTests
- MultiTaskDrawPropertyTests
- RecordEntryPenaltyDecideTests
- MeasuredValue
- PART 5 – TECHNICAL REGULATIONS FOR RADIO
- Plan
- Plan
- Story — Move the store adapters onto the JasperFx shared contracts
- Raw score
- PersonSummary
- GliderScore fixture extraction
- CompetitionEvent
- test_csvparse.py
- .SeedCompetition
- mine_catalogue.py
- Plan — Pilot Groups (organiser-scoped pilot subsets)
- Enumerations.cs
- AcceptanceFixture
- .BuildDrawnCompetition
- .DrawnCompetitionAsync
- Soarscore — Users
- Drop-worst
- 4 Soaring (all Classes)
- DrawingACatalogueChoicePhaseSteps
- FakeEventStore
- LADR-0002 — Competition Class definition: representation, ingestion and identity
- SeedF3K
- F5K — RC Electric Thermal Duration, Multiple-Task
- Story — Presence-gated flight validity (`IsRecorded` predicate)
- F3J — RC Thermal Duration Gliders
- C.16.2 Requirements for radio control
- C.2.1 First category events
- NzNdcSeedArithmeticTests
- Plan
- Scoring Service — Open Design Issues
- Soarscore.Acceptance.Tests.csproj
- Soarscore.sln
- test_fetch_comp.py
- GroupSpotsPropertyTests
- Soarscore.Infrastructure.Tests.csproj
- .DrawnCompetitionAsync
- Competition rules for RC soaring
- Competition Rules — Generally Applicable (all contest types)
- GsClient
- GroupConstraint
- C.13 REQUIREMENTS FOR ORGANISATION OF INTERNATIONAL EVENTS
- C.21 CIAM TROPHIES
- C.5.1 Competitor
- Story — Event-actor attribution (who is on the immutable event log)
- 5.5.3 CLASS F5A – RC ELECTRIC POWERED GPS MOTOR GLIDERS (PROVISIONAL RULE)
- 5.5.4 CLASS F5B – RC ELECTRIC POWERED MULTI TASK GLIDERS
- ClassDefinitionValidationPropertyTests
- csvparse.py
- Story — Resolve FlightSelector's task gate vs FlightInterpreter's per-flight zeroing
- Entry-completeness indicator
- Plan
- Ranking & tie-breaks
- Deferred decisions
- B.1.2 Classification of model aircraft
- Story — NZ NDC seed classes: X5J (Class O), F5J NDC, F5K NDC
- Soarscore.Application
- Compliance check
- BindIdentity
- test_mine_catalogue.py
- IEntryQuery
- GroupSpot
- .ClassHMetrics
- .ResolveAndInterpret
- Story — Paper-convention encodings: an entered 0 on landing scores zero; a flight that reaches the horn earns no landing
- BindParameterDecideTests
- C.18 SAFETY
- CompetitionReplaceTaskRoundPropertyTests
- 5.5.1 GENERAL RULES
- .SetUpAsync
- Plan — Per-round parameter bindings
- Remove `Flight.LaunchAt`
- Precision & storage
- Plan
- Soarscore.Architecture.Tests.csproj
- PublishClassDefinition
- Soarscore.Application.Tests.csproj
- ResultTests
- AdditionalFullRound
- Soarscore.Domain.Tests.csproj
- RC Soaring — Aggregate Boundaries
- corpus.py
- .LoadAsync
- LookupRow
- Comparison
- f5j-christchurch-2019/ladder.py
- C.20 COMPLAINTS AND PROTESTS
- .BuildCompetition
- FakeEntryQuery
- 5.5.2 CONTEST RULES
- ClassCorpusSeederHost
- Normalisation
- Soarscore.Api.csproj
- Soarscore.Infrastructure.csproj
- PerTaskGroupSizesDecideTests
- BindParameterHandler
- LinkSignInHandler
- Story — Permitted scopes on PenaltyDefinition (adoption-time scope hardening)
- Story — Teams grain in the parallel-run comparison
- AssigningSpotsSteps
- Story — Ranking's secondary key: RawScore tie-break
- Story — F5J Christchurch parallel-run witness (the guaranteed divergence)
- Story — GliderScore webmine tool (read-only online comp acquisition)
- .SeedDrawnCompetitionAsync
- CompetitionResult
- LayerRuleTests
- LADR-0003 — Library choices
- Kind
- NZ Class H — Thermal 2 Metre
- fetch_comp.py
- C.19.1 Penalties imposed by the Contest Director
- C.7 CONTEST OFFICIALS
- .BuildDrawnCompetition
- ScoreFloorTests
- Story — Coverage: normalisation is per group, not per round
- .PostAsync
- IClock
- Story - The landing tape as a declared reading scale
- SeedF5K
- .Build
- .Compute
- Work items
- HttpRequestMessage
- .Exact
- F3B.1 GENERAL RULES
- reflight-aggregate-destination.md
- .BuildGroups
- webmine/ — GliderScore online competition acquisition (read-only)
- .LoadCurrentAsync
- TaskRoundRecordingPropertyTests
- Plan
- .Rank
- Story — Resolve GliderScore scoring arithmetic from source
- Findings
- PhaseDrawPropertyTests
- Work items
- Story — NZ F3K NDC seed class
- AdoptedRules
- f5j-nz-south-island/ladder.py
- extract-mssql.py
- GliderScore fixture corpus index
- PersonId
- .BuildDrawnCompetition
- Seed classes — the authoring source
- .Compose
- TeamClassificationPropertyTests
- C.10 NUMBER OF MODELS ELIGIBLE FOR ENTRY
- C.15.6 Classification
- Plan
- GET /competition-event-log — read the event log for a competition
- MultiTaskDrawEventStoreTests
- Story — Seed-definition parallel run (corpus fixtures under the seed classes)
- 5.5.11.1 General Rules
- opencode.json
- Story — Tape-measure scale: a generic distance-marked instrument so every contest declares how landing was measured
- .DefinitionWith
- DrawOp
- Corpus.cs
- Story — Smaller items
- .mcp.json
- graphify.js
- PilotGroupSummaryDocument
- RecordingAGliderscoreFixtureSteps
- .HandleAsync
- CapturePolicyConfigured
- TieBreakDirective
- tech-debt.md
- .HandleAsync
- Story — f3j-international parallel-run re-triage
- NZ Soaring — Generally Applicable Rules
- Story — Minimum score floor: a negative raw score records zero where the class states it
- .All_seven_team_events_round_trip_through_the_real_store_and_replay_to_the_expected_state
- .ManifestEntries
- TapeView
- Story — Turn-around cap and window-sum plausibility warnings (field readout)
- Story — Signed-width piecewise bands (the FAI F5K below-NLH bonus)
- OpKind
- WhoAmI
- Story — webmine agent-skill wrapper
- 7 New Zealand Electric Classes
- AuthenticationEventStoreTests
- FakeClock
- NZ Class N — ALES 123 Open (Altitude Limited Electric Soaring)
- EntryId
- CompetitionRosterView
- .SeedCompetition
- GS ledger modes — strict/ledgered, per-entry disposition, corpus divergence report
- CapturePolicyPolicyTests
- NDC Scoresheet v3 cross-reference — Soarscore vs the scoring spreadsheet
- SeeingWhatIsRecordedSteps
- AuthAcceptanceFixture
- 1 Soaring General Rules
- NZMAA Flying Rules, Section 5: Soaring — October 2024 Rev 3.0 (extracted source text)
- TurnaroundWindowWarningsSteps
- ClassAgnosticismTests
- ScoringServicePropertyTests
- 00-general-rules.md
- IStoreFixture
- IProjection
- 3 General definitions
- AuthzOutcome
- .Apply
- 5 New Zealand Thermal Class Rules
- ClassDefinitionPublished
- F5J — RC Electric Powered Thermal Duration Gliders
- PublishedClassDefinition
- F5 Electric Soaring — Generally Applicable Rules
- PrescribedRound
- 4 F3J – RADIO CONTROLED THERMAL DURATION GLIDERS
- PhaseDefinition
- Plan
- .BuildHost
- Decision
- Story — Seed the class corpus into a deployment at startup
- .TransformAsync
- TieBreakOutcome
- Fixture → seed parallel-run mapping
- .TryParse
- Plan
- Story — F5K fixture from the GliderScore server DB export
- README.md
- NZ Class M — ALES 200 (Altitude Limited Electric Soaring)
- .Apply
- .LoadAsync
- Story — Establish an executable GliderScore corpus manifest
- CompetitionDecidePropertyTests
- F3K.11 DEFINITIONS OF TASKS
- _FormScanner
- NZ Class P — ALES Radian (or similar 2 m all-foam electric glider)
- IClassFixture
- TapeCorpus
- NormalisationEnginePropertyTests
- PostgresFixture
- .Select
- PenaltyEnginePropertyTests
- Story stub - f3j-international-flyoff parallel-run witness
- Story stub - F5J non-mandated instrument disclosure
- .CompareAsync
- 5 F3K – RADIO CONTROL HAND LAUNCH GLIDERS
- F3J.10 SCORING
- ClassDefinitionSummary
- properties
- Soarscore
- F3G.2 RULES FOR MULTI-TASK CONTESTS
- Story — Extend complete result parity across the GliderScore corpus
- Story — F5J 5.5.11.1 h) iii: start height reset to "---" zeroes the flight (droppable, local rule)
- Story — F5K 5.5.10.13 ii: launch altitude not recorded ⇒ re-flight entitlement
- FakeClock
- FakeTransport
- .CompetitionAdopting
- SeedNzF3kNdc
- Story — Make accepted GliderScore differences precise and executable
- required
- corpus-registry.schema.json
- Story — Competition-grain score floor (5.5.11.12 n), and the FAI-class floor audit
- Story — Multi-task round draws (F3B), engine pair for SoarscoreUI `ss_multi-task-round-draws`
- PrescribeDrawPropertyTests
- .New
- TapeDocument
- Story — CORS for the NdcScore companion SPA
- FakeEventStore
- .DrawnF3BRound
- SeedF5kNdc
- ICurrentUser
- PilotGroupSummary
- .LoadCurrentAsync
- F3B — RC Multi-Task Gliders
- Story — Make the F5K snapshot comparison complete
- Story — Per-term score breakdown on the wire (per-flight, generic)
- Story — Enforce the GliderScore corpus contract in CI
- .ApplyAsync
- EntryModelBasedFoldTests
- F3B.2 RULES FOR MULTI-TASK CONTESTS
- MetricAbsenceSemanticsPropertyTests
- MartenEventStore
- F5L — RC Electric Thermal Gliders, RES
- FisherEventStore
- EndpointRouteBuilderExtensions
- Story — Per-task-round group sizes for multi-task draws (F3B)
- SeedF3J
- F3J.8 LAUNCHING
- OpenFlight
- Soarscore.Application.csproj
- Story — Tape catalogue on the wire (seed + serve)
- PilotGroupsSteps
- WithdrawCompetitorHandler
- ServingTheTapeCatalogueSteps
- F5JSeed75mGateTests
- .HandleAsync
- ScoringCorpusPropertyTests
- .Every_mapped_command_and_query_resolves_its_handler_from_DI
- Soarscore — Non-Functional Requirements
- Story — Auth0 client registration automation (Management API)
- IDispatcher
- Story — Invite email delivery (organiser invite → email)
- Story — Public read surface (per-query opt-outs from Authenticated)
- Story — Scoped read policies for integrations (per-client read scoping)
- Story — Self-service competitor actions (self-entry, self-withdrawal)
- Story — Token exchange federation (RFC 8693) for integrators' own IdPs
- Story — Unlink identity and account recovery
- CreateCompetitionPropertyTests
- Story — NZ Class H seed class: Thermal 2 Metre
- A.6 BUREAU
- .FindAsync
- comparison
- F3K.9 DEFINITION OF A ROUND
- SeedingTheClassCatalogueSteps
- Story — New capture-policy modes: CompetitorsOnly and OwnEntryOnly
- Story — Source an FAI-conformant F3K fixture (seed-definition parallel-run witness)
- .DecideForCompetitorMode
- .ApplyRounding
- Soarscore.Application.Queries.Entries
- schemaVersion
- replay
- DrawPhase
- PersonRoleAndIdentityPropertyTests
- CaptureMeasurementDecideTests
- Model
- Story — Strengthen reconstructed GliderScore result oracles
- .GivenTheF3BClassIsPublishedAndAdoptedByACompetitionWithRegisteredCompetitors
- RoundingMode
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
- DocumentClassLibraryQuery
- TapeCatalogueHost
- evidenceLinks
- NZ ALES — Generally Applicable Rules
- F3 Soaring — Generally Applicable Rules
- Story — Secure automatic identity linking (email-ownership guard)
- oracleRef
- F3K.2 DEFINITION OF MODEL GLIDER
- Story — Curate the second Nbr=3 team-standings witness
- Story — OmitFromTeamScore=true witness fixture
- Story stub - Jerilderie-2010 tape witness (50-f3j parallel run)
- .MapQueries
- ParameterBinding
- fetch_catalogue
- PrescribeDrawEventStoreTests
- CompositionGuardTests
- SeedF5L
- .BuildDispatcher
- 5. Task level
- F3K.10 SCORING
- F3K.4 SAFETY
- TaskRoundRecordingView
- Story — Bulk register from a pilot group
- Story — Shared / club-visible pilot groups
- Blocked — GS 06 follow-up: independent result-report acquisition (5 NZ fixtures)
- Blocked — GS 11 follow-up: second Nbr=3 team-witness acquisition
- Blocked — GS 12 follow-up: OmitFromTeamScore=true witness acquisition
- _documented_row
- ShouldMinimaWarnPropertyTests
- .Apply
- CompetitorModel
- CapturePolicyState
- F3K.1 GENERAL
- FakeTransport
- Story — Draw view and meeting-frequency matrix (draw fairness read)
- .ActiveSlugs
- test_picker_dedupe_first_wins_and_sort_ordering_property
- RegistryReplay
- .ConfigureDocumentStore
- AnnulEntryDecideTests
- .Load
- OpenFlightDecideTests
- TapeAmendmentDecideTests
- .RunPayoffCaptureScenarioAsync
- DrawPhase
- CompetitionModelBasedFoldTests
- .Write
- SeedF5J
- Model
- .Load
- IClassLibraryQuery
- PilotGroupMemberSetPropertyTests
- Mutation
- .Of
- Story — Widen the audit endpoint to person and class streams
- FlightModel
- .ApplyAsync
- IReadOnlyList
- .Publishing_then_optionally_retiring_preserves_identity_fields_and_models_RetiredAt_correctly
- .Every_mapped_command_and_query_has_a_row_in_the_policy_table
- .Every_endpoint_is_GET_or_POST
- .The_tape_catalogue_is_served_GET_only
- RegistryParallelRun
- PersonEventJsonTests
- SeedNzMAles200
- Json.cs
- sourceRef
- Actual
- MeasurementModel

## God Nodes (most connected - your core abstractions)
1. `CompetitorId` - 346 edges
2. `CompetitionId` - 284 edges
3. `Soarscore.Domain.PublishedClassDefinition` - 267 edges
4. `ClassDefinition` - 261 edges
5. `Soarscore.Domain.Competitions` - 247 edges
6. `Soarscore.Domain.People` - 215 edges
7. `Result` - 176 edges
8. `Soarscore.Domain` - 175 edges
9. `Soarscore.SeedData` - 154 edges
10. `Competition` - 129 edges

## Surprising Connections (you probably didn't know these)
- `FakePeopleQuery` --references--> `Provider`  [EXTRACTED]
  tests/Soarscore.Application.Tests/Shared/People/TestDoubles.cs → src/Soarscore.Application/Auth/CurrentUser.cs
- `FakePeopleQuery` --references--> `Subject`  [EXTRACTED]
  tests/Soarscore.Application.Tests/Shared/People/TestDoubles.cs → src/Soarscore.Application/Auth/CurrentUser.cs
- `Row` --references--> `CompetitorId`  [EXTRACTED]
  tests/Soarscore.Domain.Tests/TeamClassificationPropertyTests.cs → src/Soarscore.Domain/Competitions/Competition.cs
- `ResolvingATieBreakSteps` --references--> `Placing`  [EXTRACTED]
  tests/Soarscore.Acceptance.Tests/Steps/ResolvingATieBreakSteps.cs → src/Soarscore.Domain/Competitions/Competition.cs
- `PhaseDrawPropertyTests` --references--> `Rounds`  [EXTRACTED]
  tests/Soarscore.Domain.Tests/PhaseDrawPropertyTests.cs → src/Soarscore.Domain/Competitions/Competition.cs

## Import Cycles
- None detected.

## Communities (559 total, 13 thin omitted)

### Community 0 - "Entry"
Cohesion: 0.05
Nodes (57): EntryProjection, DateTimeOffset, Defect, Func, ImmutableArray, Penalty, PenaltyRecorded, Result (+49 more)

### Community 1 - "Soarscore.Domain.PublishedClassDefinition"
Cohesion: 0.04
Nodes (11): Soarscore.Domain.Scoring, Soarscore.Domain.Tests, Soarscore.Domain.Competitions, Soarscore.Domain.People, Soarscore.SeedData, Soarscore.Application.Tests.Queries.Entries, Soarscore.Domain.Entries, Soarscore.Domain.PublishedClassDefinition (+3 more)

### Community 2 - "Soarscore.Application.Tests.Shared.Competitions"
Cohesion: 0.08
Nodes (13): Soarscore.Application.Tests.Queries.Competitions, Soarscore.Application.Tests.Shared.Competitions, Soarscore.Application.Tests.Commands.Competitions, IServiceProvider, Type, FutureEvent, FutureEventBase, Dictionary (+5 more)

### Community 3 - "ReflightingForAMissedRoundSteps"
Cohesion: 0.09
Nodes (22): Warnings, CompetitionId, Dictionary, EntryId, Given, Group, HttpClient, HttpResponseMessage (+14 more)

### Community 4 - ".OpenEntry"
Cohesion: 0.10
Nodes (20): CaptureSlot, PendingFlightDiagnostic, DateTimeOffset, Fact, Flight, Gen, ImmutableArray, IReadOnlyList (+12 more)

### Community 5 - "test_gsclient.py"
Cohesion: 0.10
Nodes (36): _action_candidates(), _audit_plans(), check_common_audit_fields(), exact_sleep_factory(), execute_op(), FakeClock, FakeTransport, granular_sleep_factory() (+28 more)

### Community 6 - "Work items"
Cohesion: 0.09
Nodes (22): As built (2026-08-26), Before starting — all discharged, Decisions settled during planning (2026-08-26), Execution plan, Known traps (pre-answered by planning — verified against the tree), Out of scope (deferrals restated), Pipeline shape (one feature per fixture, shared machinery), Plan (+14 more)

### Community 7 - "Soarscore.Domain"
Cohesion: 0.07
Nodes (6): Soarscore.Application.Shared.Entries, Soarscore.Application.Commands.Competitions, Soarscore.Application.Shared.People, Soarscore.Application.Auth, Soarscore.Domain, Soarscore.Application.Shared.Competitions

### Community 8 - "CatalogueDrawPropertyTests"
Cohesion: 0.13
Nodes (14): MinPerGroupByRound, Sizes, MinPerGroup, TaskCount, Competition, DateTimeOffset, Dictionary, Fact (+6 more)

### Community 9 - "NumberOrParam"
Cohesion: 0.05
Nodes (40): Bands, JsonConverter, Rows, JsonSerializerOptions, ClassDefinitionHashing, JsonSerializerOptions, Utf8JsonReader, Utf8JsonWriter (+32 more)

### Community 10 - "Competitor"
Cohesion: 0.33
Nodes (6): Competitor, CompetitorNumber, Id, PersonRef, RegisteredAt, WithdrawnAt

### Community 11 - "Competition"
Cohesion: 0.06
Nodes (36): DateOnly, DateTimeOffset, Defect, IEnumerable, Penalty, PenaltyRecorded, ReflightRuling, Result (+28 more)

### Community 12 - ".SeedWired"
Cohesion: 0.20
Nodes (15): CancellationToken, IEventStore, ImmutableArray, Task, GetTeamRosters, GetTeamRostersHandler, ProtectionGroupRosterView, ScoringTeamMemberView (+7 more)

### Community 13 - ".Aggregate"
Cohesion: 0.10
Nodes (33): aggregate, dropped, DropPolicy, ApplyWhenResultsAtLeast, ApplyWhenRoundsCompletedAtLeast, Dimension, DropCount, TieBreak (+25 more)

### Community 14 - "F5JChristchurchTapeReadingExamplesTests"
Cohesion: 0.15
Nodes (18): FlownReading, Readings, CompetitionId, Competitor, Entry, EntryId, Fact, Group (+10 more)

### Community 15 - ".Of"
Cohesion: 0.14
Nodes (10): AllOf, Children, Predicate, ResolvedTiming, ArgumentException, Fact, FlightInterpreterTests, Fact (+2 more)

### Community 16 - "DeclaredTeamResult"
Cohesion: 0.08
Nodes (28): ImmutableArray, DeclaredResult, Aggregate, CompetitorRef, Placing, Promoted, DeclaredTeamContributor, CompetitorRef (+20 more)

### Community 17 - "When"
Cohesion: 0.09
Nodes (18): When, CompetitionId, Dictionary, EntryId, Given, Group, HttpClient, HttpResponseMessage (+10 more)

### Community 18 - "ExactDivergenceContractTests"
Cohesion: 0.09
Nodes (14): Missing, Fact, InlineData, InvalidOperationException, IReadOnlyList, JsonElement, List, Theory (+6 more)

### Community 19 - "ResolvingATieBreakSteps"
Cohesion: 0.10
Nodes (16): ImmutableArray, PendingTieBreaksView, PendingTieBreakView, CompetitionId, Dictionary, EntryId, Given, Group (+8 more)

### Community 20 - ".CheckLimits"
Cohesion: 0.15
Nodes (9): IReadOnlyList, JsonSerializerOptions, List, ClassDefinitionIngestion, ClassDefinitionIngestionFixtures, Fact, ClassDefinitionIngestionPropertyTests, Fact (+1 more)

### Community 21 - "TapeLandingScaleProofTests"
Cohesion: 0.15
Nodes (9): ConditionalTerm, Else, DateTimeOffset, Dictionary, Fact, ImmutableArray, IReadOnlyList, TapeLandingScaleProofTests (+1 more)

### Community 22 - "ClassDefinition"
Cohesion: 0.05
Nodes (48): Path, HashSet, IEnumerable, ImmutableArray, IReadOnlyDictionary, List, Phase, Task (+40 more)

### Community 23 - "Parameter"
Cohesion: 0.08
Nodes (27): Exception, Parameter, AllowedValues, BoundAt, DefaultValue, Description, Kind, Label (+19 more)

### Community 24 - "Soarscore.Application.Queries.People"
Cohesion: 0.05
Nodes (26): Soarscore.Infrastructure.Competitions, Soarscore.Acceptance.Tests.Tapes, Soarscore.Application.Shared.PilotGroups, Soarscore.Application.Seeding, Soarscore.Application.Tests.Tapes, Soarscore.Infrastructure.CompetitionClasses, Soarscore.Application.Tests.Auth, Soarscore.Infrastructure.People (+18 more)

### Community 25 - "Soarscore.Application.Queries.Competitions"
Cohesion: 0.11
Nodes (13): Soarscore.Application.Commands.Entries, Soarscore.Acceptance.Tests, Soarscore.Application.Commands.People, Soarscore.Acceptance.Tests.Support, Soarscore.Application.Queries.Competitions, Soarscore.Application.Queries.Scoring, Soarscore.Acceptance.Tests.Support.Gliderscore, Soarscore.Application.Commands.CompetitionClasses (+5 more)

### Community 26 - "EntryCapturePropertyTests"
Cohesion: 0.06
Nodes (34): DecideActual, DecideFlightModel, DecideModel, FlagValue, FlightPlan, MetricIndex, NumericValue, Pick (+26 more)

### Community 27 - "RecordCompetitionPenaltyDecideTests"
Cohesion: 0.20
Nodes (7): Competitor, DateTimeOffset, Fact, Gen, Penalty, PenaltyScope, RecordCompetitionPenaltyDecideTests

### Community 28 - "ClosingACompetitionSteps"
Cohesion: 0.15
Nodes (13): CompetitionId, DateTimeOffset, Dictionary, EntryId, Given, Group, HttpClient, HttpResponseMessage (+5 more)

### Community 29 - ".New"
Cohesion: 0.11
Nodes (19): TaskRoundState, Annulled, Complete, Drawn, InProgress, DateTimeOffset, Fact, Task (+11 more)

### Community 30 - "FixtureModels.cs"
Cohesion: 0.10
Nodes (41): Dictionary, Fact, IEnumerable, InlineData, IReadOnlyList, List, Theory, SnapshotResultParityTests (+33 more)

### Community 31 - "CaptureMeasurement"
Cohesion: 0.14
Nodes (19): CancellationToken, IClock, IEventStore, Task, CaptureMeasurementHandler, DateTimeOffset, Fact, FakeEventStore (+11 more)

### Community 32 - "DeclareInstrumentsHandler"
Cohesion: 0.17
Nodes (16): CancellationToken, IClock, IEventStore, Task, CorrectInstrumentDeclarationHandler, CancellationToken, IClock, IEventStore (+8 more)

### Community 33 - "ResolvedTask"
Cohesion: 0.07
Nodes (26): ExpectedRawScore, Shape, ScoreTerm, ImmutableArray, IReadOnlyDictionary, FlightSelector, ScoreTermRefs, InterpretedFlight (+18 more)

### Community 34 - "GrainMismatch"
Cohesion: 0.09
Nodes (34): ConservationRow, DroppedCell, IEventStore, StandingsCompared, Competition, Dictionary, Entry, Func (+26 more)

### Community 35 - "AuthSettings"
Cohesion: 0.19
Nodes (13): IConfiguration, IReadOnlyList, AuthMode, Mock, None, Oidc, AuthSettings, Audience (+5 more)

### Community 36 - "ReflightingAGroupSteps"
Cohesion: 0.15
Nodes (12): CompetitionId, Dictionary, EntryId, Given, Group, HttpClient, HttpResponseMessage, List (+4 more)

### Community 37 - "AcceptingTheDrawSteps"
Cohesion: 0.13
Nodes (10): CompetitionId, EntryId, Given, HttpClient, HttpResponseMessage, IReadOnlyList, List, Task (+2 more)

### Community 38 - "Then"
Cohesion: 0.09
Nodes (16): ImmutableArray, CompetitionScoreView, Then, CompetitionId, DateTimeOffset, Dictionary, EntryId, Given (+8 more)

### Community 39 - "AmendMeasurementDecideTests"
Cohesion: 0.14
Nodes (13): AmendmentFact, MeasurementDigest, DateTimeOffset, Fact, Gen, ImmutableArray, IReadOnlyList, AmendMeasurementDecideTests (+5 more)

### Community 40 - "ICommandHandler"
Cohesion: 0.14
Nodes (26): ICommandHandler, CancellationToken, IClock, IEventStore, Task, AddProtectionGroupMemberHandler, CancellationToken, IClock (+18 more)

### Community 41 - "ProtectedPair"
Cohesion: 0.15
Nodes (19): CancellationToken, Competition, IEventStore, ImmutableArray, Task, DrawProtectionDiagnosticsView, DrawProtectionViolationView, GetDrawProtectionDiagnostics (+11 more)

### Community 42 - "Plan — Capturing a score: the Entry write path and `entry_index`"
Cohesion: 0.06
Nodes (32): Acceptance, Context, Dependency order, Finding 1 — `entry_index` cannot be built from the Entry events as they stand · **fixed here**, Finding 2 — `TimeWindow.End` cannot be stated under `UntilAllFlightsComplete` · **fixed here**, Finding 3 — `OpenFlight` must not gate on the working-time window · **scope removal**, Finding 4 — capture-time rounding · **decided: apply it**, Four findings that shape the scope (+24 more)

### Community 43 - "Plan — Scoring: de-orphaning the scoring engine"
Cohesion: 0.06
Nodes (32): Acceptance, Context, Dependency order, Finding 1 — `ScoreCompetition` is a shell, not a mis-typed method, Finding 2 — amendment resolution exists nowhere in the tree, Finding 3 — the engine speaks `string`, the domain speaks typed ids, Finding 4 — `RecordedPenalty` and `Penalty` do not have the same shape, Finding 5 — nothing ever marks a task-round `Complete`, so the leaderboard must derive its own field (+24 more)

### Community 44 - "PenaltyDefinition"
Cohesion: 0.18
Nodes (22): AccruedInfo, PenaltyScope, PenaltyDefinition, Accrual, Effects, ExclusionGroups, PermittedScopes, PenaltyEffectSpec (+14 more)

### Community 45 - "The Competition Class notation — draft spec"
Cohesion: 0.07
Nodes (27): 10. Findings F1–F15, 11. Findings F16–F21, 12. Findings F22–F23 — the F3F probe, 13. Findings F24–F27 — the NZ probe, 14. Finding F28 — the F3F re-check, 15. Findings F29–F30 — the model-sync pass, 16. Finding F31 — the recordedness predicate, 1. Three rules the notation obeys (+19 more)

### Community 46 - "EntrySummary"
Cohesion: 0.20
Nodes (16): CancellationToken, IClock, IEventStore, Task, OpenEntryHandler, EntrySummary, DateTimeOffset, Fact (+8 more)

### Community 47 - ".ScoreCompetition"
Cohesion: 0.07
Nodes (36): ImmutableDictionary, Penalty, Result, TaskRoundCoordinate, ReflightRuling, At, By, CompetitorRef (+28 more)

### Community 48 - "Refined plan"
Cohesion: 0.09
Nodes (21): API — `src/Soarscore.Api` (`Commands.cs` / `Queries.cs`, kebab-case), Application commands — `src/Soarscore.Application/Commands/Competitions/`, Application queries — derived in-handler from the Competition aggregate (no new read-model documents), Classification engine — new `src/Soarscore.Domain/Scoring/TeamClassification.cs`, Cross-reference (house rule 2 — done during refinement, 2026-09-02), Decide functions (`Competition.cs`, defect-chain style, own code prefixes), Decisions settled with the owner (2026-09-02), Domain model — all inside the Competition aggregate (+13 more)

### Community 49 - "PilotGroupId"
Cohesion: 0.06
Nodes (66): Fixture, CancellationToken, IClock, IEventStore, PersonId, Task, AddPilotGroupMember, AddPilotGroupMemberHandler (+58 more)

### Community 50 - "RecordingAReflightRulingSteps"
Cohesion: 0.14
Nodes (11): CompetitionId, EntryId, Given, Group, HttpClient, HttpResponseMessage, List, ProblemDetails (+3 more)

### Community 51 - "CompetitorId"
Cohesion: 0.05
Nodes (46): CountsFor, IParsable, Guid, IFormatProvider, CompetitorId, GroupId, Role, ReflightRole (+38 more)

### Community 52 - "B.4 DEFINITIONS OF EXPRESSIONS"
Cohesion: 0.07
Nodes (28): B.4.10 Hand launching, B.4.11 Helicopter, B.4.12 Hot-air balloon, B.4.13 Jet reaction motor, B.4.14 Landing, B.4.15 Loading, B.4.16 Motor glider, B.4.17 Multi-rotor (+20 more)

### Community 53 - "ScoringTeamsSteps"
Cohesion: 0.11
Nodes (20): CompetitorFinalScoreView, Contributes, StandingsSnapshot, CompetitionId, Competitor, Dictionary, EntryId, Given (+12 more)

### Community 54 - "4. Binding class contract — deltas to `Steps/RecordingAGliderscoreFixtureSteps.cs`"
Cohesion: 0.10
Nodes (19): 1. Ground truth established by planning, 2. Files, 3. The feature file, verbatim, 4. Binding class contract — deltas to `Steps/RecordingAGliderscoreFixtureSteps.cs`, 5. Work items, 6. Testing approach notes, 7. Scope guards and widening gates, Gherkin keyword trap (unchanged, still applies) (+11 more)

### Community 55 - ".ResolveTask"
Cohesion: 0.13
Nodes (16): HornCase, LandingTable, Metrics, Dictionary, Fact, Func, ImmutableArray, InlineData (+8 more)

### Community 56 - "CorpusReplayRegistry"
Cohesion: 0.16
Nodes (20): Lazy, GroupNo, Instrument, IReadOnlyDictionary, IReadOnlySet, JsonSerializerOptions, Parameter, PilotNo (+12 more)

### Community 57 - "Scoring Service Build Plan"
Cohesion: 0.07
Nodes (26): Dependency Graph, Design Rules Every Agent Must Uphold, File Layout, Issue Tracking, Open Issues, Overview, Parallelism Summary, Scoring Service Build Plan (+18 more)

### Community 58 - ".Handler"
Cohesion: 0.13
Nodes (22): Soarscore.Infrastructure.Auth, CallerAccessToken, Token, CancellationToken, Task, IUserInfoProvider, UserInfoLookupException, UserInfoResult (+14 more)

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
Cohesion: 0.14
Nodes (23): CancellationToken, IClock, IEventStore, PersonId, Task, GrantRole, GrantRoleHandler, CancellationToken (+15 more)

### Community 63 - "FakeCurrentUser"
Cohesion: 0.06
Nodes (46): ICommandPolicy, AuthzOutcome, CancellationToken, ICurrentUser, IServiceProvider, Task, AuthenticatedPolicy, AuthzOutcome (+38 more)

### Community 64 - "Plan — Catalogue-choice draws: the CD picks each round's task"
Cohesion: 0.08
Nodes (24): Acceptance, Appendix A — the deferred follow-on: per-round parameter bindings, Context, Dependency order, Governing documents, Out of scope (deliberately), Phase A — Domain, Phase B — Application (+16 more)

### Community 65 - "DrawProtectionPropertyTests"
Cohesion: 0.13
Nodes (16): BigSecond, MaxPairwise, MaxRoundViolations, PairCount, DateTimeOffset, Dictionary, Fact, Field (+8 more)

### Community 66 - "TaskDefinition"
Cohesion: 0.07
Nodes (41): TaskDefinition, Flights, FlightValidWhen, FloorAtZero, Group, Metrics, Name, Normalise (+33 more)

### Community 67 - "Story — Normalisation lower clamp (floor NormalisedScore at 0)"
Cohesion: 0.11
Nodes (18): As built (2026-08-28) — WI-1..WI-4 landed, WI-5 fast loop green, Context map (keep the implementer's window small), D1 — The clamp is uniform: every arrangement with a `Normalisation`, both directions, D2 — Rulebook position (cited): the clamp implements "negative → zero" at the normalised grain, D3 — Placement and exact form, D4 — Deliberately out of scope (do not "fix" here), Decisions settled during planning (do not relitigate), Ground truth — witness cell and expected post-change outcomes (+10 more)

### Community 68 - "Design decisions — settled here, do not relitigate"
Cohesion: 0.09
Nodes (22): Before starting, D1 — The composition formula and its row condition, D2 — Which flights: all of the entry's, guarded to be equivalent to the selection, D3 — Term source: the resolved task, per round, D4 — Metrics construction: decode, plus the intrinsic — do not call Interpret, D5 — The classification split dissolves; the mirror survives, re-anchored, D6 — Transitional parity gate, then delete (the prior story's proven pattern), D7 — Nothing outside `tests/` + `kanban/` (+14 more)

### Community 69 - "PrescribingADrawSteps"
Cohesion: 0.15
Nodes (13): CompetitionId, Given, HttpClient, HttpResponseMessage, IEnumerable, IReadOnlyList, List, Table (+5 more)

### Community 70 - "Work items"
Cohesion: 0.08
Nodes (23): Before starting — done, Decisions settled before planning (user, 2026-08-21), Findings from reading the tree, Out of scope — deliberately, Plan, Planner's calls — flag for veto when this plan is reviewed, Risks, Story — Reflights: `ReflightGroupAppended` (+15 more)

### Community 71 - "TeamsDecideTests"
Cohesion: 0.14
Nodes (7): Competitors, DateTimeOffset, Fact, ImmutableArray, InlineData, Theory, TeamsDecideTests

### Community 72 - ".CompetitionAdopting"
Cohesion: 0.15
Nodes (4): Fact, InlineData, Theory, PhaseDrawnDecideTests

### Community 73 - "PilotGroup"
Cohesion: 0.07
Nodes (38): DateTimeOffset, Defect, ImmutableArray, IReadOnlyList, Result, PilotGroup, DeletedAt, Id (+30 more)

### Community 74 - "Plan — The CD's choices: `BindParameter`"
Cohesion: 0.09
Nodes (22): Acceptance, Context, Dependency order, Finding 1 — `ParameterBindingPoint.PerRound` is unrepresentable · **deferred**, Finding 2 — `Parameter.DefaultValue` is inert · **fixed here, see WI-2**, Governing documents, Out of scope (deliberately), Phase A — Domain (+14 more)

### Community 75 - "Context"
Cohesion: 0.09
Nodes (22): A model gap this plan closes before WI-1, not silently, Context, Dependency order, Governing documents, Out of scope (deliberately), Phase A — Domain, Phase B — Application, Phase C — Api and verification (+14 more)

### Community 76 - "Work items"
Cohesion: 0.06
Nodes (32): As built (2026-08-28), Before starting, D1 — Replay mechanics per fixture, D2 — Divergence citation register (new token N1), D3 — F5J class-definition authoring spec (comps 45, 135, 121), D4 — F3K class-definition authoring spec (comps 17, 54), D5 — ReplayDriver / ReplaySteps widening (WI-1, exhaustive; shared files), D6 — The G4 comparator-property step (new Then, shared file, WI-1) (+24 more)

### Community 77 - ".LoadAsync"
Cohesion: 0.10
Nodes (29): CancellationToken, IClock, IEventStore, Task, AssignScoringTeamMembershipHandler, CancellationToken, IClock, IEventStore (+21 more)

### Community 78 - ".ScoreGroup"
Cohesion: 0.24
Nodes (7): GroupResult, Warnings, PenaltyApplication, ScoreWarning, TaskResultState, NoResult, Valid

### Community 79 - "ImmutableArray"
Cohesion: 0.07
Nodes (33): ICollection, ResolvedSchedule, Round, Func, ImmutableArray, Message, Draw, CreatedAt (+25 more)

### Community 80 - "TaskRoundCompleted"
Cohesion: 0.11
Nodes (20): minRounds, minTasks, outcomes, RoundOutcome, TaskRoundCompleted, taskRefs, DateTimeOffset, Fact (+12 more)

### Community 81 - "RankingEngineOutcomePropertyTests"
Cohesion: 0.17
Nodes (17): Cut, Halt, OrderKey, Policy, Strict, Cells, Disq, Fact (+9 more)

### Community 82 - "Work items"
Cohesion: 0.09
Nodes (21): Before starting — done, Decisions settled before planning (user, 2026-08-24), Findings from reading the tree, Out of scope — deliberately, Plan, Planner's calls — flag for veto when this plan is reviewed, Property-based invariants (named now, per CLAUDE.md), Reflight-scoring rulings (+13 more)

### Community 83 - "GroupScoreView"
Cohesion: 0.17
Nodes (16): CancellationToken, Entry, IEventStore, ImmutableArray, IReadOnlyDictionary, IReadOnlyList, Task, CompetitorTaskResultView (+8 more)

### Community 84 - "SystemClock"
Cohesion: 0.12
Nodes (28): CancellationToken, IClock, IEventStore, Task, FinaliseCompetition, FinaliseCompetitionHandler, IClock, IEventStore (+20 more)

### Community 85 - "Story — Model tie-break policy as class data"
Cohesion: 0.10
Nodes (19): Adoption checks 17–19 (the inventory grows by three), Decisions (pre-answered during flesh-out 2026-08-30; D1, D8, D10 and the, Engine design, Invariant T — the property, named here per CLAUDE.md (goes verbatim into, Known traps (pre-answered — do not reopen inside this story), Out of scope (restated for sign-off), Record (close-out 2026-08-30), Story invariant for sign-off (+11 more)

### Community 86 - ".Validate"
Cohesion: 0.14
Nodes (8): IReadOnlyList, ConstantTerm, Value, SingleFlight, Fact, ClassDefinitionValidationTests, AdoptedRules, ClassDefinitionFixtures

### Community 87 - "Core Principles"
Cohesion: 0.10
Nodes (20): Access is strictly via an REST based API, Append only immutable log as state storage (Event Sourced), Commands and Queries only, Core-owned invariants, Core Principles, CQRS pattern to cleanly seperate Reads from Writes, Domain Driven Design, Functional-Like as a Core Princple (+12 more)

### Community 88 - "ContactDetails"
Cohesion: 0.15
Nodes (13): PersonId, ContactDetails, Email, HomeCity, Phone, Fact, PersonTests, DateTimeOffset (+5 more)

### Community 89 - "RC Soaring Competitions — Key Concepts"
Cohesion: 0.06
Nodes (32): Assumed Value, Capture policy, Competition, Competition Class, Competitor, Contribution Eligibility, Draw, Entry (+24 more)

### Community 90 - "Plan — Command-side steel thread: Person end-to-end"
Cohesion: 0.10
Nodes (20): Context, Dependency order, Governing documents, Out of scope (deliberately), Phase A — Foundations, Phase B — The Application kernel, Phase C — Adapters, Plan — Command-side steel thread: Person end-to-end (+12 more)

### Community 91 - "DivergenceEntry"
Cohesion: 0.07
Nodes (19): Given, IReadOnlyList, Task, Then, When, HarnessSelfCheckSteps, Task, When (+11 more)

### Community 92 - "PersonDecideTests"
Cohesion: 0.19
Nodes (4): Fact, InlineData, Theory, PersonDecideTests

### Community 93 - "PrescribeDrawDecideTests"
Cohesion: 0.22
Nodes (5): DateTimeOffset, Fact, ImmutableArray, IReadOnlyList, PrescribeDrawDecideTests

### Community 94 - ".New"
Cohesion: 0.11
Nodes (29): CancellationToken, IEventStore, IReadOnlyList, PersonId, Task, GetPilotGroup, GetPilotGroupHandler, PilotGroupMemberView (+21 more)

### Community 95 - "Work items"
Cohesion: 0.11
Nodes (18): Before starting, Decisions settled during planning (2026-08-25), Execution plan — how an agent (or agents) runs this, Findings from reading the tree (verified 2026-08-25), Out of scope (deferrals restated, untouched), Plan, Story — Prescribed-draw import capability, What (+10 more)

### Community 96 - "DrawAcceptanceDecideTests"
Cohesion: 0.20
Nodes (7): CompetitorRef, DateTimeOffset, Fact, GroupRef, InlineData, Theory, DrawAcceptanceDecideTests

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

### Community 101 - "GliderscoreFixture"
Cohesion: 0.11
Nodes (27): Kept, ReflightRows, SlotCapture, GliderscoreFixture, ScoresRow, GroupNo, HttpClient, IEnumerable (+19 more)

### Community 102 - ".Fixture"
Cohesion: 0.21
Nodes (10): ActualResult, Dictionary, Fact, InlineData, InvalidOperationException, IReadOnlyList, List, Theory (+2 more)

### Community 103 - "F3F.1 GENERAL RULES"
Cohesion: 0.11
Nodes (19): F3F.1.10 Safety, F3F.1.11 Judging, F3F.1.12 Scoring, F3F.1.13 Classification, F3F.1.14 Team Classification, F3F.1.15 Organisation of the Contest, F3F.1.16 Changes, F3F.1.17 Weather Conditions and interruptions (+11 more)

### Community 104 - "OidcPinnedUserInfoTests"
Cohesion: 0.12
Nodes (18): IAsyncLifetime, StubUserInfo, CancellationToken, Dictionary, Fact, Func, HttpClient, HttpResponseMessage (+10 more)

### Community 105 - "Plan — Class-definition adoption steel thread: `Validate()` and `PublishClassDefinition`"
Cohesion: 0.11
Nodes (18): Context, Dependency order, Governing documents, Out of scope (deliberately), Phase A — `Validate()` and ingestion limits, Phase B — `class_library` read model and the write path, Phase C — Api and end-to-end verification, Plan — Class-definition adoption steel thread: `Validate()` and `PublishClassDefinition` (+10 more)

### Community 106 - "Design decisions (settled here, cited from code)"
Cohesion: 0.08
Nodes (23): Before starting — resolved at scoping (2026-08-30), Cross-references checked (housekeeping rule 2), D-A1 — Aggregate-scoped Zero* acts at the task-round stage, through the existing raw-stage engine path, D-A2 — Anchoring: the Zero* record must name the task-round it zeroes, D-A3 — A Zero* record with no `TaskRound` coordinate cannot be anchored: refused at record time, refused loudly at score time, D-A4 — Mixed-effect definitions act in both stages; that is the rule, not a double-count, D-B1 — `ApplyRawPenalties` surfaces a Disqualify flag; the raw stage's return type grows, D-B2 — The flag is flag-only: no score change, OR-accumulated through the walk (+15 more)

### Community 107 - "CompetitionId"
Cohesion: 0.04
Nodes (88): ClassCorpusSeederHost, ICommand, IHttpMaxRequestBodySizeFeature, WebApplication, Commands, IConfiguration, IReadOnlyList, JwtBearerOptions (+80 more)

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

### Community 113 - "Result"
Cohesion: 0.04
Nodes (81): Actor, Anonymous, System, CancellationToken, Guid, IReadOnlyList, Task, ExpectedVersion (+73 more)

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
Cohesion: 0.08
Nodes (26): ImmutableArray, SeedTapeMeasure, Definition, Marks, ImmutableArray, SeedTapeNzAlesM10m, Definition, Marks (+18 more)

### Community 120 - "Plan — Create-competition steel thread: `CreateCompetition`"
Cohesion: 0.12
Nodes (16): Context, Dependency order, Governing documents, Out of scope (deliberately), Phase A — `competitions` read model, Phase B — `CreateCompetition` write path, Phase C — Api and end-to-end verification, Plan — Create-competition steel thread: `CreateCompetition` (+8 more)

### Community 121 - "Person"
Cohesion: 0.14
Nodes (15): DateTimeOffset, Defect, ImmutableArray, ImmutableHashSet, Result, ClubAffiliation, ClubName, MembershipNumber (+7 more)

### Community 122 - ".Normalise"
Cohesion: 0.20
Nodes (12): Normalisation, Direction, Round, WinnerScore, Rounding, ImmutableArray, ImmutableDictionary, IReadOnlyDictionary (+4 more)

### Community 123 - "2. Findings"
Cohesion: 0.15
Nodes (12): 1. Why, 2.1 Competition catalogue (public, easy), 2.2 What `eScoringInterface.exe` actually is, 2.3 Server API (recovered by decompiling GliderScore.exe 6.79 U5), 2.4 Download zip contents, 2.5 Caveats learned the hard way, 2. Findings, 3. Fit with the existing fixture pipeline (+4 more)

### Community 124 - "Dispatcher"
Cohesion: 0.12
Nodes (22): CountLetters, Echo, CancellationToken, IServiceProvider, Task, Type, Dispatcher, ICommand (+14 more)

### Community 125 - ".EnsurePersonAsync"
Cohesion: 0.19
Nodes (12): IReadOnlyList, MockAuthOptions, MockPersona, Slug, CancellationToken, ILogger, IServiceScopeFactory, PersonId (+4 more)

### Community 126 - "Rule map — topic × class"
Cohesion: 0.12
Nodes (15): Contest shape, Contest shape, Cross-class NZ rules, Drop-worst, Flight points and landing bonus, Launch-height scoring (F5 only), Normalisation and rounding, NZ national classes (NZMAA Section 5: Soaring, October 2024 Rev 3.0) (+7 more)

### Community 127 - "SECTION A - CIAM INTERNAL REGULATIONS"
Cohesion: 0.06
Nodes (35): A.10.1 Requirements for proposals, A.10.2 Effective date of rule changes, A.10.3 Submission procedure, A.10 SUBMISSION OF PROPOSALS TO THE CIAM, A.11.1 Emergency safety rules, A.11.2 Emergency safety notices, A.11 EMERGENCY SAFETY RULES & NOTICES, A.12 AEROMODELLING FUND (+27 more)

### Community 128 - "Design decisions — settled here, do not relitigate"
Cohesion: 0.08
Nodes (23): As-built (2026-08-29), Before starting, D1 — Exact semantics of the exposed value, D2 — Placement: parallel map on `GroupResult`, not a second field on `TaskResult`, D3 — Population rules inside `NormalisationEngine.Normalise` (both branches), D4 — Fail-loud view mapping, D5 — API surface changes none, D6 — Harness grain-1 flips to HTTP where the authored class permits it (+15 more)

### Community 129 - "RoleGranted"
Cohesion: 0.20
Nodes (12): IdentityLink, DateTimeOffset, ClubAffiliationChanged, ContactDetailsChanged, IdentityLinked, PersonEvent, PersonRenamed, RoleGranted (+4 more)

### Community 130 - "AllFlights"
Cohesion: 0.33
Nodes (3): AllFlights, Fact, FlightZeroingTaskGateTests

### Community 131 - ".SeedCompetition"
Cohesion: 0.33
Nodes (7): Competition, DateTimeOffset, Fact, Func, Store, Task, GetDrawMatrixHandlerTests

### Community 132 - "Story — Ship on three stores: Fisher/SQLite, Marten/PostgreSQL, Polecat/SQL Server"
Cohesion: 0.13
Nodes (14): Also done, not in the original plan, Before starting, Deliberately not done, One thing deliberately left short of the story's title, Outcome — as built, 2026-08-16, Plan, Property-based testing, Scope of this pass — Fisher/SQLite only (+6 more)

### Community 133 - ".BuildDrawnCompetition"
Cohesion: 0.20
Nodes (11): UndefinedRequiresRuling, TieBreakFlyoff, Competition, Competitors, DateTimeOffset, Fact, ImmutableArray, InlineData (+3 more)

### Community 134 - "Refined plan"
Cohesion: 0.13
Nodes (14): Before starting, Handoff notes (read this before any sub-agent task), Hunt log (WI-2A — 2026-09-03), Move 1 — f3j-international GS team-ladder oracle + comparison, Move 2 — Grow the corpus with team-bearing comps, Move 3 (2026-09-07) — rule-5 team framing amendment, Refined plan, Story — Team-parity fixtures: validate team results against GliderScore (+6 more)

### Community 135 - "FakePeopleQuery"
Cohesion: 0.28
Nodes (13): IReadOnlyList, AuthBootstrap, LinkSignIn, DateTimeOffset, Fact, FakeEventStore, Guid, IEventStore (+5 more)

### Community 136 - ".SeedAsync"
Cohesion: 0.16
Nodes (16): EventStore, CancellationToken, IDispatcher, IReadOnlyList, Task, ClassCorpusSeedEntry, ClassCorpusSeeder, ClassCorpusSeedReport (+8 more)

### Community 137 - "FakeEventStore"
Cohesion: 0.08
Nodes (36): IClock, IEventStore, ConfigureTeamClassificationHandler, CancellationToken, IEventStore, ImmutableArray, Task, ScoreTeamStandings (+28 more)

### Community 138 - "TeamClassificationEngineTests"
Cohesion: 0.33
Nodes (6): TeamClassificationConfiguration, Enabled, Method, Fact, Result, TeamClassificationEngineTests

### Community 139 - ".LoadCurrentAsync"
Cohesion: 0.26
Nodes (10): CancellationToken, Guid, IDocumentOperations, IDocumentSession, IEvent, IReadOnlyList, Task, FisherPersonSummaryProjection (+2 more)

### Community 140 - "GetCompetition"
Cohesion: 0.14
Nodes (21): CancellationToken, Competition, IEventStore, ImmutableArray, Task, CompetitionView, GetCompetition, GetCompetitionHandler (+13 more)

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

### Community 145 - "PersonRegistered"
Cohesion: 0.23
Nodes (5): PeopleProjection, PersonRegistered, ArgumentException, Fact, PeopleProjectionTests

### Community 146 - "Pre-requisites (sub-agent dispatchable — gate WI-1–4)"
Cohesion: 0.12
Nodes (15): As built 2026-08-27, Before starting, PRE-1 — Per-comp export: comp 45, 2019 F5J Christchurch (`f5j-christchurch-2019`), PRE-2 — Per-comp export: comp 135, F5J Hawkes Bay and Team Trials (`f5j-hawkes-bay-trials`), PRE-3 — Per-comp export: comp 17, Southern Fling (`f3k-southern-fling`), PRE-4 — Per-comp export: comp 121, NZ South Island F5J (`f5j-nz-south-island`), PRE-5 — Per-comp export: comp 54, 2020 June F3K (`f3k-june-2020`), Pre-requisites (sub-agent dispatchable — gate WI-1–4) (+7 more)

### Community 147 - "ReplaySteps"
Cohesion: 0.25
Nodes (4): Table, Then, ReplaySteps, Fixture

### Community 148 - "triage.py"
Cohesion: 0.19
Nodes (18): _assignment_sort_key(), check_draw_completeness(), _common_fields(), convert_records(), _decode_duration_slots(), _decode_f3k_slots(), _decode_f5k_flights(), _decode_passthrough() (+10 more)

### Community 149 - "ReadingScale"
Cohesion: 0.15
Nodes (8): ReadingScale, Marks, OffScaleReading, ReadingSet, Unit, ScaleMark, InvalidOperationException, TapeMapping

### Community 150 - "CLAUDE.md — Soarscore"
Cohesion: 0.15
Nodes (13): Agent QA gates, CLAUDE.md — Soarscore, Core architectural law: Competition Class model vs. core system, Domain in one screen, graphify, House-keeping rules, Key constraints, Pointers (+5 more)

### Community 151 - "fai-rule.sh"
Cohesion: 0.39
Nodes (9): cmd_check_links(), cmd_find(), cmd_show(), cmd_toc(), die(), norm_ref(), fai-rule.sh script, volume_file() (+1 more)

### Community 152 - "FinaliseDecideTests"
Cohesion: 0.16
Nodes (7): DateTimeOffset, Fact, ImmutableArray, InlineData, Theory, FinaliseDecideTests, OneTeamResult

### Community 153 - "MultiTaskDrawPropertyTests"
Cohesion: 0.19
Nodes (10): Groupings, DateTimeOffset, Dictionary, Fact, Field, Gen, IEnumerable, ImmutableArray (+2 more)

### Community 154 - "RecordEntryPenaltyDecideTests"
Cohesion: 0.26
Nodes (6): Fact, Gen, ImmutableArray, Penalty, PenaltyScope, RecordEntryPenaltyDecideTests

### Community 155 - "MeasuredValue"
Cohesion: 0.10
Nodes (26): Competition, TaskResolver, DeclaredInstrument, Instrument, Metric, Scale, MeasuredValue, Flag (+18 more)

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

### Community 161 - "PersonSummary"
Cohesion: 0.05
Nodes (50): ClaimsPrincipal, IServiceCollection, Actor, CancellationToken, IReadOnlyList, PersonId, Task, HttpCurrentUser (+42 more)

### Community 162 - "GliderScore fixture extraction"
Cohesion: 0.08
Nodes (24): Adding a fixture, Deterministic row order, Differential gate result, GliderScore fixture extraction, How the corpus is consumed, Index contract (rule 5), Limitations, NZ master caveat and opt-in tolerant mode (+16 more)

### Community 163 - "CompetitionEvent"
Cohesion: 0.09
Nodes (16): InstrumentDeclaration, At, By, Instruments, InstrumentDeclarationCorrection, At, By, Instruments (+8 more)

### Community 164 - "test_csvparse.py"
Cohesion: 0.10
Nodes (22): assert_record_typed_equal(), _corrupted_documents(), default_line(), document(), _download_records(), composite, given, parametrize (+14 more)

### Community 165 - ".SeedCompetition"
Cohesion: 0.11
Nodes (27): CancellationToken, IEventStore, Task, RecordCompetitionPenalty, RecordCompetitionPenaltyHandler, Penalty, By, CompetitorRef (+19 more)

### Community 166 - "mine_catalogue.py"
Cohesion: 0.14
Nodes (21): collect_comps(), is_comp_id_value(), locate_comp_select(), main(), make_arg_parser(), mine_catalogue(), option_to_comp(), parse_comps() (+13 more)

### Community 167 - "Plan — Pilot Groups (organiser-scoped pilot subsets)"
Cohesion: 0.08
Nodes (23): Context, Dependency order, Gate G0 — Glossary approval for `Pilot Group` (no code), Gate G0′ — Read-model siting decision (no code), Governing documents, Invariants this thread is really about, Out of scope (deliberately), Phase A — Domain (+15 more)

### Community 168 - "Enumerations.cs"
Cohesion: 0.05
Nodes (38): CapScope, PerFlight, PerTask, CompositionKind, ChooseFromCatalogue, FixedSequence, DropDimension, ByRound (+30 more)

### Community 169 - "AcceptanceFixture"
Cohesion: 0.14
Nodes (13): BeforeTestRun, Program, AfterTestRun, HttpClient, PostgreSqlContainer, SemaphoreSlim, ServiceProvider, Task (+5 more)

### Community 170 - ".BuildDrawnCompetition"
Cohesion: 0.19
Nodes (12): ReflightSelection, BetterOf, NotPermitted, Replacement, Competition, Competitors, DateTimeOffset, Fact (+4 more)

### Community 171 - ".DrawnCompetitionAsync"
Cohesion: 0.22
Nodes (12): CancellationToken, IClock, IEventStore, Task, RecordReflightRulingHandler, CancellationToken, Competition, Fact (+4 more)

### Community 172 - "Soarscore — Users"
Cohesion: 0.18
Nodes (10): 1. Organiser, 2. Contest Director, 3. Scorer, 5. Pilot / Competitor, Direct users, Indirect users, Multiple "Hats" Rule, Purpose (+2 more)

### Community 173 - "Drop-worst"
Cohesion: 0.18
Nodes (11): 1. Configuration source (Comps table), 2. `DropScoreOption` decode and gating, 3. Staged activation — how many drops at R rounds flown, 4. Selection basis (task-driven vs round-driven), 5. Tie-breaking among equal drop candidates — deterministic, 6. Marking and exclusion, 7. Re-flights, 8. F3K-gated variant (`f3kRecord`) (+3 more)

### Community 174 - "4 Soaring (all Classes)"
Cohesion: 0.11
Nodes (18): 4.10 Timing, 4.11 Landing, 4.12 Precision Landings for Gliding events, 4.13 Precision Landings for Electric Events, 4.14 Contests, 4.15 NZ Classes, 4.16 FAI Classes, 4.17 Altitude Limiters (+10 more)

### Community 175 - "DrawingACatalogueChoicePhaseSteps"
Cohesion: 0.18
Nodes (12): CompetitionId, Given, HttpClient, HttpResponseMessage, List, ProblemDetails, Table, Task (+4 more)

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

### Community 184 - "NzNdcSeedArithmeticTests"
Cohesion: 0.26
Nodes (5): Dictionary, Fact, InlineData, Theory, NzNdcSeedArithmeticTests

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
Cohesion: 0.19
Nodes (34): boolean_token_csv_bytes(), check_urls(), csv_member_name(), duration_csv_bytes(), fetch(), fixture_csv_bytes(), make_client(), make_zip_bytes() (+26 more)

### Community 190 - "GroupSpotsPropertyTests"
Cohesion: 0.04
Nodes (56): DrawOp, FieldOp, IReadOnlyCollection, OpKind, Ops, SpotBase, Competition, Entry (+48 more)

### Community 191 - "Soarscore.Infrastructure.Tests.csproj"
Cohesion: 0.20
Nodes (9): $(SoarscoreTargetFramework), AwesomeAssertions, Fisher, Marten, Microsoft.NET.Test.Sdk, Testcontainers.PostgreSql, xunit.runner.visualstudio, xunit.v3 (+1 more)

### Community 192 - ".DrawnCompetitionAsync"
Cohesion: 0.20
Nodes (15): CancellationToken, IClock, IEventStore, ImmutableArray, Task, RecordTieBreakOutcome, RecordTieBreakOutcomeHandler, TieBreakOutcomePlacing (+7 more)

### Community 193 - "Competition rules for RC soaring"
Cohesion: 0.22
Nodes (8): Auditing a change for compliance, Competition rules for RC soaring, Invariants — **FAI classes only**, Never `Read` a file in `source-docs/`, Retrieval ladder — stop at the first rung that answers the question, Rules → architecture, Rules for working with this corpus, The corpus

### Community 194 - "Competition Rules — Generally Applicable (all contest types)"
Cohesion: 0.22
Nodes (9): 1. Pilot assignment to groups (the draw), 2. Data the timer / helper collects, 3. Group score (normalisation), 4. Round score, 5. Final classification (common), 6. Penalties (common), 7. Re-flights (common pattern), Competition Rules — Generally Applicable (all contest types) (+1 more)

### Community 195 - "GsClient"
Cohesion: 0.13
Nodes (12): classify_action(), GsClient, Exception, Read-only, rate-limited, auditable client for gliderscore.com., True iff action is exactly a read-only allowlisted ACTION (case-sensitive)., Raised for any attempt outside the read-only allowlist., Wraps OS/HTTP-level transport failures (never an allowlist refusal)., Default transport: one urllib.request round trip per request dict. (+4 more)

### Community 196 - "GroupConstraint"
Cohesion: 0.22
Nodes (11): MinEnforcement, Shall, Should, GroupConstraint, MinEnforcement, MinValidResults, ResolvedGroupConstraint, Dictionary (+3 more)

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

### Community 203 - "ClassDefinitionValidationPropertyTests"
Cohesion: 0.28
Nodes (6): ExpectedCode, Definition, Fact, Func, Gen, ClassDefinitionValidationPropertyTests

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

### Community 210 - "B.1.2 Classification of model aircraft"
Cohesion: 0.11
Nodes (19): B.1.1 General definition, B.1.2.1 Category F1 - Free Flight, B.1.2.2 Category F2 - Control Line Flight, B.1.2.3 Category F3 - Radio Controlled Flight, B.1.2.4 Category F4 - Scale Model Aircraft, B.1.2.5 Category F5 - Radio Control Electric Powered Aircraft, B.1.2.6 Category F7 - Radio Controlled Aerostats, B.1.2.7 Category F9 - Drone Sports (+11 more)

### Community 211 - "Story — NZ NDC seed classes: X5J (Class O), F5J NDC, F5K NDC"
Cohesion: 0.20
Nodes (9): Before starting / cross-references (house rule 2), Completion note (2026-09-04), Interpretations made (no ruling requested; Pete may veto any), Plan, Related finding (out of scope here, filed in tech-debt), Rulebook defects found (left as written; NZMAA's to fix), Story — NZ NDC seed classes: X5J (Class O), F5J NDC, F5K NDC, What (+1 more)

### Community 212 - "Soarscore.Application"
Cohesion: 0.06
Nodes (19): Alias, Soarscore.Application.Tests.Commands.Entries, Soarscore.Application.Tests, Soarscore.Infrastructure, Soarscore.Api, Soarscore.Application.Tests.Shared.Entries, Soarscore.Application, Soarscore.ArchitectureTests (+11 more)

### Community 213 - "Compliance check"
Cohesion: 0.25
Nodes (7): 1. Scope the check, 2. Pull the rules, 3. Verify numbers against source, 4. Check it against the architectural law, 5. Check it against the rest of the corpus, 6. Report, Compliance check

### Community 214 - "BindIdentity"
Cohesion: 0.21
Nodes (15): CancellationToken, IClock, IEventStore, PersonId, Task, BindIdentity, BindIdentityHandler, DateTimeOffset (+7 more)

### Community 215 - "test_mine_catalogue.py"
Cohesion: 0.25
Nodes (11): build_page(), fake_sleep(), FakeClock, make_harness(), option(), read_audit_lines(), test_all_flow_posts_generic_webforms_postback_and_audits_both_ops(), test_duplicate_option_values_keep_first_occurrence() (+3 more)

### Community 216 - "IEntryQuery"
Cohesion: 0.14
Nodes (16): CancellationToken, IEventStore, IReadOnlyDictionary, Task, EntryCollector, IEntryQuery, CancellationToken, IEventStore (+8 more)

### Community 217 - "GroupSpot"
Cohesion: 0.31
Nodes (9): GroupSpot, CancellationToken, Fact, Group, IReadOnlyList, List, Task, GroupSpotsEventStoreTests (+1 more)

### Community 218 - ".ClassHMetrics"
Cohesion: 0.36
Nodes (5): Dictionary, Fact, InlineData, Theory, NzClassHSeedArithmeticTests

### Community 219 - ".ResolveAndInterpret"
Cohesion: 0.13
Nodes (16): ISet, ImmutableArray, IReadOnlyDictionary, IReadOnlySet, FlightMetricResolution, IReadOnlyDictionary, FlightResult, FlightResultState (+8 more)

### Community 220 - "Story — Paper-convention encodings: an entered 0 on landing scores zero; a flight that reaches the horn earns no landing"
Cohesion: 0.17
Nodes (11): Alternative homes considered and set aside, As built (2026-09-28, accepted to completed 2026-09-29 — commit pending), Before starting, Cross-reference (house rule 2), Design questions to settle, NdcScore's part once it lands, Plan, Story — Paper-convention encodings: an entered 0 on landing scores zero; a flight that reaches the horn earns no landing (+3 more)

### Community 221 - "BindParameterDecideTests"
Cohesion: 0.18
Nodes (4): Fact, InlineData, Theory, BindParameterDecideTests

### Community 222 - "C.18 SAFETY"
Cohesion: 0.25
Nodes (8): C.18.1 Premise, C.18.2 Competence, C.18.3 Prohibited, C.18.4 Other requirements, C.18.5 Pre-flight checks, C.18.6 After launch of the model, C.18.7 Flying sites, C.18 SAFETY

### Community 223 - "CompetitionReplaceTaskRoundPropertyTests"
Cohesion: 0.13
Nodes (15): EventKind, phaseCount, roundsPerPhase, targetPhase, targetTaskRound, taskRoundsPerRound, Gen, kind (+7 more)

### Community 224 - "5.5.1 GENERAL RULES"
Cohesion: 0.25
Nodes (8): 5.5.1.1 Definition of Electric Powered Motor Gliders, 5.5.1.2 Builder of the Model Aircraft, 5.5.1.3 General Characteristics of RC Electric Powered Motor Gliders F5, 5.5.1.4 Energy Limiter/Logger, 5.5.1.5 Procedure for Limiter and Logger Checking, 5.5.1.6 Number of Model Aircraft, 5.5.1.7 Competitor and Helper, 5.5.1 GENERAL RULES

### Community 225 - ".SetUpAsync"
Cohesion: 0.46
Nodes (5): Fact, Group, List, Task, TaskRoundRecordingEventStoreTests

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

### Community 231 - "PublishClassDefinition"
Cohesion: 0.06
Nodes (57): Hash, SystemCurrentUser, Actor, Email, EmailVerified, IsAuthenticated, Name, PersonId (+49 more)

### Community 232 - "Soarscore.Application.Tests.csproj"
Cohesion: 0.25
Nodes (7): $(SoarscoreTargetFramework), AwesomeAssertions, CsCheck, Microsoft.NET.Test.Sdk, xunit.runner.visualstudio, xunit.v3, Microsoft.NET.Sdk

### Community 233 - "ResultTests"
Cohesion: 0.39
Nodes (3): Fact, InvalidOperationException, ResultTests

### Community 234 - "AdditionalFullRound"
Cohesion: 0.48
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

### Community 239 - "LookupRow"
Cohesion: 0.13
Nodes (16): ImmutableArray, Result, ComposedReadingScale, Awards, Tape, ReadingAward, TapeComposition, LookupRow (+8 more)

### Community 240 - "Comparison"
Cohesion: 0.12
Nodes (15): ScoreTerm, Predicate, Comparator, EqualTo, GreaterOrEqual, GreaterThan, LessOrEqual, LessThan (+7 more)

### Community 241 - "f5j-christchurch-2019/ladder.py"
Cohesion: 0.38
Nodes (6): get_time_in_seconds(), load(), main(), GlobalFunctions_MOD.vb:3116-3134 RoundNumber, VB Int floors toward -inf., Scoring_MOD.vb:626-631 GetTimeInSeconds, Fix() truncates toward zero., round_number()

### Community 242 - "C.20 COMPLAINTS AND PROTESTS"
Cohesion: 0.29
Nodes (7): C.20.1.1 Complaints prior to an event, C.20.1.2 Complaints during an event, C.20.1 Complaints, C.20.2 Protests, C.20.3 Time limit for lodging protests, C.20.4 Appeals, C.20 COMPLAINTS AND PROTESTS

### Community 243 - ".BuildCompetition"
Cohesion: 0.19
Nodes (14): RoundOrdinal, TaskCode, Competitors, DateTimeOffset, Dictionary, Fact, GroupByRound, ImmutableArray (+6 more)

### Community 244 - "FakeEntryQuery"
Cohesion: 0.23
Nodes (15): Competitors, Competition, DateTimeOffset, Fact, FakeEventStore, Group, GroupRef, ImmutableArray (+7 more)

### Community 245 - "5.5.2 CONTEST RULES"
Cohesion: 0.29
Nodes (7): 5.5.2.1 Definition of an Official Flight, 5.5.2.2 Cancelling of a Flight and Disqualification, 5.5.2.3 Organisation of the Contest, 5.5.2.4 Organisation of Starts, 5.5.2.5 Processing of Energy Limiters, 5.5.2.6 Judging, 5.5.2 CONTEST RULES

### Community 246 - "ClassCorpusSeederHost"
Cohesion: 0.28
Nodes (7): IHostedService, CancellationToken, IConfiguration, ILogger, IServiceScopeFactory, Task, ClassCorpusSeederHost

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

### Community 251 - "BindParameterHandler"
Cohesion: 0.20
Nodes (15): CancellationToken, IClock, IEventStore, Task, BindParameterHandler, ParameterBound, AdoptedRules, DateTimeOffset (+7 more)

### Community 252 - "LinkSignInHandler"
Cohesion: 0.41
Nodes (7): CancellationToken, IClock, IEventStore, PersonId, Task, LinkSignInHandler, LinkSignInResult

### Community 253 - "Story — Permitted scopes on PenaltyDefinition (adoption-time scope hardening)"
Cohesion: 0.11
Nodes (17): Before starting, D-1 — Field shape: `PenaltyScope[]?`, exactly as approved, D-2 — Check placement and precedence: scope refusal outranks payload completeness, D-3 — Adoption check 20 rejects only the empty list; no effect×scope cross-check, D-4 — Read path untouched; engine, views, handlers: zero edits, D-5 — Seeds and fixtures untouched, Design decisions (settled here, cited from code), Out of scope (+9 more)

### Community 254 - "Story — Teams grain in the parallel-run comparison"
Cohesion: 0.10
Nodes (20): Acceptance criteria, Before starting, Completion (2026-10-03), Current delivery contract, Implementation outline, Plan, Prior detailed proposal (2026-09-13; revalidate against the contract above), Requirements and verification (+12 more)

### Community 255 - "AssigningSpotsSteps"
Cohesion: 0.15
Nodes (12): EntryId, HttpClient, HttpResponseMessage, IReadOnlyList, Task, AssigningSpotsSteps, Client, CompetitionId (+4 more)

### Community 256 - "Story — Ranking's secondary key: RawScore tie-break"
Cohesion: 0.13
Nodes (14): As built (2026-08-29), Decisions (settled during planning 2026-08-28; D1 gets Pete's sign-off at WI-0), Engine design (the entire `src/` change), Known traps (pre-answered — do not reopen inside this story), Out of scope (restated for sign-off), Story invariant for sign-off, Story — Ranking's secondary key: RawScore tie-break, What (+6 more)

### Community 257 - "Story — F5J Christchurch parallel-run witness (the guaranteed divergence)"
Cohesion: 0.11
Nodes (18): Before starting, Blocker (2026-09-10 — parks the story; WI-3 measured-first run), Cross-story contract — `kanban/in-progress/tape-points-landing-seeds.md`, Plan, Scope guards and standing constraints, Settled decisions (2026-09-07, Pete; decision 2 rewritten 2026-09-08), Story — F5J Christchurch parallel-run witness (the guaranteed divergence), Testing approach (+10 more)

### Community 258 - "Story — GliderScore webmine tool (read-only online comp acquisition)"
Cohesion: 0.20
Nodes (9): As built (2026-08-27), Before starting, Confidentiality, Open questions carried forward, Plan, Story — GliderScore webmine tool (read-only online comp acquisition), Validation of the mining approach (source cross-reference, 2026-08-26), What (+1 more)

### Community 259 - ".SeedDrawnCompetitionAsync"
Cohesion: 0.19
Nodes (13): CancellationToken, IClock, IEventStore, Task, AssignGroupSpotsHandler, DateTimeOffset, Fact, FakeEventStore (+5 more)

### Community 260 - "CompetitionResult"
Cohesion: 0.20
Nodes (10): FinalRankingKind, LastPhaseReplaces, SinglePhase, SplitByPromotion, ImmutableDictionary, TieBreakDirective, CompetitionResult, PendingTieBreaks (+2 more)

### Community 261 - "LayerRuleTests"
Cohesion: 0.47
Nodes (3): Architecture, Fact, LayerRuleTests

### Community 262 - "LADR-0003 — Library choices"
Cohesion: 0.33
Nodes (5): Choices, Closed — `System.Text.Json` and the class-definition hierarchy, Deliberately not used, LADR-0003 — Library choices, Open

### Community 263 - "Kind"
Cohesion: 0.50
Nodes (4): Kind, Any, Exact, NoStream

### Community 264 - "NZ Class H — Thermal 2 Metre"
Cohesion: 0.20
Nodes (10): 1. The format — one contest window, five self-scheduled flights, 2. The model and launching, 3. Data the timer collects, 4. Scoring per flight (`NZ.5.5(e)`), 5. Score (`NZ.5.5(e)(iv)`), 6. Rounds, 7. Re-flights, 8. What is not stated (+2 more)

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
Cohesion: 0.17
Nodes (10): GroupRef, Competitors, DateTimeOffset, Fact, IEnumerable, ImmutableArray, InlineData, IReadOnlyList (+2 more)

### Community 269 - "ScoreFloorTests"
Cohesion: 0.15
Nodes (14): Refs, Competition, DateTimeOffset, Dictionary, Entries, Entry, Fact, Gen (+6 more)

### Community 270 - "Story — Coverage: normalisation is per group, not per round"
Cohesion: 0.33
Nodes (5): As built — notes, Deferred, Story — Coverage: normalisation is per group, not per round, What, Why it mattered

### Community 271 - ".PostAsync"
Cohesion: 0.09
Nodes (16): CompetitionId, EntryId, Given, Task, CapturePolicySteps, Pete, Dictionary, Given (+8 more)

### Community 272 - "IClock"
Cohesion: 0.29
Nodes (6): DateTimeOffset, IClock, UtcNow, DateTimeOffset, FakeClock, UtcNow

### Community 273 - "Story - The landing tape as a declared reading scale"
Cohesion: 0.09
Nodes (22): Code anchors (re-verify before implementation), Cross-story contract, Field evidence for decision 8 (2026-09-10, from the f3j-international parallel run), Implementation boundaries, Jerilderie evidence retained from the first plan, New domain concept - approved in principle, wording for review, Owner decisions (2026-09-08, superseding the earlier set), Owner follow-ups (2026-09-09, on branch `docs/tape-reading-scale-wording`) (+14 more)

### Community 274 - "SeedF5K"
Cohesion: 0.13
Nodes (15): ImmutableArray, SeedF5K, Catalogue, Definition, FlightMetrics, LaunchAltitude, LaunchBands, LaunchPenaltyOnlyBands (+7 more)

### Community 275 - ".Build"
Cohesion: 0.19
Nodes (13): Handler, SpyRegisterPersonHandler, AuthorizationPipeline, CancellationToken, Fact, FakeEventStore, PersonId, Store (+5 more)

### Community 276 - ".Compute"
Cohesion: 0.18
Nodes (9): ImmutableArray, ImmutableDictionary, PairwiseCoOccurrence, PairwiseCoOccurrenceEntry, Dictionary, Fact, Group, Round (+1 more)

### Community 277 - "Work items"
Cohesion: 0.10
Nodes (19): Decisions settled during planning (2026-08-31, owner-confirmed), Execution plan — how an agent with sub-agents runs this, Findings from reading the tree (verified 2026-08-31), Out of scope (deferrals restated, untouched), Plan, Rules check (fai-rules, 2026-08-31), Story — Lane/spot assignment for drawn groups, What (+11 more)

### Community 278 - "HttpRequestMessage"
Cohesion: 0.30
Nodes (7): DbPath, Factory, HttpRequestMessage, Fact, Task, WebApplicationFactory, CorsPreflightSmokeTests

### Community 279 - ".Exact"
Cohesion: 0.15
Nodes (16): CancellationToken, Competition, Func, Task, TaskRoundLifecycle, CancellationToken, IClock, IEventStore (+8 more)

### Community 280 - "F3B.1 GENERAL RULES"
Cohesion: 0.17
Nodes (12): F3B.1.10 Safety Rules, F3B.1.11 Weather Conditions / Interruptions, F3B.1.1 Definition of a Radio-Controlled Glider, F3B.1.2 Prefabrication of F3B Model Aircraft, F3B.1.3 Characteristics of Radio-Controlled Gliders F3B, F3B.1.4 Competitors and Helpers, F3B.1.5 Definition of an Attempt, F3B.1.6 Definition of the Official Flight (+4 more)

### Community 281 - "reflight-aggregate-destination.md"
Cohesion: 0.09
Nodes (22): As built (2026-08-28), Before starting — all settled, Decisions settled during planning (owner, 2026-08-28 — do not relitigate), Dispatch model, Doc amendments (approved 2026-08-28 — apply verbatim in WI-5), Execution plan, Known traps (pre-answered), Out of scope — deliberately (+14 more)

### Community 282 - ".BuildGroups"
Cohesion: 0.29
Nodes (8): Remaining, Dictionary, HashSet, IEnumerable, ImmutableArray, ImmutableHashSet, PhaseDraw, Violations

### Community 283 - "webmine/ — GliderScore online competition acquisition (read-only)"
Cohesion: 0.25
Nodes (7): Etiquette and volumes, Layout, Permission state, Pipeline position, Usage, webmine/ — GliderScore online competition acquisition (read-only), Wire-format facts worth remembering (cited, not re-derived)

### Community 284 - ".LoadCurrentAsync"
Cohesion: 0.26
Nodes (10): CancellationToken, Guid, IDocumentOperations, IDocumentSession, IEvent, IReadOnlyList, Task, EntryIndexProjection (+2 more)

### Community 285 - "TaskRoundRecordingPropertyTests"
Cohesion: 0.11
Nodes (27): GenEntry, GenFlight, Noise, PlacedEntry, Competition, DateTimeOffset, Entry, Fact (+19 more)

### Community 286 - "Plan"
Cohesion: 0.14
Nodes (13): Before starting, Gate inventory (verified against the tree 2026-09-10; cite before relying), Plan, SHOULD-vs-shall classification (via the `fai-rules` skill; verbatim verbs), Story stub — SHOULD-level minima warn, don't refuse, Warning-carriage design (recommended; alternatives rejected below), What, Why it matters (+5 more)

### Community 287 - ".Rank"
Cohesion: 0.24
Nodes (8): BestDroppedScore, QualifyingPosition, SourcePhaseOrdinal, ImmutableArray, TieBreakContext, Display, Fact, RankingEngineTests

### Community 288 - "Story — Resolve GliderScore scoring arithmetic from source"
Cohesion: 0.40
Nodes (4): Before starting, Story — Resolve GliderScore scoring arithmetic from source, What, Why it matters

### Community 289 - "Findings"
Cohesion: 0.40
Nodes (5): Divergences from FAI/NZ rules, Findings, Formula narrative (consolidated), Handoff notes, Reconciliation result

### Community 290 - "PhaseDrawPropertyTests"
Cohesion: 0.23
Nodes (9): MinPerTaskRound, Dictionary, Fact, Field, Gen, IEnumerable, ImmutableArray, MinPerGroup (+1 more)

### Community 291 - "Work items"
Cohesion: 0.09
Nodes (22): Authentication & authorisation, Before starting, Cross-checks (house-keeping rule 2), Design decisions (D1–D12), Glossary-and-diagram-amendments (proposed text for WI-1 approval), Per-command policy table, Plan, Shape of the change (+14 more)

### Community 292 - "Story — NZ F3K NDC seed class"
Cohesion: 0.22
Nodes (8): Before starting (residual items for the builder), Build plan (WI-1 .. WI-4), Completion note (2026-08-30), Rulebook findings (verified against the corpus this session), Rulings (2026-08-30 — Pete; these supersede the story's earlier, Story — NZ F3K NDC seed class, What, Why it matters

### Community 293 - "AdoptedRules"
Cohesion: 0.10
Nodes (19): AdoptedRules, AdoptedAt, Definition, SourceClassId, SourceVersion, DateTimeOffset, Fact, FakeEventStore (+11 more)

### Community 294 - "f5j-nz-south-island/ladder.py"
Cohesion: 0.27
Nodes (11): build_notes(), decode_packed_mmss(), frac(), half_up(), height_penalty(), load(), main(), problems() (+3 more)

### Community 295 - "extract-mssql.py"
Cohesion: 0.06
Nodes (54): Decimal, encode(), extract_table(), _install_tolerant_parser_patch(), load_recovered_texts(), main(), merge_recovered_texts(), apply_redaction() (+46 more)

### Community 296 - "GliderScore fixture corpus index"
Cohesion: 0.29
Nodes (6): Column migration (GS 04 Step 5), Competitions, Complete-result oracle coverage (GS 02, 2026-10-01), Diversity wanted, GliderScore fixture corpus index, Standing skip reasons

### Community 297 - "PersonId"
Cohesion: 0.05
Nodes (43): HttpContent, LinkSignInView, PersonIdView, Guid, IFormatProvider, PersonId, CompetitionId, Fact (+35 more)

### Community 298 - ".BuildDrawnCompetition"
Cohesion: 0.19
Nodes (7): Competitors, DateTimeOffset, Fact, ImmutableArray, InlineData, Theory, AppendReflightGroupDecideTests

### Community 299 - "Seed classes — the authoring source"
Cohesion: 0.33
Nodes (5): Checking for drift, How the notation maps, Running it, Seed classes — the authoring source, Status of the transcription

### Community 300 - ".Compose"
Cohesion: 0.22
Nodes (5): Lookup, Fact, IReadOnlyList, TapeCompositionTests, Unit

### Community 301 - "TeamClassificationPropertyTests"
Cohesion: 0.15
Nodes (17): Memberships, Random, Row, Scenario, Teams, Fact, Gen, IEnumerable (+9 more)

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
Cohesion: 0.24
Nodes (9): TaskRef, CancellationToken, Fact, IReadOnlyList, List, Round, Task, MultiTaskDrawEventStoreTests (+1 more)

### Community 307 - "Story — Seed-definition parallel run (corpus fixtures under the seed classes)"
Cohesion: 0.13
Nodes (14): As built (2026-09-06), Before starting (standing constraints), Plan, Property-based testing assessment, Settled decisions (2026-09-06, Pete), Story — Seed-definition parallel run (corpus fixtures under the seed classes), The load-bearing mechanism: seed metrics the foil never recorded, What (+6 more)

### Community 308 - "5.5.11.1 General Rules"
Cohesion: 0.50
Nodes (4): 5.5.11.1.1 Definition of a Radio Controlled Glider with Electric Motor, 5.5.11.1.2 Prefabrication of the Model Aircraft, 5.5.11.1.3 Characteristics of Radio Controlled Gliders with electric motor and altimeter/motor run, 5.5.11.1 General Rules

### Community 309 - "opencode.json"
Cohesion: 0.50
Nodes (3): plugin, $schema, .opencode/plugins/graphify.js

### Community 310 - "Story — Tape-measure scale: a generic distance-marked instrument so every contest declares how landing was measured"
Cohesion: 0.33
Nodes (5): Before starting, Plan sketch (grows here), Story — Tape-measure scale: a generic distance-marked instrument so every contest declares how landing was measured, What, Why it matters

### Community 311 - ".DefinitionWith"
Cohesion: 0.37
Nodes (4): DateTimeOffset, Fact, ImmutableArray, ShouldMinimaWarnTests

### Community 312 - "DrawOp"
Cohesion: 0.40
Nodes (5): DrawOp, Accept, Register, Reject, Withdraw

### Community 313 - "Corpus.cs"
Cohesion: 0.50
Nodes (4): ImmutableArray, Corpus, All, SeedClass

### Community 317 - "PilotGroupSummaryDocument"
Cohesion: 0.20
Nodes (12): CancellationToken, Guid, IDocumentOperations, IDocumentSession, IEvent, IReadOnlyList, List, Task (+4 more)

### Community 318 - "RecordingAGliderscoreFixtureSteps"
Cohesion: 0.14
Nodes (16): EnteredRow, CompetitionId, Dictionary, EntryId, Given, GroupNo, HashSet, IReadOnlyList (+8 more)

### Community 319 - ".HandleAsync"
Cohesion: 0.07
Nodes (42): Events, First, Second, IReadOnlyDictionary, EventLogNames, EventLogSummariser, CancellationToken, Guid (+34 more)

### Community 320 - "CapturePolicyConfigured"
Cohesion: 0.11
Nodes (17): Action, CompetitionProjection, CapturePolicyConfigured, Fact, Gen, CompetitionProjectionPropertyTests, Fact, CompetitionProjectionTests (+9 more)

### Community 321 - "TieBreakDirective"
Cohesion: 0.11
Nodes (23): Entry, ClassificationRounds, EqualPlaces, TieBreakDirective, UndefinedRequiresRuling, ImmutableDictionary, List, RankingEngine (+15 more)

### Community 323 - ".HandleAsync"
Cohesion: 0.18
Nodes (14): CancellationToken, IEventStore, Task, RecordEntryPenaltyHandler, CancellationToken, DateTimeOffset, Fact, FakeEventStore (+6 more)

### Community 324 - "Story — f3j-international parallel-run re-triage"
Cohesion: 0.14
Nodes (13): Before starting, Plan, Scope guards and standing constraints, Settled decisions (2026-09-10, proposed — owner may veto any before WI-1), Story — f3j-international parallel-run re-triage, Testing approach, Verified ground truth (2026-09-10, planning simulation — re-verify counts at curation), What (+5 more)

### Community 325 - "NZ Soaring — Generally Applicable Rules"
Cohesion: 0.25
Nodes (8): 1. Scope and the FAI classes, 2. Official flight and repeat attempts (`NZ.3.6`, `NZ.3.7`), 3. Landing (`NZ.4.11`–`NZ.4.13`), 4. Contests (`NZ.4.14`), 5. Altitude limiters (`NZ.4.17`), 6. What this rulebook does not state, NZ Soaring — Generally Applicable Rules, Source references

### Community 326 - "Story — Minimum score floor: a negative raw score records zero where the class states it"
Cohesion: 0.17
Nodes (11): Alternative homes considered and set aside, As built (2026-09-27), Before starting, Cross-reference (house rule 2), Design questions to settle, NdcScore's part once it lands, Plan, Story — Minimum score floor: a negative raw score records zero where the class states it (+3 more)

### Community 327 - ".All_seven_team_events_round_trip_through_the_real_store_and_replay_to_the_expected_state"
Cohesion: 0.10
Nodes (28): ProtectionGroupMemberAdded, ScoringTeamDefined, ScoringTeamMembershipAssigned, TeamClassificationConfigured, ProtectionGroup, Id, Name, ProtectionGroupMembership (+20 more)

### Community 328 - ".ManifestEntries"
Cohesion: 0.32
Nodes (5): Seed, Slug, Fact, HashSet, CorpusCoverageTests

### Community 330 - "TapeView"
Cohesion: 0.15
Nodes (18): CancellationToken, IReadOnlyList, Task, FindTapes, FindTapesHandler, CancellationToken, Task, GetTape (+10 more)

### Community 331 - "Story — Turn-around cap and window-sum plausibility warnings (field readout)"
Cohesion: 0.13
Nodes (14): Alternative homes considered and set aside, Before starting, Cross-reference (house rule 2), NdcScore's part once it lands, Plan, Story — Turn-around cap and window-sum plausibility warnings (field readout), Verified facts (traced 2026-09-30), What (+6 more)

### Community 332 - "Story — Signed-width piecewise bands (the FAI F5K below-NLH bonus)"
Cohesion: 0.29
Nodes (6): Blast-radius audit (all 12 `T.Piecewise` call sites), Completion note (2026-09-04), Plan, Story — Signed-width piecewise bands (the FAI F5K below-NLH bonus), What, Why it matters

### Community 333 - "OpKind"
Cohesion: 0.17
Nodes (12): OpKind, AnnulRound, EmptyList, InvalidSpot, MissingMember, RepeatedCompetitor, RepeatedSpot, UnknownCompetitor (+4 more)

### Community 334 - "WhoAmI"
Cohesion: 0.32
Nodes (11): CancellationToken, IReadOnlyList, PersonId, Task, CurrentUserView, WhoAmI, WhoAmIHandler, DateTimeOffset (+3 more)

### Community 335 - "Story — webmine agent-skill wrapper"
Cohesion: 0.40
Nodes (4): Before starting, Story — webmine agent-skill wrapper, What, Why it matters

### Community 336 - "7 New Zealand Electric Classes"
Cohesion: 0.20
Nodes (10): 7.1 Class E – 7 X 7 Thermal Electric Duration, 7.2 Class E2 – Thermal Electric Duration Precision Gliders, 7.3 Speed 400 Pylon Racing – Provisional Rules, 7.4 Class M – ALES 200 (Altitude Limited Electric Soaring), 7.5 Class N – ALES Open (Altitude Limited Electric Soaring), 7.6 Class O – X5J Unlimited, 7.7 Class P – ALES Radian (or similar 2m All Foam Electric Glider), 7.8 Class Q – NZ F5K (Hand Launch Electric Glider) (+2 more)

### Community 337 - "AuthenticationEventStoreTests"
Cohesion: 0.34
Nodes (7): DateTimeOffset, Fact, PersonId, Task, AuthenticationEventStoreTests, PostgresAuthenticationEventStoreTests, SqliteAuthenticationEventStoreTests

### Community 338 - "FakeClock"
Cohesion: 0.29
Nodes (7): IClock, DateTimeOffset, FakeClock, UtcNow, DateTimeOffset, FakeClock, UtcNow

### Community 339 - "NZ Class N — ALES 123 Open (Altitude Limited Electric Soaring)"
Cohesion: 0.20
Nodes (10): 1. Pilot assignment to groups (the draw), 2. Launch (`NZ.7.5(e)`, `(g)`, `(h)`), 3. Data the timer / helper collects, 4. The task (`NZ.7.5(d)`), 5. Score (`NZ.7.5(j)`), 6. Rounds, 7. Re-flights (`NZ.7.5(i)`), 8. What is not stated (+2 more)

### Community 340 - "EntryId"
Cohesion: 0.18
Nodes (17): CancellationToken, DateTimeOffset, IEventStore, ImmutableArray, Task, EntryFlightView, EntryMeasurementView, EntryView (+9 more)

### Community 341 - "CompetitionRosterView"
Cohesion: 0.20
Nodes (15): CancellationToken, IEventStore, ImmutableArray, Task, CompetitionRosterEntry, CompetitionRosterView, GetCompetitionRoster, GetCompetitionRosterHandler (+7 more)

### Community 342 - ".SeedCompetition"
Cohesion: 0.22
Nodes (11): DateTimeOffset, Fact, FakeEventStore, Guid, InlineData, IReadOnlyList, People, Store (+3 more)

### Community 343 - "GS ledger modes — strict/ledgered, per-entry disposition, corpus divergence report"
Cohesion: 0.25
Nodes (7): As built, Before starting, Decisions, GS ledger modes — strict/ledgered, per-entry disposition, corpus divergence report, Plan, What, Why it matters

### Community 344 - "CapturePolicyPolicyTests"
Cohesion: 0.05
Nodes (59): FakeServiceProvider, PersonRef, CompetitionRef, AuthzOutcome, CancellationToken, ICurrentUser, IServiceProvider, Task (+51 more)

### Community 345 - "NDC Scoresheet v3 cross-reference — Soarscore vs the scoring spreadsheet"
Cohesion: 0.17
Nodes (11): ALES 123 (Class N) — sheets 1 and 2 vs `SeedNzNAles123`, ALES Radian (Class P) — sheet 5 vs `SeedNzPRadian`, Cross-cutting findings, F3K (NDC) — sheet 8 vs `SeedNzF3kNdc`, F5J (NDC) — sheet 7 vs `SeedF5jNdc`, Headline finding, NDC Scoresheet v3 cross-reference — Soarscore vs the scoring spreadsheet, Per-class findings (+3 more)

### Community 346 - "SeeingWhatIsRecordedSteps"
Cohesion: 0.21
Nodes (8): CompetitionId, EntryId, Given, HttpClient, List, Task, SeeingWhatIsRecordedSteps, Client

### Community 347 - "AuthAcceptanceFixture"
Cohesion: 0.16
Nodes (12): AfterTestRun, Dictionary, HttpClient, IReadOnlyList, PostgreSqlContainer, SemaphoreSlim, ServiceProvider, Task (+4 more)

### Community 348 - "1 Soaring General Rules"
Cohesion: 0.22
Nodes (9): 1.1 Preface, 1.2 F3J – RC Thermal Gliders, 1.3 F3B – RC Multitask Gliders, 1.4 F5B – RC Electric powered Motor Gliders, 1.5 F3F – RC Slope Soaring Gliders, 1.6 F3K – RC Hand Launch Gliders, 1.7 F5J – RC Electric powered Thermal Duration Gliders, 1.8 F5K – RC Electric powered Hand Launch Gliders (+1 more)

### Community 349 - "NZMAA Flying Rules, Section 5: Soaring — October 2024 Rev 3.0 (extracted source text)"
Cohesion: 0.15
Nodes (13): 2.1 F3F – RC Slope Soaring Gliders, 2.2 F3K – RC Hand Launch Gliders, 2.3 FAI F3K NDC Tasks, 2.4 F5J – RC Electric powered Thermal Duration Gliders, 2.5 F5K – RC Electric Powered Hand Launch Gliders, 2 NDC Rules for FAI Events, 6.1 Definition, 6.2 Class F – Slope Soaring – Closed Circuit Distance (+5 more)

### Community 350 - "TurnaroundWindowWarningsSteps"
Cohesion: 0.15
Nodes (12): CompetitionId, Dictionary, EntryId, Given, Group, HttpClient, List, Round (+4 more)

### Community 351 - "ClassAgnosticismTests"
Cohesion: 0.27
Nodes (5): GeneratedRegex, Fact, IEnumerable, Regex, ClassAgnosticismTests

### Community 352 - "ScoringServicePropertyTests"
Cohesion: 0.15
Nodes (15): Scope, InfractionType, SubjectIndex, Competitors, DateTimeOffset, Dictionary, Entries, Fact (+7 more)

### Community 353 - "00-general-rules.md"
Cohesion: 0.11
Nodes (16): 1. Pilot assignment to groups (the draw), 2. Data the timer / helper collects, 3. Group score (`F3K.9.1`), 4. Round score, 5. Final classification (`F3K.10`), 6. Re-flights (`F3K.9.6`, `F3K.4.2`, `F3K.2.4`), F3K — RC Hand-Launch Gliders, Penalty schedule (+8 more)

### Community 354 - "IStoreFixture"
Cohesion: 0.08
Nodes (37): Round2GroupRef, CancellationToken, IClock, IEventStore, Task, RegisterCompetitorHandler, CancellationToken, IClock (+29 more)

### Community 355 - "IProjection"
Cohesion: 0.18
Nodes (13): IProjection, PersonIdentityProjection, IDocumentOperations, IDocumentSession, ClassDefinitionSummaryProjection, FisherClassDefinitionSummaryProjection, MartenClassDefinitionSummaryProjection, DocumentStore (+5 more)

### Community 356 - "3 General definitions"
Cohesion: 0.22
Nodes (9): 3.1 Definitions, 3.2 Characteristics, 3.3 Radio Control Transmitter, 3.4 Number of Models, Ownership and Operation, 3.5 Ballasting, 3.6 Official Flight, 3.7 Flight Annulment, 3.8 Transmitter Control (+1 more)

### Community 357 - "AuthzOutcome"
Cohesion: 0.23
Nodes (9): CancellationToken, IServiceProvider, Task, AuthzOutcome, IAuthorizationPipeline, ICommandPolicy, IReadOnlyDictionary, Type (+1 more)

### Community 358 - ".Apply"
Cohesion: 0.09
Nodes (37): CompetitionCompetitorProjection, DateTimeOffset, CompetitionCompetitorRow, RulesAmendment, At, By, Definition, Reason (+29 more)

### Community 359 - "5 New Zealand Thermal Class Rules"
Cohesion: 0.25
Nodes (8): 5.1 Class A - 6 Minute Thermal Duration, 5.2 Class B – 10 Minute Thermal Duration, 5.3 Class C – Premier Thermal Duration, 5.4 Class D – Thermal Formula 500, 5.5 Class H – New Zealand Thermal 2 Metre Rules, 5.6 Class J – Thermal 2,4,6,8,10., 5.7 Class K – Thermal R.E.S (Rudder, Elevator, Spoiler), 5 New Zealand Thermal Class Rules

### Community 360 - "ClassDefinitionPublished"
Cohesion: 0.23
Nodes (9): IDomainEvent, DateTimeOffset, ClassDefinitionEvent, ClassDefinitionPublished, ClassDefinitionRetired, Fact, ClassDefinitionEventJsonTests, Fact (+1 more)

### Community 361 - "F5J — RC Electric Powered Thermal Duration Gliders"
Cohesion: 0.25
Nodes (8): 1. Pilot assignment to groups (the draw), 2. Data the timer / helper collects, 3. Group score (`5.5.11.12`), 4. Round score, 5. Final classification (`5.5.11.13`), 6. Re-flights (`5.5.11.6`), F5J — RC Electric Powered Thermal Duration Gliders, Source references

### Community 362 - "PublishedClassDefinition"
Cohesion: 0.14
Nodes (12): CancellationToken, IEventStore, Task, ClassDefinitionLoader, DateTimeOffset, Guid, PublishedClassDefinition, ContentHash (+4 more)

### Community 363 - "F5 Electric Soaring — Generally Applicable Rules"
Cohesion: 0.29
Nodes (7): 1. Pilot assignment to groups (the draw), 2. Data the timer / helper collects, 3. Group score, 4. Round & final score, 5. Re-flights, F5 Electric Soaring — Generally Applicable Rules, Source references

### Community 364 - "PrescribedRound"
Cohesion: 0.27
Nodes (8): IReadOnlyList, PrescribedGroup, PrescribedRound, PrescribedTaskRound, FakeEventStore, Field, ImmutableArray, Store

### Community 365 - "4 F3J – RADIO CONTROLED THERMAL DURATION GLIDERS"
Cohesion: 0.06
Nodes (36): 4 F3J – RADIO CONTROLED THERMAL DURATION GLIDERS, F3J.11.2 Fly-off Working Time, F3J.11.3 Fly-off Scoring, F3J.11.4 Final Placing, F3J.11.5 Ranking for International Team Classification, F3J.11 FINAL CLASSIFICATION, F3J.12.1 for details., F3J.12 WEATHER CONDITIONS AND INTERRUPTIONS (+28 more)

### Community 366 - "PhaseDefinition"
Cohesion: 0.05
Nodes (46): closure, ClosureKind, ImmutableArray, PhaseDefinition, Drops, Ordinal, Promotion, Rounds (+38 more)

### Community 367 - "Plan"
Cohesion: 0.15
Nodes (12): Before starting, Execution notes, Plan, Settled decisions (2026-09-07, proposed — owner may veto any before WI-1), Shared material (every WI applies it verbatim so rows are uniform), Story — Corpus-wide fixture→seed parallel-run mapping table, What, Why it matters (+4 more)

### Community 368 - ".BuildHost"
Cohesion: 0.32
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

### Community 374 - ".TryParse"
Cohesion: 0.13
Nodes (14): ActorKind, Anonymous, Machine, Person, System, Actor, JsonSerializerOptions, ActorJson (+6 more)

### Community 375 - "Plan"
Cohesion: 0.17
Nodes (11): Consistency findings (settled 2026-09-13, user decision), House-keeping, Plan, Story — CI authoring-drift guard for the seed corpus, What, Why it matters, WI-1 — Emitter hardening (`tools/Soarscore.SeedData/Program.cs`), WI-2 — Check the corpus in (+3 more)

### Community 376 - "Story — F5K fixture from the GliderScore server DB export"
Cohesion: 0.29
Nodes (6): As built (2026-09-04), Before starting, Plan, Story — F5K fixture from the GliderScore server DB export, What, Why it matters

### Community 377 - "README.md"
Cohesion: 0.15
Nodes (6): 1. The competition spine, 2. Competition Class — structure, 3. Competition Class — the scoring vocabulary, 4. Scoring, Modelling notes, RC Soaring Competitions — Domain Class Diagram

### Community 378 - "NZ Class M — ALES 200 (Altitude Limited Electric Soaring)"
Cohesion: 0.18
Nodes (11): 1. Pilot assignment to groups (the draw), 2. Launch (`NZ.7.4(b)`), 3. Data the timer / helper collects, 4. The task (`NZ.7.4(b)(vi)`, `(vii)`, `(xiii)`, `(xiv)`), 5. Group score (`NZ.7.4(d)`), 6. Round and final score, 7. Re-flights (`NZ.7.4(f)(xii)`), 8. NDC format (`NZ.7.4(h)`) — a different scoring pipeline (+3 more)

### Community 379 - ".Apply"
Cohesion: 0.30
Nodes (5): PersonIdentityProjection, PersonIdentityRow, ArgumentException, Fact, PersonIdentityProjectionTests

### Community 380 - ".LoadAsync"
Cohesion: 0.14
Nodes (17): CancellationToken, IClock, IEventStore, Task, AnnulEntryHandler, CancellationToken, Entry, IEventStore (+9 more)

### Community 381 - "Story — Establish an executable GliderScore corpus manifest"
Cohesion: 0.17
Nodes (11): Acceptance criteria, Before starting, Completion, Debt reconciliation, Implementation outline, Old-to-new field record, Proof (existing behaviour, all active modes), Story — Establish an executable GliderScore corpus manifest (+3 more)

### Community 382 - "CompetitionDecidePropertyTests"
Cohesion: 0.43
Nodes (4): DateOnly, Fact, Gen, CompetitionDecidePropertyTests

### Community 383 - "F3K.11 DEFINITIONS OF TASKS"
Cohesion: 0.13
Nodes (15): F3K.11.10 Task J (Three last flights), F3K.11.11 Task K (Increasing time by 30 seconds, “Big Ladder”), F3K.11.12 Task L (One flight), F3K.11.13 Fly-off Task M (Increasing time by 2 minutes “Huge Ladder”), F3K.11.14 Task N (Best flight), F3K.11.1 Task A (Last flight), F3K.11.2 Task B (Next to last and last flight), F3K.11.3 Task C (All up, last down) (+7 more)

### Community 384 - "_FormScanner"
Cohesion: 0.18
Nodes (7): HTMLParser, extract_form_fields(), _FormScanner, Parse every form field (input/textarea/select, hidden included) from html., Reused-surface wrapper (WI-4): name -> current-value for every form field., Collects form fields and selects-with-options from a WebForms page., scan_form()

### Community 385 - "NZ Class P — ALES Radian (or similar 2 m all-foam electric glider)"
Cohesion: 0.18
Nodes (11): 1. Pilot assignment to groups (the draw) — **and the open problem**, 2. Launch (`NZ.7.7(e)(iv)`, `(vi)`, `(vii)`), 3. Data the timer / helper collects, 4. The task (`NZ.7.7(e)(iii)`), 5. Score (`NZ.7.7(e)(ix)`), 6. Rounds, 7. Re-flights (`NZ.7.7(e)(viii)`), 8. A defect in the rule text — `NZ.7.7(e)(x)` (+3 more)

### Community 386 - "IClassFixture"
Cohesion: 0.15
Nodes (17): IClassFixture, CancellationToken, IClock, IEventStore, Task, AppendReflightGroupHandler, CompetitionEventStoreTests, PostgresCompetitionEventStoreTests (+9 more)

### Community 387 - "TapeCorpus"
Cohesion: 0.50
Nodes (4): ImmutableArray, SeedTape, TapeCorpus, All

### Community 388 - "NormalisationEnginePropertyTests"
Cohesion: 0.22
Nodes (9): NormalisationDirection, HigherIsBetter, LowerIsBetter, state, Fact, Gen, IReadOnlyDictionary, raw (+1 more)

### Community 389 - "PostgresFixture"
Cohesion: 0.04
Nodes (53): PostgresCatalogueDrawEventStoreTests, SqliteCatalogueDrawEventStoreTests, PostgresDrawAcceptanceEventStoreTests, SqliteDrawAcceptanceEventStoreTests, PostgresEventStoreTests, SqliteEventStoreTests, PostgresMultiTaskDrawEventStoreTests, SqliteMultiTaskDrawEventStoreTests (+45 more)

### Community 390 - ".Select"
Cohesion: 0.27
Nodes (4): IReadOnlyList, Score, Fact, ReflightSelectorTests

### Community 391 - "PenaltyEnginePropertyTests"
Cohesion: 0.24
Nodes (7): PenaltyAccrual, OncePerAttempt, PerOccurrence, Fact, Gen, ImmutableArray, PenaltyEnginePropertyTests

### Community 392 - "Story stub - f3j-international-flyoff parallel-run witness"
Cohesion: 0.40
Nodes (4): Before starting, Story stub - f3j-international-flyoff parallel-run witness, What, Why it matters

### Community 393 - "Story stub - F5J non-mandated instrument disclosure"
Cohesion: 0.33
Nodes (5): Before starting, Decided (2026-09-09, interim), Story stub - F5J non-mandated instrument disclosure, What, Why it matters

### Community 394 - ".CompareAsync"
Cohesion: 0.07
Nodes (35): Compared, OracleCount, Task, Then, When, ParallelRunSteps, Competition, HashSet (+27 more)

### Community 395 - "5 F3K – RADIO CONTROL HAND LAUNCH GLIDERS"
Cohesion: 0.20
Nodes (10): 5 F3K – RADIO CONTROL HAND LAUNCH GLIDERS, F3K.3.1 Flying field, F3K.3.2 Start and landing field, F3K.3 DEFINITION OF THE FLYING FIELD, F3K.5 WEATHER CONDITIONS / INTERRUPTIONS, F3K.6.1 Landing, F3K.6.2 Valid landing, F3K.6 DEFINITION OF LANDING (+2 more)

### Community 396 - "F3J.10 SCORING"
Cohesion: 0.17
Nodes (12): F3J.10.10 Group Winner, F3J.10.11 Corrected Score, F3J.10.1 Flight Timing, F3J.10.2 Flight Time Recording, F3J.10.3 Overflying of the Working Time, F3J.10.4 Long Overflying, F3J.10.5 Landing Evaluation, F3J.10.6 Landing distance Measuring (+4 more)

### Community 397 - "ClassDefinitionSummary"
Cohesion: 0.22
Nodes (13): DateTimeOffset, Guid, ClassDefinitionSummary, CancellationToken, IReadOnlyList, Task, FindClassDefinitions, FindClassDefinitionsHandler (+5 more)

### Community 398 - "properties"
Cohesion: 0.24
Nodes (11): items, additionalProperties, properties, type, items, minItems, type, modes (+3 more)

### Community 399 - "Soarscore"
Cohesion: 0.22
Nodes (9): Building and testing, Design in brief, Docker, Documentation, Licence, Repository layout, Running, Soarscore (+1 more)

### Community 400 - "F3G.2 RULES FOR MULTI-TASK CONTESTS"
Cohesion: 0.20
Nodes (10): F3G.2.1 Definition, F3G.2.2 Launching / Relaunching, F3G.2.3 Task A – Duration, F3G.2.4 Task B Distance, F3G.2.5 Task C – Speed, F3G.2.6 Partial Scores, F3G.2.7 Total Score, F3G.2.8 Classification (+2 more)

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

### Community 407 - "SeedNzF3kNdc"
Cohesion: 0.22
Nodes (8): ImmutableArray, SeedNzF3kNdc, Definition, FlightMetrics, TaskB, TaskD, TaskG, TaskH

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

### Community 413 - "PrescribeDrawPropertyTests"
Cohesion: 0.31
Nodes (7): Mutation, DateTimeOffset, Fact, IReadOnlyList, Rounds, PrescribeDrawPropertyTests, WithdrawnId

### Community 414 - ".New"
Cohesion: 0.04
Nodes (59): Alice, Bob, EntryOne, EntryTwo, Competition, DateOnly, IReadOnlyList, Round (+51 more)

### Community 415 - "TapeDocument"
Cohesion: 0.16
Nodes (10): ImmutableArray, JsonSerializerOptions, TapeDocument, Marks, Name, OffTapeReading, Unit, TapeIngestion (+2 more)

### Community 416 - "Story — CORS for the NdcScore companion SPA"
Cohesion: 0.29
Nodes (6): Before starting, Plan — as built, Story — CORS for the NdcScore companion SPA, Verification, What, Why it matters

### Community 417 - "FakeEventStore"
Cohesion: 0.31
Nodes (8): CancellationToken, Guid, IReadOnlyDictionary, IReadOnlyList, List, Task, FakeEventStore, Streams

### Community 418 - ".DrawnF3BRound"
Cohesion: 0.32
Nodes (5): DateTimeOffset, Fact, Field, ImmutableArray, MultiTaskRoundDecideTests

### Community 419 - "SeedF5kNdc"
Cohesion: 0.14
Nodes (11): ImmutableArray, SeedF5kNdc, Catalogue, Definition, FlightMetrics, FlightValidWhen, LaunchAdjustment, TaskA (+3 more)

### Community 420 - "ICurrentUser"
Cohesion: 0.04
Nodes (63): RequestCaller, User, PersonId, ISelfPersonCommand, PersonRef, IReadOnlyList, PersonId, AnonymousCurrentUser (+55 more)

### Community 421 - "PilotGroupSummary"
Cohesion: 0.23
Nodes (9): CancellationToken, IReadOnlyList, Task, FindMyPilotGroups, FindMyPilotGroupsHandler, IReadOnlyList, PilotGroupProjection, PilotGroupSummary (+1 more)

### Community 422 - ".LoadCurrentAsync"
Cohesion: 0.22
Nodes (12): IJasperFxProjection, CancellationToken, Guid, IDocumentOperations, IDocumentSession, IEvent, IReadOnlyList, Task (+4 more)

### Community 423 - "F3B — RC Multi-Task Gliders"
Cohesion: 0.22
Nodes (9): 1. Pilot assignment to groups (the draw), 2. Data the timer / helper collects, 3. Group score — three partial scores (`F3B.2.6`), 4. Round score (`F3B.2.7`), 5. Final classification (`F3B.2.8`), 6. Re-flights (`F3B.1.5`, `F3B.1.11`), F3B — RC Multi-Task Gliders, Penalty schedule (+1 more)

### Community 424 - "Story — Make the F5K snapshot comparison complete"
Cohesion: 0.22
Nodes (8): Acceptance criteria, Before starting, Completion, Implementation outline, Story — Make the F5K snapshot comparison complete, Verification, What, Why it matters

### Community 425 - "Story — Per-term score breakdown on the wire (per-flight, generic)"
Cohesion: 0.17
Nodes (11): Acceptance, Alternative homes considered and set aside, Before starting, Cross-reference (house rule 2), Design questions — settled (owner, 2026-09-29), NdcScore's part once it lands, Plan, Story — Per-term score breakdown on the wire (per-flight, generic) (+3 more)

### Community 426 - "Story — Enforce the GliderScore corpus contract in CI"
Cohesion: 0.22
Nodes (8): Acceptance criteria, Before starting, Completion (2026-10-03), Implementation outline, Story — Enforce the GliderScore corpus contract in CI, Verification and completion, What, Why it matters

### Community 427 - ".ApplyAsync"
Cohesion: 0.27
Nodes (9): CancellationToken, IDocumentOperations, IDocumentSession, IEvent, IReadOnlyList, Task, CompetitionCompetitorRowProjection, FisherCompetitionCompetitorRowProjection (+1 more)

### Community 428 - "EntryModelBasedFoldTests"
Cohesion: 0.24
Nodes (7): Actual, Model, Fact, Gen, GenOperation, IEnumerable, EntryModelBasedFoldTests

### Community 429 - "F3B.2 RULES FOR MULTI-TASK CONTESTS"
Cohesion: 0.18
Nodes (11): F3B.2.10 Site, F3B.2.1 Definition, F3B.2.2 Launching, F3B.2.3 Task A - Duration, F3B.2.4 Task B - Distance, F3B.2.5 Task C - Speed, F3B.2.6 Partial Scores, F3B.2.7 Total Score (+3 more)

### Community 430 - "MetricAbsenceSemanticsPropertyTests"
Cohesion: 0.21
Nodes (7): Class, Fact, Gen, Metric, Value, AbsenceShape, MetricAbsenceSemanticsPropertyTests

### Community 431 - "MartenEventStore"
Cohesion: 0.16
Nodes (9): PostgresException, Exception, Guid, IDocumentReadOperations, IDocumentSessionOperations, IDocumentStore, IEventStoreOperations, IQueryEventStore (+1 more)

### Community 432 - "F5L — RC Electric Thermal Gliders, RES"
Cohesion: 0.25
Nodes (8): 1. Pilot assignment to groups (the draw), 2. Data the timer / helper collects, 3. Group score (`5.5.12.11`), 4. Round score, 5. Final classification (`5.5.12.12`), 6. Re-flights (`5.5.12.9`), F5L — RC Electric Thermal Gliders, RES, Source references

### Community 433 - "FisherEventStore"
Cohesion: 0.16
Nodes (9): SqliteException, Exception, Guid, IDocumentReadOperations, IDocumentSessionOperations, IDocumentStore, IEventStoreOperations, IQueryEventStore (+1 more)

### Community 434 - "EndpointRouteBuilderExtensions"
Cohesion: 0.21
Nodes (5): IEndpointRouteBuilder, IResult, RouteHandlerBuilder, EndpointRouteBuilderExtensions, Func

### Community 435 - "Story — Per-task-round group sizes for multi-task draws (F3B)"
Cohesion: 0.17
Nodes (11): Command, Completion record (2026-10-09), Constraints (binding), Contract, Dependency order, GliderScore / prescribe-draw precedent (checked, not assumed), Semantics (normative), Story — Per-task-round group sizes for multi-task draws (F3B) (+3 more)

### Community 436 - "SeedF3J"
Cohesion: 0.22
Nodes (7): ImmutableArray, SeedF3J, Definition, FlightMetrics, FlyoffTaskD, LandingRows, TaskD

### Community 437 - "F3J.8 LAUNCHING"
Cohesion: 0.25
Nodes (8): F3J.8.1 Start Direction, F3J.8.2 Launching, F3J.8.3 Launching Procedure, F3J.8.4 Launching Area, F3J.8.5 Launching Device, F3J.8.6 Early Start, F3J.8.7 Towlines, F3J.8 LAUNCHING

### Community 438 - "OpenFlight"
Cohesion: 0.25
Nodes (12): CancellationToken, IClock, IEventStore, Task, OpenFlightHandler, DateTimeOffset, Fact, FakeEventStore (+4 more)

### Community 440 - "Story — Tape catalogue on the wire (seed + serve)"
Cohesion: 0.17
Nodes (11): Acceptance, Alternatives considered and set aside, Before starting, Cross-reference (house rule 2), Follow-up (not this story), Plan, Recommendation — Option A (read-only), not Option B, Story — Tape catalogue on the wire (seed + serve) (+3 more)

### Community 442 - "PilotGroupsSteps"
Cohesion: 0.14
Nodes (8): CompetitionId, Given, HttpResponseMessage, List, Task, PilotGroupsSteps, PeteToken, TamaToken

### Community 443 - "WithdrawCompetitorHandler"
Cohesion: 0.22
Nodes (11): CancellationToken, IClock, IEventStore, Task, WithdrawCompetitorHandler, DateTimeOffset, Fact, FakeEventStore (+3 more)

### Community 444 - "ServingTheTapeCatalogueSteps"
Cohesion: 0.27
Nodes (6): Given, IReadOnlyList, Task, Then, When, ServingTheTapeCatalogueSteps

### Community 445 - "F5JSeed75mGateTests"
Cohesion: 0.35
Nodes (5): Dictionary, Fact, InlineData, Theory, F5JSeed75mGateTests

### Community 446 - ".HandleAsync"
Cohesion: 0.19
Nodes (16): CancellationToken, IEventStore, ImmutableArray, Task, DrawMatrixDistributionEntry, DrawMatrixEntryView, DrawMatrixGroupView, DrawMatrixPilotView (+8 more)

### Community 447 - "ScoringCorpusPropertyTests"
Cohesion: 0.25
Nodes (7): DateTimeOffset, Fact, ImmutableArray, ImmutableDictionary, Name, Value, ScoringCorpusPropertyTests

### Community 448 - ".Every_mapped_command_and_query_resolves_its_handler_from_DI"
Cohesion: 0.33
Nodes (5): Fact, MethodInfo, RouteEndpoint, Type, HandlerRegistrationTests

### Community 449 - "Soarscore — Non-Functional Requirements"
Cohesion: 0.33
Nodes (6): NFR-1 — One centralised, flexible competition class model, NFR-2 — Additive-only extensibility for new competition types, NFR-3 — Core System Only, NFR-4 — No imposed ordering on score capture, Scope amendment (2026-09-02, owner-approved) — teams in MVP software scope, Soarscore — Non-Functional Requirements

### Community 450 - "Story — Auth0 client registration automation (Management API)"
Cohesion: 0.40
Nodes (4): Before starting, Story — Auth0 client registration automation (Management API), What, Why it matters

### Community 451 - "IDispatcher"
Cohesion: 0.39
Nodes (7): IDispatcher, CancellationToken, Fact, PersonId, Task, DrawAcceptanceEventStoreTests, Ct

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

### Community 458 - "CreateCompetitionPropertyTests"
Cohesion: 0.33
Nodes (6): DurationDays, OffsetDays, Location, Gen, Name, CreateCompetitionPropertyTests

### Community 459 - "Story — NZ Class H seed class: Thermal 2 Metre"
Cohesion: 0.22
Nodes (8): Completion note (2026-09-27), Out of scope / follow-ups, Owner decisions (2026-09-27 — Pete; in-session Q&A), Plan, Story — NZ Class H seed class: Thermal 2 Metre, The model mapping, What, Why it matters

### Community 460 - "A.6 BUREAU"
Cohesion: 0.29
Nodes (7): A.6.1 Composition, A.6.2 Term of office and election, A.6.3 Resignation, A.6.4 Suspension and Dismissal, A.6.5 Competence, A.6.6 Bureau Meeting Minutes, A.6 BUREAU

### Community 461 - ".FindAsync"
Cohesion: 0.27
Nodes (11): CancellationToken, IReadOnlyList, Task, FindEntries, FindEntriesHandler, CancellationToken, IReadOnlyList, Task (+3 more)

### Community 462 - "comparison"
Cohesion: 0.29
Nodes (7): grains, additionalProperties, properties, required, type, comparison, grains

### Community 464 - "F3K.9 DEFINITION OF A ROUND"
Cohesion: 0.29
Nodes (7): F3K.9.1 Groups and round scores, F3K.9.2 Working time, F3K.9.3 Landing window, F3K.9.4 Preparation time, F3K.9.5 Flight testing time, F3K.9.6 Re-Flights, F3K.9 DEFINITION OF A ROUND

### Community 465 - "SeedingTheClassCatalogueSteps"
Cohesion: 0.36
Nodes (4): Given, IReadOnlyList, Task, SeedingTheClassCatalogueSteps

### Community 466 - "Story — New capture-policy modes: CompetitorsOnly and OwnEntryOnly"
Cohesion: 0.18
Nodes (10): Acceptance, Alternatives considered and set aside, Before starting, Decisions (settled 2026-10-08, implement as stated), Follow-up (not this story), Plan, Story — New capture-policy modes: CompetitorsOnly and OwnEntryOnly, Verified facts (traced 2026-10-07/08 at `9cab0e1`; re-verify before code) (+2 more)

### Community 467 - "Story — Source an FAI-conformant F3K fixture (seed-definition parallel-run witness)"
Cohesion: 0.18
Nodes (10): Acceptance criteria, Before starting, Current delivery contract, Hunt state (2026-10-03 — no suitable source acquirable in-session; pair left unrunnable), Hunt state addendum (2026-10-03 — public-artifact triage; no outreach sent, nothing committed), Original discovery and acquisition proposal (2026-08-29), Requirements and verification, Story — Source an FAI-conformant F3K fixture (seed-definition parallel-run witness) (+2 more)

### Community 468 - ".DecideForCompetitorMode"
Cohesion: 0.24
Nodes (8): Message, DateTimeOffset, Dictionary, IReadOnlyList, PersonId, Type, AuthorizationPipelinePropertyTests, Dummy

### Community 470 - "Soarscore.Application.Queries.Entries"
Cohesion: 0.06
Nodes (14): Soarscore.Infrastructure.Tests, Soarscore.Application.Tests.Commands.CompetitionClasses, Soarscore.Application.Tests.Seeding, Soarscore.Application.Queries.CompetitionClasses, Soarscore.Application.Tests.Shared.CompetitionClasses, Soarscore.Application.Queries.Entries, Soarscore.Application.Shared.CompetitionClasses, Soarscore.Application.Tests.Queries.CompetitionClasses (+6 more)

### Community 471 - "schemaVersion"
Cohesion: 0.29
Nodes (7): type, properties, entries, schemaVersion, const, description, type

### Community 472 - "replay"
Cohesion: 0.29
Nodes (7): parallelRun, replay, roundParameterBinds, syntheticSlots, additionalProperties, properties, type

### Community 473 - "DrawPhase"
Cohesion: 0.14
Nodes (22): CancellationToken, IClock, IEventStore, Task, DrawPhaseHandler, AdoptedRules, DateTimeOffset, Fact (+14 more)

### Community 474 - "PersonRoleAndIdentityPropertyTests"
Cohesion: 0.43
Nodes (4): DateTimeOffset, Fact, Gen, PersonRoleAndIdentityPropertyTests

### Community 475 - "CaptureMeasurementDecideTests"
Cohesion: 0.32
Nodes (3): Fact, ImmutableArray, CaptureMeasurementDecideTests

### Community 476 - "Model"
Cohesion: 0.33
Nodes (6): FlightModel, List, Model, Flights, LastAnnulmentReason, PenaltyCount

### Community 477 - "Story — Strengthen reconstructed GliderScore result oracles"
Cohesion: 0.20
Nodes (9): Acceptance criteria, Acquisition checklist, Acquisition pass 2026-10-04 (in-session, no fixture changes), Before starting, Completion, Per-report delivery, Story — Strengthen reconstructed GliderScore result oracles, What (+1 more)

### Community 478 - ".GivenTheF3BClassIsPublishedAndAdoptedByACompetitionWithRegisteredCompetitors"
Cohesion: 0.23
Nodes (9): CompetitionId, Given, HttpClient, Table, Task, Then, When, PerTaskGroupSizesSteps (+1 more)

### Community 479 - "RoundingMode"
Cohesion: 0.29
Nodes (5): RoundingMode, Ceiling, HalfUp, Truncate, Metric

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

### Community 490 - "DocumentClassLibraryQuery"
Cohesion: 0.38
Nodes (5): CancellationToken, IDocumentSessionFactory, IReadOnlyList, Task, DocumentClassLibraryQuery

### Community 491 - "TapeCatalogueHost"
Cohesion: 0.32
Nodes (6): CancellationToken, IConfiguration, ILogger, IServiceScopeFactory, Task, TapeCatalogueHost

### Community 492 - "evidenceLinks"
Cohesion: 0.50
Nodes (4): description, items, type, evidenceLinks

### Community 493 - "NZ ALES — Generally Applicable Rules"
Cohesion: 0.33
Nodes (6): 1. The shared shape, 2. Data the timer / helper collects, 3. What is *not* scoring data, 4. Re-flights, NZ ALES — Generally Applicable Rules, Source references

### Community 494 - "F3 Soaring — Generally Applicable Rules"
Cohesion: 0.29
Nodes (7): 1. Pilot assignment to groups (the draw), 2. Data the timer / helper collects, 3. Group score, 4. Round & final score, 5. Re-flights, F3 Soaring — Generally Applicable Rules, Source references

### Community 495 - "Story — Secure automatic identity linking (email-ownership guard)"
Cohesion: 0.33
Nodes (5): Before starting, Completion note (2026-10-19) — closed stale, no code changes, Story — Secure automatic identity linking (email-ownership guard), What, Why it matters

### Community 496 - "oracleRef"
Cohesion: 0.67
Nodes (3): description, type, oracleRef

### Community 497 - "F3K.2 DEFINITION OF MODEL GLIDER"
Cohesion: 0.29
Nodes (7): F3K.2.1 Specifications, F3K.2.2 Losing a part of the model glider, F3K.2.3 Change of model glider, F3K.2.4 Retrieving of model glider, F3K.2.5 Radio frequencies, F3K.2.6 Ballast, F3K.2 DEFINITION OF MODEL GLIDER

### Community 498 - "Story — Curate the second Nbr=3 team-standings witness"
Cohesion: 0.29
Nodes (6): Before starting, Delivery and acceptance (2026-10-01 refinement), Hunt state (2026-10-04 — no acquirable second witness; acquisition pending), Story — Curate the second Nbr=3 team-standings witness, What, Why it matters

### Community 499 - "Story — OmitFromTeamScore=true witness fixture"
Cohesion: 0.29
Nodes (6): Before starting, Delivery and acceptance (2026-10-01 refinement), Hunt state (2026-10-04 — no witness; acquisition pending), Story — OmitFromTeamScore=true witness fixture, What, Why it matters

### Community 500 - "Story stub - Jerilderie-2010 tape witness (50-f3j parallel run)"
Cohesion: 0.29
Nodes (6): Before starting, Delivery and acceptance (2026-10-01 refinement), Progress 2026-10-04 — non-gated work complete, pair still unrunnable (owner gate holds), Story stub - Jerilderie-2010 tape witness (50-f3j parallel run), What, Why it matters

### Community 501 - ".MapQueries"
Cohesion: 0.12
Nodes (18): IQuery, IQueryHandler, IReadOnlyList, WebApplication, Queries, CancellationToken, IEventStore, Person (+10 more)

### Community 502 - "ParameterBinding"
Cohesion: 0.29
Nodes (7): ParameterBinding, At, BoundValue, By, ParameterName, PhaseOrdinal, RoundOrdinal

### Community 503 - "fetch_catalogue"
Cohesion: 0.33
Nodes (6): build_range_postback(), fetch_catalogue(), find_range_select(), Name of the ONE select whose option texts include "All competitions", else…, Generic WebForms postback triggering the range change. Every scanned field is…, Return the OnLineScores.aspx HTML for the requested range through the safety…

### Community 504 - "PrescribeDrawEventStoreTests"
Cohesion: 0.38
Nodes (6): CancellationToken, Fact, IReadOnlyList, Task, PrescribeDrawEventStoreTests, Ct

### Community 505 - "CompositionGuardTests"
Cohesion: 0.29
Nodes (5): IOptionsMonitor, Fact, InvalidOperationException, JwtBearerOptions, CompositionGuardTests

### Community 506 - "SeedF5L"
Cohesion: 0.33
Nodes (6): ImmutableArray, SeedF5L, Definition, FlightMetrics, FlyoffTaskD, TaskD

### Community 507 - ".BuildDispatcher"
Cohesion: 0.48
Nodes (6): Fact, FakeClock, FakeEventStore, IDispatcher, Task, PersonCommandsTests

### Community 508 - "5. Task level"
Cohesion: 0.40
Nodes (5): 5. Task level, Flight selection, Metric references, Predicates, Score terms

### Community 509 - "F3K.10 SCORING"
Cohesion: 0.40
Nodes (5): F3K.10.1 Final score, F3K.10.2 Resolution of a tie, F3K.10.3 Fly-off, F3K.10.4 Team Classification, F3K.10 SCORING

### Community 510 - "F3K.4 SAFETY"
Cohesion: 0.40
Nodes (5): F3K.4.1 Contact with a person, F3K.4.2 Mid air collision, F3K.4.3 Safety area, F3K.4.4 Forbidden airspace, F3K.4 SAFETY

### Community 511 - "TaskRoundRecordingView"
Cohesion: 0.23
Nodes (10): CancellationToken, IEventStore, Task, DeclaredMetricView, GetTaskRoundRecording, GetTaskRoundRecordingHandler, TaskRoundRecordingView, DateTimeOffset (+2 more)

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

### Community 517 - "_documented_row"
Cohesion: 0.40
Nodes (5): _documented_row(), _picker_scenarios(), composite, One picker row built from documented parts, plus the parts themselves., Unique-value option lists, some duplicated, shuffled into a document order.

### Community 518 - "ShouldMinimaWarnPropertyTests"
Cohesion: 0.20
Nodes (10): DateTimeOffset, Fact, ImmutableArray, IReadOnlyList, List, Shape, BelowMinimum, Singleton (+2 more)

### Community 519 - ".Apply"
Cohesion: 0.33
Nodes (4): ClassDefinitionProjection, ArgumentException, Fact, ClassDefinitionProjectionTests

### Community 520 - "CompetitorModel"
Cohesion: 0.40
Nodes (5): Guid, CompetitorModel, CompetitorNumber, Id, Withdrawn

### Community 521 - "CapturePolicyState"
Cohesion: 0.14
Nodes (14): CompetitionId, Dictionary, EntryId, HttpResponseMessage, IReadOnlyList, CapturePolicyState, CompetitionId, Competitors (+6 more)

### Community 522 - "F3K.1 GENERAL"
Cohesion: 0.50
Nodes (4): F3K.1.1 Timekeepers, F3K.1.2 Helper, F3K.1.3 Transmitter Pound, F3K.1 GENERAL

### Community 524 - "Story — Draw view and meeting-frequency matrix (draw fairness read)"
Cohesion: 0.15
Nodes (12): Constraints (binding), Contract, Dependency order, GliderScore precedent (checked, not assumed), Query, Response, Semantics (normative), Story — Draw view and meeting-frequency matrix (draw fairness read) (+4 more)

### Community 525 - ".ActiveSlugs"
Cohesion: 0.24
Nodes (6): IndexRow, Given, IReadOnlyList, JsonSerializerOptions, FixtureLoader, IndexRow

### Community 526 - "test_picker_dedupe_first_wins_and_sort_ordering_property"
Cohesion: 0.67
Nodes (4): given, settings, test_documented_option_format_round_trip(), test_picker_dedupe_first_wins_and_sort_ordering_property()

### Community 527 - "RegistryReplay"
Cohesion: 0.17
Nodes (12): RegistryEntry, RegistryMode, RegistryParallelRun, RegistryReplay, RegistryRoundBind, RegistrySlot, RegistrySyntheticSlots, List (+4 more)

### Community 528 - ".ConfigureDocumentStore"
Cohesion: 0.18
Nodes (8): DocumentStore, FisherConfig, CancellationToken, IEvent, IReadOnlyList, PersonId, Task, PersonIdentityRowDocument

### Community 529 - "AnnulEntryDecideTests"
Cohesion: 0.35
Nodes (5): DateTimeOffset, Fact, Gen, ImmutableArray, AnnulEntryDecideTests

### Community 532 - "TapeAmendmentDecideTests"
Cohesion: 0.39
Nodes (3): Fact, ImmutableArray, TapeAmendmentDecideTests

### Community 533 - ".RunPayoffCaptureScenarioAsync"
Cohesion: 0.53
Nodes (3): Fact, Task, EntryCaptureEventStoreTests

### Community 534 - "DrawPhase"
Cohesion: 0.42
Nodes (5): IReadOnlyList, DrawPhase, Fact, JsonSerializerOptions, DrawPhaseJsonTests

### Community 535 - "CompetitionModelBasedFoldTests"
Cohesion: 0.20
Nodes (9): actual, model, Competition, Fact, Gen, GenOperation, Actual, Value (+1 more)

### Community 536 - ".Write"
Cohesion: 0.31
Nodes (3): AfterTestRun, CorpusDivergenceReport, CorpusDivergenceReportHook

### Community 537 - "SeedF5J"
Cohesion: 0.22
Nodes (8): ImmutableArray, SeedF5J, Definition, FlightMetrics, FlyoffTaskD, LandingRows, StartHeightBands, TaskD

### Community 538 - "Model"
Cohesion: 0.25
Nodes (8): CompetitorModel, List, Model, Competitors, FinalisationCount, ParameterBindingCount, PenaltyCount, RulesAmendmentCount

### Community 539 - ".Load"
Cohesion: 0.38
Nodes (3): RegistryDocument, ResolvedTables, Func

### Community 540 - "IClassLibraryQuery"
Cohesion: 0.38
Nodes (4): CancellationToken, IReadOnlyList, Task, IClassLibraryQuery

### Community 541 - "PilotGroupMemberSetPropertyTests"
Cohesion: 0.29
Nodes (6): DateTimeOffset, Fact, Gen, Index, Kind, PilotGroupMemberSetPropertyTests

### Community 542 - "Mutation"
Cohesion: 0.29
Nodes (7): Mutation, DeleteMember, DuplicateMember, MoveBetweenGroups, SplitOffSingleton, SubstituteUnregistered, WithdrawAMember

### Community 543 - ".Of"
Cohesion: 0.40
Nodes (4): ConcurrentDictionary, JsonDerivedTypeAttribute, Type, EventName

### Community 544 - "Story — Widen the audit endpoint to person and class streams"
Cohesion: 0.40
Nodes (4): Before starting, Story — Widen the audit endpoint to person and class streams, What, Why it matters

### Community 545 - "FlightModel"
Cohesion: 0.40
Nodes (4): MeasurementModel, FlightModel, Measurements, Sequence

### Community 546 - ".ApplyAsync"
Cohesion: 0.40
Nodes (4): CancellationToken, IEvent, IReadOnlyList, Task

### Community 547 - "IReadOnlyList"
Cohesion: 0.70
Nodes (3): IReadOnlyList, CorpusManifestEntry, CorpusManifestMode

### Community 548 - ".Publishing_then_optionally_retiring_preserves_identity_fields_and_models_RetiredAt_correctly"
Cohesion: 0.40
Nodes (4): DateTimeOffset, Fact, Gen, ClassDefinitionProjectionPropertyTests

### Community 549 - ".Every_mapped_command_and_query_has_a_row_in_the_policy_table"
Cohesion: 0.40
Nodes (4): Fact, MethodInfo, RouteEndpoint, PolicyTableTotalityTests

### Community 550 - ".Every_endpoint_is_GET_or_POST"
Cohesion: 0.40
Nodes (4): Fact, HttpMethodMetadata, RouteEndpoint, RouteShapeTests

### Community 551 - ".The_tape_catalogue_is_served_GET_only"
Cohesion: 0.40
Nodes (4): Fact, HttpMethodMetadata, RouteEndpoint, TapeRouteTests

### Community 552 - "RegistryParallelRun"
Cohesion: 0.50
Nodes (4): RegistryLandingInstrument, RegistryScoredWindow, RegistrySkipBinds, RegistryParallelRun

### Community 554 - "SeedNzMAles200"
Cohesion: 0.50
Nodes (3): SeedNzMAles200, Definition, TaskD

### Community 556 - "sourceRef"
Cohesion: 0.67
Nodes (3): sourceRef, description, type

### Community 557 - "Actual"
Cohesion: 0.67
Nodes (3): Entry, Actual, Value

### Community 558 - "MeasurementModel"
Cohesion: 0.67
Nodes (3): MeasurementModel, AmendmentCount, Metric

## Knowledge Gaps
- **3013 isolated node(s):** `context7`, `rider`, `$schema`, `.opencode/plugins/graphify.js`, `None` (+3008 more)
  These have ≤1 connection - possible missing edges or undocumented components.
- **13 thin communities (<3 nodes) omitted from report** — run `graphify query` to explore isolated nodes.

## Suggested Questions
_Questions this graph is uniquely positioned to answer:_

- **Why does `ClassDefinition` connect `ClassDefinition` to `ReflightingForAMissedRoundSteps`, `.OpenEntry`, `ShouldMinimaWarnPropertyTests`, `.Apply`, `CatalogueDrawPropertyTests`, `NumberOrParam`, `When`, `.Load`, `.CheckLimits`, `TapeLandingScaleProofTests`, `.RunPayoffCaptureScenarioAsync`, `Parameter`, `CompetitionModelBasedFoldTests`, `SeedF5J`, `RecordCompetitionPenaltyDecideTests`, `ClosingACompetitionSteps`, `.New`, `FixtureModels.cs`, `CaptureMeasurement`, `DeclareInstrumentsHandler`, `ResolvedTask`, `ReflightingAGroupSteps`, `AcceptingTheDrawSteps`, `Then`, `.Publishing_then_optionally_retiring_preserves_identity_fields_and_models_RetiredAt_correctly`, `SeedNzMAles200`, `PenaltyDefinition`, `EntrySummary`, `.ScoreCompetition`, `RecordingAReflightRulingSteps`, `CompetitorId`, `ScoringTeamsSteps`, `LandingTapeDeclaredScaleSteps`, `TaskDefinition`, `.CompetitionAdopting`, `.LoadAsync`, `.ScoreGroup`, `SystemClock`, `.Validate`, `PrescribeDrawDecideTests`, `GliderscoreFixture`, `CompetitionId`, `.BuildDrawnCompetition`, `.SeedAsync`, `GetCompetition`, `FinaliseDecideTests`, `MultiTaskDrawPropertyTests`, `MeasuredValue`, `CompetitionEvent`, `.SeedCompetition`, `.BuildDrawnCompetition`, `.DrawnCompetitionAsync`, `SeedF3K`, `GroupSpotsPropertyTests`, `.DrawnCompetitionAsync`, `ClassDefinitionValidationPropertyTests`, `IEntryQuery`, `GroupSpot`, `BindParameterDecideTests`, `CompetitionReplaceTaskRoundPropertyTests`, `.SetUpAsync`, `PublishClassDefinition`, `FakeEntryQuery`, `PerTaskGroupSizesDecideTests`, `BindParameterHandler`, `.SeedDrawnCompetitionAsync`, `CompetitionResult`, `ScoreFloorTests`, `.PostAsync`, `SeedF5K`, `.Exact`, `AdoptedRules`, `.BuildDrawnCompetition`, `MultiTaskDrawEventStoreTests`, `.DefinitionWith`, `Corpus.cs`, `CapturePolicyConfigured`, `.HandleAsync`, `.All_seven_team_events_round_trip_through_the_real_store_and_replay_to_the_expected_state`, `AuthenticationEventStoreTests`, `CapturePolicyPolicyTests`, `SeeingWhatIsRecordedSteps`, `TurnaroundWindowWarningsSteps`, `ScoringServicePropertyTests`, `IStoreFixture`, `.Apply`, `ClassDefinitionPublished`, `PublishedClassDefinition`, `PhaseDefinition`, `CompetitionDecidePropertyTests`, `IClassFixture`, `.CompareAsync`, `.CompetitionAdopting`, `SeedNzF3kNdc`, `PrescribeDrawPropertyTests`, `.New`, `SeedF5kNdc`, `MetricAbsenceSemanticsPropertyTests`, `SeedF3J`, `OpenFlight`, `PilotGroupsSteps`, `WithdrawCompetitorHandler`, `IDispatcher`, `CreateCompetitionPropertyTests`, `SeedingTheClassCatalogueSteps`, `DrawPhase`, `.MapQueries`, `PrescribeDrawEventStoreTests`, `SeedF5L`?**
  _High betweenness centrality (0.090) - this node is a cross-community bridge._
- **Why does `CompetitorId` connect `CompetitorId` to `Entry`, `ReflightingForAMissedRoundSteps`, `ShouldMinimaWarnPropertyTests`, `CatalogueDrawPropertyTests`, `CapturePolicyState`, `Competitor`, `Competition`, `.SeedWired`, `F5JChristchurchTapeReadingExamplesTests`, `DeclaredTeamResult`, `When`, `AnnulEntryDecideTests`, `ResolvingATieBreakSteps`, `OpenFlightDecideTests`, `TapeAmendmentDecideTests`, `.RunPayoffCaptureScenarioAsync`, `EntryCapturePropertyTests`, `RecordCompetitionPenaltyDecideTests`, `ClosingACompetitionSteps`, `.New`, `GrainMismatch`, `ReflightingAGroupSteps`, `AcceptingTheDrawSteps`, `Then`, `AmendMeasurementDecideTests`, `ICommandHandler`, `ProtectedPair`, `EntrySummary`, `.ScoreCompetition`, `RecordingAReflightRulingSteps`, `ScoringTeamsSteps`, `LandingTapeDeclaredScaleSteps`, `DrawProtectionPropertyTests`, `PrescribingADrawSteps`, `TeamsDecideTests`, `.LoadAsync`, `ImmutableArray`, `GroupScoreView`, `SystemClock`, `PrescribeDrawDecideTests`, `DrawAcceptanceDecideTests`, `GliderscoreFixture`, `CompetitionId`, `Result`, `.Classify`, `.SeedCompetition`, `.BuildDrawnCompetition`, `FakeEventStore`, `TeamClassificationEngineTests`, `GetCompetition`, `MultiTaskDrawPropertyTests`, `RecordEntryPenaltyDecideTests`, `.SeedCompetition`, `.BuildDrawnCompetition`, `.DrawnCompetitionAsync`, `DrawingACatalogueChoicePhaseSteps`, `GroupSpotsPropertyTests`, `.DrawnCompetitionAsync`, `IEntryQuery`, `GroupSpot`, `.SetUpAsync`, `.BuildCompetition`, `FakeEntryQuery`, `AssigningSpotsSteps`, `.SeedDrawnCompetitionAsync`, `.BuildDrawnCompetition`, `ScoreFloorTests`, `.PostAsync`, `.Compute`, `.BuildGroups`, `TaskRoundRecordingPropertyTests`, `PhaseDrawPropertyTests`, `PersonId`, `.BuildDrawnCompetition`, `TeamClassificationPropertyTests`, `MultiTaskDrawEventStoreTests`, `.DefinitionWith`, `RecordingAGliderscoreFixtureSteps`, `.HandleAsync`, `.All_seven_team_events_round_trip_through_the_real_store_and_replay_to_the_expected_state`, `EntryId`, `CompetitionRosterView`, `CapturePolicyPolicyTests`, `SeeingWhatIsRecordedSteps`, `TurnaroundWindowWarningsSteps`, `ScoringServicePropertyTests`, `IStoreFixture`, `.Apply`, `PrescribedRound`, `IClassFixture`, `PrescribeDrawPropertyTests`, `.New`, `.DrawnF3BRound`, `.ApplyAsync`, `WithdrawCompetitorHandler`, `.HandleAsync`, `IDispatcher`, `.FindAsync`, `.DecideForCompetitorMode`, `DrawPhase`, `CaptureMeasurementDecideTests`, `.GivenTheF3BClassIsPublishedAndAdoptedByACompetitionWithRegisteredCompetitors`, `PrescribeDrawEventStoreTests`?**
  _High betweenness centrality (0.081) - this node is a cross-community bridge._
- **Why does `CompetitionId` connect `CompetitionId` to `Entry`, `IClassFixture`, `.SeedDrawnCompetitionAsync`, `.SeedCompetition`, `FakeEventStore`, `Competition`, `GetCompetition`, `.SeedWired`, `AnnulEntryDecideTests`, `OpenFlightDecideTests`, `TapeAmendmentDecideTests`, `.RunPayoffCaptureScenarioAsync`, `DrawPhase`, `.Exact`, `EntryCapturePropertyTests`, `RecordEntryPenaltyDecideTests`, `.New`, `CaptureMeasurement`, `DeclareInstrumentsHandler`, `GrainMismatch`, `.SeedCompetition`, `.LoadCurrentAsync`, `AdoptedRules`, `ICommandHandler`, `ProtectedPair`, `AmendMeasurementDecideTests`, `.DrawnCompetitionAsync`, `.ApplyAsync`, `EntrySummary`, `MultiTaskDrawEventStoreTests`, `CompetitorId`, `OpenFlight`, `WithdrawCompetitorHandler`, `.HandleAsync`, `.HandleAsync`, `.DrawnCompetitionAsync`, `IDispatcher`, `.LoadAsync`, `.FindAsync`, `GroupScoreView`, `SystemClock`, `CompetitionRosterView`, `EntryId`, `.DecideForCompetitorMode`, `CapturePolicyPolicyTests`, `DrawPhase`, `IEntryQuery`, `.SeedCompetition`, `CaptureMeasurementDecideTests`, `GroupSpot`, `.SetUpAsync`, `IStoreFixture`, `GliderscoreFixture`, `.Apply`, `PublishClassDefinition`, `PrescribedRound`, `Result`, `FakeEntryQuery`, `.MapQueries`, `PrescribeDrawEventStoreTests`, `BindParameterHandler`, `TaskRoundRecordingView`?**
  _High betweenness centrality (0.028) - this node is a cross-community bridge._
- **Are the 2 inferred relationships involving `CompetitionId` (e.g. with `.ApplyAsync()` and `.LoadCurrentAsync()`) actually correct?**
  _`CompetitionId` has 2 INFERRED edges - model-reasoned connections that need verification._
- **What connects `context7`, `rider`, `$schema` to the rest of the system?**
  _3013 weakly-connected nodes found - possible documentation gaps or missing edges._
- **Should `Entry` be split into smaller, more focused modules?**
  _Cohesion score 0.045763760049474335 - nodes in this community are weakly interconnected._
- **Should `Soarscore.Domain.PublishedClassDefinition` be split into smaller, more focused modules?**
  _Cohesion score 0.04256765945872433 - nodes in this community are weakly interconnected._