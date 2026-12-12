// F5J only: MinPerGroup 6 gives one group per 6, with a real Normalise block. Every metric
// but flightTime scores zero, so raw == flightTime. Given text differs from other bindings.

using AwesomeAssertions;
using Reqnroll;
using Soarscore.Acceptance.Tests.Support;
using Soarscore.Application.Commands.CompetitionClasses;
using Soarscore.Application.Commands.Competitions;
using Soarscore.Application.Commands.Entries;
using Soarscore.Application.Commands.People;
using Soarscore.Application.Queries.Competitions;
using Soarscore.Application.Queries.Scoring;
using Soarscore.Domain;
using Soarscore.Domain.Competitions;
using Soarscore.Domain.Entries;
using Soarscore.Domain.People;
using Soarscore.Domain.PublishedClassDefinition;
using Soarscore.Domain.Scoring;
using Soarscore.SeedData;

namespace Soarscore.Acceptance.Tests.Steps;

[Binding]
public sealed class ScoringACompetitionSteps
{
    private static HttpClient Client => AcceptanceFixture.Client;

    private static readonly ClassDefinition F5JDefinition = Corpus.All.Single(c => c.FileName == "30-f5j").Definition;

    // No seed class declares an entry-scoped PerOccurrence deduction, so one is added to F5J;
    // it joins no exclusion group and only deducts points.
    private static readonly PenaltyDefinition LateLandingDeduction = new()
    {
        InfractionType = "lateLanding",
        Accrual = PenaltyAccrual.PerOccurrence,
        Effects = [new(PenaltyEffect.DeductPoints, 100m)],
    };

    private static readonly ClassDefinition F5JWithEntryScopedDeduction = F5JDefinition with
    {
        Name = "RC Electric Powered Thermal Duration Gliders (acceptance fixture: entry-scoped late-landing deduction)",
        Version = "FAI F5 Electric 2026 ed.2 + acceptance lateLanding",
        Penalties = [.. F5JDefinition.Penalties, LateLandingDeduction],
    };

    // Shaped like F3B's nonConformingWinch (F3B.2.2 p): zeroes the flight AND deducts 1000
    // from the final score, so one record acts in both stages.
    private static readonly PenaltyDefinition NonConformingWinchZero = new()
    {
        InfractionType = "nonConformingWinch",
        Effects = [new(PenaltyEffect.ZeroFlight), new(PenaltyEffect.DeductPoints, 1000m)],
    };

    private static readonly ClassDefinition F5JWithNonConformingWinchZero = F5JDefinition with
    {
        Name = "RC Electric Powered Thermal Duration Gliders (acceptance fixture: nonConformingWinch zero)",
        Version = "FAI F5 Electric 2026 ed.2 + acceptance nonConformingWinch",
        Penalties = [.. F5JDefinition.Penalties, NonConformingWinchZero],
        // F5J floors totals at zero (5.5.11.12 n), which would hide the -1000 deduction from a
        // dropped half's 0, so this fixture clears the floor.
        FloorTotalAtZero = null,
    };

    // Shaped like F3F's prohibitedTelemetry: Disqualify only flags, with no arithmetic change,
    // and no exclusion group can suppress it.
    private static readonly PenaltyDefinition ProhibitedTelemetryDisqualify = new()
    {
        InfractionType = "prohibitedTelemetry",
        Effects = [new(PenaltyEffect.Disqualify)],
    };

    private static readonly ClassDefinition F5JWithProhibitedTelemetryDisqualify = F5JDefinition with
    {
        Name = "RC Electric Powered Thermal Duration Gliders (acceptance fixture: prohibitedTelemetry disqualification)",
        Version = "FAI F5 Electric 2026 ed.2 + acceptance prohibitedTelemetry",
        Penalties = [.. F5JDefinition.Penalties, ProhibitedTelemetryDisqualify],
    };

    // F3K-style safetyInfraction exclusion group on F5J: two 100-point penalties that tie.
    private static readonly PenaltyDefinition SafetyAreaObjectContact = new()
    {
        InfractionType = "safetyAreaObjectContact",
        ExclusionGroups = ["safetyInfraction"],
        Effects = [new(PenaltyEffect.DeductPoints, 100m)],
    };

    private static readonly PenaltyDefinition PersonContactOutsideSafetyArea = new()
    {
        InfractionType = "personContactOutsideSafetyArea",
        ExclusionGroups = ["safetyInfraction"],
        Effects = [new(PenaltyEffect.DeductPoints, 100m)],
    };

    private static readonly ClassDefinition F5JWithSafetyInfractionTie = F5JDefinition with
    {
        Name = "RC Electric Powered Thermal Duration Gliders (acceptance fixture: safetyInfraction tie)",
        Version = "FAI F5 Electric 2026 ed.2 + acceptance safetyInfraction",
        Penalties = [.. F5JDefinition.Penalties, SafetyAreaObjectContact, PersonContactOutsideSafetyArea],
    };

    // The F5J class with its drop-worst opting in to keeping a motor-restart zero,
    // built here rather than taken from the seed catalogue.
    private static readonly ClassDefinition F5JWithUndroppableMotorRestart = F5JDefinition with
    {
        Name = "RC Electric Powered Thermal Duration Gliders (acceptance fixture: undroppable motor restart)",
        Version = "FAI F5 Electric 2026 ed.2 + acceptance undroppable motor restart",
        Phases =
        [
            F5JDefinition.Phases[0] with
            {
                Drops = [.. F5JDefinition.Phases[0].Drops.Select(d => d with { UndroppableInfractions = ["propellerTurningAfterRun"] })],
            },
            .. F5JDefinition.Phases.Skip(1),
        ],
    };

    private string? classContentHash;
    private CompetitionId competitionId;

    // Pilot 1 of the E-RES round scenarios, read by their Then steps.
    private CompetitorId eresPilot1;

    // Pilot 1 of the Premier Duration scenarios and that pilot's entry.
    private CompetitorId premierPilot1;
    private EntryId premierEntry1;

    // Round 1's flying order, naming the pilots of the multi-round E-RES tables.
    private IReadOnlyList<CompetitorId> eresField = [];

    // Populated by scenario 1's When step, read by its Then steps.
    private readonly Dictionary<CompetitorId, decimal> scenario1FlightTimes = [];

    // Populated by scenario 2's When step, read by its Then step.
    private CompetitorId competitor1;
    private decimal expectedWithDrop;
    private decimal expectedWithoutDrop;

    // Populated by scenario 3's When step, read by its Then step.
    private readonly Dictionary<CompetitorId, decimal> scenario3ExpectedTotals = [];

    // groupRef -> (competitorRef -> flight time), so each group's own winner is recoverable.
    private readonly Dictionary<GroupId, Dictionary<CompetitorId, decimal>> flightTimesByGroup = [];

    // Set by the penalty/annulment When steps and read by their Thens.
    private CompetitorId annulReplacementCompetitor;
    private CompetitorId flightPenaltyCompetitor;
    private CompetitorId flightPenaltyWinner;
    private CompetitorId aggregatePenaltyCompetitor;
    private readonly Dictionary<CompetitorId, decimal> aggregateScenarioTimes = [];

    // Set by the entry-scoped deduction When step and read by its Thens.
    private CompetitorId entryDeductionCompetitor;
    private CompetitorId entryDeductionCleanWinner;

    // Every competitor's expected normalised score, computed in the When step
    // from the deducted-ratio arithmetic the Then steps assert.
    private readonly Dictionary<CompetitorId, decimal> entryDeductionExpectedScores = [];

    // Set by the task-round zero Given and read by its Thens.
    private CompetitorId taskRoundZeroCompetitor;
    private CompetitorId taskRoundZeroCleanWinner;

