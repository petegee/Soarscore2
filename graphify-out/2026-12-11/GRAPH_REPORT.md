# Graph Report - SoarScore2  (2026-11-26)

## Corpus Check
- 1299 files · ~2,032,532 words
- Verdict: corpus is large enough that graph structure adds value.

## Summary
- 15660 nodes · 45375 edges · 671 communities (658 shown, 13 thin omitted)
- Extraction: 89% EXTRACTED · 11% INFERRED · 0% AMBIGUOUS · INFERRED: 5032 edges (avg confidence: 0.84)
- Token cost: 0 input · 0 output

## Graph Freshness
- Built from commit: `f0a22d71`
- Run `git rev-parse HEAD` and compare to check if the graph is stale.
- Run `graphify update .` after code changes (no API cost).

## Community Hubs (Navigation)
- Soarscore.Domain.PublishedClassDefinition
- .New
- CompetitionResult
- PrescribingADrawSteps
- UndroppableMarkingScoringTests
- CapturePolicyPolicyTests
- Soarscore.Domain
- PilotGroupId
- PenaltyListSteps
- .DrawnCompetitionAsync
- DiscretionaryPenaltiesSteps
- .InterpretAllFlights
- MultiTaskReplayTests
- gs_report.py
- UndroppableDropPropertyTests
- Result
- .EvaluateTerm
- .Load
- .Apply
- .New
- Soarscore.Application.Queries.Competitions
- MeasuredValue
- DiscretionaryPenaltyScoringPropertyTests
- When
- CapturingAScoreSteps
- ExactDivergenceContractTests
- make_inputs
- EntryId
- PilotGroupSummary
- PostgresFixture
- .Validate
- ResolvedTask
- PersonSummary
- GrainMismatch
- DrawProtectionPropertyTests
- .Aggregate
- .Of
- extract-mssql.py
- Then
- ProtectScoringTeamPropertyTests
- .HandleAsync
- .SeedAsync
- GliderscoreFixture
- FakeEventStore
- CorpusReplayRegistry
- PenaltyDefinition
- TurnaroundWindowPlausibilityPropertyTests
- .ForPerson
- ScoreTaskRoundHandlerTests
- CaptureMeasurement
- ScoringTeamId
- PenaltiesPerAttemptSteps
- ScoreTerm
- validate.py
- SigningInSteps
- CompetitorId
- .TryParse
- DispatcherAuthorizationTests
- .SeedScoredTeamCompetition
- IEntryQuery
- MetricDefinition
- .AddPersonAndClassHandlerRegistrations
- .ResolveTask
- .LoadCurrentAsync
- .AuthorizeAsync
- LandingTapeDeclaredScaleSteps
- ScoringTeamCommandHandlerTests
- PrescribeDrawDecideTests
- ScoringTeamsSteps
- ParallelRunHtmlReport
- SECTION A - CIAM INTERNAL REGULATIONS
- TaskRoundCompleted
- ReflightingForAMissedRoundSteps
- FakeServiceProvider
- CompetitionRosterView
- ScoringALadderTaskSteps
- Story — Close the pilot-groups test coverage gaps
- TapeLandingScaleProofTests
- .Fixture
- .UndrawnF3J
- AuthAcceptanceFixture
- FakePeopleQuery
- OpenFlight
- Competition
- test_gsclient.py
- .Penalty
- FakeCurrentUser
- ProtectScoringTeamSteps
- EventLogStreamView
- .Seed
- FakeEntryQuery
- test_triage.py
- AcceptingTheDrawSteps
- .ApplyAggregatePenalties
- TaskDefinition
- FileMetrics
- .SeedCompetition
- .CompetitionAdopting
- .CheckLimits
- .AddSoarscoreInfrastructure
- corpus.py
- test_fetch_comp.py
- LadderFlightSelectionPropertyTests
- TapeDefinition
- .SeedWired
- .SeedCompetition
- PublishClassDefinition
- CatalogueDrawPropertyTests
- .SeedPerson
- TeamClassificationEngineTests
- ClosingACompetitionSteps
- SystemClock
- F5JChristchurchTapeReadingExamplesTests
- Story — Protect a scoring team in the draw (engine composite)
- test_csvparse.py
- FinaliseDecideTests
- RankingEngineOutcomePropertyTests
- RecordingAGliderscoreFixtureSteps
- Plan — Capturing a score: the Entry write path and `entry_index`
- Work items
- Plan — Scoring: de-orphaning the scoring engine
- .BuildDrawnCompetition
- .SeedCompetitionWithProtectedPair
- .Rank
- .New
- RC Soaring Competitions — Key Concepts
- NumberOrParam
- Enumerations.cs
- AmendMeasurementDecideTests
- .Normalise
- mine_catalogue.py
- BindParameterHandler
- EntryCapturePropertyTests
- Story — Event-actor attribution (who is on the immutable event log)
- .Select
- DropPolicy
- AssigningSpotsSteps
- TaskRoundCoordinate
- Story — Close the authentication and authorisation test coverage gaps
- .DrawnCompetitionAsync
- PersonRegistered
- CompetitionView
- FakeEventStore
- Story — Generate GliderScore Overall Results oracles from a transpiled GS report, and fix the oracle's missing drop-worst
- ClassAgnosticismTests
- MultiTaskDrawPropertyTests
- CompetitionSummary
- GetTaskRoundEntriesPropertyTests
- RecordCompetitionPenalty
- DrawPhase
- .BuildDrawnCompetition
- 00-general-rules.md
- B.4 DEFINITIONS OF EXPRESSIONS
- .GeneratedPair
- FakeClock
- test_mine_catalogue.py
- Scoring Service Build Plan
- .BuildDrawnCompetition
- EntryModelBasedFoldTests
- .LoadAsync
- MinEnforcement
- Story — Operational tie-break resolution: record the outcome, re-rank
- Work items
- AuthSettings
- ClassDefinitionSummary
- ReadingScale
- ReadingATaskRoundsEntriesSteps
- PerTaskGroupSizesDecideTests
- LADR-0001 — Event store: PostgreSQL + Marten
- .SeedAsync
- CapturePolicyState
- Plan — Catalogue-choice draws: the CD picks each round's task
- DocumentCompetitionsQuery
- WithdrawCompetitorHandler
- SignInUser
- NzF3KGliderscoreSeedPropertyTests
- .Compare
- GliderScore fixture extraction
- .New
- Design decisions (settled here, cited from code)
- Plan — Pilot Groups (organiser-scoped pilot subsets)
- Design decisions — settled here, do not relitigate
- Work items
- ProtectionGroupId
- .DrawnCompetitionAsync
- Penalty
- Story — Keep a motor-restart zero out of the F5J drop-worst
- NormalisedTermBreakdownSteps
- F3B.1 GENERAL RULES
- Work items
- Plan — The CD's choices: `BindParameter`
- Work items
- Design decisions — settled here, do not relitigate
- Context
- reflight-aggregate-destination.md
- Story - The landing tape as a declared reading scale
- ScoringService
- TurnaroundWindowWarningsSteps
- TapeView
- .PostAsync
- Build Performance Baseline & Optimization
- .Compose
- PersonRole
- Work items
- Story — F3F penalty deductions can exceed the F3F.1.10 cap of 1000
- Story — Close the protect-scoring-team test coverage gaps
- Refined plan
- F3BSeedMinimumAndPenaltyTests
- .GetAsync
- .Apply
- HttpRequestMessage
- SeedF3K
- OidcPinnedUserInfoTests
- Plan — Command-side steel thread: Person end-to-end
- Story — Entry-scoped point-deduction penalties are inert
- Story — Teams grain in the parallel-run comparison
- Story — Close the scoring engine and steel-thread test coverage gaps
- HttpCurrentUser
- GsClient
- PilotGroup
- Story — Mark reflight groups in the group and recording reads
- DrawAcceptanceDecideTests
- .Accrue
- AuthenticationEventStoreTests
- Workflow
- DispatcherTests
- .LoadCurrentAsync
- 5.5.10 F5K – RC THERMAL DURATION GLIDERS FOR MULTIPLE TASK COMPETITION WITH
- PilotGroupSummaryDocument
- Work items
- Work items
- 4. Binding class contract — deltas to `Steps/RecordingAGliderscoreFixtureSteps.cs`
- Plan — The field: `RegisterCompetitor` and `WithdrawCompetitor`
- Story — Close the tie-break outcome test coverage gaps
- Story — Model tie-break policy as class data
- RecordingAReflightRulingSteps
- IProjection
- .SeedDrawnCompetitionAsync
- FisherEventStore
- NzNdcSeedArithmeticTests
- Story — Let the GliderScore replay harness run multi-task (F3B) rounds
- MartenEventStore
- PhaseDrawPropertyTests
- DrawingADummySteps
- Core Principles
- .ScoreCompetition
- F3F.1 GENERAL RULES
- .Build
- Plan — Class-definition adoption steel thread: `Validate()` and `PublishClassDefinition`
- Story — F5J Christchurch parallel-run witness (the guaranteed divergence)
- Story — Normalisation lower clamp (floor NormalisedScore at 0)
- Work items
- Story — A group deducts less than its largest contribution when its winner loses another group
- .BuildDrawnCompetition
- .Apply
- RankingEnginePropertyTests
- triage.py
- C# Refactoring (behavior-preserving)
- 4 Soaring (all Classes)
- 6 F3L – RADIO CONTROLLED THERMAL GLIDERS RES
- 5.5.11 CLASS F5J – RC ELECTRIC POWERED THERMAL DURATION GLIDERS
- 5.5.12 CLASS F5L – RADIO CONTROLLED THERMAL GLIDERS RES WITH ELECTRIC MOTOR AND
- Story — Presence-gated flight validity (`IsRecorded` predicate)
- Story — Permitted scopes on PenaltyDefinition (adoption-time scope hardening)
- Comparison
- compare_single_task.py
- SeedF5KNdc
- B.1.2 Classification of model aircraft
- AdditionalFullRound
- csvparse.py
- .EnsurePersonAsync
- MultiTaskDrawEventStoreTests
- .DefinitionWith
- RecordEntryPenaltyDecideTests
- SECTION C - CIAM GENERAL RULES FOR INTERNATIONAL EVENTS
- C.15 ORGANISATION OF WORLD AND CONTINENTAL CHAMPIONSHIPS
- Plan — Create-competition steel thread: `CreateCompetition`
- Entry-completeness indicator
- PenaltyPerAttemptPropertyTests
- .CreateDispatcher
- ApiClient
- Rule map — topic × class
- MSBuild anti-pattern catalog
- Story — Let the Contest Director record a discretionary penalty
- Pre-requisites (sub-agent dispatchable — gate WI-1–4)
- Work items
- Plan (2026-09-07)
- .ReadStreamAsync
- DeclareInstrumentsHandler
- Story — Curate NZ-master comp 33 and pair it with the NZ F3K GliderScore seed
- ScoringAGroupWithADummySteps
- binlog-failure-analysis.md
- Decision
- .DrawnEvents
- Story — Resolve FlightSelector's task gate vs FlightInterpreter's per-flight zeroing
- Refined plan
- Plan
- Story — Ship on three stores: Fisher/SQLite, Marten/PostgreSQL, Polecat/SQL Server
- Story — Ranking's secondary key: RawScore tie-break
- Plan
- Story — Seed-definition parallel run (corpus fixtures under the seed classes)
- Story — Turn-around cap and window-sum plausibility warnings (field readout)
- Soarscore
- ClassDefinition
- ScoringServicePropertyTests
- ContactDetails
- .CompetitionAdopting
- OpKind
- .Interpret
- .SetUpAsync
- .AuthorizeAsync
- Common Bottlenecks
- Optimizing MSBuild Incremental Builds
- Story — f3j-international parallel-run re-triage
- Plan
- Story — Multi-task round draws (F3B), engine pair for SoarscoreUI `ss_multi-task-round-draws`
- NZ Class H — Thermal 2 Metre
- TapeDocument
- ServingTheTapeCatalogueSteps
- PhaseDefinition
- GroupConstraint
- .BuildGroups
- .Every_mapped_command_and_query_resolves_its_handler_from_DI
- Story stub - 2020 NZ NATS F3J (NZ master comp 48) parity and parallel run
- compare_f3b.py
- CommandPolicyTableTests
- ShouldMinimaWarnPropertyTests
- DrawingACatalogueChoicePhaseSteps
- C# Expert
- Diagnosing MSBuild Evaluation Performance
- F3G.1 GENERAL RULES
- Gliderscore Jet DB — Schema Analysis and Indicative Domain Mapping
- 2. Findings
- .Apply
- GET /competition-event-log — read the event log for a competition
- Story — Competition-grain score floor (5.5.11.12 n), and the FAI-class floor audit
- Plan
- Story — Draw view and meeting-frequency matrix (draw fairness read)
- Story — Gliderscore golden-fixture pipeline
- Deferred decisions
- SeeingWhatIsRecordedSteps
- .CreateDispatcher
- compare_f3k.py
- F3K.11 DEFINITIONS OF TASKS
- .SeedF3BWithProtectedPairInTaskRoundC
- fai-rule.sh
- PART 5 – TECHNICAL REGULATIONS FOR RADIO
- FinalCompetitorScore
- Plan
- Plan
- Plan
- Story — Establish an executable GliderScore corpus manifest
- Story — Move the store adapters onto the JasperFx shared contracts
- Story — Paper-convention encodings: an entered 0 on landing scores zero; a flight that reaches the horn earns no landing
- Story — Minimum score floor: a negative raw score records zero where the class states it
- Story — Per-task-round group sizes for multi-task draws (F3B)
- Story — Per-term score breakdown on the wire (per-flight, generic)
- Story — Apply single-penalty exclusion per flight attempt, not per Entry
- Raw score
- Story — Tape catalogue on the wire (seed + serve)
- NDC Scoresheet v3 cross-reference — Soarscore vs the scoring spreadsheet
- ICompetitionsQuery
- ClassCorpusSeederHost
- .ConfigureCapturePolicy
- Story — Check a GliderScore fixture's oracle against its own inputs when it is extracted
- PilotGroupUniqueNamePropertyTests
- ComposedReadingScale
- AGENTS.md — Soarscore
- Additional MSBuild anti-patterns
- MSBuild extension points
- /start-story
- NZ Class M — ALES 200 (Altitude Limited Electric Soaring)
- NZ Class P — ALES Radian (or similar 2 m all-foam electric glider)
- Soarscore — Users
- CapturePolicy
- Story — Source an FAI-conformant F3K fixture (seed-definition parallel-run witness)
- Drop-worst
- Story — New capture-policy modes: CompetitorsOnly and OwnEntryOnly
- Soarscore.Acceptance.Tests.csproj
- 4 F3J – RADIO CONTROLED THERMAL DURATION GLIDERS
- .Build
- Fixture → seed parallel-run mapping
- Fixture → seed parallel-run mapping
- GetCompetitionPenaltiesHandler
- Soarscore.Infrastructure.Tests.csproj
- README.md
- dotnet/skills Marketplace
- LADR-0002 — Competition Class definition: representation, ingestion and identity
- F5K — RC Electric Thermal Duration, Multiple-Task
- 00-nz-general-rules.md
- NZ Class N — ALES 123 Open (Altitude Limited Electric Soaring)
- Story — Re-read the team switches of the NZ master fixtures
- C.16.2 Requirements for radio control
- C.2.1 First category events
- .Build
- 5 F3K – RADIO CONTROL HAND LAUNCH GLIDERS
- .AddEntryAndScoringHandlerRegistrations
- Story — Strengthen reconstructed GliderScore result oracles
- Story — GliderScore webmine tool (read-only online comp acquisition)
- Story — Extend complete result parity across the GliderScore corpus
- Story — Make accepted GliderScore differences precise and executable
- Story — NZ NDC seed classes: X5J (Class O), F5J NDC, F5K NDC
- Plan
- Scoring Service — Open Design Issues
- required
- corpus-registry.schema.json
- Soarscore.sln
- Story — Rationalise the GliderScore replay harness
- .DrawnF3BRound
- Story — Add an NZ F3K seed class carrying GliderScore's F3K task table
- properties
- fetch_comp.py
- Developer
- Competition rules for RC soaring
- Choosing a CopyToOutputDirectory Mode
- CompetitionId
- OpenFlightDecideTests
- F3J — RC Thermal Duration Gliders
- Story — Ladder flight selection (target advances only when reached)
- .AddAuthServices
- C.13 REQUIREMENTS FOR ORGANISATION OF INTERNATIONAL EVENTS
- C.21 CIAM TROPHIES
- C.5.1 Competitor
- 5.5.3 CLASS F5A – RC ELECTRIC POWERED GPS MOTOR GLIDERS (PROVISIONAL RULE)
- 5.5.4 CLASS F5B – RC ELECTRIC POWERED MULTI TASK GLIDERS
- Story — Make the F5K snapshot comparison complete
- Story — Enforce the GliderScore corpus contract in CI
- Story — Replay the F5K NI fixture under the canonical seed class
- Story — Witness exceptional F5J scoring with the South Island seed run
- Story — NZ Class H seed class: Thermal 2 Metre
- Story — NZ F3K NDC seed class
- Story — Deduct only one penalty when equal penalties share an exclusion group
- Ranking & tie-breaks
- Story — One read for a task-round's entries with their flights
- PenaltyPerAttemptTieBreakPropertyTests
- Story — Gate code complexity deterministically
- .BuildHost
- SeedF5K
- .ScoreWith
- ResultTests
- ScoringCorpusPropertyTests
- .ApplyAsync
- Compliance check
- TieBreakOutcome
- JasperFxEventStore
- RC Soaring — Aggregate Boundaries
- F5J — RC Electric Powered Thermal Duration Gliders
- 3 General definitions
- Story — A per-round running-total read
- C.18 SAFETY
- .The_penalty_list_read_is_described_in_the_OpenAPI_document
- 5.5.1 GENERAL RULES
- CompetitionEventLogEventStoreTests
- GS ledger modes — strict/ledgered, per-entry disposition, corpus divergence report
- Plan — Per-round parameter bindings
- Remove `Flight.LaunchAt`
- Precision & storage
- Plan
- Soarscore.Architecture.Tests.csproj
- IDomainEvent
- webmine/ — GliderScore online competition acquisition (read-only)
- Story — One read for the recording status of every task-round
- Soarscore.Application.Tests.csproj
- Soarscore.Domain.Tests.csproj
- Architect
- Code Reviewer
- Techniques
- MSBuild troubleshooting
- Story — Declare a duration display hint on the metric definition
- F3G.2 RULES FOR MULTI-TASK CONTESTS
- .The_task_round_result_read_publishes_the_normalised_terms_on_each_flight
- C.20 COMPLAINTS AND PROTESTS
- 5.5.2 CONTEST RULES
- Story — Mark the id `value` required in the OpenAPI document
- Story — Curate the second Nbr=3 team-standings witness
- Story — OmitFromTeamScore=true witness fixture
- Story stub - Jerilderie-2010 tape witness (50-f3j parallel run)
- Story — CORS for the NdcScore companion SPA
- Story — F5K fixture from the GliderScore server DB export
- Normalisation
- Story — Seed the class corpus into a deployment at startup
- Story — Signed-width piecewise bands (the FAI F5K below-NLH bonus)
- Story — UI prerequisite: production OIDC sign-in that works with a real Auth0 tenant
- Soarscore.Api.csproj
- Soarscore.Infrastructure.csproj
- test-lock.js
- comparison
- Story — Own the restored penalty declaration-order tie-break and finish proving it
- .Apply
- Story stub - Hide selected competition classes and tapes from the API
- items
- properties
- properties
- PrescribedGroup
- GliderScore fixture corpus index
- AdoptedRules
- LayerRuleTests
- PerTaskGroupSizesSteps
- Story — Add F3B competitions to the GliderScore corpus and parallel-run them against the F3B seed
- RegisterCompetitorPropertyTests
- /finish-story
- Analyzing MSBuild failures with binary logs
- Step 1: Establish a Performance Baseline
- Product Owner
- QA
- Story — Expose the normalised-term breakdown per entry on the task-round result
- LADR-0003 — Library choices
- Story — A dummy flight completes a regular group
- Add a GliderScore comp's oracle from the report proxy
- C.19.1 Penalties imposed by the Contest Director
- C.7 CONTEST OFFICIALS
- .Write
- GS vs SS comparison page
- Story stub - F5J non-mandated instrument disclosure
- A recorded-at time on every event-log event
- Story — Coverage: normalisation is per group, not per round
- Story — Secure automatic identity linking (email-ownership guard)
- Story — Tape-measure scale: a generic distance-marked instrument so every contest declares how landing was measured
- Story — UI prerequisite: competition roster read for non-organisers
- Story — UI prerequisite: CORS origins for SoarscoreUI
- Story — UI prerequisite: `POST /link-sign-in` accepts an empty body
- Story — UI prerequisite: typed OpenAPI responses and strict numbers
- Story — Widen the audit endpoint to person and class streams
- status
- extract.py
- DropTieBreak
- Seed classes — the authoring source
- End User
- Step 2: Artifacts Output Layout
- .Compute_against_a_hand_built_three_round_fixture_matches_hand_computed_counts
- Story — Auth0 client registration automation (Management API)
- Story — Bulk register from a pilot group
- Stub — christchurch teams method split (NbrForTeamScore≠3)
- Story — Let the organiser set group size on the draw screen
- Story stub - f3j-international-flyoff parallel-run witness
- Story — F5J 5.5.11.1 h) iii: start height reset to "---" zeroes the flight (droppable, local rule)
- Story — F5K 5.5.10.13 ii: launch altitude not recorded ⇒ re-flight entitlement
- Story — Internationalisation: multiple languages
- Story — Invite email delivery (organiser invite → email)
- Story — Declare a metric's role in the class model, retiring the engine's `flightTime` name test
- Story — Public read surface (per-query opt-outs from Authenticated)
- DrawPhase
- Story — Scoped read policies for integrations (per-client read scoping)
- Story — Self-service competitor actions (self-entry, self-withdrawal)
- Story — Shared / club-visible pilot groups
- Story — Token exchange federation (RFC 8693) for integrators' own IdPs
- Story — Unlink identity and account recovery
- Story — webmine agent-skill wrapper
- Blocked — GS 06 follow-up: independent result-report acquisition (5 NZ fixtures)
- Blocked — GS 11 follow-up: second Nbr=3 team-witness acquisition
- Blocked — GS 12 follow-up: OmitFromTeamScore=true witness acquisition
- Story — Resolve GliderScore scoring arithmetic from source
- Findings
- graphify.js
- TapeCatalogueHost
- PilotGroupMemberSetPropertyTests
- 7 New Zealand Electric Classes
- LadderFlights
- CompetitionReplaceTaskRoundPropertyTests
- Working the board
- Generate binary logs
- C.10 NUMBER OF MODELS ELIGIBLE FOR ENTRY
- C.15.6 Classification
- 5.5.11.1 General Rules
- Story stub - F5K NATs 2025 (NZ master comp 148) parity and parallel run
- Entries/TestDoubles.cs
- seed
- GliderScore fixture corpus index
- seedPairing
- Story stub - 2020 NATS ALES 200 (NZ master comp 46) parity and parallel run
- .AppendAsync
- EventLogNames
- SeedF3J
- Story — Smaller items
- .mcp.json
- Soarscore.Application.csproj
- TieBreakDirective
- Competition Rules — Generally Applicable (all contest types)
- CLAUDE.md
- tech-debt.md
- opencode.json
- F5L — RC Electric Thermal Gliders, RES
- TeamContributionState
- .TransformAsync
- .ApplyAsync
- Story — Pair the GliderScore F3K fixtures with the NZ F3K GliderScore seed
- CapturePolicyEventJsonTests
- Soarscore.Application.Queries.People
- ScoringRefusalErrorsSteps
- F3B — RC Multi-Task Gliders
- Story — Unify the parity and parallel-run comparators
- ClassDefinitionValidationPropertyTests
- Story — List a competition's penalties in a read
- 1 Soaring General Rules
- Story — Split the over-long methods and enforce MA0051
- RecordDiscretionaryPenaltyDecideTests
- RC Soaring Competitions — Domain Class Diagram
- Story — Close two F3B seed gaps found by replaying real F3B competitions
- Group
- Story stub - NATS NZ eRES 2024 (NZ master comp 128, F5L) parity and parallel run
- Story — Capture two course times for F3B Speed and score their average
- DivergenceEntry
- Competition.cs
- Story — Let the GliderScore result oracle name which task a dropped score belongs to
- .Every_event_on_the_wire_carries_a_utc_recordedAt
- CreateCompetitionPropertyTests
- Story — Fix the findings of the 2026-11-24 repo audit
- Story stub - 2022 Nats ALES Radian GL06 (NZ master comp 89) parity and parallel run
- SeedingTheClassCatalogueSteps
- ClassDefinitionPublished
- PublishedClassDefinition
- .Roster_marks_withdrawn_competitors_and_refuses_anonymous_callers
- CapturePolicyFoldTests
- ScoringTeamMembership
- PenaltyScope
- FormattingTests
- Mutation
- Corpus.cs
- Round
- NZMAA Flying Rules, Section 5: Soaring — October 2024 Rev 3.0 (extracted source text)
- .Registered
- 5 New Zealand Thermal Class Rules
- 6 New Zealand Slope Soaring Classes
- Story — Count a task-round or competition penalty once per task-round, not once per competition
- .ConfigureProjections
- .ConfigureProjections
- Soarscore.Application.Tests
- F3J.8 LAUNCHING
- Story — Report every validation failure at once, not just the first
- F3 Soaring — Generally Applicable Rules
- Kind
- F5JGliderscoreVariantSeedTests
- F5 Electric Soaring — Generally Applicable Rules
- CreatePilotGroupHandler
- ClassCorpusSeeder.cs
- .Every_mapped_command_and_query_has_a_row_in_the_policy_table
- .Every_endpoint_is_GET_or_POST
- Placement
- .Of
- Soarscore.Application.Tests.Common.CompetitionClasses
- .The_tape_catalogue_is_served_GET_only
- Story stub - Dummies on tasks that have no group size
- MockPersona
- TapeCorpus
- Story stub - F3B NI Round 2 2023 (NZ master comp 118) parity and parallel run
- RoundComposition
- GroupSpotsPropertyTests
- PrescribeDrawJsonTests
- FakeClock
- FakeTransport
- notes
- ClassDefinitionProjectionPropertyTests

## God Nodes (most connected - your core abstractions)
1. `CompetitorId` - 448 edges
2. `ClassDefinition` - 324 edges
3. `CompetitionId` - 316 edges
4. `Soarscore.Domain.PublishedClassDefinition` - 307 edges
5. `Soarscore.Domain.Competitions` - 306 edges
6. `Soarscore.Domain.People` - 255 edges
7. `Competition` - 236 edges
8. `Then` - 221 edges
9. `Result` - 212 edges
10. `Soarscore.SeedData` - 186 edges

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

## Communities (671 total, 13 thin omitted)

### Community 0 - "Soarscore.Domain.PublishedClassDefinition"
Cohesion: 0.03
Nodes (17): Soarscore.Domain.Scoring, Soarscore.Domain.Tests, Soarscore.Domain.Competitions, Soarscore.Application.Tests.Commands.Entries, Soarscore.Domain.People, Soarscore.Domain.Tests.Scoring, Soarscore.Application.Tests.Common.Entries, Soarscore.SeedData (+9 more)

### Community 1 - ".New"
Cohesion: 0.04
Nodes (92): Alice, Bob, EntryOne, EntryTwo, Own, Short, Competitor, DateOnly (+84 more)

### Community 2 - "CompetitionResult"
Cohesion: 0.08
Nodes (32): Candidate, Member, ImmutableDictionary, CompetitionResult, PendingTieBreaks, RoundTotals, HashSet, ImmutableArray (+24 more)

### Community 3 - "PrescribingADrawSteps"
Cohesion: 0.14
Nodes (13): CompetitionId, Given, HttpClient, HttpResponseMessage, IEnumerable, IReadOnlyList, List, Table (+5 more)

