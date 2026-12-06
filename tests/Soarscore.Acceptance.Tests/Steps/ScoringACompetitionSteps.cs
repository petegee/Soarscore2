// kanban/completed/scoring-steel-thread-plan.md WI-10 — step definitions for
// Features/ScoringACompetition.feature. Every step drives real HTTP against
// the real Soarscore.Api (AcceptanceFixture.Client), the same discipline
// CapturingAScoreSteps.cs (WI-13 of the earlier plan) established.
//
// A self-contained Steps class per feature file, exactly that earlier
// precedent's shape: Reqnroll binds step regexes assembly-wide, and its own
// scenario state lives in plain private fields (not ScenarioContext), so two
// [Binding] classes sharing an identical regex would collide as an ambiguous
// match. This class deliberately phrases its Given steps differently from
// CapturingAScoreSteps' ("the F5J class is published" vs. "a published F5J
// class definition") rather than attempting to share state across classes.
//
// F5J only (30-f5j) — literal MinPerGroup 6, so a 6-competitor field draws to
// exactly one group per round and a 12-competitor field to two
// (kanban/completed/multi-group-normalisation-coverage.md), and a real
// Normalise block (WinnerScore 1000, HigherIsBetter, no rounding). Every flight fixes
// startHeight/landingDistance/overflySeconds/touchedByCompetitor to values
// that contribute zero to the raw score (see ScoringEventStoreTests.cs's
// header, WI-9, for the identical convention), so raw score == flightTime
// exactly and every expected value below is computed from that one fact.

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

    // WI-4 (kanban/completed/entry-scoped-deduct-points-penalties-inert.md):
    // no seed class declares an entry-scoped PerOccurrence deduct-points penalty
    // — all seven FAI classes declare their deductions for Competition-scope
    // recording (story D5) — so the scenario derives one from the F5J corpus
    // class, whose task machinery these steps already fly: CaptureFlightAsync's
    // zero-contribution metrics make raw == flightTime for it exactly as for
    // plain F5J. The added definition joins no exclusion group and carries only
    // a DeductPoints effect, so adoption check 16 admits it.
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

    // WI-4 (kanban/completed/aggregated-scoped-zero-effects-and-entry-scoped-disqualify-no-op.md#wi-4):
    // a shape-alike of F3B's nonConformingWinch (SeedF3B.cs — the seed class
    // itself is not imported): the rule zeroes the flight AND deducts 1000
    // from the final score (F3B.2.2 p), so one recorded infraction acts in
    // both stages — the mixed-effect rule, D-A4. Declared on the F5J corpus
    // class so these steps' task machinery flies it unchanged; no Accrual, no
    // exclusion group — the seed definition carries neither.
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
        // Competition-floor story (competition-total-floor-and-fai-floor-audit.md;
        // owner decision 2026-09-30: class-level datum, applies corpus-wide):
        // 30-f5j's class now states FloorTotalAtZero (5.5.11.12 n),
        // which would record this scenario's 0 − 1000 as 0 — merging the two
        // outcomes the D-A4 pin must distinguish (deducted −1000 vs a dropped
        // half's un-deducted 0). The floor is not what this scenario tests, so
        // the fixture class clears the datum and keeps pinning the raw −1000.
        FloorTotalAtZero = null,
    };

    // WI-4: a Disqualify-carrying definition shaped like F3F's
    // prohibitedTelemetry (SeedF3F.cs) — flag-only at every stage (D-B2): no
    // arithmetic change, the competitor simply leaves the placings. It joins
    // no exclusion group, and adoption check 16 admits only all-DeductPoints
    // definitions into one anyway, so nothing can suppress the flag (D-B4).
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

    // WI-1 (this story): the F3K-style safetyInfraction exclusion group on the
    // F5J corpus class so the task machinery (single task per round, no
    // catalogue selection) works unchanged. The safetyInfraction group has two
    // 100-point penalties (object contact + person outside safety area) that
    // tie at 100.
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

    // Populated by the two-group scenario's When step, read by its Then steps:
    // groupRef → (competitorRef → flight time), so each group's own winner is
    // recoverable without reference to the other group's.
    private readonly Dictionary<GroupId, Dictionary<CompetitorId, decimal>> flightTimesByGroup = [];

    // Populated by the penalty/annulment scenarios' When steps, read by their
    // Then steps (kanban/completed/annul-and-penalise-the-second-entry-thread.md WI-10).
    private CompetitorId annulReplacementCompetitor;
    private CompetitorId flightPenaltyCompetitor;
    private CompetitorId flightPenaltyWinner;
    private CompetitorId aggregatePenaltyCompetitor;
    private readonly Dictionary<CompetitorId, decimal> aggregateScenarioTimes = [];

    // Populated by the entry-scoped deduction scenario's When step, read by its
    // Then steps (kanban/completed/entry-scoped-deduct-points-penalties-inert.md WI-4).
    private CompetitorId entryDeductionCompetitor;
    private CompetitorId entryDeductionCleanWinner;

    // Every competitor's expected normalised score, computed in the When step
    // from the deducted-ratio arithmetic the Then steps assert.
    private readonly Dictionary<CompetitorId, decimal> entryDeductionExpectedScores = [];

    // Populated by the task-round-scoped zero scenario's Given, read by its
    // Then steps (kanban/completed/aggregated-scoped-zero-effects-and-entry-scoped-disqualify-no-op.md#wi-4).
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

    // WI-4 — the story's Given text states the flying as already-done setup,
    // so this step makes it true: the same create/draw/fly walk the sibling
    // scenarios' Givens and Whens make, reusing those binding methods rather
    // than duplicating their bodies. Competitor 1 flies the group's LONGEST
    // time (600) — their unpenalised winner-anchor position — so a pipeline
    // that fails to zero them leaves them the placed winner and the Then
    // steps fail loudly instead of vacuously.
    [Given("^a competition adopting it, drawn, with competitor 1 having flown round 1$")]
    public async Task GivenACompetitionAdoptingItDrawnWithCompetitor1HavingFlownRound1()
    {
        await GivenACompetitionIsCreatedAdoptingItWithRegisteredCompetitors(6);
        await GivenThePreliminaryPhaseIsDrawnForRounds(1);

        var group = await ResolveGroupAsync(roundOrdinal: 1);

        // Winner-anchor times: competitor 1's 600 is the group's longest, the
        // clean best is 500, and every clean normalised score (600, 640, 680,
        // 720, 1000 against the 500 anchor) is an exact decimal.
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
    /// Makes the scenario's one-group setup explicit rather than implicit in
    /// the helpers: F5J's literal MinPerGroup 6 (SeedF5J.cs) means a 6-pilot
    /// field draws to exactly one group, which is what makes "the group's
    /// winner" and "the round's winner" indistinguishable in this scenario.
    /// Normalisation is per *group* (docs/rules/f5j.md, 5.5.11.12) — a field
    /// large enough to draw two groups produces two competitors on 1000.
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
    /// The multi-group counterpart: 12 competitors against F5J's MinPerGroup 6
    /// draw to two groups of 6 (PhaseDraw.BuildGroups: groupCount =
    /// field / minPerGroup, sizes evenly split). Asserted rather than assumed,
    /// because every later step in this scenario is about the boundary
    /// between the two groups — if the draw ever produced one group of 12 the
    /// scenario would still pass while testing nothing.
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

        // Distinct, ascending — an unambiguous single winner (the highest).
        // Capped below the horn: these scenarios are about normalisation
        // mechanics, and a 600 reading is a flyaway under the capped 599
        // prelim (landing-zero-and-flyaway-encoding) — the horn band is
        // pinned by the domain tests, not here.
        foreach (var i in Enumerable.Range(0, group.CompetitorRefs.Length))
        {
            var flightTime = 300m + i * 50m; // 300, 350, 400, 450, 500, 550
            this.scenario1FlightTimes[group.CompetitorRefs[i]] = flightTime;
            await CaptureFlightAsync(1, group.Id, group.CompetitorRefs[i], flightTime);
        }
    }

    /// <summary>
    /// Two groups flying in different air: group 1's times 300..400, group 2's
    /// 440..550. Every value is a whole multiple of its own group's winner
    /// over 1000 (750, 800, 850, 900, 950, 1000 and 800, 840, 880, 920, 960,
    /// 1000), so the expected scores are exact decimals; and the two groups'
    /// ranges do not overlap, so normalising the whole round against one
    /// winner would move every score in the other group. Group 2 stops at
    /// 550 — a 600 reading is a flyaway under the capped 599 prelim
    /// (landing-zero-and-flyaway-encoding), and these scenarios are about
    /// normalisation mechanics, not the horn band.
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

        // Skill constant per competitor across rounds (raw == flightTime, this
        // file's header), except competitor 1's deliberately low round 3 —
        // 100, well below their own normal 250, so round 3 is unambiguously
        // their worst round. Winner is always competitor index 5 (500,
        // constant), so every round's winnerRaw is 500 and normalised score
        // is exactly 2 * flightTime — no repeating decimals to compare.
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

        // competitor 1's 5 normalised round scores: 500, 500, 200, 500, 500
        // (round 3 is 2 * 100). Without the drop: sum of all 5. With the
        // drop (F5J: ByRound, DropCount 1, ApplyWhenRoundsCompletedAtLeast 5
        // — SeedF5J.cs — exactly met by 5 flown rounds): the lowest round
        // (round 3's 200) is removed.
        this.expectedWithoutDrop = (4 * (2m * skillByCompetitor[this.competitor1])) + (2m * shortFlightTime);
        this.expectedWithDrop = 4 * (2m * skillByCompetitor[this.competitor1]);
    }

    [When("^every competitor flies five rounds, competitor 1's round 2 flight zeroed for (a motor restart|a landing outside 75 m)$")]
    public async Task WhenEveryCompetitorFliesFiveRoundsCompetitor1SRound2FlightZeroedFor(string cause)
    {
        // Winner-anchor 500 in every round, so competitor 1's normalised score is 2 * flight time:
        // 600, (zeroed), 362, 580, 700. The zeroed round flies 250 first, so only the zeroing
        // takes it to 0. Pre-drop total 2242; keeping the zero drops round 3 (362) -> 1880;
        // dropping the zero keeps round 3 -> 2242.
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

        // Skill constant per competitor across the two rounds actually flown
        // — winner is always competitor index 5 (500), so normalised == 2 *
        // flightTime exactly, same reasoning as the drop scenario above.
        // Round 3 is drawn (it exists in the competition's structure) but no
        // Entry is ever opened for it, for anyone — finding 5's case.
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
    /// The F3F.1.5 provisional re-flight shape, exercised end to end: a
    /// competitor's first attempt is captured, a second open is refused while
    /// that attempt is live (openEntry.alreadyOpen), the attempt is annulled,
    /// and a replacement opens and flies — scoring the replacement, not the
    /// annulled attempt.
    /// </summary>
    [When("^competitor 1's first attempt is annulled and replaced by a re-flight$")]
    public async Task WhenCompetitor1SFirstAttemptIsAnnulledAndReplacedByAReFlight()
    {
        var group = await ResolveGroupAsync(roundOrdinal: 1);
        var competitor = group.CompetitorRefs[0];

        // First attempt: a full flight at 400 s.
        var firstEntryId = await CaptureFlightAsync(1, group.Id, competitor, 400m);

        // A second open before the annulment is refused — the bookkeeping half
        // of the re-flight rule, exercised over real HTTP (WI-6).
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

        // Times chosen so normalised scores are exact (winner 400 → ×2.5): the
        // penalised competitor flies 300 (mid-field, never the winner), the rest
        // 320..400, so zeroing the penalised attempt does not move the winner.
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
    /// The data this step flies makes the deduction's PLACEMENT observable in
    /// exact decimals (raw == flightTime per the file header). Competitor 1
    /// flies the group's longest time (590 — deliberately below the 600 horn:
    /// a 600 reading is a flyaway under the capped 599 prelim, and this
    /// scenario is about deduction placement, not the horn band) — their
    /// unpenalised winner-anchor position; one clean competitor flies 500,
    /// above competitor 1's deducted raw but below their unpenalised one;
    /// the rest fill distinct mid-field values. Two records of the same
    /// infraction are then made against competitor 1's Entry: GetEntryPenalties
    /// groups them into OccurrenceCount 2 (ScoringService), and the
    /// PerOccurrence definition accrues 2 x 100 = 200 pre-normalisation.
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

        // Recorded AFTER capture — NFR-4, no imposed ordering on score capture:
        // penalties stay recordable at any time because scoring happens only
        // at read time.
        await ApiClient.PostCommandAsync<EntryId>(
            Client, "/record-entry-penalty",
            new RecordEntryPenalty(penalisedEntryId, "lateLanding", PenaltyScope.Entry, null, "the scorer"));
        await ApiClient.PostCommandAsync<EntryId>(
            Client, "/record-entry-penalty",
            new RecordEntryPenalty(penalisedEntryId, "lateLanding", PenaltyScope.Entry, null, "the scorer"));

        // Data invariants the Then steps rely on, asserted rather than assumed:
        // the clean best raw outranks the deducted one (so the "if any clean
        // flight outscores their deducted raw" clause of the scenario holds),
        // and every normalised score divides exactly under that anchor.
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
    /// safetyInfraction tie-fix scenario: competitor 1 gets two equal 100-point
    /// safety penalties (object contact + person outside safety area) in the same
    /// attempt. F3K.4.3 "each flight attempt may only incur a single penalty… only the highest penalty will be applied"
    /// Both penalties are 100 points in the "safetyInfraction" exclusion group.
    /// The engine ensures exactly one survives → 100 total deduction, not 200.
    /// </summary>
    [When("^every competitor flies, competitor 1 committing an object contact and a person contact outside the safety area$")]
    public async Task WhenEveryCompetitorFliesCompetitor1CommittingObjectContactAndPersonContactOutsideSafetyArea()
    {
        var group = await ResolveGroupAsync(roundOrdinal: 1);
        var penalised = group.CompetitorRefs[0];

        // Times chosen so competitor 1 flies a solid mid-field time (300),
        // competitor 6 (index 5) flies 500 and is the clean winner.
        // Raw == flightTime exactly (zero-contribution metrics per file header).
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

        // Expected scores: clean winner (500 raw) → 1000 normalised.
        // Competitor 1: 300 raw, minus 100 penalty (not 200) → 200 effective raw.
        // Normalised against winner's 500: 1000 × 200 / 500 = 400.
        // Others: 1000 × their raw / 500.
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
        // The aggregate-side command — the same /record-competition-penalty
        // surface the 300-point safety scenario drives — now scoped to the
        // task-round: the payload's TaskRound coordinate is what anchors the
        // zeroing to round 1 (D-A2), and the write side refuses a
        // Zero*-carrying record without one (D-A3).
        await ApiClient.PostCommandAsync<CompetitionId>(
            Client, "/record-competition-penalty",
            new RecordCompetitionPenalty(this.competitionId, "nonConformingWinch", PenaltyScope.TaskRound,
                this.taskRoundZeroCompetitor, new TaskRoundCoordinate(0, 1, 1), "the contest director"));
    }

    [When("^the CD records that infraction against competitor 1's entry$")]
    public async Task WhenTheCdRecordsThatInfractionAgainstCompetitor1SEntry()
    {
        // The same /record-entry-penalty surface the late-landing scenario
        // drives. Recorded AFTER capture — NFR-4, no imposed ordering on score
        // capture: scoring happens only at read time.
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

        // The whole point of the scenario: a round of two groups has two
        // competitors on 1000, not one. A pipeline that normalised per round
        // would leave exactly one across the pair.
        views.SelectMany(v => v.Results).Count(r => r.RawScore == 1000m).Should().Be(2);
    }

    /// <summary>
    /// The explicit counterfactual. Normalising the whole round against its
    /// single best flight time is the plausible wrong implementation; this
    /// step computes what every score WOULD be under it and requires the
    /// slower group's actual scores to differ, so the assertion fails loudly
    /// rather than coincidentally agreeing.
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
            // The expected score already carries the single 100-point
            // deduction (100 raw, doubled to 200 on the normalised
            // leaderboard by the group's ×2). If the bug were present
            // (200 deducted), the leaderboard score would be a further
            // 200 lower.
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

        // Assertion mapping. The view layer exposes only post-normalisation
        // scores (displaying pre-normalisation scores is out of scope here:
        // kanban/completed/pre-normalisation-score-view-field.md), so "200 lower
        // than their unpenalised raw" rides the ratio the deduction feeds:
        // D3 places the subtraction pre-normalisation INSIDE winner finding,
        // so the group's 1000 anchors on the best DEDUCTED raw (500, a clean
        // flight) and every cell reads 1000 x effectiveRaw / 500 —
        //
        //     competitor 1: 1000 x (590 - 2x100) / 500 = 780   not their
        //                unpenalised anchor position of 1000 (the inert bug)
        //     clean peers:  1000 x t / 500             = 600 / 640 / 680 / 720
        //     clean best:   1000 x 500 / 500           = 1000
        //
        // Every row is asserted because misplacing the deduction moves other
        // rows even where competitor 1's coincides: applied POST-normalisation
        // flat it would leave the anchor on the unpenalised 590 (clean best
        // then reads 847.46...); ignoring occurrence count reads 980.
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

        // The "if" clause is a fact of the When step's data: the best clean
        // raw (500) outscores competitor 1's deducted raw (590 - 200 = 390),
        // so normalisation must move off them — under the same max-over-
        // deducted-raws that found them the anchor while unpenalised. A
        // pipeline scoring the penalised flight from its unpenalised anchor
        // position fails here first.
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

        // The zeroed competitor is excluded from normalisation's winner-finding
        // — the same guarantee an entry-scoped Zero* gets (D-A1). Competitor 1
        // flew the group's longest time, so a pipeline that failed to zero them
        // would keep them the 1000 anchor and this would fail loudly.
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

        // The definition's two halves act once each (D-A4): the ZeroFlight
        // half zeroed the task-round result, so 0 feeds the aggregate, and the
        // DeductPoints 1000 half still deducts at the aggregate stage —
        // total 0 - 1000, not the un-deducted 0 a dropped half would leave.
        score.Disqualified.Should().BeFalse();
        score.Score.Should().Be(-1000m);
    }

    [Then("^competitor 1's score is unchanged but they hold no placing$")]
    public async Task ThenCompetitor1SScoreIsUnchangedButTheyHoldNoPlacing()
    {
        var view = await ApiClient.GetAsync<CompetitionScoreView>(Client, new Uri($"/competition-result?competitionRef={this.competitionId.Value}", UriKind.RelativeOrAbsolute));

        var score = view.Scores.Single(s => s.CompetitorRef == this.entryDisqualifyCompetitor);

        // Flag-only (D-B2): competitor 1 flew the 1000 anchor and keeps the
        // score unchanged — but RankingEngine excludes flagged competitors
        // from placings, so Placing is null and the best clean competitor is
        // placed 1st in their stead. (A pipeline that failed to set the flag
        // would leave competitor 1 placed 1st.)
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
    /// The task-round result for every group at once — the query's groupRef is
    /// optional, and omitting it scores every group in the task-round
    /// (ScoreTaskRound.cs), which is the read a scorer actually does when a
    /// whole round is on the board.
    /// </summary>
    private async Task<List<GroupScoreView>> FetchAllGroupViewsAsync(int roundOrdinal)
    {
        var url = $"/task-round-result?competitionRef={this.competitionId.Value}&phaseOrdinal=0&roundOrdinal={roundOrdinal}&taskRoundOrdinal=1";
        return await ApiClient.GetAsync<List<GroupScoreView>>(Client, new Uri(url, UriKind.RelativeOrAbsolute));
    }

    /// <summary>
    /// Opens an Entry, opens its one flight, and captures every metric F5J's
    /// task D references. Every metric but flightTime is fixed to a value
    /// that contributes zero to the raw score (this file's header), so raw
    /// score == flightTime.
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