    // Populated by the entry-scoped disqualification scenario's Given, read by
    // its When/Then steps (same story, #wi-4).
    private CompetitorId entryDisqualifyCompetitor;
    private CompetitorId entryDisqualifyCleanBest;
    private EntryId entryDisqualifyEntryId;

    // ---------------------------------------------------------------- Given

    [Given("^the F5J class is published$")]
    public async Task GivenTheF5JClassIsPublished()
    {
        this.classContentHash = await ApiClient.PostCommandAsync<string>(
            Client, "/publish-class-definition", new PublishClassDefinition(F5JDefinition));
    }

    // Looked up inside the step: a corpus without the class fails these
    // scenarios alone, not every scenario of this class.
    [Given("^the NZ E-RES class is published$")]
    public async Task GivenTheNzEresClassIsPublished() => await PublishCorpusClassAsync("88-nz-r-eres2m");

    [Given("^the NZ E-RES NDC class is published$")]
    public async Task GivenTheNzEresNdcClassIsPublished() => await PublishCorpusClassAsync("89-nz-r-ndc");

    [Given(@"^the contest director sets the E-RES NDC round duration to (\d+) seconds$")]
    public async Task GivenTheContestDirectorSetsTheEresNdcRoundDuration(int seconds) =>
        await ApiClient.PostCommandAsync<CompetitionId>(
            Client, "/bind-parameter",
            new BindParameter(this.competitionId, "roundDuration", MeasuredValue.Of(seconds), "the contest director"));

    [Given("^the NZ Premier Duration class is published$")]
    public async Task GivenTheNzPremierDurationClassIsPublished() => await PublishCorpusClassAsync("79-nz-c-premier-duration");

    private async Task PublishCorpusClassAsync(string fileName)
    {
        var definition = Corpus.All.Should().ContainSingle(c => c.FileName == fileName).Which.Definition;
        this.classContentHash = await ApiClient.PostCommandAsync<string>(
            Client, "/publish-class-definition", new PublishClassDefinition(definition));
    }

    [Given("^the F5J class is published with a motor-restart zero that cannot be dropped$")]
    public async Task GivenTheF5JClassIsPublishedWithAMotorRestartZeroThatCannotBeDropped()
    {
        this.classContentHash = await ApiClient.PostCommandAsync<string>(
            Client, "/publish-class-definition", new PublishClassDefinition(F5JWithUndroppableMotorRestart));
    }

    [Given("^a scoring class with a safetyInfraction exclusion group is published$")]
    public async Task GivenAScoringClassWithASafetyInfractionExclusionGroupIsPublished()
    {
        this.classContentHash = await ApiClient.PostCommandAsync<string>(
            Client, "/publish-class-definition", new PublishClassDefinition(F5JWithSafetyInfractionTie));
    }

    [Given("^a published class declaring a PerOccurrence entry-scoped deduct-points penalty$")]
    public async Task GivenAPublishedClassDeclaringAPerOccurrenceEntryScopedDeductPointsPenalty()
    {
        this.classContentHash = await ApiClient.PostCommandAsync<string>(
            Client, "/publish-class-definition", new PublishClassDefinition(F5JWithEntryScopedDeduction));
    }

    [Given("^a published class declaring a Zero-carrying penalty like F3B's nonConformingWinch$")]
    public async Task GivenAPublishedClassDeclaringAZeroCarryingPenaltyLikeF3BsNonConformingWinch()
    {
        this.classContentHash = await ApiClient.PostCommandAsync<string>(
            Client, "/publish-class-definition", new PublishClassDefinition(F5JWithNonConformingWinchZero));
    }

    [Given("^a published class declaring a Disqualify-carrying penalty$")]
    public async Task GivenAPublishedClassDeclaringADisqualifyCarryingPenalty()
    {
        this.classContentHash = await ApiClient.PostCommandAsync<string>(
            Client, "/publish-class-definition", new PublishClassDefinition(F5JWithProhibitedTelemetryDisqualify));
    }

    [Given(@"^a competition is created adopting it, with (\d+) registered competitors$")]
    public async Task GivenACompetitionIsCreatedAdoptingItWithRegisteredCompetitors(int count)
    {
        // Person.IsPlausibleEmail rejects whitespace (Person.cs), same
        // discipline CapturingAScoreSteps.cs's own slug uses.
        var slug = Guid.NewGuid().ToString("N");
        this.competitionId = await ApiClient.PostCommandAsync<CompetitionId>(
            Client,
            "/create-competition",
            new CreateCompetition($"Scoring Acceptance {slug}", "Taupo", new DateOnly(2026, 1, 10), new DateOnly(2026, 1, 12), this.classContentHash!));

        foreach (var i in Enumerable.Range(0, count))
        {
            var email = $"pilot-scoring-{slug}-{i}@example.com".ToLowerInvariant();
            var personId = await ApiClient.PostCommandAsync<PersonId>(
                Client, "/register-person", new RegisterPerson($"Pilot {i + 1}", new ContactDetails { Email = email }, null));
            await ApiClient.PostCommandAsync<CompetitorId>(
                Client, "/register-competitor", new RegisterCompetitor(this.competitionId, personId));
        }
    }

    [Given(@"^the preliminary phase is drawn for (\d+) rounds?$")]
    public async Task GivenThePreliminaryPhaseIsDrawnForRounds(int rounds)
    {
        await ApiClient.PostCommandAsync<CompetitionId>(Client, "/draw-phase", new DrawPhase(this.competitionId, rounds));
        // D4: scoring scenarios fly flights — the draw must be accepted first.
        await ApiClient.PostCommandAsync<CompetitionId>(Client, "/accept-draw", new AcceptDraw(this.competitionId));
    }

    // Reuses the sibling bindings to make the Given true. Competitor 1 flies the longest 600,
    // so a failure to zero them leaves them the winner and the Thens fail loudly.
    [Given("^a competition adopting it, drawn, with competitor 1 having flown round 1$")]
    public async Task GivenACompetitionAdoptingItDrawnWithCompetitor1HavingFlownRound1()
    {
        await GivenACompetitionIsCreatedAdoptingItWithRegisteredCompetitors(6);
        await GivenThePreliminaryPhaseIsDrawnForRounds(1);

        var group = await ResolveGroupAsync(roundOrdinal: 1);

        // Competitor 1's 600 is longest and the clean best is 500, so clean scores are exact.
        var times = new[] { 600m, 300m, 320m, 340m, 360m, 500m };
        foreach (var (competitorRef, i) in group.CompetitorRefs.Select((r, i) => (r, i)))
        {
            await CaptureFlightAsync(1, group.Id, competitorRef, times[i]);
        }

        this.taskRoundZeroCompetitor = group.CompetitorRefs[0];
        this.taskRoundZeroCleanWinner = group.CompetitorRefs[5]; // the best clean flight, 500
    }

    [Given("^a competition adopting it, drawn, with competitor 1 having flown$")]
    public async Task GivenACompetitionAdoptingItDrawnWithCompetitor1HavingFlown()
    {
        await GivenACompetitionIsCreatedAdoptingItWithRegisteredCompetitors(6);
        await GivenThePreliminaryPhaseIsDrawnForRounds(1);

        var group = await ResolveGroupAsync(roundOrdinal: 1);

        // The same anchor-shape reasoning: competitor 1 flies the group's
        // longest (600 → the 1000 basis), the clean best is 500.
        var times = new[] { 600m, 300m, 340m, 380m, 420m, 500m };

        EntryId competitor1EntryId = default;
        foreach (var i in Enumerable.Range(0, group.CompetitorRefs.Length))
        {
            var entryId = await CaptureFlightAsync(1, group.Id, group.CompetitorRefs[i], times[i]);
            if (i == 0)
            {
                competitor1EntryId = entryId;
            }
        }

        this.entryDisqualifyCompetitor = group.CompetitorRefs[0];
        this.entryDisqualifyCleanBest = group.CompetitorRefs[5]; // the best clean flight, 500
        this.entryDisqualifyEntryId = competitor1EntryId;
    }