### Community 4 - "UndroppableMarkingScoringTests"
Cohesion: 0.12
Nodes (22): BestDropped, PreDrop, Raws, RestartRound, Dimension, DropCount, TieBreak, Kind (+14 more)

### Community 5 - "CapturePolicyPolicyTests"
Cohesion: 0.18
Nodes (13): AuthzOutcome, CancellationToken, ICurrentUser, IServiceProvider, Task, DateTimeOffset, CompetitorLookup, CapturePolicy (+5 more)

### Community 6 - "Soarscore.Domain"
Cohesion: 0.05
Nodes (9): Soarscore.Application.Commands.Competitions, Soarscore.Application.Tests.Common.Competitions, Soarscore.Application.Auth, Soarscore.Application.Common.Entries, Soarscore.Application.Queries.Entries, Soarscore.Domain, Soarscore.Application.Tests.Commands.Competitions, Soarscore.Application.Common.Competitions (+1 more)

### Community 7 - "PilotGroupId"
Cohesion: 0.06
Nodes (34): AfterScenario, IReadOnlyList, PersonId, CreatePilotGroup, CancellationToken, IClock, IEventStore, Task (+26 more)

### Community 8 - "PenaltyListSteps"
Cohesion: 0.11
Nodes (14): CompetitionId, Dictionary, EntryId, GeneratedRegex, Given, HttpResponseMessage, ImmutableArray, List (+6 more)

### Community 9 - ".DrawnCompetitionAsync"
Cohesion: 0.25
Nodes (11): CancellationToken, IClock, IEventStore, Task, AppendReflightGroupHandler, CancellationToken, Fact, List (+3 more)

### Community 10 - "DiscretionaryPenaltiesSteps"
Cohesion: 0.08
Nodes (18): Amount, Effect, JsonDocument, Reason, CompetitionId, Dictionary, EntryId, GeneratedRegex (+10 more)

### Community 11 - ".InterpretAllFlights"
Cohesion: 0.07
Nodes (28): CaptureSlot, Class, PendingFlightDiagnostic, DateTimeOffset, Fact, Flight, Gen, ImmutableArray (+20 more)

### Community 12 - "MultiTaskReplayTests"
Cohesion: 0.09
Nodes (21): Spec, EntryId, Exception, Fact, IEnumerable, InvalidOperationException, IReadOnlyDictionary, IReadOnlyList (+13 more)

### Community 13 - "gs_report.py"
Cohesion: 0.07
Nodes (60): Path, apply_drop_by_round(), apply_drop_by_task(), _assign(), _blank_to_space(), build_oracle(), build_rows(), build_teams_document() (+52 more)

### Community 14 - "UndroppableDropPropertyTests"
Cohesion: 0.15
Nodes (17): Cell, Coverage, Scores, Rounds, DropDimension, ByRound, ByTask, Action (+9 more)

### Community 15 - "Result"
Cohesion: 0.03
Nodes (90): IEquatable, IEventStore, CancellationToken, IClock, IEventStore, PersonId, Task, LinkSignInHandler (+82 more)

### Community 16 - ".EvaluateTerm"
Cohesion: 0.19
Nodes (10): ImmutableArray, IReadOnlyDictionary, FlightInterpreter, Intrinsic, Builder, ImmutableArray, Score, RoundingSupport (+2 more)

### Community 17 - ".Load"
Cohesion: 0.07
Nodes (33): CountedPilots, MemberData, Team, TeamScore, Fact, InlineData, Theory, F3KPokerCaptureTests (+25 more)

### Community 18 - ".Apply"
Cohesion: 0.06
Nodes (41): JsonNode, Competition, Func, DateTimeOffset, Group, Guid, ImmutableArray, IReadOnlyList (+33 more)

### Community 19 - ".New"
Cohesion: 0.14
Nodes (15): TaskRoundState, Annulled, Complete, Drawn, InProgress, Competitors, DateTimeOffset, Fact (+7 more)

### Community 20 - "Soarscore.Application.Queries.Competitions"
Cohesion: 0.10
Nodes (12): Soarscore.Application.Commands.Entries, Soarscore.Acceptance.Tests, Soarscore.Application.Commands.People, Soarscore.Acceptance.Tests.Support, Soarscore.Application.Queries.Competitions, Soarscore.Application.Queries.Scoring, Soarscore.Acceptance.Tests.Support.Gliderscore, Soarscore.Application.Commands.CompetitionClasses (+4 more)

### Community 21 - "MeasuredValue"
Cohesion: 0.07
Nodes (36): Exception, Parameter, AllowedValues, BoundAt, DefaultValue, Description, Kind, Label (+28 more)

### Community 22 - "DiscretionaryPenaltyScoringPropertyTests"
Cohesion: 0.25
Nodes (10): Competition, DateTimeOffset, Fact, Gen, ImmutableArray, InlineData, Penalty, TaskRoundCoordinate (+2 more)

### Community 23 - "When"
Cohesion: 0.08
Nodes (17): ImmutableArray, CompetitionScoreView, When, TieBreakOutcomePlacing, CompetitionId, Dictionary, EntryId, Given (+9 more)

### Community 24 - "CapturingAScoreSteps"
Cohesion: 0.07
Nodes (19): FlightTime, CompetitionId, Competitor, Dictionary, EntryId, Given, Group, HttpClient (+11 more)

### Community 25 - "ExactDivergenceContractTests"
Cohesion: 0.07
Nodes (24): Missing, Fact, InlineData, InvalidOperationException, JsonElement, List, Theory, ExactDivergenceContractTests (+16 more)

### Community 26 - "make_inputs"
Cohesion: 0.10
Nodes (8): by_pilot(), DropTests, FixtureTests, GenerativeTests, make_inputs(), RankingTests, Plain-dict inputs. rows: (pilot, round, normalised) or a dict with any score…, TotalTests

### Community 27 - "EntryId"
Cohesion: 0.06
Nodes (47): IEntryScopedCommand, EntryRef, CancellationToken, IClock, IEventStore, Task, AmendMeasurement, AmendMeasurementHandler (+39 more)

### Community 28 - "PilotGroupSummary"
Cohesion: 0.12
Nodes (18): CancellationToken, IReadOnlyList, Task, FindMyPilotGroups, FindMyPilotGroupsHandler, IReadOnlyList, SuppressMessage, PilotGroupProjection (+10 more)

### Community 29 - "PostgresFixture"
Cohesion: 0.02
Nodes (93): Soarscore.Infrastructure.Competitions, Soarscore.Infrastructure.Tests, Soarscore.Application.Common.CompetitionClasses, Soarscore.Infrastructure.CompetitionClasses, Soarscore.Infrastructure, Soarscore.Application.Queries.CompetitionClasses, Soarscore.Api, Soarscore.Application (+85 more)

### Community 30 - ".Validate"
Cohesion: 0.14
Nodes (5): IReadOnlyList, SingleFlight, Fact, ClassDefinitionValidationTests, ClassDefinitionFixtures

### Community 31 - "ResolvedTask"
Cohesion: 0.08
Nodes (17): ExpectedRawScore, AllFlights, Dictionary, ResolvedTask, ResolvedTiming, Dictionary, Fact, CourseTimeValidityTests (+9 more)

### Community 32 - "PersonSummary"
Cohesion: 0.12
Nodes (21): CancellationToken, IReadOnlyList, Task, FindPeople, FindPeopleHandler, CancellationToken, IReadOnlyList, Task (+13 more)

### Community 33 - "GrainMismatch"
Cohesion: 0.07
Nodes (46): Compared, ConservationRow, DroppedCell, OracleCount, ReFlightNo, IEventStore, StandingsCompared, Competition (+38 more)

### Community 34 - "DrawProtectionPropertyTests"
Cohesion: 0.12
Nodes (17): BigSecond, MaxPairwise, MaxRoundViolations, PairCount, ProtectedPair, DateTimeOffset, Dictionary, Fact (+9 more)

### Community 35 - ".Aggregate"
Cohesion: 0.31
Nodes (5): IReadOnlyDictionary, Dictionary, Fact, ImmutableArray, PhaseAggregatorTests

### Community 36 - ".Of"
Cohesion: 0.10
Nodes (12): Competition, Fact, InlineData, Theory, BindParameterDecideTests, Fact, ImmutableArray, CaptureMeasurementDecideTests (+4 more)

### Community 37 - "extract-mssql.py"
Cohesion: 0.14
Nodes (24): apply_redaction(), assign_names(), build_row_query(), decode_cell(), discover_tables(), encode(), fetch_columns(), main() (+16 more)

### Community 38 - "Then"
Cohesion: 0.09
Nodes (14): UndefinedRequiresRuling, Then, CompetitionId, Dictionary, EntryId, Given, Group, HttpClient (+6 more)

### Community 39 - "ProtectScoringTeamPropertyTests"
Cohesion: 0.09
Nodes (27): Drawn, MultiTeamScenario, ProtectionGroupMemberAdded, TeamRefs, Guid, CompetitorModel, CompetitorNumber, Id (+19 more)

### Community 40 - ".HandleAsync"
Cohesion: 0.15
Nodes (23): First, Second, CancellationToken, IEventStore, Task, GetCompetitionEventLog, GetCompetitionEventLogHandler, Summary (+15 more)

### Community 41 - ".SeedAsync"
Cohesion: 0.13
Nodes (21): IDisposable, TaskCompletionSource, Actor, CancellationToken, DateTimeOffset, ExpectedVersion, FakeEventStore, Guid (+13 more)

### Community 42 - "GliderscoreFixture"
Cohesion: 0.09
Nodes (37): DummyRows, Kept, MakeUpRows, NotSupportedException, SameRoundReflightGroup, SameRoundReflightRows, SlotCapture, GliderscoreFixture (+29 more)

### Community 43 - "FakeEventStore"
Cohesion: 0.07
Nodes (39): CancellationToken, Competition, Entry, Group, IEventStore, ImmutableArray, IReadOnlyDictionary, IReadOnlySet (+31 more)

### Community 44 - "CorpusReplayRegistry"
Cohesion: 0.06
Nodes (47): RegistryComparison, RegistryDocument, RegistryEntry, RegistryLandingInstrument, RegistryMode, RegistryParallelRun, RegistryPenaltyInfraction, RegistryReplay (+39 more)

### Community 45 - "PenaltyDefinition"
Cohesion: 0.11
Nodes (25): PenaltyScope, PenaltyDefinition, Accrual, Effects, ExclusionGroups, MaxDeduction, PermittedScopes, PenaltyEffectSpec (+17 more)

### Community 46 - "TurnaroundWindowPlausibilityPropertyTests"
Cohesion: 0.13
Nodes (12): ScoreTermRefs, ClassDef, ImmutableArray, WindowPlausibility, Bindings, DateTimeOffset, Fact, Func (+4 more)

### Community 47 - ".ForPerson"
Cohesion: 0.15
Nodes (11): Dictionary, Given, HttpResponseMessage, Task, Then, When, LinkSignInView, RolesSteps (+3 more)

### Community 48 - "ScoreTaskRoundHandlerTests"
Cohesion: 0.08
Nodes (46): CancellationToken, Entry, Group, IEventStore, ImmutableDictionary, ImmutableHashSet, IReadOnlyDictionary, IReadOnlyList (+38 more)

### Community 49 - "CaptureMeasurement"
Cohesion: 0.13
Nodes (20): CancellationToken, IClock, IEventStore, Task, CaptureMeasurementHandler, DateTimeOffset, Fact, Task (+12 more)

### Community 50 - "ScoringTeamId"
Cohesion: 0.11
Nodes (20): AddProtectionGroupMember, AssignScoringTeamMembership, CancellationToken, IClock, IEventStore, Task, ClearScoringTeamMembership, ClearScoringTeamMembershipHandler (+12 more)

### Community 51 - "PenaltiesPerAttemptSteps"
Cohesion: 0.08
Nodes (15): CompetitionId, Dictionary, EntryId, GeneratedRegex, Given, Group, HttpClient, HttpResponseMessage (+7 more)

### Community 52 - "ScoreTerm"
Cohesion: 0.07
Nodes (30): ISet, ResolvedTermLists, ImmutableArray, IReadOnlyDictionary, TaskDefinition, FlightScoreView, ResolvedTermLists, ScoreTermView (+22 more)

### Community 53 - "validate.py"
Cohesion: 0.07
Nodes (66): a1_excused_cells(), a1_line(), _as_int(), base_competition(), build_mini_corpus(), cell_label(), check_integrity(), check_oracle_self_consistency() (+58 more)

### Community 54 - "SigningInSteps"
Cohesion: 0.14
Nodes (13): LinkSignInView, PersonIdView, Given, Guid, HttpResponseMessage, PersonId, Task, Then (+5 more)

### Community 55 - "CompetitorId"
Cohesion: 0.03
Nodes (95): FlightPlan, IDomainEvent, IParsable, Guid, IFormatProvider, CompetitorId, GroupId, DateTimeOffset (+87 more)

### Community 56 - ".TryParse"
Cohesion: 0.12
Nodes (16): PersonId, ActorKind, Anonymous, Machine, Person, System, Actor, JsonSerializerOptions (+8 more)

### Community 57 - "DispatcherAuthorizationTests"
Cohesion: 0.10
Nodes (23): Handler, SpyRegisterPersonHandler, CancellationToken, IServiceProvider, Task, AuthorizationPipeline, AuthzOutcome, IAuthorizationPipeline (+15 more)

### Community 58 - ".SeedScoredTeamCompetition"
Cohesion: 0.13
Nodes (22): CancellationToken, IClock, IEventStore, Task, ConfigureTeamClassificationHandler, CancellationToken, IEventStore, ImmutableArray (+14 more)

### Community 59 - "IEntryQuery"
Cohesion: 0.13
Nodes (16): BeforeTestRun, IEntryQuery, AfterTestRun, ApiAsm, HttpClient, IWebHostBuilder, PostgreSqlContainer, SemaphoreSlim (+8 more)

### Community 60 - "MetricDefinition"
Cohesion: 0.05
Nodes (49): ScoreTerm, Predicate, ImmutableArray, AllOf, Children, BestNFlights, Count, RankByMetric (+41 more)

### Community 61 - ".AddPersonAndClassHandlerRegistrations"
Cohesion: 0.07
Nodes (45): IReadOnlyList, Person, PersonId, PersonId, ISelfPersonCommand, PersonRef, CancellationToken, IClock (+37 more)

### Community 62 - ".ResolveTask"
Cohesion: 0.11
Nodes (18): HornCase, LandingTable, Metrics, Competition, TaskResolver, Dictionary, Fact, Func (+10 more)

### Community 63 - ".LoadCurrentAsync"
Cohesion: 0.26
Nodes (10): CancellationToken, Guid, IDocumentOperations, IDocumentSession, IEvent, IReadOnlyList, Task, EntryIndexProjection (+2 more)

### Community 64 - ".AuthorizeAsync"
Cohesion: 0.12
Nodes (19): ICommandPolicy, AuthzOutcome, CancellationToken, ICurrentUser, IServiceProvider, Task, OrganiserPolicy, AuthzOutcome (+11 more)

### Community 65 - "LandingTapeDeclaredScaleSteps"
Cohesion: 0.13
Nodes (13): CompetitionId, Dictionary, EntryId, Given, Group, HttpClient, HttpResponseMessage, ImmutableArray (+5 more)

### Community 66 - "ScoringTeamCommandHandlerTests"
Cohesion: 0.17
Nodes (16): CancellationToken, IClock, IEventStore, Task, AssignScoringTeamMembershipHandler, CancellationToken, IClock, IEventStore (+8 more)

### Community 67 - "PrescribeDrawDecideTests"
Cohesion: 0.18
Nodes (8): PrescribedTaskRound, Competition, DateTimeOffset, Fact, ImmutableArray, IReadOnlyList, List, PrescribeDrawDecideTests

### Community 68 - "ScoringTeamsSteps"
Cohesion: 0.11
Nodes (19): CompetitorFinalScoreView, StandingsSnapshot, CompetitionId, Competitor, Dictionary, EntryId, Given, Group (+11 more)

### Community 69 - "ParallelRunHtmlReport"
Cohesion: 0.10
Nodes (25): CultureInfo, PairRow, StringBuilder, Fact, ParallelRunHtmlReportTests, IReadOnlyList, Run, Seed (+17 more)

### Community 70 - "SECTION A - CIAM INTERNAL REGULATIONS"
Cohesion: 0.05
Nodes (42): A.10.1 Requirements for proposals, A.10.2 Effective date of rule changes, A.10.3 Submission procedure, A.10 SUBMISSION OF PROPOSALS TO THE CIAM, A.11.1 Emergency safety rules, A.11.2 Emergency safety notices, A.11 EMERGENCY SAFETY RULES & NOTICES, A.12 AEROMODELLING FUND (+34 more)

### Community 71 - "TaskRoundCompleted"
Cohesion: 0.11
Nodes (20): minRounds, minTasks, outcomes, RoundOutcome, TaskRoundCompleted, taskRefs, DateTimeOffset, Fact (+12 more)

### Community 72 - "ReflightingForAMissedRoundSteps"
Cohesion: 0.13
Nodes (12): CompetitionId, Dictionary, EntryId, Given, Group, HttpClient, HttpResponseMessage, IReadOnlyList (+4 more)

### Community 73 - "FakeServiceProvider"
Cohesion: 0.23
Nodes (9): IServiceProvider, Type, Dictionary, Type, FakeServiceProvider, Dictionary, FakeServiceProvider, Dictionary (+1 more)

### Community 74 - "CompetitionRosterView"
Cohesion: 0.18
Nodes (16): CancellationToken, IEventStore, ImmutableArray, Task, CompetitionRosterEntry, CompetitionRosterView, GetCompetitionRoster, GetCompetitionRosterHandler (+8 more)

### Community 75 - "ScoringALadderTaskSteps"
Cohesion: 0.14
Nodes (12): CompetitionId, Dictionary, EntryId, GeneratedRegex, Given, HttpClient, ImmutableArray, List (+4 more)

### Community 76 - "Story — Close the pilot-groups test coverage gaps"
Cohesion: 0.07
Nodes (28): Acceptance criteria, Architect verdict, Audit (2026-10-28, /start-story at master 606165c), Before starting, Code-reviewer — FINDINGS (5), none correctness, all in locked files, Contract (2026-10-28), Cross-reference check (house rule 2), Decisions (+20 more)

### Community 77 - "TapeLandingScaleProofTests"
Cohesion: 0.15
Nodes (8): DateTimeOffset, Dictionary, Fact, ImmutableArray, IReadOnlyList, LandingTable, TapeLandingScaleProofTests, F3JDefinition

### Community 78 - ".Fixture"
Cohesion: 0.10
Nodes (44): ActualResult, Dictionary, Fact, InlineData, InvalidOperationException, IReadOnlyList, List, Theory (+36 more)

### Community 79 - ".UndrawnF3J"
Cohesion: 0.14
Nodes (7): Competitors, DateTimeOffset, Fact, ImmutableArray, InlineData, Theory, TeamsDecideTests

### Community 80 - "AuthAcceptanceFixture"
Cohesion: 0.10
Nodes (21): HttpContent, Fact, HttpResponseMessage, Task, LinkSignInEmptyBodyTests, LinkSignInView, AfterTestRun, ApiAsm (+13 more)

### Community 81 - "FakePeopleQuery"
Cohesion: 0.13
Nodes (29): IReadOnlyList, AuthBootstrap, CancellationToken, Task, IUserInfoProvider, UserInfoLookupException, UserInfoResult, LinkSignIn (+21 more)

### Community 82 - "OpenFlight"
Cohesion: 0.16
Nodes (18): CancellationToken, IClock, IEventStore, Task, OpenFlightHandler, DateTimeOffset, Fact, FakeEventStore (+10 more)

### Community 83 - "Competition"
Cohesion: 0.03
Nodes (74): Phase, Competitor, Builder, DateOnly, DateTimeOffset, Defect, IEnumerable, ImmutableArray (+66 more)

### Community 84 - "test_gsclient.py"
Cohesion: 0.10
Nodes (36): _action_candidates(), _audit_plans(), check_common_audit_fields(), exact_sleep_factory(), execute_op(), FakeClock, FakeTransport, granular_sleep_factory() (+28 more)

### Community 85 - ".Penalty"
Cohesion: 0.11
Nodes (18): Refs, Fact, ImmutableArray, InlineData, Theory, UndroppableInfractionAdoptionTests, Competition, DateTimeOffset (+10 more)

### Community 86 - "FakeCurrentUser"
Cohesion: 0.22
Nodes (16): AuthzOutcome, CancellationToken, ICurrentUser, IServiceProvider, Task, ContactDetailsPolicy, Fact, FakeServiceProvider (+8 more)

### Community 87 - "ProtectScoringTeamSteps"
Cohesion: 0.13
Nodes (12): Press, CompetitionId, Dictionary, Given, HttpClient, HttpResponseMessage, IReadOnlyList, List (+4 more)

### Community 88 - "EventLogStreamView"
Cohesion: 0.12
Nodes (20): CancellationToken, IEventStore, Task, GetClassDefinitionEventLog, GetClassDefinitionEventLogHandler, DateTimeOffset, Guid, ImmutableArray (+12 more)

### Community 89 - ".Seed"
Cohesion: 0.20
Nodes (9): Competition, DateTimeOffset, Dictionary, Entry, Fact, FakeEventStore, Id, ImmutableArray (+1 more)

### Community 90 - "FakeEntryQuery"
Cohesion: 0.07
Nodes (51): CancellationToken, IClock, IEventStore, Task, CancellationToken, Competition, IReadOnlyList, Task (+43 more)

### Community 91 - "test_triage.py"
Cohesion: 0.09
Nodes (30): assignments_of(), _convertible_record_sets(), _expected_assignment(), make_record(), composite, given, parametrize, settings (+22 more)

### Community 92 - "AcceptingTheDrawSteps"
Cohesion: 0.13
Nodes (10): CompetitionId, EntryId, Given, HttpClient, HttpResponseMessage, IReadOnlyList, List, Task (+2 more)

### Community 93 - ".ApplyAggregatePenalties"
Cohesion: 0.15
Nodes (10): ClassifyResult, Labels, PenaltyApplication, Deduction, Fact, Gen, ImmutableArray, ImmutableDictionary (+2 more)

### Community 94 - "TaskDefinition"
Cohesion: 0.03
Nodes (66): TaskDefinition, Flights, FlightValidWhen, FloorAtZero, Group, Metrics, Name, Normalise (+58 more)

### Community 95 - "FileMetrics"
Cohesion: 0.12
Nodes (11): Soarscore.CodeMetrics, GlobalStatementSyntax, SyntaxKind, SyntaxNode, HashSet, IEnumerable, IReadOnlyList, FileMetrics (+3 more)

### Community 96 - ".SeedCompetition"
Cohesion: 0.13
Nodes (26): DrawMatrixStats, CancellationToken, IEventStore, ImmutableArray, Task, Competition, Dictionary, ImmutableArray (+18 more)

### Community 97 - ".CompetitionAdopting"
Cohesion: 0.15
Nodes (4): Fact, InlineData, Theory, PhaseDrawnDecideTests

### Community 98 - ".CheckLimits"
Cohesion: 0.15
Nodes (9): IReadOnlyList, JsonSerializerOptions, List, ClassDefinitionIngestion, ClassDefinitionIngestionFixtures, Fact, ClassDefinitionIngestionPropertyTests, Fact (+1 more)

### Community 99 - ".AddSoarscoreInfrastructure"
Cohesion: 0.10
Nodes (18): IServiceCollection, DateTimeOffset, IClock, UtcNow, CancellationToken, IDocumentSessionFactory, IReadOnlyList, Task (+10 more)

### Community 100 - "corpus.py"
Cohesion: 0.12
Nodes (37): build_mini_tree(), drawn_rounds(), fail(), generated_texts(), load_json(), main(), measure_fixture(), measure_pair_ledger() (+29 more)

### Community 101 - "test_fetch_comp.py"
Cohesion: 0.18
Nodes (35): boolean_token_csv_bytes(), check_urls(), csv_member_name(), duration_csv_bytes(), fetch(), fixture_csv_bytes(), make_client(), make_zip_bytes() (+27 more)

### Community 102 - "LadderFlightSelectionPropertyTests"
Cohesion: 0.19
Nodes (10): Choice, Delta, LadderCase, Dictionary, Fact, Gen, ImmutableArray, IReadOnlyList (+2 more)

### Community 103 - "TapeDefinition"
Cohesion: 0.07
Nodes (28): ImmutableArray, SeedTapeMeasure, Definition, Marks, ImmutableArray, SeedTapeNzAlesM10M, Definition, Marks (+20 more)

### Community 104 - ".SeedWired"
Cohesion: 0.21
Nodes (16): CancellationToken, IEventStore, ImmutableArray, Task, GetTeamRosters, GetTeamRostersHandler, ProtectionGroupRosterView, ScoringTeamMemberView (+8 more)

### Community 105 - ".SeedCompetition"
Cohesion: 0.22
Nodes (11): DateTimeOffset, Fact, FakeEventStore, Guid, InlineData, List, People, Store (+3 more)

### Community 106 - "PublishClassDefinition"
Cohesion: 0.07
Nodes (55): Hash, SystemCurrentUser, Actor, Email, EmailVerified, IsAuthenticated, Name, PersonId (+47 more)

### Community 107 - "CatalogueDrawPropertyTests"
Cohesion: 0.14
Nodes (12): MinPerGroupByRound, Selection, TaskCount, DateTimeOffset, Dictionary, Fact, Gen, IEnumerable (+4 more)

### Community 108 - ".SeedPerson"
Cohesion: 0.14
Nodes (23): CancellationToken, IClock, IEventStore, PersonId, Task, GrantRole, GrantRoleHandler, CancellationToken (+15 more)

### Community 109 - "TeamClassificationEngineTests"
Cohesion: 0.33
Nodes (6): TeamClassificationConfiguration, Enabled, Method, Fact, Result, TeamClassificationEngineTests

### Community 110 - "ClosingACompetitionSteps"
Cohesion: 0.14
Nodes (12): CompetitionId, Dictionary, EntryId, Given, Group, HttpClient, HttpResponseMessage, List (+4 more)

### Community 111 - "SystemClock"
Cohesion: 0.07
Nodes (49): CancellationToken, IClock, IEventStore, Task, RegisterCompetitorHandler, CancellationToken, IClock, IEventStore (+41 more)

### Community 112 - "F5JChristchurchTapeReadingExamplesTests"
Cohesion: 0.16
Nodes (17): FlownReading, Readings, CompetitionId, Competitor, EntryId, Fact, Group, HttpClient (+9 more)

### Community 113 - "Story — Protect a scoring team in the draw (engine composite)"
Cohesion: 0.06
Nodes (33): Acceptance, Advisory shape (the generalised carrier), Before starting, Citations that moved because this story changed the files, Corrections / additions from this re-verification (2026-10-20), Cross-reference (house rule 2), Decisions inherited from the UI story (settled with the owner, 2026-10-20), Delivery notes (2026-10-20) (+25 more)

### Community 114 - "test_csvparse.py"
Cohesion: 0.10
Nodes (22): assert_record_typed_equal(), _corrupted_documents(), default_line(), document(), _download_records(), composite, given, parametrize (+14 more)

### Community 115 - "FinaliseDecideTests"
Cohesion: 0.15
Nodes (7): DateTimeOffset, Fact, ImmutableArray, InlineData, Theory, FinaliseDecideTests, OneTeamResult

### Community 116 - "RankingEngineOutcomePropertyTests"
Cohesion: 0.16
Nodes (20): Cut, OrderKey, Policy, Entry, ImmutableDictionary, ResolvedTieBreakOutcome, Strict, Cells (+12 more)

### Community 117 - "RecordingAGliderscoreFixtureSteps"
Cohesion: 0.13
Nodes (17): EnteredRow, CompetitionId, Dictionary, EntryId, GeneratedRegex, Given, GroupNo, HashSet (+9 more)

