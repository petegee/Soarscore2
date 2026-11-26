// A one-task club class for scenarios about the duration flag: best three
// flights inside a ten-minute window, with the time metric named by the caller.
// Derived from the F3K seed so the group, normalisation, phase and tie-break
// settings are ones the draw and scoring already accept.

using Soarscore.Domain.PublishedClassDefinition;
using Soarscore.SeedData;

namespace Soarscore.Acceptance.Tests.Support;

internal static class ClubClass
{
    public const string TaskCode = "T";

    public static ClassDefinition Build(string timeMetricName, bool declaresDuration)
    {
        var f3k = Corpus.All.Single(c => c.FileName == "10-f3k").Definition;
        var phase = f3k.Phases[0];
        var task = phase.Tasks[0] with
        {
            Code = TaskCode,
            Name = "Best three in ten minutes",
            Metrics =
            [
                new MetricDefinition
                {
                    Name = timeMetricName,
                    Kind = MeasuredKind.Number,
                    Unit = "s",
                    Duration = declaresDuration ? true : null,
                },
                new MetricDefinition { Name = "height", Kind = MeasuredKind.Number, Unit = "m" },
            ],
            Flights = new BestNFlights { Count = 3 },
            Timing = new TaskTiming { Kind = WorkingTimeKind.Fixed, WorkingTime = 600, MaxLaunches = 6 },
            FlightValidWhen = null,
            Score = [new RateTerm { MetricRef = timeMetricName, Rate = 1 }],
        };

        return f3k with
        {
            Name = $"Ten-minute club class ({timeMetricName}, {(declaresDuration ? "duration" : "no duration")})",
            Phases = [phase with { Tasks = [task] }],
        };
    }
}