    /// <summary>
    /// Makes the one-group setup explicit: normalisation is per group (F5J 5.5.11.12),
    /// so two groups would put two pilots on 1000.
    /// </summary>
    [Given(@"^round (\d+) is drawn as a single group holding all (\d+) competitors$")]
    public async Task GivenRoundIsDrawnAsASingleGroupHoldingAllCompetitors(int roundOrdinal, int count)
    {
        var view = await ApiClient.GetAsync<CompetitionView>(Client, new Uri($"/competition?id={this.competitionId.Value}", UriKind.RelativeOrAbsolute));
        var round = view.Competition.Phases.Single().Rounds.Single(r => r.Ordinal == roundOrdinal);

        round.TaskRounds.Should().ContainSingle();
        round.TaskRounds.Single().Groups.Should().ContainSingle();
        round.TaskRounds.Single().Groups.Single().CompetitorRefs.Should().HaveCount(count);
    }

    /// <summary>
    /// Twelve pilots draw two groups of 6; asserted, since one group of 12 would
    /// leave the scenario testing nothing.
    /// </summary>
    [Given(@"^round (\d+) is drawn as (\d+) groups of (\d+) competitors$")]
    public async Task GivenRoundIsDrawnAsGroupsOfCompetitors(int roundOrdinal, int groupCount, int perGroup)
    {
        var groups = await ResolveGroupsAsync(roundOrdinal);

        groups.Should().HaveCount(groupCount);
        groups.Should().AllSatisfy(g => g.CompetitorRefs.Should().HaveCount(perGroup));
    }

    // ----------------------------------------------------------------- When

    [When("^every competitor in that group flies with a distinct flight time$")]
    public async Task WhenEveryCompetitorInThatGroupFliesWithADistinctFlightTime()
    {
        var group = await ResolveGroupAsync(roundOrdinal: 1);
        group.CompetitorRefs.Should().HaveCount(6);

        // Distinct and ascending, so one winner; all below the horn, since 600 is a flyaway
        // under the capped 599 prelim.
        foreach (var i in Enumerable.Range(0, group.CompetitorRefs.Length))
        {
            var flightTime = 300m + i * 50m; // 300, 350, 400, 450, 500, 550
            this.scenario1FlightTimes[group.CompetitorRefs[i]] = flightTime;
            await CaptureFlightAsync(1, group.Id, group.CompetitorRefs[i], flightTime);
        }
    }

    /// <summary>
    /// Group 1 flies 300..400 and group 2 440..550, exact multiples of their winners; one
    /// winner across both would move every score. 600 would be a flyaway.
    /// </summary>
    [When("^every competitor flies, one group flying markedly longer times than the other$")]
    public async Task WhenEveryCompetitorFliesOneGroupFlyingMarkedlyLongerTimes()
    {
        var groups = await ResolveGroupsAsync(roundOrdinal: 1);

        // Group ordinal 1 → 300, 320, 340, 360, 380, 400 (winner 400).
        // Group ordinal 2 → 440, 462, 484, 506, 528, 550 (winner 550).
        var timesByGroupOrdinal = new Dictionary<int, decimal[]>
        {
            [1] = [300m, 320m, 340m, 360m, 380m, 400m],
            [2] = [440m, 462m, 484m, 506m, 528m, 550m],
        };

        foreach (var group in groups)
        {
            var times = timesByGroupOrdinal[group.Ordinal];
            var byCompetitor = new Dictionary<CompetitorId, decimal>();

            foreach (var i in Enumerable.Range(0, group.CompetitorRefs.Length))
            {
                byCompetitor[group.CompetitorRefs[i]] = times[i];
                await CaptureFlightAsync(1, group.Id, group.CompetitorRefs[i], times[i]);
            }

            this.flightTimesByGroup[group.Id] = byCompetitor;
        }
    }

    [When("^every competitor flies every round, competitor 1 flying a deliberately short flight time in round 3$")]
    public async Task WhenEveryCompetitorFliesEveryRoundCompetitor1FlyingAShortFlightTimeInRound3()
    {
        var group = await ResolveGroupAsync(roundOrdinal: 1); // membership is the same 6 people every round (one group, 6-pilot field)
        group.CompetitorRefs.Should().HaveCount(6);

        // Constant per pilot but for pilot 1's low round 3 (100), their worst. The winner is
        // always 500, so normalised scores are 2 * flightTime.
        var skillByCompetitor = group.CompetitorRefs
            .Select((c, i) => (c, skill: 250m + i * 50m)) // 250, 300, 350, 400, 450, 500
            .ToDictionary(x => x.c, x => x.skill);

        this.competitor1 = group.CompetitorRefs[0];
        const decimal shortFlightTime = 100m;

        foreach (var roundOrdinal in Enumerable.Range(1, 5))
        {
            var roundGroup = roundOrdinal == 1 ? group : await ResolveGroupAsync(roundOrdinal);

            foreach (var competitorRef in roundGroup.CompetitorRefs)
            {
                var flightTime = (roundOrdinal == 3 && competitorRef == this.competitor1)
                    ? shortFlightTime
                    : skillByCompetitor[competitorRef];

                await CaptureFlightAsync(roundOrdinal, roundGroup.Id, competitorRef, flightTime);
            }
        }

        // Pilot 1's scores are 500, 500, 200, 500, 500. F5J drops one round once 5 are completed,
        // removing the 200.
        this.expectedWithoutDrop = (4 * (2m * skillByCompetitor[this.competitor1])) + (2m * shortFlightTime);
        this.expectedWithDrop = 4 * (2m * skillByCompetitor[this.competitor1]);
    }

    [When("^every competitor flies five rounds, competitor 1's round 2 flight zeroed for (a motor restart|a landing outside 75 m)$")]
    public async Task WhenEveryCompetitorFliesFiveRoundsCompetitor1SRound2FlightZeroedFor(string cause)
    {
        // Pilot 1 scores 600, zeroed, 362, 580, 700 (the zeroed round flies 250). Keeping the
        // zero drops 362 -> 1880; dropping the zero would keep it -> 2242.
        var competitor1Times = new[] { 300m, 250m, 181m, 290m, 350m };
        var group = await ResolveGroupAsync(roundOrdinal: 1);
        this.competitor1 = group.CompetitorRefs[0];

        foreach (var roundOrdinal in Enumerable.Range(1, 5))
        {
            var roundGroup = roundOrdinal == 1 ? group : await ResolveGroupAsync(roundOrdinal);
            foreach (var competitorRef in roundGroup.CompetitorRefs)
            {
                var isCompetitor1 = competitorRef == this.competitor1;
                var entryId = await CaptureFlightAsync(
                    roundOrdinal, roundGroup.Id, competitorRef, isCompetitor1 ? competitor1Times[roundOrdinal - 1] : 500m);

                if (isCompetitor1 && roundOrdinal == 2)
                {
                    if (cause == "a motor restart")
                    {
                        await ApiClient.PostCommandAsync<EntryId>(
                            Client, "/record-entry-penalty",
                            new RecordEntryPenalty(entryId, "propellerTurningAfterRun", PenaltyScope.Entry, null, "the scorer"));
                    }
                    else
                    {
                        await CaptureAsync(entryId, "landedWithin75m", MeasuredValue.Of(false));
                    }
                }
            }
        }

        this.expectedWithDrop = 1880m;
        this.expectedWithoutDrop = 2242m;
    }

