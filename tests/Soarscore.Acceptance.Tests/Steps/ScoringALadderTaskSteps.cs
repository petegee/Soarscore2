// Step definitions for Features/ScoringALadderTask.feature. Real HTTP against
// the real Soarscore.Api (AcceptanceFixture.Client). Reqnroll binds step regexes
// assembly-wide, so every step here says "ladder pilot" and cannot collide with
// another feature's phrasing.
//
// The class is test-only: nothing is added to the seed catalogue. Its single
// task (code L) selects a ladder of 30 s, +15 s a rung, 7 rungs and scores each
// credited flight's clamped flight time at 1 point per second; flights that
// land outside the field are zeroed by the flight gate; the landing penalty is
// an aggregate 100-point deduction. flightTime is unassumed, so a flight
// opened without it is awaiting capture.

using System.Collections.Immutable;
using System.Globalization;
using System.Text.RegularExpressions;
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

namespace Soarscore.Acceptance.Tests.Steps;

[Binding]
public sealed partial class ScoringALadderTaskSteps
{
    private static HttpClient Client => AcceptanceFixture.Client;

    private static readonly ClassDefinition LadderClass = new()
    {
        Name = "Ladder acceptance fixture",
        Version = "acceptance ladder",
        Reflight = new ReflightRule
        {
            EntitledScores = ReflightSelection.Replacement,
            OthersScore = ReflightSelection.BetterOf,
            MinNewGroupSize = 4,
        },
        Penalties =
        [
            new PenaltyDefinition
            {
                InfractionType = "landing",
                Effects = [new PenaltyEffectSpec(PenaltyEffect.DeductPoints, 100m)],
            },
        ],
        Phases =
        [
            new PhaseDefinition
            {
                Ordinal = 1,
                Type = PhaseType.Preliminary,
                Validity = new ValidityRule { MinRounds = 1 },
                Tasks =
                [
                    new TaskDefinition
                    {
                        Code = "L",
                        Name = "Ladder",
                        Metrics =
                        [
                            new MetricDefinition { Name = "flightTime", Kind = MeasuredKind.Number, Unit = "s" },
                            new MetricDefinition
                            {
                                Name = "landedWithinWindow",
                                Kind = MeasuredKind.Flag,
                                WhenNotRecorded = MeasuredValue.Of(true),
                            },
                        ],
                        Flights = new LadderFlights { StartTarget = 30m, Step = 15m, Count = 7 },
                        Timing = new TaskTiming { Kind = WorkingTimeKind.Fixed, WorkingTime = 600 },
                        Group = new GroupConstraint { MinPerGroup = 4 },
                        FlightValidWhen = new Comparison
                        {
                            LeftMetricRef = "landedWithinWindow",
                            Op = Comparator.EqualTo,
                            RightValue = MeasuredValue.Of(true),
                        },
                        Score = [new RateTerm { MetricRef = "flightTime", Rate = 1 }],
                    },
                ],
            },
        ],
    };

    private string? classContentHash;
    private CompetitionId competitionId;
    private readonly List<CompetitorId> competitors = [];
    private GroupId groupId;
    private readonly Dictionary<CompetitorId, EntryId> originalEntries = [];
    private EntryId? reflightEntryId;

    // ---------------------------------------------------------------- Given

    [Given(@"^a published ladder class of 30 seconds, rising 15 seconds a rung, up to 7 rungs$")]
    public async Task GivenAPublishedLadderClass()
    {
        this.classContentHash = await ApiClient.PostCommandAsync<string>(
            Client, "/publish-class-definition", new PublishClassDefinition(LadderClass));
    }

    [Given(@"^a ladder competition is created with (\d+) registered pilots$")]
    public async Task GivenALadderCompetitionIsCreated(int count)
    {
        var slug = Guid.NewGuid().ToString("N")[..8];
        this.competitionId = await ApiClient.PostCommandAsync<CompetitionId>(
            Client, "/create-competition",
            new CreateCompetition($"Ladder Acceptance {slug}", "Taupo", new DateOnly(2026, 11, 18), new DateOnly(2026, 11, 19), this.classContentHash!));

        for (var i = 0; i < count; i++)
        {
            var personId = await ApiClient.PostCommandAsync<PersonId>(
                Client, "/register-person",
                new RegisterPerson($"Ladder Pilot {i + 1}", new ContactDetails { Email = $"ladder-{slug}-{i}@soarscore.test" }, null));
            this.competitors.Add(await ApiClient.PostCommandAsync<CompetitorId>(
                Client, "/register-competitor", new RegisterCompetitor(this.competitionId, personId)));
        }
    }

