using System.Collections.Immutable;
using AwesomeAssertions;
using Soarscore.Domain.Competitions;
using Soarscore.Domain.Entries;
using Soarscore.Domain.PublishedClassDefinition;
using Soarscore.Domain.Scoring;
using Xunit;

namespace Soarscore.Domain.Tests;

/// <summary>The shared-window check applies unless the task's own scoring ceiling shows the flights
/// cannot share one window; targets, a capped alternative branch and an open launch count decide that.</summary>
public class WindowPlausibilityCeilingTests
{
    private const string WindowCode = "score.windowSumExceeded";

    private static readonly DateTimeOffset Now = new(2026, 8, 9, 9, 0, 0, TimeSpan.Zero);

    private static readonly ImmutableArray<MetricDefinition> Metrics =
        [new() { Name = "flightTime", Kind = MeasuredKind.Number, Duration = true }];

    private static readonly IReadOnlyDictionary<string, MeasuredValue> NoBindings = new Dictionary<string, MeasuredValue>();

    private static TaskDefinition Task(FlightSelection flights, int window, params ScoreTerm[] score) => new()
    {
        Code = "D",
        Name = "Test task",
        Metrics = Metrics,
        Flights = flights,
        Timing = new TaskTiming { Kind = WorkingTimeKind.Fixed, WorkingTime = window },
        Score = [.. score],
    };

    private static readonly RateTerm Uncapped = new() { MetricRef = "flightTime", Rate = 1 };

    private static Entry FlownEntry(GroupId group, CompetitorId competitor, decimal[] times)
    {
        var entry = Entry.Create(new EntryOpened(
            EntryId.New(), CompetitionId.New(), 0, 1, 1, group, competitor, ReflightRole.Original, Now));
        foreach (var (i, time) in times.Index())
        {
            entry = entry.Apply(new FlightOpened(i + 1, Now));
            entry = entry.Apply(entry.CaptureMeasurement(i + 1, "flightTime", MeasuredValue.Of(time), Now, Metrics).Value);
        }

        return entry;
    }

    private static ImmutableArray<ScoreWarning> WarningsFor(TaskDefinition task, params decimal[] times)
    {
        var classDef = new ClassDefinition
        {
            Name = "Synthetic",
            Version = "1.0",
            Reflight = new ReflightRule { EntitledScores = ReflightSelection.Replacement, OthersScore = ReflightSelection.BetterOf },
            Phases =
            [
                new PhaseDefinition
                {
                    Ordinal = 1,
                    Type = PhaseType.Preliminary,
                    Validity = new ValidityRule { MinRounds = 1 },
                    Tasks = [task],
                },
            ],
        };
        var group = GroupId.New();
        var competitor = CompetitorId.New();
        var entries = ImmutableDictionary<string, Entry>.Empty.Add(competitor.ToString(), FlownEntry(group, competitor, times));

        return ScoringService.ScoreGroup("group", task, classDef, entries, NoBindings).Warnings[competitor.ToString()];
    }

    private static void AssertWindowWarning(ImmutableArray<ScoreWarning> warnings, bool expected)
    {
        if (expected)
            warnings.Should().ContainSingle();
        else
            warnings.Should().BeEmpty();
    }

    [Fact]
    public void An_open_launch_count_has_no_ceiling_so_the_window_check_applies()
    {
        var warnings = WarningsFor(Task(new AllFlights(), 600, Uncapped), 300m, 300m);

        warnings.Should().ContainSingle().Which.Code.Should().Be(WindowCode);
    }

    [Theory]
    [InlineData(250, false)]
    [InlineData(299, false)]
    [InlineData(300, true)]
    [InlineData(301, true)]
    public void Best_N_target_values_set_the_ceiling_at_their_sum(int window, bool checkApplies)
    {
        var task = Task(new BestNFlights { Count = 2, TargetValues = [200m, 100m] }, window, Uncapped);

        var warnings = WarningsFor(task, 150m, 150m);

        AssertWindowWarning(warnings, checkApplies);
    }

    [Theory]
    [InlineData(250, false)]
    [InlineData(299, false)]
    [InlineData(300, true)]
    public void In_order_target_values_set_the_ceiling_at_their_sum(int window, bool checkApplies)
    {
        var task = Task(new ExactlyNInOrder { Count = 2, TargetValues = [200m, 100m] }, window, Uncapped);

        var warnings = WarningsFor(task, 250m, 250m);

        AssertWindowWarning(warnings, checkApplies);
    }

    [Fact]
    public void A_cap_on_the_else_branch_of_a_conditional_term_sets_the_ceiling()
    {
        var conditional = new ConditionalTerm
        {
            When = new Comparison
            {
                LeftMetricRef = "flightTime",
                Op = Comparator.GreaterOrEqual,
                RightValue = MeasuredValue.Of(0m),
            },
            Then = Uncapped,
            Else = new RateTerm { MetricRef = "flightTime", Rate = 1, Cap = 240m, CapScope = CapScope.PerFlight },
        };
        var task = Task(new AllFlights(), 241, conditional) with
        {
            Timing = new TaskTiming { Kind = WorkingTimeKind.Fixed, WorkingTime = 241, MaxLaunches = 3 },
        };

        WarningsFor(task, 240m, 240m, 240m).Should().BeEmpty("three 240 s caps exceed one 241 s window, so each flight has its own");
    }

    [Fact]
    public void A_valid_result_with_no_selection_has_no_warning()
    {
        var task = Task(new LastNFlights(2), 600, Uncapped);
        var resolved = ParameterResolver.ResolveTask(task, NoBindings, []);

        WindowPlausibility.Check(resolved, new TaskResult(TaskResultState.Valid, null, 0m), "c", "g", "D")
            .Should().BeNull();
        WindowPlausibility.Check(
                resolved,
                new TaskResult(TaskResultState.Valid, new SelectedFlights([], new Dictionary<int, decimal?>()), 0m),
                "c", "g", "D")
            .Should().BeNull();
    }
}