    [When("^every competitor flies rounds 1 and 2, and nobody flies round 3$")]
    public async Task WhenEveryCompetitorFliesRounds1And2AndNobodyFliesRound3()
    {
        var group = await ResolveGroupAsync(roundOrdinal: 1);
        group.CompetitorRefs.Should().HaveCount(6);

        // Winner 500, so normalised == 2 * flightTime. Round 3 is drawn but nobody opens an
        // Entry for it.
        var skillByCompetitor = group.CompetitorRefs
            .Select((c, i) => (c, skill: 250m + i * 50m))
            .ToDictionary(x => x.c, x => x.skill);

        foreach (var roundOrdinal in new[] { 1, 2 })
        {
            var roundGroup = roundOrdinal == 1 ? group : await ResolveGroupAsync(roundOrdinal);

            foreach (var competitorRef in roundGroup.CompetitorRefs)
            {
                await CaptureFlightAsync(roundOrdinal, roundGroup.Id, competitorRef, skillByCompetitor[competitorRef]);
            }
        }

        foreach (var (competitorRef, skill) in skillByCompetitor)
        {
            // Two rounds flown, each normalised to 2 * skill, no drop (only
            // 2 completed rounds — F5J's drop gate needs at least 5).
            this.scenario3ExpectedTotals[competitorRef] = 2 * (2m * skill);
        }
    }

    /// <summary>
    /// F3F.1.5 re-flight: a second open is refused while the first attempt is live; it is
    /// annulled and the replacement is what scores.
    /// </summary>
    [When("^competitor 1's first attempt is annulled and replaced by a re-flight$")]
    public async Task WhenCompetitor1SFirstAttemptIsAnnulledAndReplacedByAReFlight()
    {
        var group = await ResolveGroupAsync(roundOrdinal: 1);
        var competitor = group.CompetitorRefs[0];

        // First attempt: a full flight at 400 s.
        var firstEntryId = await CaptureFlightAsync(1, group.Id, competitor, 400m);

        // A second open before the annulment is refused.
        var refused = await ApiClient.PostCommandRawAsync(
            Client, "/open-entry", new OpenEntry(this.competitionId, 0, 1, 1, group.Id, competitor));
        refused.StatusCode.Should().Be(System.Net.HttpStatusCode.BadRequest);
        (await ReadProblemTitleAsync(refused)).Should().Be("openEntry.alreadyOpen");

        // The jury annuls the provisional attempt.
        await ApiClient.PostCommandAsync<EntryId>(
            Client, "/annul-entry",
            new AnnulEntry(firstEntryId, "the competitor re-flew under protest", "the jury"));

        // The replacement opens and flies 500 s — now the group's longest.
        await CaptureFlightAsync(1, group.Id, competitor, 500m);

        // The other five fly shorter, distinct times.
        var others = group.CompetitorRefs.Where(c => c != competitor).ToArray();
        var times = new[] { 100m, 150m, 200m, 250m, 300m };
        foreach (var i in Enumerable.Range(0, others.Length))
        {
            await CaptureFlightAsync(1, group.Id, others[i], times[i]);
        }

        this.annulReplacementCompetitor = competitor;
    }

    [When("^every competitor flies, competitor 1 committing a launch-outside-corridor infraction$")]
    public async Task WhenEveryCompetitorFliesCompetitor1CommittingALaunchOutsideCorridorInfraction()
    {
        var group = await ResolveGroupAsync(roundOrdinal: 1);
        var penalised = group.CompetitorRefs[0];

        // Exact normalised scores (winner 400); the penalised pilot (300) never wins, so zeroing
        // them leaves the winner.
        var times = new[] { 300m, 320m, 340m, 360m, 380m, 400m };
        EntryId penalisedEntryId = default;
        foreach (var i in Enumerable.Range(0, group.CompetitorRefs.Length))
        {
            var entryId = await CaptureFlightAsync(1, group.Id, group.CompetitorRefs[i], times[i]);
            if (i == 0)
            {
                penalisedEntryId = entryId;
            }
        }

        await ApiClient.PostCommandAsync<EntryId>(
            Client, "/record-entry-penalty",
            new RecordEntryPenalty(penalisedEntryId, "launchOutsideCorridor", PenaltyScope.Flight, 1, "the scorer"));

        this.flightPenaltyCompetitor = penalised;
        this.flightPenaltyWinner = group.CompetitorRefs[5];
    }

    [When("^every competitor flies and a 300-point safety penalty is recorded against competitor 1$")]
    public async Task WhenEveryCompetitorFliesAndA300PointSafetyPenaltyIsRecordedAgainstCompetitor1()
    {
        var group = await ResolveGroupAsync(roundOrdinal: 1);
        var penalised = group.CompetitorRefs[0];

        // Skill constant per competitor (winner 500 → normalised == 2 * skill).
        var times = group.CompetitorRefs
            .Select((c, i) => (c, skill: 250m + i * 50m))
            .ToArray();

        foreach (var (competitorRef, skill) in times)
        {
            await CaptureFlightAsync(1, group.Id, competitorRef, skill);
            this.aggregateScenarioTimes[competitorRef] = 2m * skill;
        }

        // The 300-point safety penalty, Competition-scoped, against competitor 1.
        await ApiClient.PostCommandAsync<CompetitionId>(
            Client, "/record-competition-penalty",
            new RecordCompetitionPenalty(this.competitionId, "safetyAreaInfringement", PenaltyScope.Competition,
                penalised, new TaskRoundCoordinate(0, 1, 1), "the contest director"));

        this.aggregatePenaltyCompetitor = penalised;
    }

    /// <summary>
    /// Pilot 1 flies the longest (590, below the 600 flyaway) and a clean pilot 500, so the
    /// two penalty records (2 x 100, before normalising) move the winner.
    /// </summary>
    [When("^competitor 1 commits the infraction twice and everyone else flies clean$")]
    public async Task WhenCompetitor1CommitsTheInfractionTwiceAndEveryoneElseFliesClean()
    {
        var group = await ResolveGroupAsync(roundOrdinal: 1);
        var penalised = group.CompetitorRefs[0];

        var times = new[] { 590m, 300m, 320m, 340m, 360m, 500m };
        const decimal perOccurrencePoints = 100m;
        const int committedOccurrences = 2;

        EntryId penalisedEntryId = default;
        foreach (var i in Enumerable.Range(0, group.CompetitorRefs.Length))
        {
            var entryId = await CaptureFlightAsync(1, group.Id, group.CompetitorRefs[i], times[i]);
            if (i == 0)
            {
                penalisedEntryId = entryId;
            }
        }

        // Recorded after capture: penalties stay recordable at any time, as scoring is at read time.
        await ApiClient.PostCommandAsync<EntryId>(
            Client, "/record-entry-penalty",
            new RecordEntryPenalty(penalisedEntryId, "lateLanding", PenaltyScope.Entry, null, "the scorer"));
        await ApiClient.PostCommandAsync<EntryId>(
            Client, "/record-entry-penalty",
            new RecordEntryPenalty(penalisedEntryId, "lateLanding", PenaltyScope.Entry, null, "the scorer"));

        // Asserted, not assumed: the clean best raw outranks the deducted one.
        var deductedRaw = times[0] - perOccurrencePoints * committedOccurrences; // 390
        var cleanBestRaw = times.Skip(1).Max();                                  // 500
        deductedRaw.Should().BeLessThan(cleanBestRaw);

        foreach (var (competitorRef, i) in group.CompetitorRefs.Select((r, i) => (r, i)))
        {
            var effectiveRaw = i == 0 ? deductedRaw : times[i];
            this.entryDeductionExpectedScores[competitorRef] = 1000m * effectiveRaw / cleanBestRaw;
        }

        this.entryDeductionCompetitor = penalised;
        this.entryDeductionCleanWinner = group.CompetitorRefs[5]; // index 5 flies the clean best, 500
    }