### Community 118 - "Plan — Capturing a score: the Entry write path and `entry_index`"
Cohesion: 0.06
Nodes (32): Acceptance, Context, Dependency order, Finding 1 — `entry_index` cannot be built from the Entry events as they stand · **fixed here**, Finding 2 — `TimeWindow.End` cannot be stated under `UntilAllFlightsComplete` · **fixed here**, Finding 3 — `OpenFlight` must not gate on the working-time window · **scope removal**, Finding 4 — capture-time rounding · **decided: apply it**, Four findings that shape the scope (+24 more)

### Community 119 - "Work items"
Cohesion: 0.06
Nodes (32): As built (2026-08-28), Before starting, D1 — Replay mechanics per fixture, D2 — Divergence citation register (new token N1), D3 — F5J class-definition authoring spec (comps 45, 135, 121), D4 — F3K class-definition authoring spec (comps 17, 54), D5 — ReplayDriver / ReplaySteps widening (WI-1, exhaustive; shared files), D6 — The G4 comparator-property step (new Then, shared file, WI-1) (+24 more)

### Community 120 - "Plan — Scoring: de-orphaning the scoring engine"
Cohesion: 0.06
Nodes (32): Acceptance, Context, Dependency order, Finding 1 — `ScoreCompetition` is a shell, not a mis-typed method, Finding 2 — amendment resolution exists nowhere in the tree, Finding 3 — the engine speaks `string`, the domain speaks typed ids, Finding 4 — `RecordedPenalty` and `Penalty` do not have the same shape, Finding 5 — nothing ever marks a task-round `Complete`, so the leaderboard must derive its own field (+24 more)

### Community 121 - ".BuildDrawnCompetition"
Cohesion: 0.23
Nodes (9): Competitors, DateTimeOffset, Fact, ImmutableArray, InlineData, ReflightRuling, TaskRoundCoordinate, Theory (+1 more)

### Community 122 - ".SeedCompetitionWithProtectedPair"
Cohesion: 0.14
Nodes (20): CancellationToken, Competition, IEventStore, ImmutableArray, Task, DrawProtectionDiagnosticsView, DrawProtectionViolationView, GetDrawProtectionDiagnostics (+12 more)

### Community 123 - ".Rank"
Cohesion: 0.29
Nodes (5): ImmutableArray, TieBreakContext, Display, Fact, RankingEngineTests

### Community 124 - ".New"
Cohesion: 0.16
Nodes (6): ProtectionGroupDefined, Fact, ProtectScoringTeamDecideTests, DateTimeOffset, Fact, TeamsEventJsonTests

### Community 125 - "RC Soaring Competitions — Key Concepts"
Cohesion: 0.06
Nodes (33): Assumed Value, Capture policy, Competition, Competition Class, Competitor, Contribution Eligibility, Draw, Dummy (+25 more)

### Community 126 - "NumberOrParam"
Cohesion: 0.04
Nodes (48): Bands, JsonConverter, Rows, JsonSerializerOptions, ClassDefinitionHashing, JsonSerializerOptions, Utf8JsonReader, Utf8JsonWriter (+40 more)

### Community 127 - "Enumerations.cs"
Cohesion: 0.07
Nodes (27): CapScope, PerFlight, PerTask, CompositionKind, ChooseFromCatalogue, FixedSequence, FinalRankingKind, LastPhaseReplaces (+19 more)

### Community 128 - "AmendMeasurementDecideTests"
Cohesion: 0.14
Nodes (13): AmendmentFact, MeasurementDigest, DateTimeOffset, Fact, Gen, ImmutableArray, IReadOnlyList, AmendMeasurementDecideTests (+5 more)

### Community 129 - ".Normalise"
Cohesion: 0.07
Nodes (31): CarrierFlight, CarrierRow, KeyValuePair, NormalisationDirection, HigherIsBetter, LowerIsBetter, RoundingMode, Ceiling (+23 more)

### Community 130 - "mine_catalogue.py"
Cohesion: 0.08
Nodes (34): HTMLParser, build_range_postback(), collect_comps(), extract_form_fields(), fetch_catalogue(), find_range_select(), _FormScanner, is_comp_id_value() (+26 more)

### Community 131 - "BindParameterHandler"
Cohesion: 0.20
Nodes (14): CancellationToken, IClock, IEventStore, Task, BindParameterHandler, AdoptedRules, DateTimeOffset, Fact (+6 more)

### Community 132 - "EntryCapturePropertyTests"
Cohesion: 0.06
Nodes (35): actual, DecideActual, DecideFlightModel, DecideModel, FlagValue, MetricIndex, model, NumericValue (+27 more)

### Community 133 - "Story — Event-actor attribution (who is on the immutable event log)"
Cohesion: 0.06
Nodes (30): Acceptance criteria (whole story), Appendix A — production `AppendAsync` sites to stamp (WI-3), Appendix B — read call sites to adapt (WI-4), Appendix C — house-rule-2 cross-references checked (2026-10-19), Before starting, Completion note (2026-10-19), Decision (settled 2026-10-19, owner-confirmed), Design (implementation-grade) (+22 more)

### Community 134 - ".Select"
Cohesion: 0.17
Nodes (9): CountsFor, IReadOnlyList, Result, Score, ReflightSelector, Fact, InlineData, Theory (+1 more)

### Community 135 - "DropPolicy"
Cohesion: 0.18
Nodes (18): DropPolicy, ApplyWhenResultsAtLeast, ApplyWhenRoundsCompletedAtLeast, UndroppableInfractions, RoundData, TaskRoundData, TaskRoundState, Annulled (+10 more)

### Community 136 - "AssigningSpotsSteps"
Cohesion: 0.14
Nodes (14): Spots, EntryId, HttpClient, HttpResponseMessage, IReadOnlyList, List, Task, AssigningSpotsSteps (+6 more)

### Community 137 - "TaskRoundCoordinate"
Cohesion: 0.17
Nodes (9): TaskRoundCoordinate, Competitor, DateTimeOffset, Fact, Gen, ImmutableArray, Penalty, PenaltyScope (+1 more)

### Community 138 - "Story — Close the authentication and authorisation test coverage gaps"
Cohesion: 0.07
Nodes (29): Acceptance Criteria, Architect verdict, As-built (2026-10-28, green commit 80ee5f1 + review fixes), Audit (2026-10-28), Before starting (updated), Code review gate — findings and dispositions, Contract (2026-10-28), Cross-checks (house-keeping rule 2) (+21 more)

### Community 139 - ".DrawnCompetitionAsync"
Cohesion: 0.23
Nodes (12): CancellationToken, IClock, IEventStore, Task, RecordTieBreakOutcomeHandler, CancellationToken, Competition, Fact (+4 more)

### Community 140 - "PersonRegistered"
Cohesion: 0.05
Nodes (43): PeopleProjection, DateTimeOffset, Defect, ImmutableArray, ImmutableHashSet, Result, SuppressMessage, ClubAffiliation (+35 more)

### Community 141 - "CompetitionView"
Cohesion: 0.12
Nodes (16): Competition, ImmutableArray, CompetitionView, CompetitionId, Dictionary, EntryId, Given, Group (+8 more)

### Community 142 - "FakeEventStore"
Cohesion: 0.28
Nodes (11): DateTimeOffset, Fact, FakeEventStore, Store, Task, ProtectScoringTeamCommandHandlerTests, Guid, IReadOnlyDictionary (+3 more)

### Community 143 - "Story — Generate GliderScore Overall Results oracles from a transpiled GS report, and fix the oracle's missing drop-worst"
Cohesion: 0.13
Nodes (14): Acceptance criteria, Before starting, Closing notes (developer green step, 2026-11-20), Corrections to completed stories (not edited there), Decisions (owner, 2026-11-20), Story — Generate GliderScore Overall Results oracles from a transpiled GS report, and fix the oracle's missing drop-worst, Test plan, The rule the proxy follows (`dtCompResults_ApplyDropScores` and its callers) (+6 more)

### Community 144 - "ClassAgnosticismTests"
Cohesion: 0.24
Nodes (6): Fact, GeneratedRegex, IEnumerable, List, Regex, ClassAgnosticismTests

### Community 145 - "MultiTaskDrawPropertyTests"
Cohesion: 0.17
Nodes (11): Groupings, MinPerGroup, DateTimeOffset, Dictionary, Fact, Field, Gen, IEnumerable (+3 more)

### Community 146 - "CompetitionSummary"
Cohesion: 0.19
Nodes (17): PersonRef, ICompetitionScopedCommand, CompetitionRef, DateOnly, CompetitionSummary, CancellationToken, DateOnly, IReadOnlyList (+9 more)

### Community 147 - "GetTaskRoundEntriesPropertyTests"
Cohesion: 0.04
Nodes (66): BuiltEntry, GenAmendment, GenEntry, GenFlight, GenMeasurement, IsNz, Noise, PlacedEntry (+58 more)

### Community 148 - "RecordCompetitionPenalty"
Cohesion: 0.19
Nodes (16): CancellationToken, IEventStore, Task, RecordCompetitionPenalty, RecordCompetitionPenaltyHandler, CancellationToken, DateTimeOffset, ExpectedVersion (+8 more)

### Community 149 - "DrawPhase"
Cohesion: 0.07
Nodes (49): IClassFixture, Round2GroupRef, CancellationToken, IClock, IEventStore, Task, DrawPhaseHandler, CancellationToken (+41 more)

### Community 150 - ".BuildDrawnCompetition"
Cohesion: 0.21
Nodes (11): TieBreakFlyoff, Competitors, DateTimeOffset, Fact, ImmutableArray, InlineData, Theory, TieBreakOutcome (+3 more)

### Community 151 - "00-general-rules.md"
Cohesion: 0.11
Nodes (16): 1. Pilot assignment to groups (the draw), 2. Data the timer / helper collects, 3. Group score (`F3K.9.1`), 4. Round score, 5. Final classification (`F3K.10`), 6. Re-flights (`F3K.9.6`, `F3K.4.2`, `F3K.2.4`), F3K — RC Hand-Launch Gliders, Penalty schedule (+8 more)

### Community 152 - "B.4 DEFINITIONS OF EXPRESSIONS"
Cohesion: 0.07
Nodes (28): B.4.10 Hand launching, B.4.11 Helicopter, B.4.12 Hot-air balloon, B.4.13 Jet reaction motor, B.4.14 Landing, B.4.15 Loading, B.4.16 Motor glider, B.4.17 Multi-rotor (+20 more)

### Community 153 - ".GeneratedPair"
Cohesion: 0.29
Nodes (6): Tape, Rows, Fact, ImmutableArray, IReadOnlyList, TapeCompositionPropertyTests

### Community 154 - "FakeClock"
Cohesion: 0.14
Nodes (24): CancellationToken, IClock, IEventStore, Task, AddProtectionGroupMemberHandler, CancellationToken, IClock, IEventStore (+16 more)

### Community 155 - "test_mine_catalogue.py"
Cohesion: 0.12
Nodes (22): build_page(), _documented_row(), fake_sleep(), FakeClock, FakeTransport, make_harness(), option(), _picker_scenarios() (+14 more)

### Community 156 - "Scoring Service Build Plan"
Cohesion: 0.07
Nodes (26): Dependency Graph, Design Rules Every Agent Must Uphold, File Layout, Issue Tracking, Open Issues, Overview, Parallelism Summary, Scoring Service Build Plan (+18 more)

### Community 157 - ".BuildDrawnCompetition"
Cohesion: 0.19
Nodes (9): Competitors, DateTimeOffset, Fact, IEnumerable, ImmutableArray, InlineData, IReadOnlyList, Theory (+1 more)

### Community 158 - "EntryModelBasedFoldTests"
Cohesion: 0.06
Nodes (36): CompetitorModel, Actual, Model, FlightModel, MeasurementModel, Fact, Gen, GenOperation (+28 more)

### Community 159 - ".LoadAsync"
Cohesion: 0.22
Nodes (10): CancellationToken, Task, TapeCatalogueLoader, DirectoryNotFoundException, Fact, InlineData, InvalidOperationException, Task (+2 more)

### Community 160 - "MinEnforcement"
Cohesion: 0.16
Nodes (13): ResolvedSchedule, Builder, Group, ImmutableArray, IReadOnlyList, List, Result, Round (+5 more)

### Community 161 - "Story — Operational tie-break resolution: record the outcome, re-rank"
Cohesion: 0.08
Nodes (25): Command — `src/Soarscore.Application/Commands/Competitions/RecordTieBreakOutcome.cs` (new), Decisions, Design, Engine — `src/Soarscore.Domain/Scoring/RankingEngine.cs`, Event — `src/Soarscore.Domain/Competitions/CompetitionEvents.cs`, Fold + decide — `src/Soarscore.Domain/Competitions/Competition.cs`, Invariant O — the property, named here per CLAUDE.md (goes verbatim into the, Out of scope (+17 more)

### Community 162 - "Work items"
Cohesion: 0.08
Nodes (25): 1. `TaskRoundState.InProgress` stays unreachable — but `TaskRoundReopened` is added, 2. Finalisation is competition-scope only this thread, Before starting — done, Out of scope — deliberately, Plan — Task-round lifecycle: `TaskRoundCompleted` / `TaskRoundReopened` / `TaskRoundAnnulled` / `Finalised`, Risks, The governing principle: the system does not order score capture, Three decisions taken up front (+17 more)

### Community 163 - "AuthSettings"
Cohesion: 0.17
Nodes (14): IConfiguration, IReadOnlyList, List, AuthMode, Mock, None, Oidc, AuthSettings (+6 more)

### Community 164 - "ClassDefinitionSummary"
Cohesion: 0.15
Nodes (17): DateTimeOffset, Guid, ClassDefinitionSummary, CancellationToken, IReadOnlyList, Task, FindClassDefinitions, FindClassDefinitionsHandler (+9 more)

### Community 165 - "ReadingScale"
Cohesion: 0.13
Nodes (9): ReadingScale, Marks, OffScaleReading, ReadingSet, Unit, ScaleMark, Competition, InvalidOperationException (+1 more)

### Community 166 - "ReadingATaskRoundsEntriesSteps"
Cohesion: 0.16
Nodes (11): CompetitionId, Dictionary, EntryId, HttpClient, HttpResponseMessage, JsonElement, List, PersonId (+3 more)

### Community 167 - "PerTaskGroupSizesDecideTests"
Cohesion: 0.20
Nodes (8): C, DateTimeOffset, Fact, Field, Gen, ImmutableArray, Rounds, PerTaskGroupSizesDecideTests

### Community 168 - "LADR-0001 — Event store: PostgreSQL + Marten"
Cohesion: 0.08
Nodes (24): 1. Why Marten, 2. What we use, and what we deliberately do not, 3. Read models — the complete inventory, 4. Constraints that keep a SQLite adapter possible, 5. What a swap would actually cost, 6. When to revisit, 7. Not decided here, 8. Amendment, 2026-08-16 — the swap cost in §5 is wrong (+16 more)

### Community 169 - ".SeedAsync"
Cohesion: 0.19
Nodes (13): EventStore, CancellationToken, IDispatcher, Task, DirectoryNotFoundException, Dispatcher, Fact, FakeEventStore (+5 more)

### Community 170 - "CapturePolicyState"
Cohesion: 0.10
Nodes (20): IDictionary, HttpResponseMessage, List, Task, Then, When, TaskRoundEntriesAccessSteps, CompetitionId (+12 more)

### Community 171 - "Plan — Catalogue-choice draws: the CD picks each round's task"
Cohesion: 0.08
Nodes (24): Acceptance, Appendix A — the deferred follow-on: per-round parameter bindings, Context, Dependency order, Governing documents, Out of scope (deliberately), Phase A — Domain, Phase B — Application (+16 more)

### Community 172 - "DocumentCompetitionsQuery"
Cohesion: 0.33
Nodes (6): CancellationToken, DateOnly, IDocumentSessionFactory, IReadOnlyList, Task, DocumentCompetitionsQuery

### Community 173 - "WithdrawCompetitorHandler"
Cohesion: 0.23
Nodes (11): CancellationToken, IClock, IEventStore, Task, WithdrawCompetitorHandler, DateTimeOffset, Fact, FakeEventStore (+3 more)

### Community 174 - "SignInUser"
Cohesion: 0.16
Nodes (18): Actor, CancellationToken, Fact, Guid, IReadOnlyList, PersonId, Task, FirstAppendsViolateStore (+10 more)

### Community 175 - "NzF3KGliderscoreSeedPropertyTests"
Cohesion: 0.07
Nodes (26): Differs, FlightIn, Flights, GsCode, Launches, Literal, Mapped, Tenths (+18 more)

### Community 176 - ".Compare"
Cohesion: 0.24
Nodes (8): Dictionary, Fact, IEnumerable, InlineData, IReadOnlyList, List, Theory, SnapshotResultParityTests

### Community 177 - "GliderScore fixture extraction"
Cohesion: 0.08
Nodes (24): Adding a fixture, Deterministic row order, Differential gate result, GliderScore fixture extraction, How the corpus is consumed, Limitations, NZ master caveat and tolerant mode, Offline-only rule (+16 more)

### Community 178 - ".New"
Cohesion: 0.10
Nodes (29): CancellationToken, IEventStore, IReadOnlyList, PersonId, Task, GetPilotGroup, GetPilotGroupHandler, PilotGroupMemberView (+21 more)

### Community 179 - "Design decisions (settled here, cited from code)"
Cohesion: 0.08
Nodes (23): Before starting — resolved at scoping (2026-08-30), Cross-references checked (housekeeping rule 2), D-A1 — Aggregate-scoped Zero* acts at the task-round stage, through the existing raw-stage engine path, D-A2 — Anchoring: the Zero* record must name the task-round it zeroes, D-A3 — A Zero* record with no `TaskRound` coordinate cannot be anchored: refused at record time, refused loudly at score time, D-A4 — Mixed-effect definitions act in both stages; that is the rule, not a double-count, D-B1 — `ApplyRawPenalties` surfaces a Disqualify flag; the raw stage's return type grows, D-B2 — The flag is flag-only: no score change, OR-accumulated through the walk (+15 more)

### Community 180 - "Plan — Pilot Groups (organiser-scoped pilot subsets)"
Cohesion: 0.08
Nodes (23): Context, Dependency order, Gate G0 — Glossary approval for `Pilot Group` (no code), Gate G0′ — Read-model siting decision (no code), Governing documents, Invariants this thread is really about, Out of scope (deliberately), Phase A — Domain (+15 more)

### Community 181 - "Design decisions — settled here, do not relitigate"
Cohesion: 0.08
Nodes (23): As-built (2026-08-29), Before starting, D1 — Exact semantics of the exposed value, D2 — Placement: parallel map on `GroupResult`, not a second field on `TaskResult`, D3 — Population rules inside `NormalisationEngine.Normalise` (both branches), D4 — Fail-loud view mapping, D5 — API surface changes none, D6 — Harness grain-1 flips to HTTP where the authored class permits it (+15 more)

### Community 182 - "Work items"
Cohesion: 0.08
Nodes (23): Before starting — done, Decisions settled before planning (user, 2026-08-21), Findings from reading the tree, Out of scope — deliberately, Plan, Planner's calls — flag for veto when this plan is reviewed, Risks, Story — Reflights: `ReflightGroupAppended` (+15 more)

### Community 183 - "ProtectionGroupId"
Cohesion: 0.08
Nodes (30): ScoringTeamDefined, ScoringTeamMembershipAssigned, Guid, ImmutableArray, ProtectionGroup, Id, Name, ScoringTeamRef (+22 more)

### Community 184 - ".DrawnCompetitionAsync"
Cohesion: 0.25
Nodes (11): CancellationToken, IClock, IEventStore, Task, RecordReflightRulingHandler, CancellationToken, Fact, List (+3 more)

### Community 185 - "Penalty"
Cohesion: 0.08
Nodes (33): At, EntryStream, Penalties, Recorder, CompetitionPenaltyView, Version, Penalty, By (+25 more)

### Community 186 - "Story — Keep a motor-restart zero out of the F5J drop-worst"
Cohesion: 0.20
Nodes (9): Acceptance criteria, Before starting, Before starting (re-verify, rule 8), Decisions (owner, 2026-11-20), Story — Keep a motor-restart zero out of the F5J drop-worst, Test plan, What, Why it matters (+1 more)

### Community 187 - "NormalisedTermBreakdownSteps"
Cohesion: 0.20
Nodes (8): CompetitionId, EntryId, Given, HttpClient, List, Task, NormalisedTermBreakdownSteps, Client

### Community 188 - "F3B.1 GENERAL RULES"
Cohesion: 0.08
Nodes (23): F3B.1.10 Safety Rules, F3B.1.11 Weather Conditions / Interruptions, F3B.1.1 Definition of a Radio-Controlled Glider, F3B.1.2 Prefabrication of F3B Model Aircraft, F3B.1.3 Characteristics of Radio-Controlled Gliders F3B, F3B.1.4 Competitors and Helpers, F3B.1.5 Definition of an Attempt, F3B.1.6 Definition of the Official Flight (+15 more)

### Community 189 - "Work items"
Cohesion: 0.09
Nodes (22): Authentication & authorisation, Before starting, Cross-checks (house-keeping rule 2), Design decisions (D1–D12), Glossary-and-diagram-amendments (proposed text for WI-1 approval), Per-command policy table, Plan, Shape of the change (+14 more)

### Community 190 - "Plan — The CD's choices: `BindParameter`"
Cohesion: 0.09
Nodes (22): Acceptance, Context, Dependency order, Finding 1 — `ParameterBindingPoint.PerRound` is unrepresentable · **deferred**, Finding 2 — `Parameter.DefaultValue` is inert · **fixed here, see WI-2**, Governing documents, Out of scope (deliberately), Phase A — Domain (+14 more)

### Community 191 - "Work items"
Cohesion: 0.09
Nodes (22): As built (2026-08-26), Before starting — all discharged, Decisions settled during planning (2026-08-26), Execution plan, Known traps (pre-answered by planning — verified against the tree), Out of scope (deferrals restated), Pipeline shape (one feature per fixture, shared machinery), Plan (+14 more)

### Community 192 - "Design decisions — settled here, do not relitigate"
Cohesion: 0.09
Nodes (22): Before starting, D1 — The composition formula and its row condition, D2 — Which flights: all of the entry's, guarded to be equivalent to the selection, D3 — Term source: the resolved task, per round, D4 — Metrics construction: decode, plus the intrinsic — do not call Interpret, D5 — The classification split dissolves; the mirror survives, re-anchored, D6 — Transitional parity gate, then delete (the prior story's proven pattern), D7 — Nothing outside `tests/` + `kanban/` (+14 more)

### Community 193 - "Context"
Cohesion: 0.09
Nodes (22): A model gap this plan closes before WI-1, not silently, Context, Dependency order, Governing documents, Out of scope (deliberately), Phase A — Domain, Phase B — Application, Phase C — Api and verification (+14 more)

### Community 194 - "reflight-aggregate-destination.md"
Cohesion: 0.09
Nodes (22): As built (2026-08-28), Before starting — all settled, Decisions settled during planning (owner, 2026-08-28 — do not relitigate), Dispatch model, Doc amendments (approved 2026-08-28 — apply verbatim in WI-5), Execution plan, Known traps (pre-answered), Out of scope — deliberately (+14 more)

### Community 195 - "Story - The landing tape as a declared reading scale"
Cohesion: 0.09
Nodes (22): Code anchors (re-verify before implementation), Cross-story contract, Field evidence for decision 8 (2026-09-10, from the f3j-international parallel run), Implementation boundaries, Jerilderie evidence retained from the first plan, New domain concept - approved in principle, wording for review, Owner decisions (2026-09-08, superseding the earlier set), Owner follow-ups (2026-09-09, on branch `docs/tape-reading-scale-wording`) (+14 more)

### Community 196 - "ScoringService"
Cohesion: 0.05
Nodes (53): Destination, EmittedCell, PhaseWalk, RunningTotals, Competition, Role, RoundTotal, Competition (+45 more)

### Community 197 - "TurnaroundWindowWarningsSteps"
Cohesion: 0.15
Nodes (12): CompetitionId, Dictionary, EntryId, Given, Group, HttpClient, List, Round (+4 more)

### Community 198 - "TapeView"
Cohesion: 0.17
Nodes (17): CancellationToken, IReadOnlyList, Task, FindTapes, FindTapesHandler, CancellationToken, Task, GetTape (+9 more)

### Community 199 - ".PostAsync"
Cohesion: 0.14
Nodes (8): CompetitionId, EntryId, Given, Task, CapturePolicySteps, Pete, LinkSignInView, Guid

### Community 200 - "Build Performance Baseline & Optimization"
Cohesion: 0.09
Nodes (22): Benefits, Binary Log for All Investigations, Build Performance Baseline & Optimization, Enabling Deterministic Builds, Enabling Graph Build, Identifying Parallelism Bottlenecks, MaxCpuCount, Optimization Decision Tree (+14 more)

### Community 201 - ".Compose"
Cohesion: 0.22
Nodes (5): Lookup, Fact, IReadOnlyList, TapeCompositionTests, Unit

### Community 202 - "PersonRole"
Cohesion: 0.06
Nodes (43): IReadOnlyList, PersonId, AnonymousCurrentUser, Actor, Email, EmailVerified, IsAuthenticated, Name (+35 more)

### Community 203 - "Work items"
Cohesion: 0.09
Nodes (21): Before starting — done, Decisions settled before planning (user, 2026-08-24), Findings from reading the tree, Out of scope — deliberately, Plan, Planner's calls — flag for veto when this plan is reviewed, Property-based invariants (named now, per CLAUDE.md), Reflight-scoring rulings (+13 more)

### Community 204 - "Story — F3F penalty deductions can exceed the F3F.1.10 cap of 1000"
Cohesion: 0.09
Nodes (21): Acceptance criteria, Architect audit, Audit (2026-10-28, master 6dd7427), Audit addition (2026-10-28, found during premise verification): the declaration-order tie-break is GONE from master — restored under this story as WI-8, Audit addition (2026-10-28, green-phase HALT): master diverged — fast-forward impossible; WI-8 already on master; the red fixture collides with the C.19 floor, Before starting (kanban rule 8 — re-verify premises), Contract (2026-10-28), Cross-reference check (house rule 2) (+13 more)

### Community 205 - "Story — Close the protect-scoring-team test coverage gaps"
Cohesion: 0.09
Nodes (21): Acceptance criteria, Architect verdict, Audit, Before starting, Contract, Corrections applied to the plan (mechanical, no owner decision), Cross-reference check (house rule 2), Decisions (+13 more)

### Community 206 - "Refined plan"
Cohesion: 0.09
Nodes (21): API — `src/Soarscore.Api` (`Commands.cs` / `Queries.cs`, kebab-case), Application commands — `src/Soarscore.Application/Commands/Competitions/`, Application queries — derived in-handler from the Competition aggregate (no new read-model documents), Classification engine — new `src/Soarscore.Domain/Scoring/TeamClassification.cs`, Cross-reference (house rule 2 — done during refinement, 2026-09-02), Decide functions (`Competition.cs`, defect-chain style, own code prefixes), Decisions settled with the owner (2026-09-02), Domain model — all inside the Competition aggregate (+13 more)

### Community 207 - "F3BSeedMinimumAndPenaltyTests"
Cohesion: 0.15
Nodes (9): Competition, DateTimeOffset, Fact, IEnumerable, ImmutableArray, InlineData, List, Theory (+1 more)

### Community 208 - ".GetAsync"
Cohesion: 0.18
Nodes (6): Task, IntegrationsSteps, HttpResponseMessage, Task, Uri, AuthApi

### Community 209 - ".Apply"
Cohesion: 0.30
Nodes (4): CompetitionProjection, Fact, Fact, CompetitionProjectionTests

### Community 210 - "HttpRequestMessage"
Cohesion: 0.20
Nodes (12): DbPath, Factory, HttpRequestMessage, Key, ApiAsm, Fact, IWebHostBuilder, Task (+4 more)

### Community 211 - "SeedF3K"
Cohesion: 0.10
Nodes (19): ImmutableArray, SeedF3K, Catalogue, Definition, FlightMetrics, TaskA, TaskB, TaskC (+11 more)

