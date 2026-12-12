// Steps against the real API. Every phrase says "any-order" so Reqnroll's
// assembly-wide binding cannot collide with another feature. The test-only
// class is shaped like F5K Task A: four flights against 60/120/180/240 second
// targets in any order at 1 point per second, a 0.5 point per metre bonus
// below the 60 m reference launch height, a −10 penalty for landing outside
// the pilot area, and a flight gate that zeroes a landing outside the field.
// A twin task pairs the same targets in launch order, one per launch.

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
using Soarscore.Domain.Competitions;
using Soarscore.Domain.Entries;
using Soarscore.Domain.People;
using Soarscore.Domain.PublishedClassDefinition;
using Soarscore.Domain.Scoring;
using Xunit;

namespace Soarscore.Acceptance.Tests.Steps;

[Binding]
public sealed partial class ScoringAnAnyOrderTargetTaskSteps
{
    private static HttpClient Client => AcceptanceFixture.Client;

    private const string Director = "the contest director";

    private static readonly ClassDefinition AnyOrderClass = new()
    {
        Name = "Any-order target acceptance fixture",
        Version = "acceptance any-order",
        Reflight = new ReflightRule
        {
            EntitledScores = ReflightSelection.Replacement,
            OthersScore = ReflightSelection.BetterOf,
            MinNewGroupSize = 2,
        },
        Phases =
        [
            new PhaseDefinition
            {
                Ordinal = 1,
                Type = PhaseType.Preliminary,
                Validity = new ValidityRule { MinRounds = 2 },
                Rounds = new() { Kind = CompositionKind.ChooseFromCatalogue, TasksPerRound = 1 },
                Tasks =
                [
                    new TaskDefinition
                    {
                        Code = "A",
                        Name = "1, 2, 3, 4 minute flights in any order",
                        Metrics =
                        [
                            new MetricDefinition { Name = "flightTime", Kind = MeasuredKind.Number, Unit = "s" },
                            new MetricDefinition { Name = "launchAltitude", Kind = MeasuredKind.Number, Unit = "m" },
                            new MetricDefinition
                            {
                                Name = "landedOnField",
                                Kind = MeasuredKind.Flag,
                                WhenNotRecorded = MeasuredValue.Of(true),
                            },
                            new MetricDefinition
                            {
                                Name = "landedInPilotArea",
                                Kind = MeasuredKind.Flag,
                                WhenNotRecorded = MeasuredValue.Of(true),
                            },
                        ],
                        Flights = new BestNFlights
                        {
                            Count = 4,
                            RankByMetric = "flightTime",
                            Targets = TargetAssignment.AnyOrder,
                            TargetValues = [60, 120, 180, 240],
                        },
                        Timing = new TaskTiming { Kind = WorkingTimeKind.Fixed, WorkingTime = 600, MaxLaunches = 4 },
                        Group = new GroupConstraint { MinPerGroup = 2 },
                        FlightValidWhen = new Comparison
                        {
                            LeftMetricRef = "landedOnField",
                            Op = Comparator.EqualTo,
                            RightValue = MeasuredValue.Of(true),
                        },
                        Score =
                        [
                            new RateTerm { MetricRef = "flightTime", Rate = 1 },
                            new PiecewiseTerm
                            {
                                MetricRef = "launchAltitude",
                                Origin = 60m,
                                Bands = [new Band(null, 0, -0.5m)],
                            },
                            new ConditionalTerm
                            {
                                When = new Comparison
                                {
                                    LeftMetricRef = "landedInPilotArea",
                                    Op = Comparator.EqualTo,
                                    RightValue = MeasuredValue.Of(false),
                                },
                                Then = new ConstantTerm { Value = -10m },
                            },
                        ],
                    },
                    new TaskDefinition
                    {
                        Code = "B",
                        Name = "1, 2, 3, 4 minute flights in launch order",
                        Metrics =
                        [
                            new MetricDefinition { Name = "flightTime", Kind = MeasuredKind.Number, Unit = "s" },
                            new MetricDefinition { Name = "launchAltitude", Kind = MeasuredKind.Number, Unit = "m" },
                            new MetricDefinition
                            {
                                Name = "landedOnField",
                                Kind = MeasuredKind.Flag,
                                WhenNotRecorded = MeasuredValue.Of(true),
                            },
                            new MetricDefinition
                            {
                                Name = "landedInPilotArea",
                                Kind = MeasuredKind.Flag,
                                WhenNotRecorded = MeasuredValue.Of(true),
                            },
                        ],
                        Flights = new ExactlyNInOrder { Count = 4, TargetValues = [60, 120, 180, 240] },
                        Timing = new TaskTiming { Kind = WorkingTimeKind.Fixed, WorkingTime = 600, MaxLaunches = 4 },
                        Group = new GroupConstraint { MinPerGroup = 2 },
                        FlightValidWhen = new Comparison
                        {
                            LeftMetricRef = "landedOnField",
                            Op = Comparator.EqualTo,
                            RightValue = MeasuredValue.Of(true),
                        },
                        Score =
                        [
                            new RateTerm { MetricRef = "flightTime", Rate = 1 },
                            new PiecewiseTerm
                            {
                                MetricRef = "launchAltitude",
                                Origin = 60m,
                                Bands = [new Band(null, 0, -0.5m)],
                            },
                            new ConditionalTerm
                            {
                                When = new Comparison
                                {
                                    LeftMetricRef = "landedInPilotArea",
                                    Op = Comparator.EqualTo,
                                    RightValue = MeasuredValue.Of(false),
                                },
                                Then = new ConstantTerm { Value = -10m },
                            },
                        ],
                    },
                ],
            },
        ],
    };