    /// <summary>
    /// Two 100-point safety penalties in one attempt: F3K.4.3 applies only the highest,
    /// so 100 is deducted, not 200.
    /// </summary>
    [When("^every competitor flies, competitor 1 committing an object contact and a person contact outside the safety area$")]
    public async Task WhenEveryCompetitorFliesCompetitor1CommittingObjectContactAndPersonContactOutsideSafetyArea()
    {
        var group = await ResolveGroupAsync(roundOrdinal: 1);
        var penalised = group.CompetitorRefs[0];

        // Pilot 1 flies 300 and pilot 6 500, the clean winner; raw == flightTime.
        var times = new[] { 300m, 320m, 340m, 360m, 380m, 500m };
        EntryId penalisedEntryId = default;
        foreach (var i in Enumerable.Range(0, group.CompetitorRefs.Length))
        {
            var entryId = await CaptureFlightAsync(1, group.Id, group.CompetitorRefs[i], times[i]);
            if (i == 0)
            {
                penalisedEntryId = entryId;
            }
        }

        // Record two equal 100-point safety penalties against competitor 1's Entry.
        // Both are in the "safetyInfraction" exclusion group of the published class.
        await ApiClient.PostCommandAsync<EntryId>(
            Client, "/record-entry-penalty",
            new RecordEntryPenalty(penalisedEntryId, "safetyAreaObjectContact", PenaltyScope.Entry, null, "the scorer"));
        await ApiClient.PostCommandAsync<EntryId>(
            Client, "/record-entry-penalty",
            new RecordEntryPenalty(penalisedEntryId, "personContactOutsideSafetyArea", PenaltyScope.Entry, null, "the scorer"));

        // Pilot 1: 300 - 100 (not 200) = 200 raw -> 400; the clean winner is 1000.
        foreach (var (competitorRef, i) in group.CompetitorRefs.Select((r, i) => (r, i)))
        {
            var effectiveRaw = i == 0 ? 200m : times[i]; // 300 - 100 penalty
            this.aggregateScenarioTimes[competitorRef] = 1000m * effectiveRaw / 500m;
        }

        this.aggregatePenaltyCompetitor = penalised;
    }

    [When("^the CD records that infraction against competitor 1 scoped to round 1's task-round$")]
    public async Task WhenTheCdRecordsThatInfractionAgainstCompetitor1ScopedToRound1STaskRound()
    {
        // The task-round coordinate anchors the zeroing to round 1; a Zero* record without one
        // is refused.
        await ApiClient.PostCommandAsync<CompetitionId>(
            Client, "/record-competition-penalty",
            new RecordCompetitionPenalty(this.competitionId, "nonConformingWinch", PenaltyScope.TaskRound,
                this.taskRoundZeroCompetitor, new TaskRoundCoordinate(0, 1, 1), "the contest director"));
    }

    [When("^the CD records that infraction against competitor 1's entry$")]
    public async Task WhenTheCdRecordsThatInfractionAgainstCompetitor1SEntry()
    {
        // Recorded after capture: scoring happens only at read time.
        await ApiClient.PostCommandAsync<EntryId>(
            Client, "/record-entry-penalty",
            new RecordEntryPenalty(this.entryDisqualifyEntryId, "prohibitedTelemetry", PenaltyScope.Entry, null, "the scorer"));
    }

    // The other three pilots fly 5:00 and land within 1 m: the group's best
    // raw score is 350.
    [When(@"^the pilots fly the E-RES round, pilot 1 flying (\d+):(\d+) and landing ([\d.]+) metres from the spot$")]
    public async Task WhenThePilotsFlyTheEresRound(int minutes, int seconds, decimal distance) =>
        await FlyEresRoundAsync(minutes * 60 + seconds, distance, within75M: true);

    [When(@"^the pilots fly the E-RES round, pilot 1 flying (\d+):(\d+) and coming to rest (\d+) metres from the spot$")]
    public async Task WhenPilot1ComesToRestFarFromTheSpot(int minutes, int seconds, int distance) =>
        await FlyEresRoundAsync(minutes * 60 + seconds, distance, within75M: distance <= 75);

    private async Task FlyEresRoundAsync(decimal flightTime, decimal distance, bool within75M)
    {
        var group = await ResolveGroupAsync(roundOrdinal: 1);
        this.eresPilot1 = group.CompetitorRefs[0];
        await CaptureEresFlightAsync(1, group.Id, this.eresPilot1, flightTime, distance, within75M);
        foreach (var other in group.CompetitorRefs.Skip(1))
        {
            await CaptureEresFlightAsync(1, group.Id, other, 300m, 0.5m, within75M: true);
        }
    }

    // Pilot n is the n-th competitor of round 1's flying order. A landing 20 m
    // out is off the 10 m tape, so the raw score is the flight points alone.
    [When("^the pilots fly these E-RES flight times in seconds, each landing off the tape$")]
    public async Task WhenThePilotsFlyTheseEresFlightTimes(Table table)
    {
        ArgumentNullException.ThrowIfNull(table);
        var field = (await ResolveGroupAsync(roundOrdinal: 1)).CompetitorRefs;
        foreach (var roundOrdinal in Enumerable.Range(1, table.Header.Count - 1))
        {
            var groups = await ResolveGroupsAsync(roundOrdinal);
            foreach (var row in table.Rows)
            {
                var pilot = field[ParseInt(row["pilot"]) - 1];
                var group = groups.Single(g => g.CompetitorRefs.Contains(pilot));
                await CaptureEresFlightAsync(
                    roundOrdinal, group.Id, pilot, ParseInt(row[$"round {roundOrdinal}"]), 20m, within75M: true);
            }
        }

        this.eresField = field;
    }

    [Then(@"^pilot 1's raw round score is (\d+)$")]
    public async Task ThenPilot1SRawRoundScoreIs(int expected)
    {
        var view = (await FetchAllGroupViewsAsync(roundOrdinal: 1)).Single();
        view.Results.Single(r => r.CompetitorRef == this.eresPilot1).PreNormalisationScore.Should().Be(expected);
    }

    [Then(@"^pilot 1's group score is 1000 times (\d+) over the group's best raw score of (\d+)$")]
    public async Task ThenPilot1SGroupScoreIsNormalised(int own, int best)
    {
        var view = (await FetchAllGroupViewsAsync(roundOrdinal: 1)).Single();
        view.Results.Single(r => r.CompetitorRef == this.eresPilot1).RawScore.Should().Be(1000m * own / best);
        view.Results.Where(r => r.CompetitorRef != this.eresPilot1)
            .Should().OnlyContain(r => r.RawScore == 1000m);
    }

    [Then("^pilot 1's group score is 0$")]
    public async Task ThenPilot1SGroupScoreIsZero()
    {
        var view = (await FetchAllGroupViewsAsync(roundOrdinal: 1)).Single();
        view.Results.Single(r => r.CompetitorRef == this.eresPilot1).RawScore.Should().Be(0m);
        view.Results.Where(r => r.CompetitorRef != this.eresPilot1)
            .Should().OnlyContain(r => r.RawScore == 1000m);
    }

    [Then("^the E-RES competition totals are$")]
    public async Task ThenTheEresCompetitionTotalsAre(Table table)
    {
        ArgumentNullException.ThrowIfNull(table);
        var view = await ApiClient.GetAsync<CompetitionScoreView>(Client, new Uri($"/competition-result?competitionRef={this.competitionId.Value}", UriKind.RelativeOrAbsolute));
        foreach (var row in table.Rows)
        {
            var pilot = this.eresField[ParseInt(row["pilot"]) - 1];
            view.Scores.Single(s => s.CompetitorRef == pilot).Score.Should().Be(ParseInt(row["total"]), $"pilot {row["pilot"]}");
        }
    }