### Community 212 - "OidcPinnedUserInfoTests"
Cohesion: 0.10
Nodes (22): IAsyncLifetime, Program, StubUserInfo, ApiAsm, CancellationToken, Dictionary, Fact, Func (+14 more)

### Community 213 - "Plan — Command-side steel thread: Person end-to-end"
Cohesion: 0.10
Nodes (20): Context, Dependency order, Governing documents, Out of scope (deliberately), Phase A — Foundations, Phase B — The Application kernel, Phase C — Adapters, Plan — Command-side steel thread: Person end-to-end (+12 more)

### Community 214 - "Story — Entry-scoped point-deduction penalties are inert"
Cohesion: 0.10
Nodes (20): Cross-references checked (housekeeping rule 2), D1 — Stage follows recorded scope; effect picks the action within the stage, D2 — Accrual and exclusion-group semantics at the raw stage are identical to the aggregate stage, D3 — Ordering within one entry's penalty set: contribution, suppression, then zeroing dominance, D4 — Floor: a deducted HigherIsBetter raw never goes below zero, D5 — Existing fixtures and seed classes are unaffected byte-for-byte, D6 — Read-side tolerance unchanged, Decision (argued, per "to be argued in-story") (+12 more)

### Community 215 - "Story — Teams grain in the parallel-run comparison"
Cohesion: 0.10
Nodes (20): Acceptance criteria, Before starting, Completion (2026-10-03), Current delivery contract, Implementation outline, Plan, Prior detailed proposal (2026-09-13; revalidate against the contract above), Requirements and verification (+12 more)

### Community 216 - "Story — Close the scoring engine and steel-thread test coverage gaps"
Cohesion: 0.10
Nodes (20): Acceptance criteria, Architect, Audit (2026-10-28, master 606165c), Before starting, Code review + QA verify (2026-10-29), Decisions (owner, 2026-10-27), Finish-story gates (2026-10-29), For the owner (+12 more)

### Community 217 - "HttpCurrentUser"
Cohesion: 0.11
Nodes (17): ClaimsPrincipal, Actor, CancellationToken, IReadOnlyList, PersonId, SuppressMessage, Task, HttpCurrentUser (+9 more)

### Community 218 - "GsClient"
Cohesion: 0.13
Nodes (12): classify_action(), GsClient, Exception, Read-only, rate-limited, auditable client for gliderscore.com., True iff action is exactly a read-only allowlisted ACTION (case-sensitive)., Raised for any attempt outside the read-only allowlist., Wraps OS/HTTP-level transport failures (never an allowlist refusal)., Default transport: one urllib.request round trip per request dict. (+4 more)

### Community 219 - "PilotGroup"
Cohesion: 0.07
Nodes (37): DateTimeOffset, Defect, ImmutableArray, IReadOnlyList, Result, PilotGroup, DeletedAt, Id (+29 more)

### Community 220 - "Story — Mark reflight groups in the group and recording reads"
Cohesion: 0.22
Nodes (8): Acceptance criteria, Before starting, Decisions (owner, 2026-11-02), Story — Mark reflight groups in the group and recording reads, Test plan, What, Why it matters, Work items

### Community 221 - "DrawAcceptanceDecideTests"
Cohesion: 0.20
Nodes (7): CompetitorRef, DateTimeOffset, Fact, GroupRef, InlineData, Theory, DrawAcceptanceDecideTests

### Community 222 - ".Accrue"
Cohesion: 0.15
Nodes (16): AccruedInfo, Contributions, Def, FlightSequenceAccrual, FlightSequenceContributions, Dictionary, FlightSequence, HashSet (+8 more)

### Community 223 - "AuthenticationEventStoreTests"
Cohesion: 0.34
Nodes (7): DateTimeOffset, Fact, PersonId, Task, AuthenticationEventStoreTests, PostgresAuthenticationEventStoreTests, SqliteAuthenticationEventStoreTests

### Community 224 - "Workflow"
Cohesion: 0.10
Nodes (19): Common pitfalls, Inputs / Prerequisites, Prerequisites, Purpose, setup-local-sdk, Step 10 — Create team install scripts, Step 11 — Verify SDK resolution, Step 12 — Summarize and explain cleanup (+11 more)

### Community 225 - "DispatcherTests"
Cohesion: 0.21
Nodes (14): CountLetters, Echo, CancellationToken, Dictionary, Fact, InvalidOperationException, Task, Type (+6 more)

### Community 226 - ".LoadCurrentAsync"
Cohesion: 0.26
Nodes (10): CancellationToken, Guid, IDocumentOperations, IDocumentSession, IEvent, IReadOnlyList, Task, FisherPersonSummaryProjection (+2 more)

### Community 227 - "5.5.10 F5K – RC THERMAL DURATION GLIDERS FOR MULTIPLE TASK COMPETITION WITH"
Cohesion: 0.10
Nodes (20): 5.5.10.10 Number of Model Aircraft, 5.5.10.11 Launch and Landing area (Pilots Area), 5.5.10.12 Penalty overview, 5.5.10.13 Reflight, 5.5.10.14 Preparation time, 5.5.10.15 Scoring, 5.5.10.16 Final score, 5.5.10.17 Resolution of a tie (+12 more)

### Community 228 - "PilotGroupSummaryDocument"
Cohesion: 0.19
Nodes (13): IJasperFxProjection, CancellationToken, Guid, IDocumentOperations, IDocumentSession, IEvent, IReadOnlyList, List (+5 more)

### Community 229 - "Work items"
Cohesion: 0.10
Nodes (19): Before starting, Decisions settled during planning (2026-08-24), Execution plan — how an agent (or agents) runs this, Findings from reading the tree (re-verified 2026-08-24), Out of scope (deferrals restated, untouched), Plan, Story — Accepting or rejecting the draw, and redrawing, What (+11 more)

### Community 230 - "Work items"
Cohesion: 0.10
Nodes (19): Decisions settled during planning (2026-08-31, owner-confirmed), Execution plan — how an agent with sub-agents runs this, Findings from reading the tree (verified 2026-08-31), Out of scope (deferrals restated, untouched), Plan, Rules check (fai-rules, 2026-08-31), Story — Lane/spot assignment for drawn groups, What (+11 more)

### Community 231 - "4. Binding class contract — deltas to `Steps/RecordingAGliderscoreFixtureSteps.cs`"
Cohesion: 0.10
Nodes (19): 1. Ground truth established by planning, 2. Files, 3. The feature file, verbatim, 4. Binding class contract — deltas to `Steps/RecordingAGliderscoreFixtureSteps.cs`, 5. Work items, 6. Testing approach notes, 7. Scope guards and widening gates, Gherkin keyword trap (unchanged, still applies) (+11 more)

### Community 232 - "Plan — The field: `RegisterCompetitor` and `WithdrawCompetitor`"
Cohesion: 0.10
Nodes (19): Context, Dependency order, Governing documents, Out of scope (deliberately), Phase A — Domain, Phase B — Application, Phase C — Api and verification, Plan — The field: `RegisterCompetitor` and `WithdrawCompetitor` (+11 more)

### Community 233 - "Story — Close the tie-break outcome test coverage gaps"
Cohesion: 0.10
Nodes (19): Acceptance criteria, Before starting, Cross-reference check (house rule 2), Decisions, Gherkin scenario titles (feature file under `tests/Soarscore.Acceptance.Tests/Features/ResolvingATieBreak.feature`), Invariants (named, one per line — each becomes a property or example test), Out of scope (reaffirmed from completed story), Story — Close the tie-break outcome test coverage gaps (+11 more)

