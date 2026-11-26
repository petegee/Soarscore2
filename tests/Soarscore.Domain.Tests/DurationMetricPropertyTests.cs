// The window and turn-around checks find a task's flown time through the
// metric the class flags as its duration, whatever the class calls it — never
// through a metric's name.
//
// Cards are scored through ScoringService.ScoreGroup against a synthetic
// class. The expected warning is recomputed here from the card's own sum, the
// working time and the flight count. Generated: duration metric names
// (flightTime, time, glideTime, courseTime, tt), shapes with and without a
// per-flight cap and with 2, 3 or 4 flights, and sums straddling both
// thresholds (clean, turn-around only, window).

using System.Collections.Immutable;
using AwesomeAssertions;
using CsCheck;
using Soarscore.Domain.Competitions;
using Soarscore.Domain.Entries;
using Soarscore.Domain.PublishedClassDefinition;
using Soarscore.Domain.Scoring;
using Xunit;

namespace Soarscore.Domain.Tests;

public class DurationMetricPropertyTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 26, 9, 0, 0, TimeSpan.Zero);

    private const decimal Window = 600m;

    private static readonly string[] Names = ["flightTime", "time", "glideTime", "courseTime", "tt"];

    private sealed record Shape(int Flights, decimal? PerFlightCap);

    private static readonly Shape[] Shapes =
    [
        new(2, 300m),
        new(3, 200m),
        new(2, null),
        new(4, null),
    ];

    private static readonly decimal[] Offsets = [-1.5m, -1m, -0.5m, 0m, 0.5m, 1m];

    private sealed record Sample(Shape Shape, string NameA, string NameB, decimal Sum, bool? OtherFlag);

    private static readonly Gen<Sample> Samples =
        from shape in Gen.OneOfConst(Shapes)
        from nameA in Gen.OneOfConst(Names)
        from nameB in Gen.OneOfConst(Names)
        from offset in Gen.OneOfConst(Offsets)
        from anchorIsWindow in Gen.Bool
        from otherFlag in Gen.OneOfConst<bool?>(null, false)
        let anchor = anchorIsWindow ? Window : Window - shape.Flights
        select new Sample(shape, nameA, nameB, Math.Max(0m, anchor + offset), otherFlag);

    private static decimal[] Split(decimal sum, int n)
    {
        var parts = new decimal[n];
        foreach (var i in Enumerable.Range(0, n))
            parts[i] = Math.Floor(sum / n);
        var remainder = sum - parts.Sum();
        parts[0] += remainder;
        return parts;
    }

    private static string? ExpectedCode(Sample s)
    {
        if (s.Sum >= Window)
            return WindowPlausibility.WindowSumExceeded;
        return s.Sum > Window - s.Shape.Flights ? WindowPlausibility.TurnaroundCapExceeded : null;
    }

    private static (TaskDefinition Task, ClassDefinition Class) Build(
        Shape shape, string timeName, bool? timeFlag, string secondName, bool? secondFlag)
    {
        ImmutableArray<MetricDefinition> metrics =
        [
            new() { Name = timeName, Kind = MeasuredKind.Number, Unit = "s", Duration = timeFlag },
            new() { Name = secondName, Kind = MeasuredKind.Number, Unit = "s", Duration = secondFlag },
        ];
        var task = new TaskDefinition
        {
            Code = "D",
            Name = "Window task",
            Metrics = metrics,
            Flights = new LastNFlights(shape.Flights),
            Timing = new TaskTiming { Kind = WorkingTimeKind.Fixed, WorkingTime = (int)Window },
            Score =
            [
                new RateTerm
                {
                    MetricRef = timeName,
                    Rate = 1,
                    Cap = shape.PerFlightCap,
                    CapScope = CapScope.PerFlight,
                },
            ],
        };
        var definition = new ClassDefinition
        {
            Name = "Club class",
            Version = "1",
            Reflight = new ReflightRule
            {
                EntitledScores = ReflightSelection.Replacement,
                OthersScore = ReflightSelection.BetterOf,
            },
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
        return (task, definition);
    }

    private static Entry Fly(
        GroupId group, CompetitorId competitor, TaskDefinition task, string timeName, decimal[] times)
    {
        var entry = Entry.Create(new EntryOpened(
            EntryId.New(), CompetitionId.New(), 0, 1, 1, group, competitor, ReflightRole.Original, Now));
        foreach (var i in Enumerable.Range(0, times.Length))
        {
            entry = entry.Apply(new FlightOpened(i + 1, Now));
            var captured = entry.CaptureMeasurement(i + 1, timeName, MeasuredValue.Of(times[i]), Now, task.Metrics);
            captured.IsSuccess.Should().BeTrue();
            entry = entry.Apply(captured.Value);
        }
        return entry;
    }

    private static string? WinnerLabel(string? winner, string generated)
    {
        if (winner is null)
            return null;
        return winner == generated ? "generated" : "clean";
    }

    private sealed record Outcome(
        string?[] Codes,
        decimal[] Scores,
        decimal[] PreNormalisation,
        string? Winner);

    // Two competitors: one flies the generated card, the other a card well
    // inside the window, so a ranking exists to compare.
    private static Outcome Score(
        Sample s, string timeName, bool? timeFlag, string secondName, bool? secondFlag)
    {
        var (task, definition) = Build(s.Shape, timeName, timeFlag, secondName, secondFlag);
        var group = GroupId.New();
        var generated = CompetitorId.New();
        var clean = CompetitorId.New();
        var entries = ImmutableDictionary<string, Entry>.Empty
            .Add(generated.ToString(), Fly(group, generated, task, timeName, Split(s.Sum, s.Shape.Flights)))
            .Add(clean.ToString(), Fly(group, clean, task, timeName, Split(100m * s.Shape.Flights, s.Shape.Flights)));

        var result = ScoringService.ScoreGroup(
            "group", task, definition, entries, new Dictionary<string, MeasuredValue>());

        var keys = new[] { generated.ToString(), clean.ToString() };
        return new Outcome(
            [.. keys.Select(k => result.Warnings[k].Select(w => w.Code).SingleOrDefault())],
            [.. keys.Select(k => result.Results[k].RawScore)],
            [.. keys.Select(k => result.PreNormalisationScores[k])],
            WinnerLabel(result.WinnerRef, generated.ToString()));
    }

    [Fact]
    public void A_class_gets_the_same_warnings_scores_and_ranking_whatever_its_duration_metric_is_called()
    {
        Samples.Sample(s =>
        {
            var expected = ExpectedCode(s);

            var a = Score(s, s.NameA, true, "targetTime", null);
            var b = Score(s, s.NameB, true, "targetTime", null);

            a.Codes[0].Should().Be(expected, $"{s.NameA}, sum {s.Sum}, {s.Shape}");
            b.Codes[0].Should().Be(expected, $"{s.NameB}, sum {s.Sum}, {s.Shape}");
            a.Codes[1].Should().BeNull("the clean card is inside the window");
            b.Should().BeEquivalentTo(a, "renaming the duration metric changes no warning, score or ranking");
        });
    }

    [Fact]
    public void A_metric_called_flightTime_without_the_flag_never_warns_and_scores_as_when_flagged()
    {
        Samples.Sample(s =>
        {
            var flagged = Score(s, s.NameA, true, "targetTime", null);
            var unflagged = Score(s, s.NameA, s.OtherFlag, "targetTime", null);

            unflagged.Codes.Should().OnlyContain(c => c == null, $"{s.NameA} unflagged ({s.OtherFlag?.ToString() ?? "absent"}), sum {s.Sum}");
            unflagged.Scores.Should().Equal(flagged.Scores, "the flag changes no score");
            unflagged.Winner.Should().Be(flagged.Winner);
        }, iter: 200);
    }

    [Fact]
    public void A_task_with_no_duration_metric_never_warns_however_its_time_metrics_are_named()
    {
        Samples.Sample(s =>
        {
            // The scored time metric and a second seconds metric, neither flagged.
            var outcome = Score(s, s.NameA, null, s.NameB == s.NameA ? "other" : s.NameB, s.OtherFlag);

            outcome.Codes.Should().OnlyContain(c => c == null, $"{s.NameA}/{s.NameB}, sum {s.Sum}");
        });
    }
}