    [Given(@"^the ladder round is drawn with all (\d+) pilots in one group$")]
    public async Task GivenTheLadderRoundIsDrawn(int count)
    {
        await ApiClient.PostCommandAsync<CompetitionId>(Client, "/draw-phase", new DrawPhase(this.competitionId, 1));
        await ApiClient.PostCommandAsync<CompetitionId>(Client, "/accept-draw", new AcceptDraw(this.competitionId));

        var view = await ApiClient.GetAsync<CompetitionView>(
            Client, new Uri($"/competition?id={this.competitionId.Value}", UriKind.RelativeOrAbsolute));
        var groups = view.Competition.Phases.Single().Rounds.Single().TaskRounds.Single().Groups;
        groups.Should().ContainSingle();
        groups.Single().CompetitorRefs.Should().HaveCount(count);
        this.groupId = groups.Single().Id;
    }

    [Given(@"^ladder pilot (\d+) has flown ([\d, and]+) seconds$")]
    public async Task GivenLadderPilotHasFlown(int pilot, string times) => await FlyAsync(pilot, times);

    [Given(@"^the CD grants ladder pilot (\d+) a re-flight with the other three pilots as fillers$")]
    public async Task GivenTheCdGrantsAReflight(int pilot)
    {
        var competitorRef = this.competitors[pilot - 1];
        var fillers = this.competitors.Where(c => c != competitorRef).Take(3).ToImmutableArray();

        var reflightGroup = await ApiClient.PostCommandAsync<GroupId>(
            Client, "/append-reflight-group",
            new AppendReflightGroup(this.competitionId, 0, 1, 1, [competitorRef, .. fillers], "Timing failure"));
        this.reflightEntryId = await ApiClient.PostCommandAsync<EntryId>(
            Client, "/open-entry",
            new OpenEntry(this.competitionId, 0, 1, 1, reflightGroup, competitorRef, ReflightRole.Entitled));
    }

    // ----------------------------------------------------------------- When

    [When(@"^ladder pilot (\d+) flies ([\d, and]+) seconds$")]
    public async Task WhenLadderPilotFlies(int pilot, string times) => await FlyAsync(pilot, times);

    [When(@"^ladder pilot (\d+) flies the re-flight for ([\d, and]+) seconds$")]
    public async Task WhenLadderPilotFliesTheReflight(int pilot, string times)
    {
        pilot.Should().BePositive();
        this.reflightEntryId.Should().NotBeNull("the re-flight must be granted before it is flown");
        var sequence = 0;
        foreach (var seconds in ParseNumbers(times))
        {
            sequence++;
            await ApiClient.PostCommandAsync<EntryId>(Client, "/open-flight", new OpenFlight(this.reflightEntryId!.Value, sequence));
            await CaptureAsync(this.reflightEntryId.Value, sequence, "flightTime", MeasuredValue.Of(seconds));
        }
    }

    [When(@"^ladder pilot (\d+)'s flight (\d+) landed outside the field$")]
    public async Task WhenLadderPilotsFlightLandedOutsideTheField(int pilot, int sequence)
    {
        var entryId = this.originalEntries[this.competitors[pilot - 1]];
        await CaptureAsync(entryId, sequence, "landedWithinWindow", MeasuredValue.Of(false));
    }

    [When(@"^ladder pilot (\d+) opens flight (\d+) with no flight time captured yet$")]
    public async Task WhenLadderPilotOpensAFlightWithNoTime(int pilot, int sequence)
    {
        var entryId = await EntryOfAsync(pilot);
        await ApiClient.PostCommandAsync<EntryId>(Client, "/open-flight", new OpenFlight(entryId, sequence));
    }

    [When(@"^the CD records a landing penalty against ladder pilot (\d+)$")]
    public async Task WhenTheCdRecordsALandingPenalty(int pilot)
    {
        await ApiClient.PostCommandAsync<CompetitionId>(
            Client, "/record-competition-penalty",
            new RecordCompetitionPenalty(
                this.competitionId, "landing", PenaltyScope.Competition,
                this.competitors[pilot - 1], new TaskRoundCoordinate(0, 1, 1), "the contest director"));
    }

    // ----------------------------------------------------------------- Then

    [Then(@"^ladder pilot (\d+)'s round score is (\d+)$")]
    public async Task ThenLadderPilotsRoundScoreIs(int pilot, decimal score)
    {
        var row = await RowAsync(pilot, ReflightRole.Original);
        row.State.Should().Be(TaskResultState.Valid);
        row.RawScore.Should().Be(score);
    }

    [Then(@"^ladder pilot (\d+)'s credited flights are ([\d, and]+)$")]
    public async Task ThenLadderPilotsCreditedFlightsAre(int pilot, string flights)
    {
        var row = await RowAsync(pilot, ReflightRole.Original);
        row.Flights.Select(f => f.Sequence).Should().Equal(ParseNumbers(flights).Select(n => (int)n));
    }

    [Then(@"^ladder pilot (\d+)'s credited points are ([\d, and]+)$")]
    public async Task ThenLadderPilotsCreditedPointsAre(int pilot, string points)
    {
        var row = await RowAsync(pilot, ReflightRole.Original);
        row.Flights.Select(f => f.Terms.Sum(t => t.Points)).Should().Equal(ParseNumbers(points));
    }