    [When(@"^the pilots fly the Premier Duration round, pilot 1 flying (\d+):(\d+) and landing ([\d.]+) metres from the spot$")]
    public async Task WhenThePilotsFlyThePremierRound(int minutes, int seconds, decimal distance) =>
        await FlyPremierRoundAsync(minutes * 60 + seconds, distance, airborne: false);

    // A model with no measured landing is entered at 0 m; entered at 0.1 m here,
    // a landing that would otherwise earn the full 100.
    [When(@"^the pilots fly the Premier Duration round, pilot 1 flying (\d+):(\d+) and still airborne when the working time ends, entered at ([\d.]+) metres$")]
    public async Task WhenPilot1IsStillAirborneAtTheEndOfWorkingTime(int minutes, int seconds, decimal distance) =>
        await FlyPremierRoundAsync(minutes * 60 + seconds, distance, airborne: true);

    [When(@"^Premier Duration pilot 1 relaunches, flies (\d+):(\d+) and loses a part, with no landing measured$")]
    public async Task WhenPilot1RelaunchesAndLosesAPart(int minutes, int seconds)
    {
        var sequence = await FlyPremierFlightAsync(this.premierEntry1, minutes * 60 + seconds, 0m);
        await CapturePremierFlagAsync(this.premierEntry1, sequence, "lostPart");
    }

    [When(@"^Premier Duration pilot 1 relaunches, flies (\d+):(\d+) and lands (\d+) metres from the spot$")]
    public async Task WhenPilot1RelaunchesAndLands(int minutes, int seconds, int distance) =>
        await FlyPremierFlightAsync(this.premierEntry1, minutes * 60 + seconds, distance);

    [Then(@"^Premier Duration pilot 1's raw round score is (\d+)$")]
    public async Task ThenPremierPilot1SRawRoundScoreIs(int expected) =>
        (await PremierResultOfPilot1Async()).Result.PreNormalisationScore.Should().Be(expected);

    [Then(@"^Premier Duration pilot 1's group score is 1000 times (\d+) over the group's best raw score of (\d+)$")]
    public async Task ThenPremierPilot1SGroupScoreIsNormalised(int own, int best)
    {
        var (view, result) = await PremierResultOfPilot1Async();
        result.RawScore.Should().Be(1000m * own / best);
        view.Results.Where(r => r.CompetitorRef != this.premierPilot1)
            .Should().OnlyContain(r => r.PreNormalisationScore == best && r.RawScore == 1000m);
    }

    // ----------------------------------------------------------------- Then

    [Then("^the group's result holds a normalised score for each of its 6 competitors$")]
    public async Task ThenTheGroupsResultHoldsANormalisedScoreForEachOfIts6Competitors()
    {
        var group = await ResolveGroupAsync(roundOrdinal: 1);
        var url = $"/task-round-result?competitionRef={this.competitionId.Value}&phaseOrdinal=0&roundOrdinal=1&taskRoundOrdinal=1&groupRef={group.Id.Value}";
        var views = await ApiClient.GetAsync<List<GroupScoreView>>(Client, new Uri(url, UriKind.RelativeOrAbsolute));

        views.Should().ContainSingle();
        var view = views[0];
        view.GroupRef.Should().Be(group.Id);
        view.ValidCount.Should().Be(6);
        view.IsAnnulled.Should().BeFalse();
        view.Results.Should().HaveCount(6);

        var winnerFlightTime = this.scenario1FlightTimes.Values.Max();
        foreach (var result in view.Results)
        {
            var expected = 1000m * this.scenario1FlightTimes[result.CompetitorRef] / winnerFlightTime;
            result.RawScore.Should().Be(expected);
        }
    }

    [Then("^the competitor with the longest flight time in the group is that group's winner, scoring the class's normalisation target of 1000$")]
    public async Task ThenTheCompetitorWithTheLongestFlightTimeInTheGroupIsThatGroupsWinner()
    {
        var group = await ResolveGroupAsync(roundOrdinal: 1);
        var url = $"/task-round-result?competitionRef={this.competitionId.Value}&phaseOrdinal=0&roundOrdinal=1&taskRoundOrdinal=1&groupRef={group.Id.Value}";
        var views = await ApiClient.GetAsync<List<GroupScoreView>>(Client, new Uri(url, UriKind.RelativeOrAbsolute));
        var view = views.Single();

        var winner = this.scenario1FlightTimes.MaxBy(kv => kv.Value).Key;
        view.WinnerRef.Should().Be(winner);
        view.Results.Count(r => r.RawScore == 1000m).Should().Be(1);
        view.Results.Single(r => r.CompetitorRef == winner).RawScore.Should().Be(1000m);
    }

    [Then("^each competitor's score is their flight time relative to their own group's winner$")]
    public async Task ThenEachCompetitorsScoreIsRelativeToTheirOwnGroupsWinner()
    {
        var views = await FetchAllGroupViewsAsync(roundOrdinal: 1);
        views.Should().HaveCount(2);

        foreach (var view in views)
        {
            var times = this.flightTimesByGroup[view.GroupRef];
            var groupWinnerTime = times.Values.Max();

            view.ValidCount.Should().Be(6);
            view.IsAnnulled.Should().BeFalse();
            view.WinnerRef.Should().Be(times.MaxBy(kv => kv.Value).Key);

            foreach (var result in view.Results)
            {
                result.RawScore.Should().Be(1000m * times[result.CompetitorRef] / groupWinnerTime);
            }
        }
    }

    [Then("^exactly one competitor in each group scores the class's normalisation target of 1000$")]
    public async Task ThenExactlyOneCompetitorInEachGroupScores1000()
    {
        var views = await FetchAllGroupViewsAsync(roundOrdinal: 1);

        foreach (var view in views)
        {
            view.Results.Count(r => r.RawScore == 1000m).Should().Be(1);
        }

        // Two groups give two pilots on 1000; per-round normalisation would leave one.
        views.SelectMany(v => v.Results).Count(r => r.RawScore == 1000m).Should().Be(2);
    }

    /// <summary>
    /// Computes the scores a whole-round normalisation would give and requires the slower
    /// group's actual scores to differ.
    /// </summary>
    [Then("^nobody is normalised against the best flight time in the other group$")]
    public async Task ThenNobodyIsNormalisedAgainstTheOtherGroupsBestFlightTime()
    {
        var views = await FetchAllGroupViewsAsync(roundOrdinal: 1);

        var roundBestTime = this.flightTimesByGroup.Values.SelectMany(t => t.Values).Max();

        var slowerGroup = views.Single(v => this.flightTimesByGroup[v.GroupRef].Values.Max() != roundBestTime);

        foreach (var result in slowerGroup.Results)
        {
            var ifNormalisedAcrossTheRound =
                1000m * this.flightTimesByGroup[slowerGroup.GroupRef][result.CompetitorRef] / roundBestTime;

            result.RawScore.Should().NotBe(ifNormalisedAcrossTheRound);
        }
    }

    [Then("^the competition leaderboard excludes competitor 1's round 3 score from their final aggregate$")]
    public async Task ThenTheCompetitionLeaderboardExcludesCompetitor1SRound3ScoreFromTheirFinalAggregate()
    {
        var view = await ApiClient.GetAsync<CompetitionScoreView>(Client, new Uri($"/competition-result?competitionRef={this.competitionId.Value}", UriKind.RelativeOrAbsolute));
        var score = view.Scores.Single(s => s.CompetitorRef == this.competitor1);

        score.Disqualified.Should().BeFalse();
        score.Score.Should().Be(this.expectedWithDrop);
        score.Score.Should().NotBe(this.expectedWithoutDrop);
    }