    private string? classContentHash;
    private CompetitionId competitionId;
    private readonly List<CompetitorId> competitors = [];

    private sealed record Flown(decimal Seconds, decimal Height, bool Outside, bool OutsidePilotArea);

    // ---------------------------------------------------------------- Given

    [Given("^a published any-order class with 60, 120, 180 and 240 second targets$")]
    public async Task GivenAPublishedAnyOrderClass()
    {
        this.classContentHash = await ApiClient.PostCommandAsync<string>(
            Client, "/publish-class-definition", new PublishClassDefinition(AnyOrderClass));
    }

    [Given(@"^an any-order competition with (\d+) registered pilots$")]
    public async Task GivenAnAnyOrderCompetition(int count)
    {
        var slug = Guid.NewGuid().ToString("N")[..8];
        this.competitionId = await ApiClient.PostCommandAsync<CompetitionId>(
            Client, "/create-competition",
            new CreateCompetition($"Any-order Acceptance {slug}", "Taupo", new DateOnly(2026, 12, 10), new DateOnly(2026, 12, 11), this.classContentHash!));

        foreach (var i in Enumerable.Range(0, count))
        {
            var personId = await ApiClient.PostCommandAsync<PersonId>(
                Client, "/register-person",
                new RegisterPerson($"Any-order Pilot {i + 1}", new ContactDetails { Email = $"any-order-{slug}-{i}@soarscore.test" }, null));
            this.competitors.Add(await ApiClient.PostCommandAsync<CompetitorId>(
                Client, "/register-competitor", new RegisterCompetitor(this.competitionId, personId)));
        }
    }

    [Given("^the any-order rounds are drawn as tasks A and B$")]
    public async Task GivenTheAnyOrderRoundsAreDrawn()
    {
        PrescribedRound[] rounds =
        [
            new("A", [new PrescribedGroup([.. this.competitors])]),
            new("B", [new PrescribedGroup([.. this.competitors])]),
        ];

        var response = await ApiClient.PostCommandRawAsync(
            Client, "/prescribe-draw", new PrescribeDraw(this.competitionId, rounds, Director));

        var body = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        response.IsSuccessStatusCode.Should().BeTrue($"the any-order rounds prescribe: {body}");
        await ApiClient.PostCommandAsync<CompetitionId>(Client, "/accept-draw", new AcceptDraw(this.competitionId));
    }

    // ----------------------------------------------------------------- When