### Community 234 - "Story — Model tie-break policy as class data"
Cohesion: 0.10
Nodes (19): Adoption checks 17–19 (the inventory grows by three), Decisions (pre-answered during flesh-out 2026-08-30; D1, D8, D10 and the, Engine design, Invariant T — the property, named here per CLAUDE.md (goes verbatim into, Known traps (pre-answered — do not reopen inside this story), Out of scope (restated for sign-off), Record (close-out 2026-08-30), Story invariant for sign-off (+11 more)

### Community 235 - "RecordingAReflightRulingSteps"
Cohesion: 0.14
Nodes (11): CompetitionId, EntryId, Given, Group, HttpClient, HttpResponseMessage, List, ProblemDetails (+3 more)

### Community 236 - "IProjection"
Cohesion: 0.24
Nodes (11): IProjection, CancellationToken, Guid, IDocumentOperations, IDocumentSession, IEvent, IReadOnlyList, Task (+3 more)

### Community 237 - ".SeedDrawnCompetitionAsync"
Cohesion: 0.17
Nodes (14): CancellationToken, IClock, IEventStore, Task, AssignGroupSpotsHandler, GroupRef, DateTimeOffset, Fact (+6 more)

### Community 238 - "FisherEventStore"
Cohesion: 0.16
Nodes (9): SqliteException, Exception, Guid, IDocumentReadOperations, IDocumentSessionOperations, IDocumentStore, IEventStoreOperations, IQueryEventStore (+1 more)

### Community 239 - "NzNdcSeedArithmeticTests"
Cohesion: 0.26
Nodes (5): Dictionary, Fact, InlineData, Theory, NzNdcSeedArithmeticTests

### Community 240 - "Story — Let the GliderScore replay harness run multi-task (F3B) rounds"
Cohesion: 0.18
Nodes (10): Acceptance criteria, Before starting, Correction 2026-11-17 (plan audit, owner-approved), Decisions (owner, 2026-11-16), Premises re-verified 2026-11-16 (kanban rule 8), Story — Let the GliderScore replay harness run multi-task (F3B) rounds, Test plan, What (+2 more)

### Community 241 - "MartenEventStore"
Cohesion: 0.16
Nodes (9): PostgresException, Exception, Guid, IDocumentReadOperations, IDocumentSessionOperations, IDocumentStore, IEventStoreOperations, IQueryEventStore (+1 more)

### Community 242 - "PhaseDrawPropertyTests"
Cohesion: 0.22
Nodes (9): MinPerTaskRound, Dictionary, Fact, Field, Gen, IEnumerable, ImmutableArray, MinPerGroup (+1 more)

### Community 243 - "DrawingADummySteps"
Cohesion: 0.16
Nodes (13): Dummy, OddPilot, CompetitionId, EntryId, Given, HttpClient, IReadOnlyList, JsonElement (+5 more)

### Community 244 - "Core Principles"
Cohesion: 0.10
Nodes (20): Access is strictly via an REST based API, Append only immutable log as state storage (Event Sourced), Commands and Queries only, Core-owned invariants, Core Principles, CQRS pattern to cleanly seperate Reads from Writes, Domain Driven Design, Functional-Like as a Core Princple (+12 more)

### Community 245 - ".ScoreCompetition"
Cohesion: 0.07
Nodes (38): ReflightRuling, At, By, CompetitorRef, Reason, Selection, TaskRound, Competition (+30 more)

### Community 246 - "F3F.1 GENERAL RULES"
Cohesion: 0.11
Nodes (19): F3F.1.10 Safety, F3F.1.11 Judging, F3F.1.12 Scoring, F3F.1.13 Classification, F3F.1.14 Team Classification, F3F.1.15 Organisation of the Contest, F3F.1.16 Changes, F3F.1.17 Weather Conditions and interruptions (+11 more)

### Community 247 - ".Build"
Cohesion: 0.15
Nodes (19): Ids, Mode, Pre, DateTimeOffset, Fact, FakeEventStore, Gen, IEnumerable (+11 more)

### Community 248 - "Plan — Class-definition adoption steel thread: `Validate()` and `PublishClassDefinition`"
Cohesion: 0.11
Nodes (18): Context, Dependency order, Governing documents, Out of scope (deliberately), Phase A — `Validate()` and ingestion limits, Phase B — `class_library` read model and the write path, Phase C — Api and end-to-end verification, Plan — Class-definition adoption steel thread: `Validate()` and `PublishClassDefinition` (+10 more)

### Community 249 - "Story — F5J Christchurch parallel-run witness (the guaranteed divergence)"
Cohesion: 0.11
Nodes (18): Before starting, Blocker (2026-09-10 — parks the story; WI-3 measured-first run), Cross-story contract — `kanban/in-progress/tape-points-landing-seeds.md`, Plan, Scope guards and standing constraints, Settled decisions (2026-09-07, Pete; decision 2 rewritten 2026-09-08), Story — F5J Christchurch parallel-run witness (the guaranteed divergence), Testing approach (+10 more)

### Community 250 - "Story — Normalisation lower clamp (floor NormalisedScore at 0)"
Cohesion: 0.11
Nodes (18): As built (2026-08-28) — WI-1..WI-4 landed, WI-5 fast loop green, Context map (keep the implementer's window small), D1 — The clamp is uniform: every arrangement with a `Normalisation`, both directions, D2 — Rulebook position (cited): the clamp implements "negative → zero" at the normalised grain, D3 — Placement and exact form, D4 — Deliberately out of scope (do not "fix" here), Decisions settled during planning (do not relitigate), Ground truth — witness cell and expected post-change outcomes (+10 more)

### Community 251 - "Work items"
Cohesion: 0.11
Nodes (18): Before starting, Decisions settled during planning (2026-08-25), Execution plan — how an agent (or agents) runs this, Findings from reading the tree (verified 2026-08-25), Out of scope (deferrals restated, untouched), Plan, Story — Prescribed-draw import capability, What (+10 more)

### Community 252 - "Story — A group deducts less than its largest contribution when its winner loses another group"
Cohesion: 0.11
Nodes (18): Acceptance criteria, Architect (audit mode), Audit (2026-10-28), Before starting (kanban rule 8 — re-verify premises), Contract (2026-10-28), Cross-reference check (house rule 2), Decisions (proposed — D1 open for the owner), Finish-story gates — 2026-10-29 (post-merge, commit 6cc9b0a) (+10 more)

### Community 253 - ".BuildDrawnCompetition"
Cohesion: 0.19
Nodes (7): Competitors, DateTimeOffset, Fact, ImmutableArray, InlineData, Theory, AppendReflightGroupDecideTests

### Community 254 - ".Apply"
Cohesion: 0.40
Nodes (4): EntryProjection, DateTimeOffset, Fact, EntryProjectionTests

### Community 255 - "RankingEnginePropertyTests"
Cohesion: 0.22
Nodes (12): Cells, Disq, Fact, Gen, ImmutableArray, ImmutableDictionary, IReadOnlyList, List (+4 more)

### Community 256 - "triage.py"
Cohesion: 0.19
Nodes (18): _assignment_sort_key(), check_draw_completeness(), _common_fields(), convert_records(), _decode_duration_slots(), _decode_f3k_slots(), _decode_f5k_flights(), _decode_passthrough() (+10 more)

### Community 257 - "C# Refactoring (behavior-preserving)"
Cohesion: 0.11
Nodes (16): C# refactoring operation catalog (detail), Contents, "Modernize" is defined by the repo's analyzer config, not personal taste, Operation catalog, C# Refactoring (behavior-preserving), Consolidate toward the existing source of truth, Cross-boundary hazards (only when it touches a boundary), Decisions that change the edit (+8 more)

### Community 258 - "4 Soaring (all Classes)"
Cohesion: 0.11
Nodes (18): 4.10 Timing, 4.11 Landing, 4.12 Precision Landings for Gliding events, 4.13 Precision Landings for Electric Events, 4.14 Contests, 4.15 NZ Classes, 4.16 FAI Classes, 4.17 Altitude Limiters (+10 more)

### Community 259 - "6 F3L – RADIO CONTROLLED THERMAL GLIDERS RES"
Cohesion: 0.11
Nodes (18): 6 F3L – RADIO CONTROLLED THERMAL GLIDERS RES, F3L.10 Landing, F3L.11.1 Scoring of the Flight Time, F3L.11.2 Scoring of the Landing, F3L.11.3 Normalised Score, F3L.11 Scoring, F3L.12 Final Classification, F3L.1 General Rules (+10 more)

### Community 260 - "5.5.11 CLASS F5J – RC ELECTRIC POWERED THERMAL DURATION GLIDERS"
Cohesion: 0.11
Nodes (18): 5.5.11.10 Launching, 5.5.11.11 Landing, 5.5.11.12 Scoring, 5.5.11.13 Final Classification, 5.5.11.14.1 Organisational Requirements, 5.5.11.14.2 Timekeeper Responsibilities, 5.5.11.14 Advisory Information, 5.5.11.2 Competitors and Helpers (+10 more)

### Community 261 - "5.5.12 CLASS F5L – RADIO CONTROLLED THERMAL GLIDERS RES WITH ELECTRIC MOTOR AND"
Cohesion: 0.11
Nodes (18): 5.5.12.10 Landing, 5.5.12.11.1 Scoring of the Flight Time, 5.5.12.11.2 Scoring of the Landing, 5.5.12.11 Scoring, 5.5.12.12 Final Classification, 5.5.12.13 Additional Information, 5.5.12.1 General Rules, 5.5.12.2 Definition of a Radio-Controlled Glider (+10 more)

### Community 262 - "Story — Presence-gated flight validity (`IsRecorded` predicate)"
Cohesion: 0.11
Nodes (17): As-built results (2026-09-22), Glossary, House-keeping, Plan, Settled decisions (2026-09-22, Pete), Story — Presence-gated flight validity (`IsRecorded` predicate), Tests (WI-5 discipline — summary), Verification (+9 more)

### Community 263 - "Story — Permitted scopes on PenaltyDefinition (adoption-time scope hardening)"
Cohesion: 0.11
Nodes (17): Before starting, D-1 — Field shape: `PenaltyScope[]?`, exactly as approved, D-2 — Check placement and precedence: scope refusal outranks payload completeness, D-3 — Adoption check 20 rejects only the empty list; no effect×scope cross-check, D-4 — Read path untouched; engine, views, handlers: zero edits, D-5 — Seeds and fixtures untouched, Design decisions (settled here, cited from code), Out of scope (+9 more)

### Community 264 - "Comparison"
Cohesion: 0.14
Nodes (13): Comparator, EqualTo, GreaterOrEqual, GreaterThan, LessOrEqual, LessThan, Comparison, LeftMetricRef (+5 more)

### Community 265 - "compare_single_task.py"
Cohesion: 0.25
Nodes (17): build(), cls(), D(), discover(), fmt(), load(), load_optional(), main() (+9 more)

### Community 266 - "SeedF5KNdc"
Cohesion: 0.14
Nodes (11): ImmutableArray, SeedF5KNdc, Catalogue, Definition, FlightMetrics, FlightValidWhen, LaunchAdjustment, TaskA (+3 more)

### Community 267 - "B.1.2 Classification of model aircraft"
Cohesion: 0.11
Nodes (19): B.1.1 General definition, B.1.2.1 Category F1 - Free Flight, B.1.2.2 Category F2 - Control Line Flight, B.1.2.3 Category F3 - Radio Controlled Flight, B.1.2.4 Category F4 - Scale Model Aircraft, B.1.2.5 Category F5 - Radio Control Electric Powered Aircraft, B.1.2.6 Category F7 - Radio Controlled Aerostats, B.1.2.7 Category F9 - Drone Sports (+11 more)

### Community 268 - "AdditionalFullRound"
Cohesion: 0.44
Nodes (4): AdditionalFullRound, Fact, ImmutableArray, RankingEngineTieBreakOutcomeTests

### Community 269 - "csvparse.py"
Cohesion: 0.16
Nodes (17): _convert(), CsvParseError, DownloadRecord, parse_csv(), parse_field(), parse_line(), A download CSV line/document violates the wire contract., One wire row with every field strictly typed (order = wire order). (+9 more)

### Community 270 - ".EnsurePersonAsync"
Cohesion: 0.09
Nodes (20): IEndpointRouteBuilder, IResult, RouteHandlerBuilder, CancellationToken, ILogger, IServiceScopeFactory, LoggerMessage, PersonId (+12 more)

### Community 271 - "MultiTaskDrawEventStoreTests"
Cohesion: 0.27
Nodes (8): CancellationToken, Fact, IReadOnlyList, List, Round, Task, MultiTaskDrawEventStoreTests, Ct

### Community 272 - ".DefinitionWith"
Cohesion: 0.37
Nodes (4): DateTimeOffset, Fact, ImmutableArray, ShouldMinimaWarnTests

### Community 273 - "RecordEntryPenaltyDecideTests"
Cohesion: 0.15
Nodes (10): DateTimeOffset, Fact, Gen, ImmutableArray, AnnulEntryDecideTests, Fact, Gen, ImmutableArray (+2 more)

### Community 274 - "SECTION C - CIAM GENERAL RULES FOR INTERNATIONAL EVENTS"
Cohesion: 0.12
Nodes (17): C.11.1 Class F - Model Aircraft, C.11.2 Class S - Space models, C.11 IDENTIFICATION MARKS, C.12 MODEL PROCESSING, C.14.1 Eligibility for World and Continental Championship, C.14.2 Maintaining championship status, C.14 CHAMPIONSHIP STATUS, C.17.1 Duration (+9 more)

### Community 275 - "C.15 ORGANISATION OF WORLD AND CONTINENTAL CHAMPIONSHIPS"
Cohesion: 0.12
Nodes (17): C.15.10 Multiple Classes (combined Championships – Cancellation of a class, C.15.1 CIAM championships naming policy, C.15.2.1 Class F (Model Aircraft), C.15.2.2 Class S (Space Models), C.15.2 Current World Championships, C.15.3 Offers to host a World or Continental Championship, C.15.4.1 Bulletin 0, C.15.4.2 Bulletin 1 (+9 more)

### Community 276 - "Plan — Create-competition steel thread: `CreateCompetition`"
Cohesion: 0.12
Nodes (16): Context, Dependency order, Governing documents, Out of scope (deliberately), Phase A — `competitions` read model, Phase B — `CreateCompetition` write path, Phase C — Api and end-to-end verification, Plan — Create-competition steel thread: `CreateCompetition` (+8 more)

### Community 277 - "Entry-completeness indicator"
Cohesion: 0.12
Nodes (17): As built, Before starting, Before starting — done, Design constraints, Entry-completeness indicator, Not blocked by, and does not block, What, Why it cannot simply be derived — the reason this is an indicator, not a state (+9 more)

### Community 278 - "PenaltyPerAttemptPropertyTests"
Cohesion: 0.17
Nodes (8): PenaltyAccrual, OncePerAttempt, PerOccurrence, Fact, FlightSequence, Gen, ImmutableArray, PenaltyPerAttemptPropertyTests

### Community 279 - ".CreateDispatcher"
Cohesion: 0.34
Nodes (7): CancellationToken, Fact, IReadOnlyList, PersonId, Task, PrescribeDrawEventStoreTests, Ct

### Community 280 - "ApiClient"
Cohesion: 0.22
Nodes (10): Warnings, HttpClient, HttpResponseMessage, IReadOnlyList, JsonSerializerOptions, Task, Uri, Value (+2 more)

### Community 281 - "Rule map — topic × class"
Cohesion: 0.12
Nodes (15): Contest shape, Contest shape, Cross-class NZ rules, Drop-worst, Flight points and landing bonus, Launch-height scoring (F5 only), Normalisation and rounding, NZ national classes (NZMAA Section 5: Soaring, October 2024 Rev 3.0) (+7 more)

### Community 282 - "MSBuild anti-pattern catalog"
Cohesion: 0.12
Nodes (16): AP-01: Exec for operations with built-in tasks, AP-02: Unquoted string comparisons, AP-03: Hardcoded absolute paths, AP-04: Restating SDK defaults, AP-05: Redundant file lists in SDK-style projects, AP-06: Package DLL HintPaths instead of package references, AP-07: Build-only packages exposed to consumers, AP-08: Copy-pasted shared properties (+8 more)

### Community 283 - "Story — Let the Contest Director record a discretionary penalty"
Cohesion: 0.22
Nodes (8): Acceptance criteria, Before starting, Decisions (owner, 2026-11-03), Story — Let the Contest Director record a discretionary penalty, Test plan, What, Why it matters, Work items

### Community 284 - "Pre-requisites (sub-agent dispatchable — gate WI-1–4)"
Cohesion: 0.12
Nodes (15): As built 2026-08-27, Before starting, PRE-1 — Per-comp export: comp 45, 2019 F5J Christchurch (`f5j-christchurch-2019`), PRE-2 — Per-comp export: comp 135, F5J Hawkes Bay and Team Trials (`f5j-hawkes-bay-trials`), PRE-3 — Per-comp export: comp 17, Southern Fling (`f3k-southern-fling`), PRE-4 — Per-comp export: comp 121, NZ South Island F5J (`f5j-nz-south-island`), PRE-5 — Per-comp export: comp 54, 2020 June F3K (`f3k-june-2020`), Pre-requisites (sub-agent dispatchable — gate WI-1–4) (+7 more)

### Community 285 - "Work items"
Cohesion: 0.12
Nodes (15): Before starting, Decision — evidence-based triage refinement (2026-08-26, Pete approved), Story — Grow the Gliderscore fixture corpus, Survey of the export (2026-08-26), What, Why it matters, WI-1 — Refine validation rule 5 + index standing-skip wording, WI-2 — Commit the shared source export (+7 more)

### Community 286 - "Plan (2026-09-07)"
Cohesion: 0.12
Nodes (15): 1. Ground truth established by planning, 2. Files, 3. The feature file, verbatim, 4. Binding class contract — `Steps/RecordingAGliderscoreFixtureSteps.cs`, 5. Work items, 6. Testing approach notes, 7. Scope guards and widening gates, Before starting (+7 more)

### Community 287 - ".ReadStreamAsync"
Cohesion: 0.09
Nodes (24): Soarscore.Application.Tests.Common, CancellationToken, ExpectedVersion, Guid, IReadOnlyDictionary, IReadOnlyList, List, RecordedEvent (+16 more)

### Community 288 - "DeclareInstrumentsHandler"
Cohesion: 0.17
Nodes (16): CancellationToken, IClock, IEventStore, Task, CorrectInstrumentDeclarationHandler, CancellationToken, IClock, IEventStore (+8 more)

### Community 289 - "Story — Curate NZ-master comp 33 and pair it with the NZ F3K GliderScore seed"
Cohesion: 0.17
Nodes (11): Acceptance criteria, Before starting, Completion note (2026-11-20), Cross-reference (house rule 2), Decisions (owner, 2026-11-19), Story — Curate NZ-master comp 33 and pair it with the NZ F3K GliderScore seed, Survey (2026-11-19), Test plan (+3 more)

### Community 290 - "ScoringAGroupWithADummySteps"
Cohesion: 0.18
Nodes (9): CompetitionId, EntryId, Given, Group, HttpClient, List, Task, ScoringAGroupWithADummySteps (+1 more)

### Community 292 - "Decision"
Cohesion: 0.13
Nodes (14): Actor attribution is deferred (D6), Auth0 is the identity provider, Auth modes and the Production guard (D8), Bootstrap of the first organiser (D3), Capture policy is competition configuration (D10), Compliance mapping, Consequences, Context (+6 more)

### Community 293 - ".DrawnEvents"
Cohesion: 0.30
Nodes (8): Competitors, DateTimeOffset, Fact, Group, IEnumerable, ImmutableArray, IReadOnlyList, GroupKindTests

### Community 294 - "Story — Resolve FlightSelector's task gate vs FlightInterpreter's per-flight zeroing"
Cohesion: 0.13
Nodes (14): (a) Verbatim rule — flight penalty b is flight-scoped; the SeedF5K encoding stands, Acceptance, As-built (2026-09-10), (b) Combination semantics — the task gate judges countable flights only, Before starting, (c) BestN interplay — a zeroed flight ranks by score 0: confirmed intended, Finding for WI-2/WI-3 — ClampAndRecompute can un-zero a flight, House-rule 2 cross-reference (+6 more)

### Community 295 - "Refined plan"
Cohesion: 0.13
Nodes (14): Before starting, Handoff notes (read this before any sub-agent task), Hunt log (WI-2A — 2026-09-03), Move 1 — f3j-international GS team-ladder oracle + comparison, Move 2 — Grow the corpus with team-bearing comps, Move 3 (2026-09-07) — rule-5 team framing amendment, Refined plan, Story — Team-parity fixtures: validate team results against GliderScore (+6 more)

### Community 296 - "Plan"
Cohesion: 0.13
Nodes (14): Plan, Settled decisions (2026-09-06, Pete), Story — Metric absence semantics (assumed values + pending results), The general rule: tolerance to missing/incomplete data, Verification, What, Why it matters, WI-1 — Model + engine (`src/Soarscore.Domain`) (+6 more)

### Community 297 - "Story — Ship on three stores: Fisher/SQLite, Marten/PostgreSQL, Polecat/SQL Server"
Cohesion: 0.13
Nodes (14): Also done, not in the original plan, Before starting, Deliberately not done, One thing deliberately left short of the story's title, Outcome — as built, 2026-08-16, Plan, Property-based testing, Scope of this pass — Fisher/SQLite only (+6 more)

### Community 298 - "Story — Ranking's secondary key: RawScore tie-break"
Cohesion: 0.13
Nodes (14): As built (2026-08-29), Decisions (settled during planning 2026-08-28; D1 gets Pete's sign-off at WI-0), Engine design (the entire `src/` change), Known traps (pre-answered — do not reopen inside this story), Out of scope (restated for sign-off), Story invariant for sign-off, Story — Ranking's secondary key: RawScore tie-break, What (+6 more)

### Community 299 - "Plan"
Cohesion: 0.13
Nodes (15): Before starting, Decisions — user-confirmed 2026-08-21, Plan, Stop storing `Entry.WorkingTime`, Sub-agent split, What, What a removal must not break, Why it matters (+7 more)

### Community 300 - "Story — Seed-definition parallel run (corpus fixtures under the seed classes)"
Cohesion: 0.13
Nodes (14): As built (2026-09-06), Before starting (standing constraints), Plan, Property-based testing assessment, Settled decisions (2026-09-06, Pete), Story — Seed-definition parallel run (corpus fixtures under the seed classes), The load-bearing mechanism: seed metrics the foil never recorded, What (+6 more)

### Community 301 - "Story — Turn-around cap and window-sum plausibility warnings (field readout)"
Cohesion: 0.13
Nodes (14): Alternative homes considered and set aside, Before starting, Cross-reference (house rule 2), NdcScore's part once it lands, Plan, Story — Turn-around cap and window-sum plausibility warnings (field readout), Verified facts (traced 2026-09-30), What (+6 more)

### Community 302 - "Soarscore"
Cohesion: 0.13
Nodes (15): 1. Create — `/product-owner new <title>`, 2. Flesh out — `/product-owner refine <story>`, 3. Implement — `/start-story <story>`, 4. Sign off — `/finish-story <story>`, Also, Building and testing, Design in brief, Docker (+7 more)

### Community 303 - "ClassDefinition"
Cohesion: 0.10
Nodes (24): Dictionary, HashSet, IEnumerable, ImmutableArray, List, Task, ClassDefinitionValidation, ClassDefinition (+16 more)

### Community 304 - "ScoringServicePropertyTests"
Cohesion: 0.14
Nodes (15): Scope, InfractionType, SubjectIndex, Competition, Competitors, DateTimeOffset, Dictionary, Fact (+7 more)

### Community 305 - "ContactDetails"
Cohesion: 0.06
Nodes (25): PersonIdentityProjection, PersonIdentityRow, Guid, IFormatProvider, ContactDetails, Email, HomeCity, Phone (+17 more)

### Community 306 - ".CompetitionAdopting"
Cohesion: 0.27
Nodes (6): DateTimeOffset, Fact, ImmutableArray, InlineData, Theory, BackToBackWarnTests

### Community 307 - "OpKind"
Cohesion: 0.17
Nodes (12): OpKind, AnnulRound, EmptyList, InvalidSpot, MissingMember, RepeatedCompetitor, RepeatedSpot, UnknownCompetitor (+4 more)

### Community 308 - ".Interpret"
Cohesion: 0.09
Nodes (13): Dictionary, Fact, InlineData, Theory, F5JSeed75MGateTests, ArgumentException, Fact, FlightInterpreterTests (+5 more)

### Community 309 - ".SetUpAsync"
Cohesion: 0.41
Nodes (6): Fact, Group, List, SuppressMessage, Task, TaskRoundRecordingEventStoreTests

### Community 310 - ".AuthorizeAsync"
Cohesion: 0.21
Nodes (9): AuthzOutcome, CancellationToken, ICurrentUser, IServiceProvider, Task, AuthenticatedPolicy, Fact, Task (+1 more)

### Community 311 - "Common Bottlenecks"
Cohesion: 0.14
Nodes (14): 1. ResolveAssemblyReference (RAR) Slowness, 2. Roslyn Analyzers and Source Generators, 3. Serialization Bottlenecks (Single-threaded Targets), 4. Excessive File I/O (Copy Tasks), 5. Evaluation Overhead, 6. NuGet Restore in Build, 7. Large Project Count and Graph Shape, Common Bottlenecks (+6 more)

### Community 312 - "Optimizing MSBuild Incremental Builds"
Cohesion: 0.14
Nodes (14): Additional Diagnostic Techniques, Common Fixes, Common Mistakes to Avoid, Diagnosing "Why Did This Rebuild?", FileWrites and Clean Build, How MSBuild Incremental Build Works, Making Custom Targets Incremental, Optimizing MSBuild Incremental Builds (+6 more)

### Community 313 - "Story — f3j-international parallel-run re-triage"
Cohesion: 0.14
Nodes (13): Before starting, Plan, Scope guards and standing constraints, Settled decisions (2026-09-10, proposed — owner may veto any before WI-1), Story — f3j-international parallel-run re-triage, Testing approach, Verified ground truth (2026-09-10, planning simulation — re-verify counts at curation), What (+5 more)

### Community 314 - "Plan"
Cohesion: 0.14
Nodes (13): Before starting, Gate inventory (verified against the tree 2026-09-10; cite before relying), Plan, SHOULD-vs-shall classification (via the `fai-rules` skill; verbatim verbs), Story stub — SHOULD-level minima warn, don't refuse, Warning-carriage design (recommended; alternatives rejected below), What, Why it matters (+5 more)

### Community 315 - "Story — Multi-task round draws (F3B), engine pair for SoarscoreUI `ss_multi-task-round-draws`"
Cohesion: 0.14
Nodes (13): Acceptance, Alternatives considered and set aside, Before starting, Cross-reference (house rule 2), Deviations and decisions made during implementation, Follow-up (not this story), Implementation record (2026-10-09), Plan (+5 more)

### Community 316 - "NZ Class H — Thermal 2 Metre"
Cohesion: 0.20
Nodes (10): 1. The format — one contest window, five self-scheduled flights, 2. The model and launching, 3. Data the timer collects, 4. Scoring per flight (`NZ.5.5(e)`), 5. Score (`NZ.5.5(e)(iv)`), 6. Rounds, 7. Re-flights, 8. What is not stated (+2 more)

### Community 317 - "TapeDocument"
Cohesion: 0.16
Nodes (10): ImmutableArray, JsonSerializerOptions, TapeDocument, Marks, Name, OffTapeReading, Unit, TapeIngestion (+2 more)

### Community 318 - "ServingTheTapeCatalogueSteps"
Cohesion: 0.27
Nodes (6): Given, IReadOnlyList, Task, Then, When, ServingTheTapeCatalogueSteps

### Community 319 - "PhaseDefinition"
Cohesion: 0.05
Nodes (42): closure, ClosureKind, ImmutableArray, PhaseDefinition, Drops, Ordinal, Promotion, Tasks (+34 more)

### Community 320 - "GroupConstraint"
Cohesion: 0.30
Nodes (7): GroupConstraint, MinEnforcement, MinValidResults, Dictionary, Fact, ImmutableArray, GroupConstraintHardnessTests

### Community 321 - ".BuildGroups"
Cohesion: 0.23
Nodes (10): Remaining, Dictionary, Func, Group, HashSet, IEnumerable, ImmutableArray, ImmutableHashSet (+2 more)

### Community 322 - ".Every_mapped_command_and_query_resolves_its_handler_from_DI"
Cohesion: 0.33
Nodes (5): Fact, MethodInfo, RouteEndpoint, Type, HandlerRegistrationTests

### Community 323 - "Story stub - 2020 NZ NATS F3J (NZ master comp 48) parity and parallel run"
Cohesion: 0.18
Nodes (10): Acceptance criteria, Completion note (2026-11-24), Cross-reference (house rule 2), Decisions, Premises re-verified 2026-11-24 (kanban rule 8), Story stub - 2020 NZ NATS F3J (NZ master comp 48) parity and parallel run, Test plan, What (+2 more)

### Community 324 - "compare_f3b.py"
Cohesion: 0.40
Nodes (10): build(), cls(), fmt(), load(), main(), q2(), ranks_of(), stats() (+2 more)

### Community 325 - "CommandPolicyTableTests"
Cohesion: 0.38
Nodes (4): Fact, IReadOnlyDictionary, Type, CommandPolicyTableTests

### Community 326 - "ShouldMinimaWarnPropertyTests"
Cohesion: 0.19
Nodes (10): DateTimeOffset, Fact, ImmutableArray, IReadOnlyList, List, Shape, BelowMinimum, Singleton (+2 more)

### Community 327 - "DrawingACatalogueChoicePhaseSteps"
Cohesion: 0.21
Nodes (10): CompetitionId, Given, HttpClient, HttpResponseMessage, List, ProblemDetails, Table, Task (+2 more)

### Community 328 - "C# Expert"
Cohesion: 0.15
Nodes (12): Boundaries and Failure Handling, C# Expert, Installed but not discovered, Observable Completion Criteria, Purpose, Routing Contract, Step 1: Classify the Prompt, Step 2: Detect the Solution Type (+4 more)

### Community 329 - "Diagnosing MSBuild Evaluation Performance"
Cohesion: 0.15
Nodes (13): Confirm the Problem Before Changing Anything, Diagnosing Evaluation Performance, Diagnosing MSBuild Evaluation Performance, Expensive Glob Patterns, Import Chain Analysis, MSBuild Evaluation Phases, Multiple Evaluations, Optimization Checklist (+5 more)

### Community 330 - "F3G.1 GENERAL RULES"
Cohesion: 0.15
Nodes (13): F3G.1.10 Organisation of Contests, F3G.1.11 Safety Rules, F3G.1.12 Weather Conditions/Interruptions, F3G.1.1 Definition of a Radio-Controlled Glider with Electric Motor, F3G.1.2 Characteristics data of Radio-Controlled Gliders F3G, F3G.1.3 Technical equipment, F3G.1.4 General requirements, F3G.1.5 Competitors and Helpers (+5 more)

### Community 331 - "Gliderscore Jet DB — Schema Analysis and Indicative Domain Mapping"
Cohesion: 0.15
Nodes (12): 1. Table inventory, 2. Relationships, 3. Indicative mapping to the Soarscore domain, 4. Observations on `Scores`, 5. The structural lesson, 6. Concept gaps surfaced (require glossary approval — not silently added), Competition setup, Event-time records (+4 more)

### Community 332 - "2. Findings"
Cohesion: 0.15
Nodes (12): 1. Why, 2.1 Competition catalogue (public, easy), 2.2 What `eScoringInterface.exe` actually is, 2.3 Server API (recovered by decompiling GliderScore.exe 6.79 U5), 2.4 Download zip contents, 2.5 Caveats learned the hard way, 2. Findings, 3. Fit with the existing fixture pipeline (+4 more)

### Community 333 - ".Apply"
Cohesion: 0.29
Nodes (7): CompetitionCompetitorProjection, DateTimeOffset, CompetitionCompetitorRow, Competitor, DateTimeOffset, Fact, CompetitionCompetitorProjectionTests

### Community 334 - "GET /competition-event-log — read the event log for a competition"
Cohesion: 0.15
Nodes (12): Before starting, Built as (2026-09-11), Cross-references, GET /competition-event-log — read the event log for a competition, Plan, Status, What, Why it matters (+4 more)

### Community 335 - "Story — Competition-grain score floor (5.5.11.12 n), and the FAI-class floor audit"
Cohesion: 0.15
Nodes (12): Alternative homes considered and set aside, As built, Before starting, Cross-reference (house rule 2), Design questions to settle, NdcScore's part once it lands, Owner rework note (2026-09-30, after the As-built below), Plan (+4 more)

### Community 336 - "Plan"
Cohesion: 0.15
Nodes (12): Before starting, Execution notes, Plan, Settled decisions (2026-09-07, proposed — owner may veto any before WI-1), Shared material (every WI applies it verbatim so rows are uniform), Story — Corpus-wide fixture→seed parallel-run mapping table, What, Why it matters (+4 more)

### Community 337 - "Story — Draw view and meeting-frequency matrix (draw fairness read)"
Cohesion: 0.15
Nodes (12): Constraints (binding), Contract, Dependency order, GliderScore precedent (checked, not assumed), Query, Response, Semantics (normative), Story — Draw view and meeting-frequency matrix (draw fairness read) (+4 more)

### Community 338 - "Story — Gliderscore golden-fixture pipeline"
Cohesion: 0.15
Nodes (12): Before starting, Export format — resolved from source 2026-08-25, Ranking oracle — decided 2026-08-25 (hybrid), Sequencing, Story — Gliderscore golden-fixture pipeline, What, Why it matters, WI-1 — Extraction tool (+4 more)

### Community 339 - "Deferred decisions"
Cohesion: 0.15
Nodes (12): Annulments and penalties, Authentication and authorisation, Competition class model, Decisions that have since been taken up, Deferred decisions, Draw, Event store, GliderScore replay harness (+4 more)

### Community 340 - "SeeingWhatIsRecordedSteps"
Cohesion: 0.20
Nodes (8): CompetitionId, EntryId, Given, HttpClient, List, Task, SeeingWhatIsRecordedSteps, Client

### Community 341 - ".CreateDispatcher"
Cohesion: 0.16
Nodes (19): IServiceProvider, Dispatcher, GroupSpot, CancellationToken, Fact, PersonId, Task, DrawAcceptanceEventStoreTests (+11 more)

### Community 342 - "compare_f3k.py"
Cohesion: 0.44
Nodes (10): build(), cls(), D(), fmt(), load(), main(), q2(), ranks_of() (+2 more)

### Community 343 - "F3K.11 DEFINITIONS OF TASKS"
Cohesion: 0.13
Nodes (15): F3K.11.10 Task J (Three last flights), F3K.11.11 Task K (Increasing time by 30 seconds, “Big Ladder”), F3K.11.12 Task L (One flight), F3K.11.13 Fly-off Task M (Increasing time by 2 minutes “Huge Ladder”), F3K.11.14 Task N (Best flight), F3K.11.1 Task A (Last flight), F3K.11.2 Task B (Next to last and last flight), F3K.11.3 Task C (All up, last down) (+7 more)

### Community 344 - ".SeedF3BWithProtectedPairInTaskRoundC"
Cohesion: 0.26
Nodes (8): Competition, DateTimeOffset, Fact, FakeEventStore, Func, Store, Task, MultiTaskRoundQueryTests

### Community 345 - "fai-rule.sh"
Cohesion: 0.39
Nodes (9): cmd_check_links(), cmd_find(), cmd_show(), cmd_toc(), die(), norm_ref(), fai-rule.sh script, volume_file() (+1 more)

### Community 346 - "PART 5 – TECHNICAL REGULATIONS FOR RADIO"
Cohesion: 0.17
Nodes (12): 5.5.7.1 Definition, 5.5.7.2 Course Layout and Organisation, 5.5.7.3 Scoring, 5.5.7 F5E – RC SOLAR POWERED MOTOR GLIDERS (PROVISIONAL), 5.5.8.1 Model Aircraft Specifications:, 5.5.8 F5F – RC 6 CELL ELECTRIC POWERED MOTOR GLIDERS (PROVISIONAL), 5.5.9.1 Definition, 5.5.9.2 Model Aircraft Specifications: (+4 more)

### Community 347 - "FinalCompetitorScore"
Cohesion: 0.13
Nodes (18): Placings, RankLadder, List, Dictionary, ImmutableArray, List, RankingEngine, RankLadder (+10 more)

### Community 348 - "Plan"
Cohesion: 0.17
Nodes (11): Amend a captured measurement, Before starting, Decisions settled before planning (user, 2026-08-18), Findings from reading the tree, Out of scope, Plan, Property-based invariants (CsCheck), Separation of duty — the open design question (+3 more)

### Community 349 - "Plan"
Cohesion: 0.17
Nodes (11): Before starting, Decisions settled before planning (user, 2026-08-21), Findings from reading the tree, Implementation notes (deviations from the plan as written), Out of scope, Plan, Property-based invariants (CsCheck), Story — The second Entry thread (annul and penalise) (+3 more)

### Community 350 - "Plan"
Cohesion: 0.17
Nodes (11): Consistency findings (settled 2026-09-13, user decision), House-keeping, Plan, Story — CI authoring-drift guard for the seed corpus, What, Why it matters, WI-1 — Emitter hardening (`tools/Soarscore.SeedData/Program.cs`), WI-2 — Check the corpus in (+3 more)

### Community 351 - "Story — Establish an executable GliderScore corpus manifest"
Cohesion: 0.17
Nodes (11): Acceptance criteria, Before starting, Completion, Debt reconciliation, Implementation outline, Old-to-new field record, Proof (existing behaviour, all active modes), Story — Establish an executable GliderScore corpus manifest (+3 more)

### Community 352 - "Story — Move the store adapters onto the JasperFx shared contracts"
Cohesion: 0.17
Nodes (11): Also done, not in the original plan, Before starting, Decision — `ReadAllAsync` stays, as a per-store method, Outcome — as built, 2026-08-16, Plan, Property-based testing, Story — Move the store adapters onto the JasperFx shared contracts, Two collisions worth knowing about (+3 more)

### Community 353 - "Story — Paper-convention encodings: an entered 0 on landing scores zero; a flight that reaches the horn earns no landing"
Cohesion: 0.17
Nodes (11): Alternative homes considered and set aside, As built (2026-09-28, accepted to completed 2026-09-29 — commit pending), Before starting, Cross-reference (house rule 2), Design questions to settle, NdcScore's part once it lands, Plan, Story — Paper-convention encodings: an entered 0 on landing scores zero; a flight that reaches the horn earns no landing (+3 more)

### Community 354 - "Story — Minimum score floor: a negative raw score records zero where the class states it"
Cohesion: 0.17
Nodes (11): Alternative homes considered and set aside, As built (2026-09-27), Before starting, Cross-reference (house rule 2), Design questions to settle, NdcScore's part once it lands, Plan, Story — Minimum score floor: a negative raw score records zero where the class states it (+3 more)

### Community 355 - "Story — Per-task-round group sizes for multi-task draws (F3B)"
Cohesion: 0.17
Nodes (11): Command, Completion record (2026-10-09), Constraints (binding), Contract, Dependency order, GliderScore / prescribe-draw precedent (checked, not assumed), Semantics (normative), Story — Per-task-round group sizes for multi-task draws (F3B) (+3 more)

### Community 356 - "Story — Per-term score breakdown on the wire (per-flight, generic)"
Cohesion: 0.17
Nodes (11): Acceptance, Alternative homes considered and set aside, Before starting, Cross-reference (house rule 2), Design questions — settled (owner, 2026-09-29), NdcScore's part once it lands, Plan, Story — Per-term score breakdown on the wire (per-flight, generic) (+3 more)

### Community 357 - "Story — Apply single-penalty exclusion per flight attempt, not per Entry"
Cohesion: 0.17
Nodes (11): Acceptance criteria, Before starting (kanban rule 8 — re-verify premises), Cross-reference check (house rule 2), Decisions, Gherkin scenario titles (feature file:, Invariants (named, one per line), Story — Apply single-penalty exclusion per flight attempt, not per Entry, Test plan (+3 more)

### Community 358 - "Raw score"
Cohesion: 0.17
Nodes (12): Duration time→points curve (`GetTimeScore` Case 1, `Scoring_MOD.vb:645–673`), F3K (`CalcRawScoreF3K`, `Scoring_MOD.vb:1467–1887`), F5K four-flights-in-four-columns packing and height bonus, Landing distance → points (`GetLandingBonus`, `Scoring_MOD.vb:726–803`), Per-family raw-score formulas (`Update_RawScore`, `Scoring_MOD.vb:137–244`; branch on `drv("TaskNo")` at :162), Raw score, Score pipeline and persistence, Unresolved (+4 more)

### Community 359 - "Story — Tape catalogue on the wire (seed + serve)"
Cohesion: 0.17
Nodes (11): Acceptance, Alternatives considered and set aside, Before starting, Cross-reference (house rule 2), Follow-up (not this story), Plan, Recommendation — Option A (read-only), not Option B, Story — Tape catalogue on the wire (seed + serve) (+3 more)

### Community 360 - "NDC Scoresheet v3 cross-reference — Soarscore vs the scoring spreadsheet"
Cohesion: 0.17
Nodes (11): ALES 123 (Class N) — sheets 1 and 2 vs `SeedNzNAles123`, ALES Radian (Class P) — sheet 5 vs `SeedNzPRadian`, Cross-cutting findings, F3K (NDC) — sheet 8 vs `SeedNzF3kNdc`, F5J (NDC) — sheet 7 vs `SeedF5jNdc`, Headline finding, NDC Scoresheet v3 cross-reference — Soarscore vs the scoring spreadsheet, Per-class findings (+3 more)

### Community 361 - "ICompetitionsQuery"
Cohesion: 0.16
Nodes (13): Denied, EntryRow, AuthzOutcome, CancellationToken, CompetitionRef, IServiceProvider, Task, CapturePolicyPolicy (+5 more)

### Community 362 - "ClassCorpusSeederHost"
Cohesion: 0.32
Nodes (7): CancellationToken, IConfiguration, ILogger, IServiceScopeFactory, LoggerMessage, Task, ClassCorpusSeederHost

### Community 363 - ".ConfigureCapturePolicy"
Cohesion: 0.33
Nodes (5): DateTimeOffset, Fact, InlineData, Theory, CapturePolicyDecideTests

### Community 364 - "Story — Check a GliderScore fixture's oracle against its own inputs when it is extracted"
Cohesion: 0.22
Nodes (8): Acceptance criteria, Before starting, Decisions (owner, 2026-11-18), Story — Check a GliderScore fixture's oracle against its own inputs when it is extracted, Test plan, What, Why it matters, Work items

### Community 365 - "PilotGroupUniqueNamePropertyTests"
Cohesion: 0.18
Nodes (9): IsCaseTwin, NameIndex, OwnerIndex, TargetIndex, ConcurrentDictionary, DateTimeOffset, Gen, Coverage (+1 more)

### Community 366 - "ComposedReadingScale"
Cohesion: 0.32
Nodes (6): ImmutableArray, Result, ComposedReadingScale, Awards, ReadingAward, TapeComposition

### Community 367 - "AGENTS.md — Soarscore"
Cohesion: 0.18
Nodes (11): AGENTS.md — Soarscore, Code comments, Core architectural law: Competition Class model vs. core system, House-keeping rules, Key constraints, Pointers, Repository map, Skills and subagents (+3 more)

### Community 368 - "Additional MSBuild anti-patterns"
Cohesion: 0.18
Nodes (11): Additional MSBuild anti-patterns, AP-16: Exec for string or path operations, AP-17: Updating an item before it exists, AP-18: Apparently redundant transitive project references, AP-19: Side effects during evaluation, AP-20: Platform-specific Exec without a platform contract, AP-21: An early property condition reads TargetFramework too soon, AP-22: Project instances with path-neutral global properties (+3 more)

### Community 369 - "MSBuild extension points"
Cohesion: 0.18
Nodes (11): Creating your own extension point, CustomBefore / CustomAfter hooks, Directory.Build discovery, Forwarding chain, Import gating and control properties, Import guard pattern, MSBuild extension points, NuGet package build extension layout (+3 more)

### Community 370 - "/start-story"
Cohesion: 0.18
Nodes (10): 1. Take the story, 2. Read the track, 3. Plan audit (full and standard) — no code until it is clean, 4. Contract (full — subagent **developer**), 5. Red (full — subagent **qa**, author mode), 6. Green (full and standard — subagent **developer**), 7. Tests (tests-only — subagent **qa**, tests-only mode), 8. Hand over (+2 more)

### Community 371 - "NZ Class M — ALES 200 (Altitude Limited Electric Soaring)"
Cohesion: 0.18
Nodes (11): 1. Pilot assignment to groups (the draw), 2. Launch (`NZ.7.4(b)`), 3. Data the timer / helper collects, 4. The task (`NZ.7.4(b)(vi)`, `(vii)`, `(xiii)`, `(xiv)`), 5. Group score (`NZ.7.4(d)`), 6. Round and final score, 7. Re-flights (`NZ.7.4(f)(xii)`), 8. NDC format (`NZ.7.4(h)`) — a different scoring pipeline (+3 more)

### Community 372 - "NZ Class P — ALES Radian (or similar 2 m all-foam electric glider)"
Cohesion: 0.18
Nodes (11): 1. Pilot assignment to groups (the draw) — **and the open problem**, 2. Launch (`NZ.7.7(e)(iv)`, `(vi)`, `(vii)`), 3. Data the timer / helper collects, 4. The task (`NZ.7.7(e)(iii)`), 5. Score (`NZ.7.7(e)(ix)`), 6. Rounds, 7. Re-flights (`NZ.7.7(e)(viii)`), 8. A defect in the rule text — `NZ.7.7(e)(x)` (+3 more)

### Community 373 - "Soarscore — Users"
Cohesion: 0.18
Nodes (10): 1. Organiser, 2. Contest Director, 3. Scorer, 5. Pilot / Competitor, Direct users, Indirect users, Multiple "Hats" Rule, Purpose (+2 more)

### Community 374 - "CapturePolicy"
Cohesion: 0.15
Nodes (13): IReadOnlyList, CapturePolicy, CapturePolicyMode, AllowList, AnyRegisteredPerson, CompetitorsOnly, OrganisersOnly, OwnEntryOnly (+5 more)

### Community 375 - "Story — Source an FAI-conformant F3K fixture (seed-definition parallel-run witness)"
Cohesion: 0.18
Nodes (10): Acceptance criteria, Before starting, Current delivery contract, Hunt state (2026-10-03 — no suitable source acquirable in-session; pair left unrunnable), Hunt state addendum (2026-10-03 — public-artifact triage; no outreach sent, nothing committed), Original discovery and acquisition proposal (2026-08-29), Requirements and verification, Story — Source an FAI-conformant F3K fixture (seed-definition parallel-run witness) (+2 more)

### Community 376 - "Drop-worst"
Cohesion: 0.18
Nodes (11): 1. Configuration source (Comps table), 2. `DropScoreOption` decode and gating, 3. Staged activation — how many drops at R rounds flown, 4. Selection basis (task-driven vs round-driven), 5. Tie-breaking among equal drop candidates — deterministic, 6. Marking and exclusion, 7. Re-flights, 8. F3K-gated variant (`f3kRecord`) (+3 more)

### Community 377 - "Story — New capture-policy modes: CompetitorsOnly and OwnEntryOnly"
Cohesion: 0.18
Nodes (10): Acceptance, Alternatives considered and set aside, Before starting, Decisions (settled 2026-10-08, implement as stated), Follow-up (not this story), Plan, Story — New capture-policy modes: CompetitorsOnly and OwnEntryOnly, Verified facts (traced 2026-10-07/08 at `9cab0e1`; re-verify before code) (+2 more)

### Community 378 - "Soarscore.Acceptance.Tests.csproj"
Cohesion: 0.18
Nodes (10): Microsoft.AspNetCore.Mvc.Testing, Reqnroll.xunit.v3, $(SoarscoreTargetFramework), AwesomeAssertions, Microsoft.IdentityModel.JsonWebTokens, Microsoft.NET.Test.Sdk, Testcontainers.PostgreSql, xunit.runner.visualstudio (+2 more)

### Community 379 - "4 F3J – RADIO CONTROLED THERMAL DURATION GLIDERS"
Cohesion: 0.04
Nodes (48): 4 F3J – RADIO CONTROLED THERMAL DURATION GLIDERS, F3J.10.10 Group Winner, F3J.10.11 Corrected Score, F3J.10.1 Flight Timing, F3J.10.2 Flight Time Recording, F3J.10.3 Overflying of the Working Time, F3J.10.4 Long Overflying, F3J.10.5 Landing Evaluation (+40 more)

### Community 380 - ".Build"
Cohesion: 0.24
Nodes (8): Competition, Competitors, DateTimeOffset, Dictionary, Fact, ImmutableArray, List, CompetitionRoundTotalsTests

### Community 381 - "Fixture → seed parallel-run mapping"
Cohesion: 0.18
Nodes (10): Citations (closed set), Closed vocabularies, Evidence bar, Fixture → seed parallel-run mapping, Fixture-to-seed coverage (generated, GS 04 Step 4), Pairs, Row schema, Runnability gates (+2 more)

### Community 382 - "Fixture → seed parallel-run mapping"
Cohesion: 0.18
Nodes (10): Citations (closed set), Closed vocabularies, Evidence bar, Fixture → seed parallel-run mapping, Fixture-to-seed coverage (generated, GS 04 Step 4), Pairs, Row schema, Runnability gates (+2 more)

### Community 383 - "GetCompetitionPenaltiesHandler"
Cohesion: 0.28
Nodes (10): PenaltyRow, CancellationToken, IEventStore, IReadOnlyList, List, RecordedEvent, Task, GetCompetitionPenalties (+2 more)

### Community 384 - "Soarscore.Infrastructure.Tests.csproj"
Cohesion: 0.18
Nodes (10): $(SoarscoreTargetFramework), AwesomeAssertions, CsCheck, Fisher, Marten, Microsoft.NET.Test.Sdk, Testcontainers.PostgreSql, xunit.runner.visualstudio (+2 more)

### Community 385 - "README.md"
Cohesion: 0.18
Nodes (6): NFR-1 — One centralised, flexible competition class model, NFR-2 — Additive-only extensibility for new competition types, NFR-3 — Core System Only, NFR-4 — No imposed ordering on score capture, Soarscore — Non-Functional Requirements, Teams are in MVP scope

### Community 386 - "dotnet/skills Marketplace"
Cohesion: 0.20
Nodes (9): Codex CLI, Common Exact Skill Routes, Copilot CLI and Claude Code, Cursor, dotnet/skills Marketplace, Individual Skill Fallback, Marketplace Identity, Plugin Catalog (+1 more)

### Community 387 - "LADR-0002 — Competition Class definition: representation, ingestion and identity"
Cohesion: 0.20
Nodes (9): 1. Users POST definitions, 2. Authoring: C# records, not a fluent DSL, 3. No notation parser in the core, 4. Ingestion — one path, 5. Identity: content hash, not versions, 6. Transcribing `seed-data/*.class`, 7. Citations are not in the model — decided, rejected, Decision (+1 more)

### Community 388 - "F5K — RC Electric Thermal Duration, Multiple-Task"
Cohesion: 0.20
Nodes (10): 1. Pilot assignment to groups (the draw), 2. Data the timer / helper collects, 3. Group score (`5.5.10.15`), 4. Round score, 5. Final classification (`5.5.10.16–10.18`), 6. Re-flights (`5.5.10.13`), F5K — RC Electric Thermal Duration, Multiple-Task, Nominal Launch Height (NLH) and launch points (`5.5.10.3–10.4`) (+2 more)

### Community 389 - "00-nz-general-rules.md"
Cohesion: 0.14
Nodes (14): 1. Scope and the FAI classes, 2. Official flight and repeat attempts (`NZ.3.6`, `NZ.3.7`), 3. Landing (`NZ.4.11`–`NZ.4.13`), 4. Contests (`NZ.4.14`), 5. Altitude limiters (`NZ.4.17`), 6. What this rulebook does not state, NZ Soaring — Generally Applicable Rules, Source references (+6 more)

### Community 390 - "NZ Class N — ALES 123 Open (Altitude Limited Electric Soaring)"
Cohesion: 0.20
Nodes (10): 1. Pilot assignment to groups (the draw), 2. Launch (`NZ.7.5(e)`, `(g)`, `(h)`), 3. Data the timer / helper collects, 4. The task (`NZ.7.5(d)`), 5. Score (`NZ.7.5(j)`), 6. Rounds, 7. Re-flights (`NZ.7.5(i)`), 8. What is not stated (+2 more)

### Community 391 - "Story — Re-read the team switches of the NZ master fixtures"
Cohesion: 0.18
Nodes (10): Acceptance criteria, Before starting, Decisions (owner, 2026-11-20), Premises re-checked (2026-11-20), Result (2026-11-23), Story — Re-read the team switches of the NZ master fixtures, Test plan, What (+2 more)

### Community 392 - "C.16.2 Requirements for radio control"
Cohesion: 0.20
Nodes (10): C.16.1 General requirements, C.16.2.1 Flight area, C.16.2.2 Transmitter pound, C.16.2.3 Spread spectrum transmitters, C.16.2.4 AM/FM transmitters, C.16.2.5 Detection of radio interference, C.16.2.6 Starting order, C.16.2.7 Other requirements (+2 more)

### Community 393 - "C.2.1 First category events"
Cohesion: 0.20
Nodes (10): C.2.1.1 World Championships, C.2.1.2 Continental Championships, C.2.1.3 World Air Games and World Games, C.2.1 First category events, C.2.2.1 Open International, C.2.2.2 International Series, C.2.2.3 World Cup, C.2.2 Second category events (+2 more)

### Community 394 - ".Build"
Cohesion: 0.20
Nodes (9): ConfigurationManager, IHttpMaxRequestBodySizeFeature, IOptionsMonitor, WebApplication, Composition, Fact, InvalidOperationException, JwtBearerOptions (+1 more)

### Community 395 - "5 F3K – RADIO CONTROL HAND LAUNCH GLIDERS"
Cohesion: 0.05
Nodes (38): 5 F3K – RADIO CONTROL HAND LAUNCH GLIDERS, F3K.10.1 Final score, F3K.10.2 Resolution of a tie, F3K.10.3 Fly-off, F3K.10.4 Team Classification, F3K.10 SCORING, F3K.1.1 Timekeepers, F3K.1.2 Helper (+30 more)

### Community 396 - ".AddEntryAndScoringHandlerRegistrations"
Cohesion: 0.11
Nodes (27): IQuery, IQueryHandler, IReadOnlyList, WebApplication, QueryEndpoints, IEventStore, PersonId, GetPersonEventLog (+19 more)

### Community 397 - "Story — Strengthen reconstructed GliderScore result oracles"
Cohesion: 0.20
Nodes (9): Acceptance criteria, Acquisition checklist, Acquisition pass 2026-10-04 (in-session, no fixture changes), Before starting, Completion, Per-report delivery, Story — Strengthen reconstructed GliderScore result oracles, What (+1 more)

### Community 398 - "Story — GliderScore webmine tool (read-only online comp acquisition)"
Cohesion: 0.20
Nodes (9): As built (2026-08-27), Before starting, Confidentiality, Open questions carried forward, Plan, Story — GliderScore webmine tool (read-only online comp acquisition), Validation of the mining approach (source cross-reference, 2026-08-26), What (+1 more)

### Community 399 - "Story — Extend complete result parity across the GliderScore corpus"
Cohesion: 0.20
Nodes (9): Acceptance criteria, Before starting, Boundaries and completion, Completion (2026-10-01), Implementation outline, Story — Extend complete result parity across the GliderScore corpus, Verification, What (+1 more)

### Community 400 - "Story — Make accepted GliderScore differences precise and executable"
Cohesion: 0.20
Nodes (9): Acceptance criteria, Before starting, Boundaries and follow-up, Completion (2026-10-01), Implementation outline, Story — Make accepted GliderScore differences precise and executable, Verification, What (+1 more)

### Community 401 - "Story — NZ NDC seed classes: X5J (Class O), F5J NDC, F5K NDC"
Cohesion: 0.20
Nodes (9): Before starting / cross-references (house rule 2), Completion note (2026-09-04), Interpretations made (no ruling requested; Pete may veto any), Plan, Related finding (out of scope here, filed in tech-debt), Rulebook defects found (left as written; NZMAA's to fix), Story — NZ NDC seed classes: X5J (Class O), F5J NDC, F5K NDC, What (+1 more)

### Community 402 - "Plan"
Cohesion: 0.20
Nodes (9): As built (2026-08-24), Decisions settled during planning (2026-08-24), Findings from reading the tree, Flights within an Entry can be recorded out of order, Out of scope, Plan, What, Why it matters (+1 more)

### Community 403 - "Scoring Service — Open Design Issues"
Cohesion: 0.20
Nodes (9): Issue #1: `CapScope.PerTask` — flight interpreter / flight selector interaction, Issue #2: `validWhen` evaluation semantics, Issue #3: `BestNFlights` AnyOrder target pairing algorithm, Issue #4: Measurement amendment resolution — where does it live?, Issue #5: `minValidResults` and group annulment — whose job?, Issue #6: `validWhen` and flight selection — what ordering?, Issue #7: `ResolvedTask` type placement, Issue #8: `ByTask` drop dimension — exact algorithm (+1 more)

### Community 404 - "required"
Cohesion: 0.20
Nodes (10): comparison, evidenceLinks, mode, modes, notes, oracleRef, replay, slug (+2 more)

### Community 405 - "corpus-registry.schema.json"
Cohesion: 0.18
Nodes (10): entries, schemaVersion, seeds, additionalProperties, description, $id, required, $schema (+2 more)

### Community 406 - "Soarscore.sln"
Cohesion: 0.25
Nodes (3): Microsoft.CodeAnalysis.CSharp, $(SoarscoreTargetFramework), Microsoft.NET.Sdk

### Community 407 - "Story — Rationalise the GliderScore replay harness"
Cohesion: 0.20
Nodes (9): Acceptance criteria, Before starting, Decisions (owner, 2026-11-16), Story — Rationalise the GliderScore replay harness, Test plan, What, Why it matters, WI-6 evidence (+1 more)

### Community 408 - ".DrawnF3BRound"
Cohesion: 0.32
Nodes (5): DateTimeOffset, Fact, Field, ImmutableArray, MultiTaskRoundDecideTests

### Community 409 - "Story — Add an NZ F3K seed class carrying GliderScore's F3K task table"
Cohesion: 0.13
Nodes (14): Acceptance criteria, Arithmetic differences to ledger or know (GS source vs seed task), Before starting, Corrections after the start audit (kanban rule 8, 2026-11-19), Corrections to the earlier text (kanban rule 8, 2026-11-18), Decisions (owner, 2026-11-18), How the existing fixtures pair with it (for the follow-on story), Per-code verdict (from the VB source) (+6 more)

### Community 410 - "properties"
Cohesion: 0.14
Nodes (14): properties, description, type, oracleRef, slug, sourceRef, uncoveredReason, description (+6 more)

### Community 411 - "fetch_comp.py"
Cohesion: 0.31
Nodes (9): _emitter(), _excerpt(), fetch_competition(), main(), _perform_fetch(), _ProtocolAbort, Exception, Run the four-step sequence plus WI-4 conversion for one CompID. Returns the… (+1 more)

### Community 412 - "Developer"
Cohesion: 0.22
Nodes (8): Analyser and suppression discipline, Before you say "done" — the fast loop, Build the least that meets the story (YAGNI), Developer, How to work, Test-first stories: the red tests are locked, Testing rules, Things analysers cannot see — check them yourself

### Community 413 - "Competition rules for RC soaring"
Cohesion: 0.22
Nodes (8): Auditing a change for compliance, Competition rules for RC soaring, Invariants — **FAI classes only**, Never `Read` a file in `source-docs/`, Retrieval ladder — stop at the first rung that answers the question, Rules → architecture, Rules for working with this corpus, The corpus

### Community 414 - "Choosing a CopyToOutputDirectory Mode"
Cohesion: 0.22
Nodes (9): Choosing a CopyToOutputDirectory Mode, Globally Softening `Always` with `$(SkipUnchangedFilesOnCopyAlways)`, How the Modes Flow Through the Build, `IfDifferent`: Copy When Different, in Either Direction, Overview, Quick Decision Guide, Verify the Choice, Version Requirement (+1 more)

### Community 415 - "CompetitionId"
Cohesion: 0.03
Nodes (120): Build, ICommand, ICommandHandler, WebApplication, WebApplication, CommandEndpoints, ICurrentUser, Actor (+112 more)

### Community 417 - "F3J — RC Thermal Duration Gliders"
Cohesion: 0.22
Nodes (9): 1. Pilot assignment to groups (the draw), 2. Data the timer / helper collects, 3. Group score (`F3J.10.10–10.11`), 4. Round score, 5. Final classification (`F3J.3.1`, `F3J.11`), 6. Re-flights (`F3J.4`, `F3J.5.2`), F3J — RC Thermal Duration Gliders, Penalty schedule (+1 more)

### Community 418 - "Story — Ladder flight selection (target advances only when reached)"
Cohesion: 0.20
Nodes (9): Acceptance criteria, Before starting, Decisions (owner, 2026-11-18), Re-verification (2026-11-18, GliderScore source at `gliderscore/GliderScore_Master/`), Story — Ladder flight selection (target advances only when reached), Test plan, What, Why it matters (+1 more)

### Community 419 - ".AddAuthServices"
Cohesion: 0.16
Nodes (11): ClassCorpusSeederHost, Soarscore.Infrastructure.Auth, RequestCaller, User, TapeCatalogueHost, CallerAccessToken, Token, HttpClient (+3 more)

### Community 420 - "C.13 REQUIREMENTS FOR ORGANISATION OF INTERNATIONAL EVENTS"
Cohesion: 0.22
Nodes (9): C.13.1 Organisation, C.13.2 Local rules, C.13.3 Number of entries, C.13.4 Entry forms, C.13.5 Junior classification in an Open International, C.13.6 Female classification in an Open International, C.13.7 Results of international events, C.13.8 Fuel (+1 more)

### Community 421 - "C.21 CIAM TROPHIES"
Cohesion: 0.22
Nodes (9): C.21.1 Registration of CIAM trophies, C.21.2 Acceptance of CIAM trophies, C.21.3 Award of CIAM trophies, C.21.4 CIAM trophies report forms, C.21.5 Championship trophies, C.21.6 World Cup trophies, C.21.7 Responsibilities of the holder of a CIAM trophy, C.21.8 Loss of a CIAM trophy (+1 more)

### Community 422 - "C.5.1 Competitor"
Cohesion: 0.22
Nodes (9): C.5.1.1 Age of participants for Junior World or Continental Championships, C.5.1.2 Builder of the model, C.5.1.3 Competitor's proxy and substitution of team members, C.5.1.4 Anti-Doping Policy for Competitors, C.5.1 Competitor, C.5.2 Team manager, C.5.3 National team for World and Continental Championships, C.5.4 Competitor Invitation Procedure Phases (+1 more)

### Community 423 - "5.5.3 CLASS F5A – RC ELECTRIC POWERED GPS MOTOR GLIDERS (PROVISIONAL RULE)"
Cohesion: 0.22
Nodes (9): 5.5.3.1 Definition, 5.5.3.2 Energy Management, 5.5.3.3 Course Layout, 5.5.3.4 Launching, 5.5.3.5 Distance Task, 5.5.3.6 Landing Task, 5.5.3.7 Contest organisation, 5.5.3.8 Scoring (+1 more)

### Community 424 - "5.5.4 CLASS F5B – RC ELECTRIC POWERED MULTI TASK GLIDERS"
Cohesion: 0.22
Nodes (9): 5.5.4.1 Definition, 5.5.4.2 Course Layout and Organisation, 5.5.4.3 F5B Contest Site Layout, 5.5.4.4 Scoring, 5.5.4.5 Launching, 5.5.4.6 Distance Task, 5.5.4.7 Duration and Landing Task, 5.5.4.8 Site (+1 more)

### Community 425 - "Story — Make the F5K snapshot comparison complete"
Cohesion: 0.22
Nodes (8): Acceptance criteria, Before starting, Completion, Implementation outline, Story — Make the F5K snapshot comparison complete, Verification, What, Why it matters

### Community 426 - "Story — Enforce the GliderScore corpus contract in CI"
Cohesion: 0.22
Nodes (8): Acceptance criteria, Before starting, Completion (2026-10-03), Implementation outline, Story — Enforce the GliderScore corpus contract in CI, Verification and completion, What, Why it matters

### Community 427 - "Story — Replay the F5K NI fixture under the canonical seed class"
Cohesion: 0.22
Nodes (8): Acceptance criteria, Before starting, Completion (2026-10-03), Implementation outline, Story — Replay the F5K NI fixture under the canonical seed class, Verification and completion, What, Why it matters

### Community 428 - "Story — Witness exceptional F5J scoring with the South Island seed run"
Cohesion: 0.22
Nodes (8): Acceptance criteria, Before starting, Completion (2026-10-04), Implementation outline, Story — Witness exceptional F5J scoring with the South Island seed run, Verification and completion, What, Why it matters

### Community 429 - "Story — NZ Class H seed class: Thermal 2 Metre"
Cohesion: 0.22
Nodes (8): Completion note (2026-09-27), Out of scope / follow-ups, Owner decisions (2026-09-27 — Pete; in-session Q&A), Plan, Story — NZ Class H seed class: Thermal 2 Metre, The model mapping, What, Why it matters

### Community 430 - "Story — NZ F3K NDC seed class"
Cohesion: 0.22
Nodes (8): Before starting (residual items for the builder), Build plan (WI-1 .. WI-4), Completion note (2026-08-30), Rulebook findings (verified against the corpus this session), Rulings (2026-08-30 — Pete; these supersede the story's earlier, Story — NZ F3K NDC seed class, What, Why it matters

### Community 431 - "Story — Deduct only one penalty when equal penalties share an exclusion group"
Cohesion: 0.22
Nodes (8): Acceptance criteria, Close-out (2026-10-27/28, /finish-story), Decisions (owner, 2026-10-27), Story — Deduct only one penalty when equal penalties share an exclusion group, Test plan, What, Why it matters, Work items

### Community 432 - "Ranking & tie-breaks"
Cohesion: 0.22
Nodes (9): Fly-off / preliminary-final override (note), `HiddenRanking` vs displayed `Rank`, Percent column, Ranking & tie-breaks, Sanity check vs sample comp (ALES, `/tmp/opencode/gs_data.json`), Sort-key spec (primary ladder), Team / Comp-Series / By-Task (note), THE LADDER — ordered comparisons (+1 more)

### Community 433 - "Story — One read for a task-round's entries with their flights"
Cohesion: 0.22
Nodes (8): Acceptance criteria, Before starting, Decisions (owner, 2026-10-26), Story — One read for a task-round's entries with their flights, Test plan, What, Why it matters, Work items

### Community 434 - "PenaltyPerAttemptTieBreakPropertyTests"
Cohesion: 0.26
Nodes (7): Deduction, Fact, Gen, ImmutableArray, PenaltyPerAttemptTieBreakPropertyTests, Ties, TotalAccrued

### Community 435 - "Story — Gate code complexity deterministically"
Cohesion: 0.22
Nodes (8): Acceptance criteria, Before starting, Decisions (owner, 2026-11-24), Story — Gate code complexity deterministically, Test plan, What, Why it matters, Work items

### Community 436 - ".BuildHost"
Cohesion: 0.31
Nodes (8): Catalogue, Host, Dictionary, Fact, InvalidOperationException, IServiceScopeFactory, Task, TapeCatalogueHostTests

### Community 437 - "SeedF5K"
Cohesion: 0.13
Nodes (15): ImmutableArray, SeedF5K, Catalogue, Definition, FlightMetrics, LaunchAltitude, LaunchBands, LaunchPenaltyOnlyBands (+7 more)

### Community 438 - ".ScoreWith"
Cohesion: 0.25
Nodes (8): Competition, DateTimeOffset, Fact, Func, Group, ImmutableArray, NormalisationGroupIsolationPropertyTests, World

### Community 439 - "ResultTests"
Cohesion: 0.33
Nodes (3): Fact, InvalidOperationException, ResultTests

### Community 440 - "ScoringCorpusPropertyTests"
Cohesion: 0.25
Nodes (7): DateTimeOffset, Fact, ImmutableArray, ImmutableDictionary, Name, Value, ScoringCorpusPropertyTests

### Community 441 - ".ApplyAsync"
Cohesion: 0.27
Nodes (9): CancellationToken, IDocumentOperations, IDocumentSession, IEvent, IReadOnlyList, Task, CompetitionCompetitorRowProjection, FisherCompetitionCompetitorRowProjection (+1 more)

### Community 442 - "Compliance check"
Cohesion: 0.25
Nodes (7): 1. Scope the check, 2. Pull the rules, 3. Verify numbers against source, 4. Check it against the architectural law, 5. Check it against the rest of the corpus, 6. Report, Compliance check

### Community 443 - "TieBreakOutcome"
Cohesion: 0.22
Nodes (9): DateTimeOffset, ImmutableArray, TieBreakOutcome, At, By, Directive, PhaseOrdinal, Placings (+1 more)

### Community 444 - "JasperFxEventStore"
Cohesion: 0.09
Nodes (23): ExpectedVersion, Any, IsAny, IsExact, IsNoStream, NoStream, Version, Kind (+15 more)

### Community 445 - "RC Soaring — Aggregate Boundaries"
Cohesion: 0.25
Nodes (8): 1. CompetitionClass — the rulebook library, 2. Person — a registered person, 3. Competition — the event structure, field and schedule, 4. Entry — the live flying record, 5. PilotGroup — an organiser's working set, RC Soaring — Aggregate Boundaries, Scoring is cross-aggregate (not a root), Why there are five roots, not four

### Community 446 - "F5J — RC Electric Powered Thermal Duration Gliders"
Cohesion: 0.25
Nodes (8): 1. Pilot assignment to groups (the draw), 2. Data the timer / helper collects, 3. Group score (`5.5.11.12`), 4. Round score, 5. Final classification (`5.5.11.13`), 6. Re-flights (`5.5.11.6`), F5J — RC Electric Powered Thermal Duration Gliders, Source references

### Community 447 - "3 General definitions"
Cohesion: 0.22
Nodes (9): 3.1 Definitions, 3.2 Characteristics, 3.3 Radio Control Transmitter, 3.4 Number of Models, Ownership and Operation, 3.5 Ballasting, 3.6 Official Flight, 3.7 Flight Annulment, 3.8 Transmitter Control (+1 more)

### Community 448 - "Story — A per-round running-total read"
Cohesion: 0.20
Nodes (9): Acceptance criteria, As built (2026-11-12), Before starting, Decisions (owner, 2026-11-12), Story — A per-round running-total read, Test plan, What, Why it matters (+1 more)

### Community 449 - "C.18 SAFETY"
Cohesion: 0.25
Nodes (8): C.18.1 Premise, C.18.2 Competence, C.18.3 Prohibited, C.18.4 Other requirements, C.18.5 Pre-flight checks, C.18.6 After launch of the model, C.18.7 Flying sites, C.18 SAFETY

### Community 450 - ".The_penalty_list_read_is_described_in_the_OpenAPI_document"
Cohesion: 0.50
Nodes (3): Fact, Task, CompetitionPenaltiesOpenApiTests

### Community 451 - "5.5.1 GENERAL RULES"
Cohesion: 0.25
Nodes (8): 5.5.1.1 Definition of Electric Powered Motor Gliders, 5.5.1.2 Builder of the Model Aircraft, 5.5.1.3 General Characteristics of RC Electric Powered Motor Gliders F5, 5.5.1.4 Energy Limiter/Logger, 5.5.1.5 Procedure for Limiter and Logger Checking, 5.5.1.6 Number of Model Aircraft, 5.5.1.7 Competitor and Helper, 5.5.1 GENERAL RULES

### Community 452 - "CompetitionEventLogEventStoreTests"
Cohesion: 0.35
Nodes (5): Fact, Guid, IReadOnlyList, Task, CompetitionEventLogEventStoreTests

### Community 453 - "GS ledger modes — strict/ledgered, per-entry disposition, corpus divergence report"
Cohesion: 0.25
Nodes (7): As built, Before starting, Decisions, GS ledger modes — strict/ledgered, per-entry disposition, corpus divergence report, Plan, What, Why it matters

### Community 454 - "Plan — Per-round parameter bindings"
Cohesion: 0.25
Nodes (7): Before starting, Plan — Per-round parameter bindings, Shape, as far as the prior thread's design settled it, The freeze rule — decided, What, Why it matters, Work items — as built

### Community 455 - "Remove `Flight.LaunchAt`"
Cohesion: 0.25
Nodes (7): Before starting, Blast radius, Remove `Flight.LaunchAt`, What, What was done, What was left alone, Why it matters

### Community 456 - "Precision & storage"
Cohesion: 0.25
Nodes (8): 1. `RoundNumber(Nbr As Double, Decs As Integer) As Double` — `GlobalFunctions_MOD.vb:3116-3134`, 2. `TruncateNumber(Nbr As Double, Decs As Integer) As Double` — `GlobalFunctions_MOD.vb:3155-3176`, 3. `Decs` range, 4. Stage-by-stage storage map (acceptance gate), 5. Config plumbing, 6. Comparator recommendation, Precision & storage, Unresolved

### Community 457 - "Plan"
Cohesion: 0.25
Nodes (8): Execution waves for sub-agents, Plan, WI-1 — RawScore composition, per task family, WI-2 — NormalisedScore: the group-score matrix, WI-3 — Precision, rounding, and storage map, WI-4 — Drop-worst: activation schedule and algorithm, WI-5 — Final ranking, tie-breaks, percent, fly-offs, WI-6 — Reconciliation gate and consolidation

### Community 458 - "Soarscore.Architecture.Tests.csproj"
Cohesion: 0.25
Nodes (7): TngTech.ArchUnitNET.xUnitV3, $(SoarscoreTargetFramework), AwesomeAssertions, Microsoft.NET.Test.Sdk, xunit.runner.visualstudio, xunit.v3, Microsoft.NET.Sdk

### Community 459 - "IDomainEvent"
Cohesion: 0.06
Nodes (51): Actor, Anonymous, System, CancellationToken, IClock, IEventStore, PersonId, SuppressMessage (+43 more)

### Community 460 - "webmine/ — GliderScore online competition acquisition (read-only)"
Cohesion: 0.25
Nodes (7): Etiquette and volumes, Layout, Permission state, Pipeline position, Usage, webmine/ — GliderScore online competition acquisition (read-only), Wire-format facts worth remembering (cited, not re-derived)

### Community 461 - "Story — One read for the recording status of every task-round"
Cohesion: 0.22
Nodes (8): Acceptance criteria, Before starting, Decisions (proposed by product owner, 2026-11-03 — owner approval pending), Story — One read for the recording status of every task-round, Test plan, What, Why it matters, Work items

### Community 462 - "Soarscore.Application.Tests.csproj"
Cohesion: 0.15
Nodes (11): $(SoarscoreTargetFramework), Microsoft.NET.Sdk, $(SoarscoreTargetFramework), AwesomeAssertions, CsCheck, Microsoft.NET.Test.Sdk, xunit.runner.visualstudio, xunit.v3 (+3 more)

### Community 463 - "Soarscore.Domain.Tests.csproj"
Cohesion: 0.25
Nodes (7): $(SoarscoreTargetFramework), AwesomeAssertions, CsCheck, Microsoft.NET.Test.Sdk, xunit.runner.visualstudio, xunit.v3, Microsoft.NET.Sdk

### Community 464 - "Architect"
Cohesion: 0.29
Nodes (6): Architect, Constraints that shape designs, Decision records and shape docs, Layer and store rules, The law you enforce above all, When auditing a story (the /start-story gate)

### Community 465 - "Code Reviewer"
Cohesion: 0.29
Nodes (6): Acceptance (folded in from the Product Owner), Also, Checklist, in priority order, Code Reviewer, Report, Scope

### Community 466 - "Techniques"
Cohesion: 0.29
Nodes (7): Audit the Dependency Graph, Build-Order-Only References, Disable Transitive Project References, Prevent Transitive Asset Flow, Remove Redundant Transitive References, Step 4: Dependency Graph Trimming, Techniques

### Community 467 - "MSBuild troubleshooting"
Cohesion: 0.29
Nodes (7): 1. Troubleshoot build issues, 2. Diagnose and improve build performance, 3. Review build authoring, Completion, MSBuild troubleshooting, Shared evidence and safety, Start with the task and evidence

### Community 468 - "Story — Declare a duration display hint on the metric definition"
Cohesion: 0.22
Nodes (8): Acceptance criteria, Before starting, Decisions (proposed by product owner, 2026-11-03 — owner approval pending), Story — Declare a duration display hint on the metric definition, Test plan, What, Why it matters, Work items

### Community 469 - "F3G.2 RULES FOR MULTI-TASK CONTESTS"
Cohesion: 0.20
Nodes (10): F3G.2.1 Definition, F3G.2.2 Launching / Relaunching, F3G.2.3 Task A – Duration, F3G.2.4 Task B Distance, F3G.2.5 Task C – Speed, F3G.2.6 Partial Scores, F3G.2.7 Total Score, F3G.2.8 Classification (+2 more)

### Community 470 - ".The_task_round_result_read_publishes_the_normalised_terms_on_each_flight"
Cohesion: 0.40
Nodes (4): Fact, JsonElement, Task, TaskRoundResultOpenApiTests

### Community 471 - "C.20 COMPLAINTS AND PROTESTS"
Cohesion: 0.29
Nodes (7): C.20.1.1 Complaints prior to an event, C.20.1.2 Complaints during an event, C.20.1 Complaints, C.20.2 Protests, C.20.3 Time limit for lodging protests, C.20.4 Appeals, C.20 COMPLAINTS AND PROTESTS

### Community 472 - "5.5.2 CONTEST RULES"
Cohesion: 0.29
Nodes (7): 5.5.2.1 Definition of an Official Flight, 5.5.2.2 Cancelling of a Flight and Disqualification, 5.5.2.3 Organisation of the Contest, 5.5.2.4 Organisation of Starts, 5.5.2.5 Processing of Energy Limiters, 5.5.2.6 Judging, 5.5.2 CONTEST RULES

### Community 473 - "Story — Mark the id `value` required in the OpenAPI document"
Cohesion: 0.22
Nodes (8): Acceptance criteria, Before starting, Decisions (proposed by product owner, 2026-11-03 — owner approval pending), Story — Mark the id `value` required in the OpenAPI document, Test plan, What, Why it matters, Work items

### Community 474 - "Story — Curate the second Nbr=3 team-standings witness"
Cohesion: 0.29
Nodes (6): Before starting, Delivery and acceptance (2026-10-01 refinement), Hunt state (2026-10-04 — no acquirable second witness; acquisition pending), Story — Curate the second Nbr=3 team-standings witness, What, Why it matters

### Community 475 - "Story — OmitFromTeamScore=true witness fixture"
Cohesion: 0.29
Nodes (6): Before starting, Delivery and acceptance (2026-10-01 refinement), Hunt state (2026-10-04 — no witness; acquisition pending), Story — OmitFromTeamScore=true witness fixture, What, Why it matters

### Community 476 - "Story stub - Jerilderie-2010 tape witness (50-f3j parallel run)"
Cohesion: 0.29
Nodes (6): Before starting, Delivery and acceptance (2026-10-01 refinement), Progress 2026-10-04 — non-gated work complete, pair still unrunnable (owner gate holds), Story stub - Jerilderie-2010 tape witness (50-f3j parallel run), What, Why it matters

### Community 477 - "Story — CORS for the NdcScore companion SPA"
Cohesion: 0.29
Nodes (6): Before starting, Plan — as built, Story — CORS for the NdcScore companion SPA, Verification, What, Why it matters

### Community 478 - "Story — F5K fixture from the GliderScore server DB export"
Cohesion: 0.29
Nodes (6): As built (2026-09-04), Before starting, Plan, Story — F5K fixture from the GliderScore server DB export, What, Why it matters

### Community 479 - "Normalisation"
Cohesion: 0.29
Nodes (7): Decision matrix — `GroupScoreOption` × task family × `varFltDednIdx`, Names and configuration plumbing, Normalisation, Re-run paths (who recomputes normalised scores), Shape of `Update_GroupScores` (`Scoring_MOD.vb:247-486`), Unresolved, Validation gate — sample comp reproduced from the matrix

### Community 480 - "Story — Seed the class corpus into a deployment at startup"
Cohesion: 0.29
Nodes (6): Design notes (settled while raising), Plan (as built), Story — Seed the class corpus into a deployment at startup, Verification, What, Why it matters

### Community 481 - "Story — Signed-width piecewise bands (the FAI F5K below-NLH bonus)"
Cohesion: 0.29
Nodes (6): Blast-radius audit (all 12 `T.Piecewise` call sites), Completion note (2026-09-04), Plan, Story — Signed-width piecewise bands (the FAI F5K below-NLH bonus), What, Why it matters

### Community 482 - "Story — UI prerequisite: production OIDC sign-in that works with a real Auth0 tenant"
Cohesion: 0.29
Nodes (6): Acceptance, Before starting, Completion, Story — UI prerequisite: production OIDC sign-in that works with a real Auth0 tenant, What, Why it matters

### Community 483 - "Soarscore.Api.csproj"
Cohesion: 0.29
Nodes (6): Microsoft.AspNetCore.Authentication.JwtBearer, Microsoft.AspNetCore.OpenApi, Swashbuckle.AspNetCore.SwaggerUI, Microsoft.NET.Sdk.Web, $(SoarscoreTargetFramework), Microsoft.IdentityModel.JsonWebTokens

### Community 484 - "Soarscore.Infrastructure.csproj"
Cohesion: 0.29
Nodes (6): Microsoft.Data.Sqlite, Npgsql, $(SoarscoreTargetFramework), Fisher, Marten, Microsoft.NET.Sdk

### Community 485 - "test-lock.js"
Cohesion: 0.48
Nodes (6): EDIT_TOOLS, guard(), lockedPaths(), server(), setup(), targets()

### Community 486 - "comparison"
Cohesion: 0.29
Nodes (7): grains, additionalProperties, properties, required, type, comparison, grains

### Community 487 - "Story — Own the restored penalty declaration-order tie-break and finish proving it"
Cohesion: 0.18
Nodes (10): Acceptance criteria, Before starting (kanban rule 8) — re-verified 2026-10-30 on master tip, Close-out evidence (2026-10-30), Cross-reference check (house rule 2, 2026-10-30), Decisions (owner, 2026-10-30), Story — Own the restored penalty declaration-order tie-break and finish proving it, Test plan, What (+2 more)

### Community 488 - ".Apply"
Cohesion: 0.19
Nodes (8): ClassDefinitionProjection, CancellationToken, IEvent, IReadOnlyList, Task, ArgumentException, Fact, ClassDefinitionProjectionTests

### Community 489 - "Story stub - Hide selected competition classes and tapes from the API"
Cohesion: 0.33
Nodes (5): Before starting, Open questions (owner), Story stub - Hide selected competition classes and tapes from the API, What, Why it matters

### Community 490 - "items"
Cohesion: 0.18
Nodes (14): items, description, items, type, additionalProperties, then, type, items (+6 more)

### Community 491 - "properties"
Cohesion: 0.20
Nodes (10): type, properties, entries, schemaVersion, seeds, const, description, type (+2 more)

### Community 492 - "properties"
Cohesion: 0.25
Nodes (8): parallelRun, replay, roundParameterBinds, sameRoundReflights, syntheticSlots, additionalProperties, properties, type

### Community 493 - "PrescribedGroup"
Cohesion: 0.13
Nodes (18): Mutation, IReadOnlyList, PrescribedGroup, DummyCount, Size, PrescribedRound, DummySlot, DateTimeOffset (+10 more)

### Community 494 - "GliderScore fixture corpus index"
Cohesion: 0.29
Nodes (6): Column migration (GS 04 Step 5), Competitions, Complete-result oracle coverage (GS 02, 2026-10-01), Diversity wanted, GliderScore fixture corpus index, Standing skip reasons

### Community 495 - "AdoptedRules"
Cohesion: 0.07
Nodes (19): AdoptedRules, AdoptedAt, Definition, SourceClassId, SourceVersion, AdoptedRules, EntryQuery, FakeEventStore (+11 more)

### Community 496 - "LayerRuleTests"
Cohesion: 0.47
Nodes (3): Architecture, Fact, LayerRuleTests

### Community 497 - "PerTaskGroupSizesSteps"
Cohesion: 0.21
Nodes (10): CompetitionId, Given, HttpClient, HttpResponseMessage, Table, Task, Then, When (+2 more)

### Community 498 - "Story — Add F3B competitions to the GliderScore corpus and parallel-run them against the F3B seed"
Cohesion: 0.15
Nodes (12): Acceptance criteria, Conflicts and gaps (none reconciled silently), Decisions (owner, 2026-11-16), Dependency order, Premises re-verified 2026-11-16 (kanban rule 8), Story — Add F3B competitions to the GliderScore corpus and parallel-run them against the F3B seed, Test plan, The NZ candidates vetted against Decision 1 (re-vetted 2026-11-16) (+4 more)

### Community 499 - "RegisterCompetitorPropertyTests"
Cohesion: 0.24
Nodes (7): DateTimeOffset, Fact, FakeEventStore, Gen, Index, IsBogus, RegisterCompetitorPropertyTests

### Community 500 - "/finish-story"
Cohesion: 0.33
Nodes (5): 1. The full gate — once, 2. Gates — by track, in parallel, 3. Every finding is fixed or recorded, 4. Close, /finish-story

### Community 501 - "Analyzing MSBuild failures with binary logs"
Cohesion: 0.33
Nodes (6): Analyzing MSBuild failures with binary logs, Before analysis, Find independent causes, Inspect the replayed text, Replay a binary log, Verify and report

### Community 502 - "Step 1: Establish a Performance Baseline"
Cohesion: 0.33
Nodes (6): Cold Build (First Build), No-Op Build (Nothing Changed), Recording Baselines, Step 1: Establish a Performance Baseline, Warm Build (Incremental Build), What Good Looks Like

### Community 503 - "Product Owner"
Cohesion: 0.33
Nodes (5): Product Owner, Sources of truth (read the relevant part, not the whole file), When accepting a finished story (the /finish-story gate), When auditing a story (the /start-story gate), When writing or refining a story

### Community 504 - "QA"
Cohesion: 0.33
Nodes (5): Author mode (red phase), QA, Test what the story promises, no more (YAGNI), Tests-only mode (a tests-only story), Verify mode (/finish-story)

### Community 505 - "Story — Expose the normalised-term breakdown per entry on the task-round result"
Cohesion: 0.17
Nodes (11): Acceptance criteria, Before starting, Decisions (owner, 2026-11-12), Gates (2026-11-12), Invariants (named, one per line), Scenarios, Story — Expose the normalised-term breakdown per entry on the task-round result, Test plan (+3 more)

### Community 506 - "LADR-0003 — Library choices"
Cohesion: 0.33
Nodes (5): Choices, Closed — `System.Text.Json` and the class-definition hierarchy, Deliberately not used, LADR-0003 — Library choices, Open

### Community 507 - "Story — A dummy flight completes a regular group"
Cohesion: 0.22
Nodes (8): Acceptance criteria, Before starting, Decisions (owner, 2026-11-24 / 25), Story — A dummy flight completes a regular group, Test plan, What, Why it matters, Work items

### Community 508 - "Add a GliderScore comp's oracle from the report proxy"
Cohesion: 0.33
Nodes (5): Add a GliderScore comp's oracle from the report proxy, Doing several comps at once, Per-comp steps, Proof, When something does not match

### Community 509 - "C.19.1 Penalties imposed by the Contest Director"
Cohesion: 0.33
Nodes (6): C.19.1.1 Range of penalties imposed by the Contest Director with the consent of the FAI Jury, C.19.1.2 Information and publication, C.19.1 Penalties imposed by the Contest Director, C.19.2.1 Types of penalties imposed by CIAM Bureau, C.19.2 Penalties imposed by CIAM Bureau, C.19 PENALTIES

### Community 510 - "C.7 CONTEST OFFICIALS"
Cohesion: 0.33
Nodes (6): C.7.1 FAI Jury, C.7.2 FAI Jury at World and Continental Championships & WAG, C.7.3 FAI Jury at Open International, C.7.4 World Cup Board, C.7.5 Contest officials, C.7 CONTEST OFFICIALS

### Community 511 - ".Write"
Cohesion: 0.07
Nodes (20): Lock, SortedDictionary, SortedSet, IReadOnlyDictionary, JsonSerializerOptions, ComparedCellsRecorder, AfterTestRun, SuppressMessage (+12 more)

### Community 512 - "GS vs SS comparison page"
Cohesion: 0.33
Nodes (5): Adding a family or a fixture, Gotchas, GS vs SS comparison page, How the numbers are made (no engine run), Run it

### Community 513 - "Story stub - F5J non-mandated instrument disclosure"
Cohesion: 0.33
Nodes (5): Before starting, Decided (2026-09-09, interim), Story stub - F5J non-mandated instrument disclosure, What, Why it matters

### Community 514 - "A recorded-at time on every event-log event"
Cohesion: 0.33
Nodes (5): A recorded-at time on every event-log event, Before starting, What, Why it matters, Work items

### Community 515 - "Story — Coverage: normalisation is per group, not per round"
Cohesion: 0.33
Nodes (5): As built — notes, Deferred, Story — Coverage: normalisation is per group, not per round, What, Why it mattered

### Community 516 - "Story — Secure automatic identity linking (email-ownership guard)"
Cohesion: 0.33
Nodes (5): Before starting, Completion note (2026-10-19) — closed stale, no code changes, Story — Secure automatic identity linking (email-ownership guard), What, Why it matters

### Community 517 - "Story — Tape-measure scale: a generic distance-marked instrument so every contest declares how landing was measured"
Cohesion: 0.33
Nodes (5): Before starting, Plan sketch (grows here), Story — Tape-measure scale: a generic distance-marked instrument so every contest declares how landing was measured, What, Why it matters

### Community 518 - "Story — UI prerequisite: competition roster read for non-organisers"
Cohesion: 0.33
Nodes (5): Acceptance, Before starting, Story — UI prerequisite: competition roster read for non-organisers, What, Why it matters

### Community 519 - "Story — UI prerequisite: CORS origins for SoarscoreUI"
Cohesion: 0.33
Nodes (5): Acceptance, Before starting, Story — UI prerequisite: CORS origins for SoarscoreUI, What, Why it matters

### Community 520 - "Story — UI prerequisite: `POST /link-sign-in` accepts an empty body"
Cohesion: 0.33
Nodes (5): Acceptance, Before starting, Story — UI prerequisite: `POST /link-sign-in` accepts an empty body, What, Why it matters

### Community 521 - "Story — UI prerequisite: typed OpenAPI responses and strict numbers"
Cohesion: 0.33
Nodes (5): Acceptance, Before starting, Story — UI prerequisite: typed OpenAPI responses and strict numbers, What, Why it matters

### Community 522 - "Story — Widen the audit endpoint to person and class streams"
Cohesion: 0.33
Nodes (5): Before starting, Outcome (2026-10-21), Story — Widen the audit endpoint to person and class streams, What, Why it matters

### Community 523 - "status"
Cohesion: 0.18
Nodes (11): active, skipped, status, properties, required, if, status, const (+3 more)

### Community 524 - "extract.py"
Cohesion: 0.29
Nodes (11): encode(), extract_table(), _install_tolerant_parser_patch(), load_recovered_texts(), main(), merge_recovered_texts(), Merge the recovered variable-length Text columns into the Comps payload. Per-…, Monkeypatch AccessTable._parse_row, and only that. (+3 more)

### Community 525 - "DropTieBreak"
Cohesion: 0.38
Nodes (8): aggregate, dropped, DropTieBreak, Earliest, Latest, ImmutableArray, List, PhaseAggregator

### Community 526 - "Seed classes — the authoring source"
Cohesion: 0.33
Nodes (5): Checking for drift, Running it, Seed classes — the authoring source, Status of the transcription, Writing a class

### Community 527 - "End User"
Cohesion: 0.40
Nodes (4): End User, Report, The cast, Walk the contest day

### Community 528 - "Step 2: Artifacts Output Layout"
Cohesion: 0.40
Nodes (5): Before vs After, Benefits, Customizing, Enabling Artifacts Output, Step 2: Artifacts Output Layout

### Community 529 - ".Compute_against_a_hand_built_three_round_fixture_matches_hand_computed_counts"
Cohesion: 0.33
Nodes (5): Dictionary, Fact, Group, Round, PairwiseCoOccurrenceTests

### Community 530 - "Story — Auth0 client registration automation (Management API)"
Cohesion: 0.40
Nodes (4): Before starting, Story — Auth0 client registration automation (Management API), What, Why it matters

### Community 531 - "Story — Bulk register from a pilot group"
Cohesion: 0.40
Nodes (4): Before starting, Story — Bulk register from a pilot group, What, Why it matters

### Community 532 - "Stub — christchurch teams method split (NbrForTeamScore≠3)"
Cohesion: 0.40
Nodes (4): Scope, Stub — christchurch teams method split (NbrForTeamScore≠3), What, Why it matters

### Community 533 - "Story — Let the organiser set group size on the draw screen"
Cohesion: 0.40
Nodes (4): Before starting, Story — Let the organiser set group size on the draw screen, What, Why it matters

### Community 534 - "Story stub - f3j-international-flyoff parallel-run witness"
Cohesion: 0.40
Nodes (4): Before starting, Story stub - f3j-international-flyoff parallel-run witness, What, Why it matters

### Community 535 - "Story — F5J 5.5.11.1 h) iii: start height reset to "---" zeroes the flight (droppable, local rule)"
Cohesion: 0.40
Nodes (4): Before starting, Story — F5J 5.5.11.1 h) iii: start height reset to "---" zeroes the flight (droppable, local rule), What, Why it matters

### Community 536 - "Story — F5K 5.5.10.13 ii: launch altitude not recorded ⇒ re-flight entitlement"
Cohesion: 0.40
Nodes (4): Before starting, Story — F5K 5.5.10.13 ii: launch altitude not recorded ⇒ re-flight entitlement, What, Why it matters

### Community 537 - "Story — Internationalisation: multiple languages"
Cohesion: 0.40
Nodes (4): Before starting, Story — Internationalisation: multiple languages, What, Why it matters

### Community 538 - "Story — Invite email delivery (organiser invite → email)"
Cohesion: 0.40
Nodes (4): Before starting, Story — Invite email delivery (organiser invite → email), What, Why it matters

### Community 539 - "Story — Declare a metric's role in the class model, retiring the engine's `flightTime` name test"
Cohesion: 0.40
Nodes (4): Before starting, Story — Declare a metric's role in the class model, retiring the engine's `flightTime` name test, What, Why it matters

### Community 540 - "Story — Public read surface (per-query opt-outs from Authenticated)"
Cohesion: 0.40
Nodes (4): Before starting, Story — Public read surface (per-query opt-outs from Authenticated), What, Why it matters

### Community 541 - "DrawPhase"
Cohesion: 0.42
Nodes (5): IReadOnlyList, DrawPhase, Fact, JsonSerializerOptions, DrawPhaseJsonTests

### Community 542 - "Story — Scoped read policies for integrations (per-client read scoping)"
Cohesion: 0.40
Nodes (4): Before starting, Story — Scoped read policies for integrations (per-client read scoping), What, Why it matters

### Community 543 - "Story — Self-service competitor actions (self-entry, self-withdrawal)"
Cohesion: 0.40
Nodes (4): Before starting, Story — Self-service competitor actions (self-entry, self-withdrawal), What, Why it matters

### Community 544 - "Story — Shared / club-visible pilot groups"
Cohesion: 0.40
Nodes (4): Before starting, Story — Shared / club-visible pilot groups, What, Why it matters

### Community 545 - "Story — Token exchange federation (RFC 8693) for integrators' own IdPs"
Cohesion: 0.40
Nodes (4): Before starting, Story — Token exchange federation (RFC 8693) for integrators' own IdPs, What, Why it matters

### Community 546 - "Story — Unlink identity and account recovery"
Cohesion: 0.40
Nodes (4): Before starting, Story — Unlink identity and account recovery, What, Why it matters

### Community 547 - "Story — webmine agent-skill wrapper"
Cohesion: 0.40
Nodes (4): Before starting, Story — webmine agent-skill wrapper, What, Why it matters

### Community 548 - "Blocked — GS 06 follow-up: independent result-report acquisition (5 NZ fixtures)"
Cohesion: 0.40
Nodes (4): Acceptance, Blocked — GS 06 follow-up: independent result-report acquisition (5 NZ fixtures), Scope, Unblock routes (in order)

### Community 549 - "Blocked — GS 11 follow-up: second Nbr=3 team-witness acquisition"
Cohesion: 0.40
Nodes (4): Acceptance, Blocked — GS 11 follow-up: second Nbr=3 team-witness acquisition, Scope, Unblock routes (in order)

### Community 550 - "Blocked — GS 12 follow-up: OmitFromTeamScore=true witness acquisition"
Cohesion: 0.40
Nodes (4): Acceptance, Blocked — GS 12 follow-up: OmitFromTeamScore=true witness acquisition, Scope, Unblock routes (in order)

### Community 551 - "Story — Resolve GliderScore scoring arithmetic from source"
Cohesion: 0.40
Nodes (4): Before starting, Story — Resolve GliderScore scoring arithmetic from source, What, Why it matters

### Community 552 - "Findings"
Cohesion: 0.40
Nodes (5): Divergences from FAI/NZ rules, Findings, Formula narrative (consolidated), Handoff notes, Reconciliation result

### Community 554 - "TapeCatalogueHost"
Cohesion: 0.28
Nodes (8): IHostedService, CancellationToken, IConfiguration, ILogger, IServiceScopeFactory, LoggerMessage, Task, TapeCatalogueHost

### Community 555 - "PilotGroupMemberSetPropertyTests"
Cohesion: 0.20
Nodes (8): ConcurrentDictionary, DateTimeOffset, Fact, Gen, Index, Kind, Coverage, PilotGroupMemberSetPropertyTests

### Community 556 - "7 New Zealand Electric Classes"
Cohesion: 0.20
Nodes (10): 7.1 Class E – 7 X 7 Thermal Electric Duration, 7.2 Class E2 – Thermal Electric Duration Precision Gliders, 7.3 Speed 400 Pylon Racing – Provisional Rules, 7.4 Class M – ALES 200 (Altitude Limited Electric Soaring), 7.5 Class N – ALES Open (Altitude Limited Electric Soaring), 7.6 Class O – X5J Unlimited, 7.7 Class P – ALES Radian (or similar 2m All Foam Electric Glider), 7.8 Class Q – NZ F5K (Hand Launch Electric Glider) (+2 more)

### Community 557 - "LadderFlights"
Cohesion: 0.22
Nodes (9): ScoreTerm&gt;, LadderFlights, Count, StartTarget, Step, Fact, InlineData, Theory (+1 more)

### Community 558 - "CompetitionReplaceTaskRoundPropertyTests"
Cohesion: 0.13
Nodes (15): EventKind, phaseCount, roundsPerPhase, targetPhase, targetTaskRound, taskRoundsPerRound, Gen, kind (+7 more)

### Community 559 - "Working the board"
Cohesion: 0.50
Nodes (3): Rules, Story template, Working the board

### Community 560 - "Generate binary logs"
Cohesion: 0.50
Nodes (4): Generate binary logs, Preserve the operation, Privacy and retention, Verify the artifact, including on failure

### Community 561 - "C.10 NUMBER OF MODELS ELIGIBLE FOR ENTRY"
Cohesion: 0.50
Nodes (4): C.10.1 Class F - Model aircraft, C.10.2 Class S - Space models, C.10.3 General requirements, C.10 NUMBER OF MODELS ELIGIBLE FOR ENTRY

### Community 562 - "C.15.6 Classification"
Cohesion: 0.50
Nodes (4): C.15.6.1 Individual classification, C.15.6.2 National team classification, C.15.6.3 Overall classification in multiple contest categories, C.15.6 Classification

### Community 563 - "5.5.11.1 General Rules"
Cohesion: 0.50
Nodes (4): 5.5.11.1.1 Definition of a Radio Controlled Glider with Electric Motor, 5.5.11.1.2 Prefabrication of the Model Aircraft, 5.5.11.1.3 Characteristics of Radio Controlled Gliders with electric motor and altimeter/motor run, 5.5.11.1 General Rules

### Community 564 - "Story stub - F5K NATs 2025 (NZ master comp 148) parity and parallel run"
Cohesion: 0.17
Nodes (11): Acceptance criteria, Before starting, Completion note (2026-11-24), Cross-reference (house rule 2), Decisions (owner, 2026-11-23), Premises re-verified 2026-11-23 (kanban rule 8), Story stub - F5K NATs 2025 (NZ master comp 148) parity and parallel run, Test plan (+3 more)

### Community 565 - "Entries/TestDoubles.cs"
Cohesion: 0.18
Nodes (10): IClock, DateTimeOffset, FakeClock, UtcNow, DateTimeOffset, FakeClock, UtcNow, DateTimeOffset (+2 more)

### Community 566 - "seed"
Cohesion: 0.29
Nodes (7): character, seed, why, description, pattern, type, properties

### Community 567 - "GliderScore fixture corpus index"
Cohesion: 0.29
Nodes (6): Column migration (GS 04 Step 5), Competitions, Complete-result oracle coverage (GS 02, 2026-10-01), Diversity wanted, GliderScore fixture corpus index, Standing skip reasons

### Community 568 - "seedPairing"
Cohesion: 0.25
Nodes (8): character, seed, why, seedPairing, additionalProperties, description, required, type

### Community 569 - "Story stub - 2020 NATS ALES 200 (NZ master comp 46) parity and parallel run"
Cohesion: 0.18
Nodes (10): Acceptance criteria, Completion note (2026-11-24), Cross-reference (house rule 2), Decisions, Premises re-verified 2026-11-24 (kanban rule 8), Story stub - 2020 NATS ALES 200 (NZ master comp 46) parity and parallel run, Test plan, What (+2 more)

### Community 570 - ".AppendAsync"
Cohesion: 0.09
Nodes (31): Seeded, EntryViewBuilder, CancellationToken, DateTimeOffset, IEventStore, ImmutableArray, Task, EntryFlightView (+23 more)

### Community 571 - "EventLogNames"
Cohesion: 0.22
Nodes (6): CancellationToken, Competition, IReadOnlyDictionary, Task, EventLogNames, EventLogSummariser

### Community 572 - "SeedF3J"
Cohesion: 0.22
Nodes (7): ImmutableArray, SeedF3J, Definition, FlightMetrics, FlyoffTaskD, LandingRows, TaskD

### Community 576 - "TieBreakDirective"
Cohesion: 0.36
Nodes (7): BestDroppedScore, ClassificationRounds, EqualPlaces, QualifyingPosition, SourcePhaseOrdinal, TieBreakDirective, UndefinedRequiresRuling

### Community 577 - "Competition Rules — Generally Applicable (all contest types)"
Cohesion: 0.22
Nodes (9): 1. Pilot assignment to groups (the draw), 2. Data the timer / helper collects, 3. Group score (normalisation), 4. Round score, 5. Final classification (common), 6. Penalties (common), 7. Re-flights (common pattern), Competition Rules — Generally Applicable (all contest types) (+1 more)

### Community 600 - "F5L — RC Electric Thermal Gliders, RES"
Cohesion: 0.25
Nodes (8): 1. Pilot assignment to groups (the draw), 2. Data the timer / helper collects, 3. Group score (`5.5.12.11`), 4. Round score, 5. Final classification (`5.5.12.12`), 6. Re-flights (`5.5.12.9`), F5L — RC Electric Thermal Gliders, RES, Source references

### Community 601 - "TeamContributionState"
Cohesion: 0.25
Nodes (8): TeamContributionState, Contributor, EligibleNotCounting, Ineligible, NoScoreYet, TeamMemberContribution, CompetitorRef, State

### Community 602 - ".TransformAsync"
Cohesion: 0.25
Nodes (6): IOpenApiDocumentTransformer, OpenApiDocument, OpenApiDocumentTransformerContext, CancellationToken, Task, BearerSecurityScheme

### Community 603 - ".ApplyAsync"
Cohesion: 0.29
Nodes (6): CancellationToken, IEvent, IReadOnlyList, PersonId, Task, PersonIdentityProjection

### Community 604 - "Story — Pair the GliderScore F3K fixtures with the NZ F3K GliderScore seed"
Cohesion: 0.18
Nodes (10): Acceptance criteria, Completion note (2026-11-20), Cross-reference (house rule 2), Decisions (owner, 2026-11-19), Premises re-verified 2026-11-19 (kanban rule 8), Story — Pair the GliderScore F3K fixtures with the NZ F3K GliderScore seed, Test plan, What (+2 more)

### Community 605 - "CapturePolicyEventJsonTests"
Cohesion: 0.29
Nodes (6): Action, DateTimeOffset, Fact, InlineData, Theory, CapturePolicyEventJsonTests

### Community 606 - "Soarscore.Application.Queries.People"
Cohesion: 0.04
Nodes (40): Alias, Soarscore.Acceptance.Tests.Tapes, Soarscore.Application.Seeding, Soarscore.Application.Tests.Tapes, Soarscore.Application.Tests.Seeding, Soarscore.Application.Tests.Auth, Soarscore.Infrastructure.People, Soarscore.Application.Common.PilotGroups (+32 more)

### Community 607 - "ScoringRefusalErrorsSteps"
Cohesion: 0.23
Nodes (7): CompetitionId, Given, HttpClient, HttpResponseMessage, Task, ScoringRefusalErrorsSteps, Client

### Community 608 - "F3B — RC Multi-Task Gliders"
Cohesion: 0.22
Nodes (9): 1. Pilot assignment to groups (the draw), 2. Data the timer / helper collects, 3. Group score — three partial scores (`F3B.2.6`), 4. Round score (`F3B.2.7`), 5. Final classification (`F3B.2.8`), 6. Re-flights (`F3B.1.5`, `F3B.1.11`), F3B — RC Multi-Task Gliders, Penalty schedule (+1 more)

### Community 609 - "Story — Unify the parity and parallel-run comparators"
Cohesion: 0.20
Nodes (9): Acceptance criteria, Cross-references (house rule 2), Decisions (owner, 2026-11-16), Premises re-verified 2026-11-16 (kanban rule 8) — corrections to the stub, Story — Unify the parity and parallel-run comparators, Test plan, What, Why it matters (+1 more)

### Community 610 - "ClassDefinitionValidationPropertyTests"
Cohesion: 0.28
Nodes (6): ExpectedCode, Definition, Fact, Func, Gen, ClassDefinitionValidationPropertyTests

### Community 611 - "Story — List a competition's penalties in a read"
Cohesion: 0.22
Nodes (8): Acceptance criteria, Before starting, Decisions (owner, 2026-11-04), Story — List a competition's penalties in a read, Test plan, What, Why it matters, Work items

### Community 612 - "1 Soaring General Rules"
Cohesion: 0.22
Nodes (9): 1.1 Preface, 1.2 F3J – RC Thermal Gliders, 1.3 F3B – RC Multitask Gliders, 1.4 F5B – RC Electric powered Motor Gliders, 1.5 F3F – RC Slope Soaring Gliders, 1.6 F3K – RC Hand Launch Gliders, 1.7 F5J – RC Electric powered Thermal Duration Gliders, 1.8 F5K – RC Electric powered Hand Launch Gliders (+1 more)

### Community 613 - "Story — Split the over-long methods and enforce MA0051"
Cohesion: 0.22
Nodes (8): Acceptance criteria, Before starting, Decisions (owner, 2026-11-24), Story — Split the over-long methods and enforce MA0051, Test plan, What, Why it matters, Work items

### Community 614 - "RecordDiscretionaryPenaltyDecideTests"
Cohesion: 0.17
Nodes (11): PenaltyEffect, DeductPoints, Disqualify, ZeroFlight, ZeroRound, ZeroTask, DateTimeOffset, Fact (+3 more)

### Community 615 - "RC Soaring Competitions — Domain Class Diagram"
Cohesion: 0.33
Nodes (6): 1. The competition spine, 2. Competition Class — structure, 3. Competition Class — the scoring vocabulary, 4. Scoring, Modelling notes, RC Soaring Competitions — Domain Class Diagram

### Community 616 - "Story — Close two F3B seed gaps found by replaying real F3B competitions"
Cohesion: 0.17
Nodes (11): Acceptance criteria, Before starting, Corrections (2026-11-17, plan audit, owner-approved), Decisions (owner, 2026-11-16), Premises verified (2026-11-16, against the tree), Story — Close two F3B seed gaps found by replaying real F3B competitions, Test plan, Tests that must change deliberately (+3 more)

### Community 617 - "Group"
Cohesion: 0.08
Nodes (24): Input, Group, CompetitorRefs, Dummies, Id, Kind, Ordinal, DummyDraw (+16 more)

### Community 618 - "Story stub - NATS NZ eRES 2024 (NZ master comp 128, F5L) parity and parallel run"
Cohesion: 0.18
Nodes (10): Acceptance criteria, Completion note (2026-11-24), Cross-reference (house rule 2), Decisions (owner, 2026-11-24), Premises re-verified 2026-11-24 (kanban rule 8), Story stub - NATS NZ eRES 2024 (NZ master comp 128, F5L) parity and parallel run, Test plan, What (+2 more)

### Community 619 - "Story — Capture two course times for F3B Speed and score their average"
Cohesion: 0.40
Nodes (4): Before starting, Story — Capture two course times for F3B Speed and score their average, What, Why it matters

### Community 620 - "DivergenceEntry"
Cohesion: 0.05
Nodes (29): Fact, IReadOnlyList, ComparatorSeededMismatchTests, Exception, Fact, InlineData, InvalidOperationException, IReadOnlyDictionary (+21 more)

### Community 621 - "Competition.cs"
Cohesion: 0.05
Nodes (47): Round, Competitor, CompetitorNumber, Id, PersonRef, RegisteredAt, WithdrawnAt, DeclaredResult (+39 more)

### Community 622 - "Story — Let the GliderScore result oracle name which task a dropped score belongs to"
Cohesion: 0.40
Nodes (4): Before starting, Story — Let the GliderScore result oracle name which task a dropped score belongs to, What, Why it matters

### Community 623 - ".Every_event_on_the_wire_carries_a_utc_recordedAt"
Cohesion: 0.25
Nodes (7): CompetitionId, Fact, InlineData, Task, Theory, CompetitionEventLogRecordedAtTests, Pete

### Community 624 - "CreateCompetitionPropertyTests"
Cohesion: 0.33
Nodes (6): DurationDays, OffsetDays, Location, Gen, Name, CreateCompetitionPropertyTests

### Community 625 - "Story — Fix the findings of the 2026-11-24 repo audit"
Cohesion: 0.22
Nodes (8): Acceptance criteria, Before starting, Decisions (owner, pending), Story — Fix the findings of the 2026-11-24 repo audit, Test plan, What, Why it matters, Work items

### Community 626 - "Story stub - 2022 Nats ALES Radian GL06 (NZ master comp 89) parity and parallel run"
Cohesion: 0.18
Nodes (10): Acceptance criteria, Completion note (2026-11-24), Cross-reference (house rule 2), Decisions, Premises re-verified 2026-11-24 (kanban rule 8), Story stub - 2022 Nats ALES Radian GL06 (NZ master comp 89) parity and parallel run, Test plan, What (+2 more)

### Community 627 - "SeedingTheClassCatalogueSteps"
Cohesion: 0.31
Nodes (4): Given, IReadOnlyList, Task, SeedingTheClassCatalogueSteps

### Community 628 - "ClassDefinitionPublished"
Cohesion: 0.20
Nodes (9): DateTimeOffset, ClassDefinitionEvent, ClassDefinitionPublished, ClassDefinitionRetired, Fact, ClassDefinitionEventJsonTests, Fact, Fact (+1 more)

### Community 629 - "PublishedClassDefinition"
Cohesion: 0.14
Nodes (12): CancellationToken, IEventStore, Task, ClassDefinitionLoader, DateTimeOffset, Guid, PublishedClassDefinition, ContentHash (+4 more)

### Community 630 - ".Roster_marks_withdrawn_competitors_and_refuses_anonymous_callers"
Cohesion: 0.36
Nodes (6): CompetitionId, Fact, Task, CompetitionRosterTests, Pete, Tama

### Community 631 - "CapturePolicyFoldTests"
Cohesion: 0.52
Nodes (3): DateTimeOffset, Fact, CapturePolicyFoldTests

### Community 632 - "ScoringTeamMembership"
Cohesion: 0.12
Nodes (21): Memberships, Random, Row, ScoringTeamMembership, CompetitorRef, Contributes, TeamRef, Teams (+13 more)

### Community 633 - "PenaltyScope"
Cohesion: 0.40
Nodes (5): PenaltyScope, Competition, Entry, Flight, TaskRound

### Community 635 - "Mutation"
Cohesion: 0.29
Nodes (7): Mutation, DeleteMember, DuplicateMember, MoveBetweenGroups, SplitOffSingleton, SubstituteUnregistered, WithdrawAMember

### Community 636 - "Corpus.cs"
Cohesion: 0.50
Nodes (4): ImmutableArray, Corpus, All, SeedClass

### Community 637 - "Round"
Cohesion: 0.22
Nodes (9): ImmutableArray, ImmutableDictionary, PairwiseCoOccurrence, PairwiseCoOccurrenceEntry, Round, IsCompleteOrAnnulled, IsFullyFlown, Ordinal (+1 more)

### Community 638 - "NZMAA Flying Rules, Section 5: Soaring — October 2024 Rev 3.0 (extracted source text)"
Cohesion: 0.29
Nodes (7): 2.1 F3F – RC Slope Soaring Gliders, 2.2 F3K – RC Hand Launch Gliders, 2.3 FAI F3K NDC Tasks, 2.4 F5J – RC Electric powered Thermal Duration Gliders, 2.5 F5K – RC Electric Powered Hand Launch Gliders, 2 NDC Rules for FAI Events, NZMAA Flying Rules, Section 5: Soaring — October 2024 Rev 3.0 (extracted source text)

### Community 639 - ".Registered"
Cohesion: 0.62
Nodes (3): Fact, SuppressMessage, PersonLinkIdentityCaseTests

### Community 640 - "5 New Zealand Thermal Class Rules"
Cohesion: 0.25
Nodes (8): 5.1 Class A - 6 Minute Thermal Duration, 5.2 Class B – 10 Minute Thermal Duration, 5.3 Class C – Premier Thermal Duration, 5.4 Class D – Thermal Formula 500, 5.5 Class H – New Zealand Thermal 2 Metre Rules, 5.6 Class J – Thermal 2,4,6,8,10., 5.7 Class K – Thermal R.E.S (Rudder, Elevator, Spoiler), 5 New Zealand Thermal Class Rules

### Community 641 - "6 New Zealand Slope Soaring Classes"
Cohesion: 0.33
Nodes (6): 6.1 Definition, 6.2 Class F – Slope Soaring – Closed Circuit Distance, 6.3 Class G1 and G2 – Slope Soaring – Pylon Racing, 6.4 Class G3 – Slope Soaring Combat, 6.5 Class L – Dynamic Soaring Speed – Provisional rules, 6 New Zealand Slope Soaring Classes

### Community 642 - "Story — Count a task-round or competition penalty once per task-round, not once per competition"
Cohesion: 0.33
Nodes (5): Before starting, Open question for the owner, Story — Count a task-round or competition penalty once per task-round, not once per competition, What, Why it matters

### Community 643 - ".ConfigureProjections"
Cohesion: 0.36
Nodes (5): DocumentStore, StoreOptions, FisherConfig, IDocumentSession, FisherPersonIdentityProjection

### Community 644 - ".ConfigureProjections"
Cohesion: 0.31
Nodes (6): PersonIdentityProjection, DocumentStore, StoreOptions, MartenConfig, IDocumentOperations, MartenPersonIdentityProjection

### Community 645 - "Soarscore.Application.Tests"
Cohesion: 0.19
Nodes (3): Soarscore.Application.Tests, JsonSerializerContext, ClassDefinitionContext

### Community 646 - "F3J.8 LAUNCHING"
Cohesion: 0.25
Nodes (8): F3J.8.1 Start Direction, F3J.8.2 Launching, F3J.8.3 Launching Procedure, F3J.8.4 Launching Area, F3J.8.5 Launching Device, F3J.8.6 Early Start, F3J.8.7 Towlines, F3J.8 LAUNCHING

### Community 647 - "Story — Report every validation failure at once, not just the first"
Cohesion: 0.33
Nodes (5): Before starting, Decisions (owner, pending), Story — Report every validation failure at once, not just the first, What, Why it matters

### Community 648 - "F3 Soaring — Generally Applicable Rules"
Cohesion: 0.29
Nodes (7): 1. Pilot assignment to groups (the draw), 2. Data the timer / helper collects, 3. Group score, 4. Round & final score, 5. Re-flights, F3 Soaring — Generally Applicable Rules, Source references

### Community 649 - "Kind"
Cohesion: 0.29
Nodes (7): Kind, ListedEntryScope, ListedFlightScope, ListedTaskRoundScope, Plain, UnlistedEntryScope, UnlistedFlightScope

### Community 651 - "F5 Electric Soaring — Generally Applicable Rules"
Cohesion: 0.29
Nodes (7): 1. Pilot assignment to groups (the draw), 2. Data the timer / helper collects, 3. Group score, 4. Round & final score, 5. Re-flights, F5 Electric Soaring — Generally Applicable Rules, Source references

### Community 652 - "CreatePilotGroupHandler"
Cohesion: 0.09
Nodes (39): Fixture, CancellationToken, IClock, IEventStore, PersonId, Task, AddPilotGroupMember, AddPilotGroupMemberHandler (+31 more)

### Community 653 - "ClassCorpusSeeder.cs"
Cohesion: 0.40
Nodes (5): IReadOnlyList, ClassCorpusSeedEntry, ClassCorpusSeeder, ClassCorpusSeedReport, Count

### Community 654 - ".Every_mapped_command_and_query_has_a_row_in_the_policy_table"
Cohesion: 0.40
Nodes (4): Fact, MethodInfo, RouteEndpoint, PolicyTableTotalityTests

### Community 655 - ".Every_endpoint_is_GET_or_POST"
Cohesion: 0.40
Nodes (4): Fact, HttpMethodMetadata, RouteEndpoint, RouteShapeTests

### Community 656 - "Placement"
Cohesion: 0.33
Nodes (6): Placement, OtherCompetition, OtherPhase, OtherRound, OtherTaskRound, Target

### Community 657 - ".Of"
Cohesion: 0.40
Nodes (4): JsonDerivedTypeAttribute, ConcurrentDictionary, Type, EventName

### Community 658 - "Soarscore.Application.Tests.Common.CompetitionClasses"
Cohesion: 0.06
Nodes (13): Soarscore.Application.Tests.Common.CompetitionClasses, Soarscore.Application.Tests.Commands.CompetitionClasses, Soarscore.Application.Tests.Queries.Competitions, Penalty, PenaltyRecorded, Fact, ClassDefinitionHashingTests, DateTimeOffset (+5 more)

### Community 659 - ".The_tape_catalogue_is_served_GET_only"
Cohesion: 0.40
Nodes (4): Fact, HttpMethodMetadata, RouteEndpoint, TapeRouteTests

### Community 660 - "Story stub - Dummies on tasks that have no group size"
Cohesion: 0.40
Nodes (4): Before starting, Story stub - Dummies on tasks that have no group size, What, Why it matters

### Community 661 - "MockPersona"
Cohesion: 0.21
Nodes (8): IReadOnlyList, MockAuthOptions, MockPersona, Slug, DateTimeOffset, MockTokens, JwtBearerOptions, SymmetricSecurityKey

### Community 662 - "TapeCorpus"
Cohesion: 0.50
Nodes (4): ImmutableArray, SeedTape, TapeCorpus, All

### Community 663 - "Story stub - F3B NI Round 2 2023 (NZ master comp 118) parity and parallel run"
Cohesion: 0.33
Nodes (5): Before starting, Review 2026-11-24 (product-owner): BLOCKED, owner decision needed, Story stub - F3B NI Round 2 2023 (NZ master comp 118) parity and parallel run, What, Why it matters

### Community 664 - "RoundComposition"
Cohesion: 0.40
Nodes (5): RoundComposition, Kind, MaxRounds, RequireDistinctTaskPerRound, TasksPerRound

### Community 665 - "GroupSpotsPropertyTests"
Cohesion: 0.05
Nodes (50): DrawOp, FieldOp, OpKind, Ops, SpotBase, GroupSpotView, Op, Gen (+42 more)

### Community 666 - "PrescribeDrawJsonTests"
Cohesion: 0.50
Nodes (3): Fact, JsonSerializerOptions, PrescribeDrawJsonTests

### Community 669 - "notes"
Cohesion: 0.50
Nodes (4): description, minLength, type, notes

### Community 670 - "ClassDefinitionProjectionPropertyTests"
Cohesion: 0.67
Nodes (3): DateTimeOffset, Gen, ClassDefinitionProjectionPropertyTests

## Knowledge Gaps
- **3838 isolated node(s):** `context7`, `rider`, `$schema`, `SHELL_TOOLS`, `EDIT_TOOLS` (+3833 more)
  These have ≤1 connection - possible missing edges or undocumented components.
- **13 thin communities (<3 nodes) omitted from report** — run `graphify query` to explore isolated nodes.

## Suggested Questions
_Questions this graph is uniquely positioned to answer:_

- **Why does `ClassDefinition` connect `ClassDefinition` to `.New`, `PilotGroupId`, `PenaltyListSteps`, `.DrawnCompetitionAsync`, `DiscretionaryPenaltiesSteps`, `.InterpretAllFlights`, `MultiTaskReplayTests`, `.Load`, `.Apply`, `.New`, `MeasuredValue`, `DiscretionaryPenaltyScoringPropertyTests`, `CapturingAScoreSteps`, `EntryId`, `.Validate`, `ResolvedTask`, `GrainMismatch`, `.Of`, `Then`, `GliderscoreFixture`, `FakeEventStore`, `PenaltyDefinition`, `LadderFlights`, `CompetitionReplaceTaskRoundPropertyTests`, `ScoreTaskRoundHandlerTests`, `CaptureMeasurement`, `TurnaroundWindowPlausibilityPropertyTests`, `PenaltiesPerAttemptSteps`, `ScoreTerm`, `CompetitorId`, `MetricDefinition`, `.AddPersonAndClassHandlerRegistrations`, `SeedF3J`, `LandingTapeDeclaredScaleSteps`, `ScoringTeamCommandHandlerTests`, `PrescribeDrawDecideTests`, `ScoringTeamsSteps`, `ReflightingForAMissedRoundSteps`, `ScoringALadderTaskSteps`, `TapeLandingScaleProofTests`, `.UndrawnF3J`, `OpenFlight`, `.Penalty`, `ProtectScoringTeamSteps`, `FakeEntryQuery`, `AcceptingTheDrawSteps`, `TaskDefinition`, `ScoringRefusalErrorsSteps`, `.CompetitionAdopting`, `.CheckLimits`, `ClassDefinitionValidationPropertyTests`, `RecordDiscretionaryPenaltyDecideTests`, `PublishClassDefinition`, `CatalogueDrawPropertyTests`, `Competition.cs`, `ClosingACompetitionSteps`, `SystemClock`, `CreateCompetitionPropertyTests`, `SeedingTheClassCatalogueSteps`, `ClassDefinitionPublished`, `PublishedClassDefinition`, `FinaliseDecideTests`, `CapturePolicyFoldTests`, `.BuildDrawnCompetition`, `Corpus.cs`, `NumberOrParam`, `Enumerations.cs`, `.Normalise`, `BindParameterHandler`, `TaskRoundCoordinate`, `.DrawnCompetitionAsync`, `CompetitionView`, `MultiTaskDrawPropertyTests`, `GetTaskRoundEntriesPropertyTests`, `RecordCompetitionPenalty`, `DrawPhase`, `.BuildDrawnCompetition`, `GroupSpotsPropertyTests`, `ClassDefinitionProjectionPropertyTests`, `EntryModelBasedFoldTests`, `MinEnforcement`, `ReadingScale`, `PerTaskGroupSizesDecideTests`, `.SeedAsync`, `WithdrawCompetitorHandler`, `NzF3KGliderscoreSeedPropertyTests`, `ProtectionGroupId`, `.DrawnCompetitionAsync`, `Penalty`, `NormalisedTermBreakdownSteps`, `ScoringService`, `TurnaroundWindowWarningsSteps`, `.PostAsync`, `F3BSeedMinimumAndPenaltyTests`, `.Apply`, `SeedF3K`, `DrawAcceptanceDecideTests`, `AuthenticationEventStoreTests`, `RecordingAReflightRulingSteps`, `.SeedDrawnCompetitionAsync`, `.ScoreCompetition`, `.Build`, `.BuildDrawnCompetition`, `SeedF5KNdc`, `MultiTaskDrawEventStoreTests`, `.DefinitionWith`, `.CreateDispatcher`, `DeclareInstrumentsHandler`, `.CompetitionAdopting`, `.SetUpAsync`, `PhaseDefinition`, `ShouldMinimaWarnPropertyTests`, `DrawingACatalogueChoicePhaseSteps`, `SeeingWhatIsRecordedSteps`, `.CreateDispatcher`, `.ConfigureCapturePolicy`, `.AddEntryAndScoringHandlerRegistrations`, `CompetitionId`, `SeedF5K`, `.Apply`, `PrescribedGroup`, `AdoptedRules`, `RegisterCompetitorPropertyTests`?**
  _High betweenness centrality (0.143) - this node is a cross-community bridge._
- **Why does `CompetitorId` connect `CompetitorId` to `.New`, `CompetitionResult`, `PrescribingADrawSteps`, `CapturePolicyPolicyTests`, `PenaltyListSteps`, `.DrawnCompetitionAsync`, `DiscretionaryPenaltiesSteps`, `MultiTaskReplayTests`, `.Compute_against_a_hand_built_three_round_fixture_matches_hand_computed_counts`, `.Apply`, `.New`, `DiscretionaryPenaltyScoringPropertyTests`, `When`, `CapturingAScoreSteps`, `GrainMismatch`, `DrawProtectionPropertyTests`, `.Of`, `Then`, `ProtectScoringTeamPropertyTests`, `GliderscoreFixture`, `FakeEventStore`, `ScoreTaskRoundHandlerTests`, `ScoringTeamId`, `PenaltiesPerAttemptSteps`, `.AppendAsync`, `EventLogNames`, `.SeedScoredTeamCompetition`, `LandingTapeDeclaredScaleSteps`, `ScoringTeamCommandHandlerTests`, `PrescribeDrawDecideTests`, `ScoringTeamsSteps`, `ReflightingForAMissedRoundSteps`, `CompetitionRosterView`, `ScoringALadderTaskSteps`, `.UndrawnF3J`, `Competition`, `.Penalty`, `ProtectScoringTeamSteps`, `TeamContributionState`, `FakeEntryQuery`, `AcceptingTheDrawSteps`, `ScoringRefusalErrorsSteps`, `.SeedCompetition`, `.SeedWired`, `Group`, `CatalogueDrawPropertyTests`, `Competition.cs`, `ClosingACompetitionSteps`, `SystemClock`, `F5JChristchurchTapeReadingExamplesTests`, `TeamClassificationEngineTests`, `RecordingAGliderscoreFixtureSteps`, `.Roster_marks_withdrawn_competitors_and_refuses_anonymous_callers`, `ScoringTeamMembership`, `.BuildDrawnCompetition`, `.SeedCompetitionWithProtectedPair`, `.New`, `Round`, `AmendMeasurementDecideTests`, `EntryCapturePropertyTests`, `AssigningSpotsSteps`, `TaskRoundCoordinate`, `.DrawnCompetitionAsync`, `CompetitionView`, `FakeEventStore`, `MultiTaskDrawPropertyTests`, `GetTaskRoundEntriesPropertyTests`, `RecordCompetitionPenalty`, `DrawPhase`, `.BuildDrawnCompetition`, `GroupSpotsPropertyTests`, `FakeClock`, `.BuildDrawnCompetition`, `MinEnforcement`, `ReadingATaskRoundsEntriesSteps`, `CapturePolicyState`, `WithdrawCompetitorHandler`, `ProtectionGroupId`, `.DrawnCompetitionAsync`, `Penalty`, `NormalisedTermBreakdownSteps`, `ScoringService`, `TurnaroundWindowWarningsSteps`, `.PostAsync`, `F3BSeedMinimumAndPenaltyTests`, `DrawAcceptanceDecideTests`, `RecordingAReflightRulingSteps`, `.SeedDrawnCompetitionAsync`, `PhaseDrawPropertyTests`, `DrawingADummySteps`, `.ScoreCompetition`, `.Build`, `.BuildDrawnCompetition`, `MultiTaskDrawEventStoreTests`, `.DefinitionWith`, `RecordEntryPenaltyDecideTests`, `.CreateDispatcher`, `.ReadStreamAsync`, `ScoringAGroupWithADummySteps`, `.DrawnEvents`, `ScoringServicePropertyTests`, `ContactDetails`, `.SetUpAsync`, `.BuildGroups`, `ShouldMinimaWarnPropertyTests`, `DrawingACatalogueChoicePhaseSteps`, `.Apply`, `SeeingWhatIsRecordedSteps`, `.CreateDispatcher`, `.SeedF3BWithProtectedPairInTaskRoundC`, `.Build`, `GetCompetitionPenaltiesHandler`, `.AddEntryAndScoringHandlerRegistrations`, `.DrawnF3BRound`, `CompetitionId`, `OpenFlightDecideTests`, `.ScoreWith`, `.ApplyAsync`, `PrescribedGroup`, `AdoptedRules`, `PerTaskGroupSizesSteps`?**
  _High betweenness centrality (0.075) - this node is a cross-community bridge._
- **Why does `Soarscore.Domain.PublishedClassDefinition` connect `Soarscore.Domain.PublishedClassDefinition` to `Soarscore.Application.Tests`, `Soarscore.Domain`, `DropPolicy`, `ClassCorpusSeeder.cs`, `Soarscore.Application.Tests.Common.CompetitionClasses`, `.Apply`, `Soarscore.Application.Queries.Competitions`, `PostgresFixture`, `PenaltyDefinition`, `CompetitorId`, `MetricDefinition`, `PhaseDefinition`, `TieBreakDirective`, `TapeView`, `.Fixture`, `Soarscore.Application.Queries.People`, `Competition.cs`, `ComposedReadingScale`, `ClassDefinitionPublished`, `PublishedClassDefinition`, `Corpus.cs`, `NumberOrParam`, `Enumerations.cs`?**
  _High betweenness centrality (0.039) - this node is a cross-community bridge._
- **Are the 2 inferred relationships involving `CompetitorId` (e.g. with `.A_third_cell_for_a_collapsed_slot_is_refused_naming_the_slot()` and `.CompetitorId_stringify_then_parse_is_the_identity()`) actually correct?**
  _`CompetitorId` has 2 INFERRED edges - model-reasoned connections that need verification._
- **Are the 2 inferred relationships involving `CompetitionId` (e.g. with `.ApplyAsync()` and `.LoadCurrentAsync()`) actually correct?**
  _`CompetitionId` has 2 INFERRED edges - model-reasoned connections that need verification._
- **What connects `context7`, `rider`, `$schema` to the rest of the system?**
  _3838 weakly-connected nodes found - possible documentation gaps or missing edges._
- **Should `Soarscore.Domain.PublishedClassDefinition` be split into smaller, more focused modules?**
  _Cohesion score 0.031385281385281384 - nodes in this community are weakly interconnected._