    [Then(@"^competitor 1's leaderboard score is (\d+)$")]
    public async Task ThenCompetitor1SLeaderboardScoreIs(int expected)
    {
        var view = await ApiClient.GetAsync<CompetitionScoreView>(Client, new Uri($"/competition-result?competitionRef={this.competitionId.Value}", UriKind.RelativeOrAbsolute));

        view.Scores.Single(s => s.CompetitorRef == this.competitor1).Score.Should().Be(expected);
    }

    [Then("^the competition leaderboard scores every competitor as the sum of rounds 1 and 2 only$")]
    public async Task ThenTheCompetitionLeaderboardScoresEveryCompetitorAsTheSumOfRounds1And2Only()
    {
        var view = await ApiClient.GetAsync<CompetitionScoreView>(Client, new Uri($"/competition-result?competitionRef={this.competitionId.Value}", UriKind.RelativeOrAbsolute));
        view.Scores.Should().HaveCount(6);

        foreach (var score in view.Scores)
        {
            score.Disqualified.Should().BeFalse();
            score.Score.Should().Be(this.scenario3ExpectedTotals[score.CompetitorRef]);
        }
    }

    [Then("^the competitor's group result reflects the replacement's flight time, not the annulled attempt's$")]
    public async Task ThenTheCompetitorsGroupResultReflectsTheReplacementFlightTime()
    {
        var view = (await FetchAllGroupViewsAsync(roundOrdinal: 1)).Single();

        // The replacement (500 s) is the group's best flight → 1000; the
        // annulled 400 s contributed nothing.
        var result = view.Results.Single(r => r.CompetitorRef == this.annulReplacementCompetitor);
        result.State.Should().Be(TaskResultState.Valid);
        result.RawScore.Should().Be(1000m);
        view.WinnerRef.Should().Be(this.annulReplacementCompetitor);
    }

    [Then("^competitor 1's group result is no result, and the group's winner still scores 1000$")]
    public async Task ThenCompetitor1SGroupResultIsNoResultAndTheGroupsWinnerStillScores1000()
    {
        var view = (await FetchAllGroupViewsAsync(roundOrdinal: 1)).Single();

        var penalised = view.Results.Single(r => r.CompetitorRef == this.flightPenaltyCompetitor);
        penalised.State.Should().Be(TaskResultState.NoResult);
        penalised.RawScore.Should().Be(0m);

        var winner = view.Results.Single(r => r.CompetitorRef == this.flightPenaltyWinner);
        winner.RawScore.Should().Be(1000m);
        view.WinnerRef.Should().Be(this.flightPenaltyWinner);
    }

    [Then("^competitor 1's leaderboard score is 300 lower, and every other competitor's is unchanged$")]
    public async Task ThenCompetitor1SLeaderboardScoreIs300LowerAndEveryOtherCompetitorsIsUnchanged()
    {
        var view = await ApiClient.GetAsync<CompetitionScoreView>(Client, new Uri($"/competition-result?competitionRef={this.competitionId.Value}", UriKind.RelativeOrAbsolute));

        foreach (var score in view.Scores)
        {
            score.Disqualified.Should().BeFalse();

            if (score.CompetitorRef == this.aggregatePenaltyCompetitor)
            {
                score.Score.Should().Be(this.aggregateScenarioTimes[score.CompetitorRef] - 300m);
            }
            else
            {
                score.Score.Should().Be(this.aggregateScenarioTimes[score.CompetitorRef]);
            }
        }
    }

    [Then("^competitor 1's leaderboard score reflects one 100-point deduction, not two$")]
    public async Task ThenCompetitor1SLeaderboardScoreReflectsOne100PointDeductionNotTwo()
    {
        var view = await ApiClient.GetAsync<CompetitionScoreView>(Client, new Uri($"/competition-result?competitionRef={this.competitionId.Value}", UriKind.RelativeOrAbsolute));

        foreach (var score in view.Scores)
        {
            score.Disqualified.Should().BeFalse();
            // The expectation carries one 100-point deduction (doubled by the group's x2);
            // deducting 200 would be 200 lower again.
            score.Score.Should().Be(this.aggregateScenarioTimes[score.CompetitorRef]);
        }
    }

    [Then("^every other competitor's score is unchanged$")]
    public async Task ThenEveryOtherCompetitorsScoreIsUnchanged()
    {
        var view = await ApiClient.GetAsync<CompetitionScoreView>(Client, new Uri($"/competition-result?competitionRef={this.competitionId.Value}", UriKind.RelativeOrAbsolute));

        foreach (var score in view.Scores)
        {
            if (score.CompetitorRef != this.aggregatePenaltyCompetitor)
            {
                score.Score.Should().Be(this.aggregateScenarioTimes[score.CompetitorRef]);
            }
        }
    }

    [Then("^competitor 1's pre-normalisation group score is 200 lower than their unpenalised raw$")]
    public async Task ThenCompetitor1SPreNormalisationGroupScoreIs200LowerThanTheirUnpenalisedRaw()
    {
        var view = (await FetchAllGroupViewsAsync(roundOrdinal: 1)).Single();

        // The deduction applies before winner finding, so cells read 1000 x effectiveRaw / 500:
        // pilot 1 780. Every row is checked, as applying it after normalising moves others.
        view.ValidCount.Should().Be(6);

        foreach (var result in view.Results)
        {
            result.State.Should().Be(TaskResultState.Valid);
            result.RawScore.Should().Be(this.entryDeductionExpectedScores[result.CompetitorRef]);
        }
    }

    [Then("^competitor 1 is not the group winner-anchor if any clean flight outscores their deducted raw$")]
    public async Task ThenCompetitor1IsNotTheGroupWinnerAnchorIfAnyCleanFlightOutscoresTheirDeductedRaw()
    {
        var view = (await FetchAllGroupViewsAsync(roundOrdinal: 1)).Single();

        // Clean 500 beats pilot 1's deducted 390, so the winner must move off pilot 1.
        view.WinnerRef.Should().NotBeNull();
        view.WinnerRef.Should().NotBe(this.entryDeductionCompetitor);
        view.WinnerRef.Should().Be(this.entryDeductionCleanWinner);
        view.Results.Single(r => r.CompetitorRef == this.entryDeductionCleanWinner)
            .RawScore.Should().Be(1000m);
    }

    [Then("^competitor 1's round 1 result is NoResult and they are not the group winner$")]
    public async Task ThenCompetitor1SRound1ResultIsNoResultAndTheyAreNotTheGroupWinner()
    {
        var view = (await FetchAllGroupViewsAsync(roundOrdinal: 1)).Single();

        var zeroed = view.Results.Single(r => r.CompetitorRef == this.taskRoundZeroCompetitor);
        zeroed.State.Should().Be(TaskResultState.NoResult);
        zeroed.RawScore.Should().Be(0m);

        // A zeroed pilot is excluded from winner-finding; pilot 1 flew the longest, so a failure
        // to zero them would keep them the winner.
        view.WinnerRef.Should().NotBeNull();
        view.WinnerRef.Should().NotBe(this.taskRoundZeroCompetitor);
        view.WinnerRef.Should().Be(this.taskRoundZeroCleanWinner);
        view.Results.Single(r => r.CompetitorRef == this.taskRoundZeroCleanWinner)
            .RawScore.Should().Be(1000m);
    }

    [Then("^competitor 1's final total is still reduced by the definition's point deduction$")]
    public async Task ThenCompetitor1SFinalTotalIsStillReducedByTheDefinitionsPointDeduction()
    {
        var view = await ApiClient.GetAsync<CompetitionScoreView>(Client, new Uri($"/competition-result?competitionRef={this.competitionId.Value}", UriKind.RelativeOrAbsolute));
        var score = view.Scores.Single(s => s.CompetitorRef == this.taskRoundZeroCompetitor);

        // ZeroFlight feeds 0 to the aggregate and DeductPoints 1000 still applies there:
        // 0 - 1000, not 0.
        score.Disqualified.Should().BeFalse();
        score.Score.Should().Be(-1000m);
    }