    [Then(@"^ladder pilot (\d+)'s round shows a result of 0 with no credited flights$")]
    public async Task ThenLadderPilotsRoundShowsZero(int pilot)
    {
        var row = await RowAsync(pilot, ReflightRole.Original);
        row.State.Should().Be(TaskResultState.Valid);
        row.RawScore.Should().Be(0m);
        row.Flights.Should().BeEmpty();
    }

    [Then(@"^ladder pilot (\d+)'s competition total is (-?\d+) points$")]
    public async Task ThenLadderPilotsCompetitionTotalIs(int pilot, decimal total)
    {
        var view = await ApiClient.GetAsync<CompetitionScoreView>(
            Client, new Uri($"/competition-result?competitionRef={this.competitionId.Value}", UriKind.RelativeOrAbsolute));
        view.Scores.Single(s => s.CompetitorRef == this.competitors[pilot - 1]).Score.Should().Be(total);
    }

    [Then(@"^ladder pilot (\d+)'s flight (\d+) is awaiting capture$")]
    public async Task ThenLadderPilotsFlightIsAwaitingCapture(int pilot, int sequence)
    {
        var row = await RowAsync(pilot, ReflightRole.Original);
        row.AwaitingCapture.Select(a => a.FlightSequence).Should().Contain(sequence);
    }

    [Then(@"^ladder pilot (\d+) has no round result yet$")]
    public async Task ThenLadderPilotHasNoRoundResultYet(int pilot)
    {
        var row = await RowAsync(pilot, ReflightRole.Original);
        row.State.Should().Be(TaskResultState.NoResult);
        row.AwaitingCapture.Should().NotBeEmpty();
    }

    [Then(@"^ladder pilot (\d+)'s re-flight round score is (\d+)$")]
    public async Task ThenLadderPilotsReflightScoreIs(int pilot, decimal score)
    {
        var row = await RowAsync(pilot, ReflightRole.Entitled);
        row.State.Should().Be(TaskResultState.Valid);
        row.RawScore.Should().Be(score);
    }

    [Then(@"^ladder pilot (\d+)'s re-flight credited points are ([\d, and]+)$")]
    public async Task ThenLadderPilotsReflightCreditedPointsAre(int pilot, string points)
    {
        var row = await RowAsync(pilot, ReflightRole.Entitled);
        row.Flights.Select(f => f.Terms.Sum(t => t.Points)).Should().Equal(ParseNumbers(points));
    }

    // --------------------------------------------------------------- helpers

    private async Task<EntryId> EntryOfAsync(int pilot)
    {
        var competitorRef = this.competitors[pilot - 1];
        if (!this.originalEntries.TryGetValue(competitorRef, out var entryId))
        {
            entryId = await ApiClient.PostCommandAsync<EntryId>(
                Client, "/open-entry", new OpenEntry(this.competitionId, 0, 1, 1, this.groupId, competitorRef));
            this.originalEntries[competitorRef] = entryId;
        }

        return entryId;
    }

    private async Task FlyAsync(int pilot, string times)
    {
        var entryId = await EntryOfAsync(pilot);
        var sequence = 0;
        foreach (var seconds in ParseNumbers(times))
        {
            sequence++;
            await ApiClient.PostCommandAsync<EntryId>(Client, "/open-flight", new OpenFlight(entryId, sequence));
            await CaptureAsync(entryId, sequence, "flightTime", MeasuredValue.Of(seconds));
        }
    }

    private static async Task CaptureAsync(EntryId entryId, int sequence, string metric, MeasuredValue value) =>
        await ApiClient.PostCommandAsync<EntryId>(
            Client, "/capture-measurement", new CaptureMeasurement(entryId, sequence, metric, value));

    private async Task<CompetitorTaskResultView> RowAsync(int pilot, ReflightRole role)
    {
        var views = await ApiClient.GetAsync<List<GroupScoreView>>(
            Client,
            new Uri($"/task-round-result?competitionRef={this.competitionId.Value}&phaseOrdinal=0&roundOrdinal=1&taskRoundOrdinal=1", UriKind.RelativeOrAbsolute));
        var rows = views.SelectMany(v => v.Results)
            .Where(r => r.CompetitorRef == this.competitors[pilot - 1] && r.Role == role)
            .ToList();
        rows.Should().ContainSingle($"ladder pilot {pilot} has one {role} row");
        return rows[0];
    }

    private static ImmutableArray<decimal> ParseNumbers(string list) =>
        [.. DigitsRegex().Matches(list).Select(m => decimal.Parse(m.Value, CultureInfo.InvariantCulture))];

    [GeneratedRegex(@"\d+")]
    private static partial Regex DigitsRegex();
}