    [When(@"^any-order round (\d+) is flown:$")]
    public async Task WhenAnAnyOrderRoundIsFlown(int round, DataTable table)
    {
        ArgumentNullException.ThrowIfNull(table);
        foreach (var row in table.Rows)
        {
            Flown[] flights =
            [
                .. FlightRegex.Matches(row["flights"]).Select(m => new Flown(
                    decimal.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture),
                    decimal.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture),
                    m.Groups[3].Success,
                    m.Groups[4].Success)),
            ];
            await FlyAsync(int.Parse(row["pilot"], CultureInfo.InvariantCulture), round, flights);
        }
    }

    // ----------------------------------------------------------------- Then

    [Then(@"^any-order pilot (\d+)'s round (\d+) flight scores are ([\d, .and]+)$")]
    public async Task ThenAnyOrderPilotsFlightScoresAre(int pilot, int round, string scores)
    {
        var row = await RowAsync(pilot, round);
        row.Flights.OrderBy(f => f.Sequence).Select(f => f.Terms.Sum(t => t.Points))
            .Should().Equal(ParseDecimals(scores));
    }

    [Then(@"^any-order pilot (\d+)'s round (\d+) task result is ([\d.]+)$")]
    public async Task ThenAnyOrderPilotsTaskResultIs(int pilot, int round, decimal result) =>
        (await RowAsync(pilot, round)).PreNormalisationScore.Should().Be(result);

    [Then(@"^any-order pilot (\d+)'s round (\d+) shows a valid zero with (\d+) zeroed flights$")]
    public async Task ThenAnyOrderPilotsRoundShowsAValidZero(int pilot, int round, int zeroed)
    {
        var row = await RowAsync(pilot, round);
        row.State.Should().Be(TaskResultState.Valid);
        row.PreNormalisationScore.Should().Be(0m);
        row.Flights.Should().HaveCount(zeroed);
        row.Flights.Should().OnlyContain(f => f.Terms.Sum(t => t.Points) == 0m);
    }

    // --------------------------------------------------------------- helpers

    private async Task FlyAsync(int pilot, int round, IReadOnlyList<Flown> flights)
    {
        var view = await ApiClient.GetAsync<CompetitionView>(
            Client, new Uri($"/competition?id={this.competitionId.Value}", UriKind.RelativeOrAbsolute));
        var group = view.Competition.Phases.Single().Rounds.Single(r => r.Ordinal == round).TaskRounds.Single().Groups.Single();

        var entryId = await ApiClient.PostCommandAsync<EntryId>(
            Client, "/open-entry", new OpenEntry(this.competitionId, 0, round, 1, group.Id, this.competitors[pilot - 1]));

        foreach (var (index, flight) in flights.Index())
        {
            var sequence = index + 1;
            await ApiClient.PostCommandAsync<EntryId>(Client, "/open-flight", new OpenFlight(entryId, sequence));
            await CaptureAsync(entryId, sequence, "flightTime", MeasuredValue.Of(flight.Seconds));
            await CaptureAsync(entryId, sequence, "launchAltitude", MeasuredValue.Of(flight.Height));
            if (flight.Outside)
                await CaptureAsync(entryId, sequence, "landedOnField", MeasuredValue.Of(false));
            if (flight.OutsidePilotArea)
                await CaptureAsync(entryId, sequence, "landedInPilotArea", MeasuredValue.Of(false));
        }
    }

    private static async Task CaptureAsync(EntryId entryId, int sequence, string metric, MeasuredValue value) =>
        await ApiClient.PostCommandAsync<EntryId>(
            Client, "/capture-measurement", new CaptureMeasurement(entryId, sequence, metric, value));

    private async Task<CompetitorTaskResultView> RowAsync(int pilot, int round)
    {
        var views = await ApiClient.GetAsync<List<GroupScoreView>>(
            Client,
            new Uri($"/task-round-result?competitionRef={this.competitionId.Value}&phaseOrdinal=0&roundOrdinal={round}&taskRoundOrdinal=1", UriKind.RelativeOrAbsolute));
        var rows = views.SelectMany(v => v.Results)
            .Where(r => r.CompetitorRef == this.competitors[pilot - 1] && r.Role == ReflightRole.Original)
            .ToList();
        rows.Should().ContainSingle($"any-order pilot {pilot} has one original row in round {round}");
        return rows[0];
    }

    private static List<decimal> ParseDecimals(string list) =>
        [.. DecimalRegex.Matches(list).Select(m => decimal.Parse(m.Value, CultureInfo.InvariantCulture))];

    [GeneratedRegex(@"(\d+(?:\.\d+)?) s at (\d+) m( outside)?( not in the pilot area)?")]
    private static partial Regex FlightRegex { get; }

    [GeneratedRegex(@"\d+(?:\.\d+)?")]
    private static partial Regex DecimalRegex { get; }
}