    [Then("^competitor 1's score is unchanged but they hold no placing$")]
    public async Task ThenCompetitor1SScoreIsUnchangedButTheyHoldNoPlacing()
    {
        var view = await ApiClient.GetAsync<CompetitionScoreView>(Client, new Uri($"/competition-result?competitionRef={this.competitionId.Value}", UriKind.RelativeOrAbsolute));

        var score = view.Scores.Single(s => s.CompetitorRef == this.entryDisqualifyCompetitor);

        // Disqualify only flags: pilot 1 keeps 1000 but has no placing.
        score.Disqualified.Should().BeTrue();
        score.Score.Should().Be(1000m);
        score.Placing.Should().BeNull();

        view.Scores.Single(s => s.CompetitorRef == this.entryDisqualifyCleanBest)
            .Placing.Should().Be(1);
    }

    // --------------------------------------------------------------- helpers

    private static int ParseInt(string value) => int.Parse(value, System.Globalization.CultureInfo.InvariantCulture);

    // The touch flag is left unrecorded (nobody touched the model); the 75 m
    // flag is recorded only when the model came to rest beyond it.
    private async Task CaptureEresFlightAsync(
        int roundOrdinal, GroupId groupRef, CompetitorId competitorRef, decimal flightTime, decimal distance, bool within75M)
    {
        var entryId = await ApiClient.PostCommandAsync<EntryId>(
            Client, "/open-entry", new OpenEntry(this.competitionId, 0, roundOrdinal, 1, groupRef, competitorRef));
        await ApiClient.PostCommandAsync<EntryId>(Client, "/open-flight", new OpenFlight(entryId));
        await CaptureAsync(entryId, "flightTime", MeasuredValue.Of(flightTime));
        await CaptureAsync(entryId, "landingDistance", MeasuredValue.Of(distance));
        if (!within75M)
        {
            await CaptureAsync(entryId, "landedWithin75m", MeasuredValue.Of(false));
        }
    }

    // Everyone but pilot 1 flies 10:00 and lands within 0.2 m, so every group's
    // best raw score is 700, however the field is split.
    private async Task FlyPremierRoundAsync(decimal flightTime, decimal distance, bool airborne)
    {
        var groups = await ResolveGroupsAsync(roundOrdinal: 1);
        this.premierPilot1 = groups[0].CompetitorRefs[0];
        foreach (var group in groups)
        {
            foreach (var pilot in group.CompetitorRefs)
            {
                var entryId = await ApiClient.PostCommandAsync<EntryId>(
                    Client, "/open-entry", new OpenEntry(this.competitionId, 0, 1, 1, group.Id, pilot));
                if (pilot != this.premierPilot1)
                {
                    await FlyPremierFlightAsync(entryId, 600m, 0.2m);
                    continue;
                }

                this.premierEntry1 = entryId;
                var sequence = await FlyPremierFlightAsync(entryId, flightTime, distance);
                if (airborne)
                {
                    await CapturePremierFlagAsync(entryId, sequence, "airborneAtWorkingTimeEnd");
                }
            }
        }
    }

    private readonly Dictionary<EntryId, int> premierFlightCounts = [];

    private async Task<int> FlyPremierFlightAsync(EntryId entryId, decimal flightTime, decimal distance)
    {
        var sequence = this.premierFlightCounts.GetValueOrDefault(entryId) + 1;
        this.premierFlightCounts[entryId] = sequence;
        await ApiClient.PostCommandAsync<EntryId>(Client, "/open-flight", new OpenFlight(entryId, sequence));
        await ApiClient.PostCommandAsync<EntryId>(
            Client, "/capture-measurement", new CaptureMeasurement(entryId, sequence, "flightTime", MeasuredValue.Of(flightTime)));
        await ApiClient.PostCommandAsync<EntryId>(
            Client, "/capture-measurement", new CaptureMeasurement(entryId, sequence, "landingDistance", MeasuredValue.Of(distance)));
        return sequence;
    }

    private static async Task CapturePremierFlagAsync(EntryId entryId, int sequence, string flag) =>
        await ApiClient.PostCommandAsync<EntryId>(
            Client, "/capture-measurement", new CaptureMeasurement(entryId, sequence, flag, MeasuredValue.Of(true)));

    private async Task<(GroupScoreView View, CompetitorTaskResultView Result)> PremierResultOfPilot1Async()
    {
        var view = (await FetchAllGroupViewsAsync(roundOrdinal: 1))
            .Single(v => v.Results.Any(r => r.CompetitorRef == this.premierPilot1));
        return (view, view.Results.Single(r => r.CompetitorRef == this.premierPilot1));
    }

    private static async Task<string> ReadProblemTitleAsync(HttpResponseMessage response)
    {
        using var document = System.Text.Json.JsonDocument.Parse(await response.Content.ReadAsStringAsync(Xunit.TestContext.Current.CancellationToken));
        return document.RootElement.GetProperty("title").GetString()!;
    }

    private async Task<Group> ResolveGroupAsync(int roundOrdinal) =>
        (await ResolveGroupsAsync(roundOrdinal)).Single(g => g.Ordinal == 1);

    /// <summary>Every group drawn into the round's one task-round, in draw order.</summary>
    private async Task<IReadOnlyList<Group>> ResolveGroupsAsync(int roundOrdinal)
    {
        var view = await ApiClient.GetAsync<CompetitionView>(Client, new Uri($"/competition?id={this.competitionId.Value}", UriKind.RelativeOrAbsolute));
        var phase = view.Competition.Phases.Single();
        var round = phase.Rounds.Single(r => r.Ordinal == roundOrdinal);
        return round.TaskRounds.Single().Groups;
    }

    /// <summary>
    /// The task-round result for every group: omitting groupRef scores them all.
    /// </summary>
    private async Task<List<GroupScoreView>> FetchAllGroupViewsAsync(int roundOrdinal)
    {
        var url = $"/task-round-result?competitionRef={this.competitionId.Value}&phaseOrdinal=0&roundOrdinal={roundOrdinal}&taskRoundOrdinal=1";
        return await ApiClient.GetAsync<List<GroupScoreView>>(Client, new Uri(url, UriKind.RelativeOrAbsolute));
    }

    /// <summary>
    /// Opens an entry and flight and captures every task D metric; all but flightTime
    /// contribute zero, so raw == flightTime.
    /// </summary>
    private async Task<EntryId> CaptureFlightAsync(int roundOrdinal, GroupId groupRef, CompetitorId competitorRef, decimal flightTime)
    {
        var entryId = await ApiClient.PostCommandAsync<EntryId>(
            Client, "/open-entry", new OpenEntry(this.competitionId, 0, roundOrdinal, 1, groupRef, competitorRef));

        await ApiClient.PostCommandAsync<EntryId>(Client, "/open-flight", new OpenFlight(entryId));

        await CaptureAsync(entryId, "flightTime", MeasuredValue.Of(flightTime));
        await CaptureAsync(entryId, "startHeight", MeasuredValue.Of(0m));
        await CaptureAsync(entryId, "overflySeconds", MeasuredValue.Of(0m));
        await CaptureAsync(entryId, "touchedByCompetitor", MeasuredValue.Of(false));
        await CaptureAsync(entryId, "landingDistance", MeasuredValue.Of(100m)); // beyond the last row -> Rest(0)

        return entryId;
    }

    private static async Task CaptureAsync(EntryId entryId, string metric, MeasuredValue value) =>
        await ApiClient.PostCommandAsync<EntryId>(Client, "/capture-measurement", new CaptureMeasurement(entryId, 1, metric, value));
}
