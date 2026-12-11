using AwesomeAssertions;
using CsCheck;
using Soarscore.Domain.Entries;
using Soarscore.Domain.PublishedClassDefinition;
using Soarscore.Domain.Scoring;
using Xunit;

namespace Soarscore.Domain.Tests;

/// <summary>A Measurement's effective value is its latest Amendment by At, ties to the
/// last appended, else the original Value.</summary>
public class MeasurementDigestPropertyTests
{
    private static readonly DateTimeOffset Base = new(2026, 8, 9, 9, 0, 0, TimeSpan.Zero);

    private static readonly Gen<Amendment> AmendmentGen =
        // A narrow offset range makes At values collide, so the
        // last-appended tie-break is exercised too.
        from atOffsetSeconds in Gen.Int[0, 20]
        from number in Gen.Int[0, 100_000].Select(i => i / 100m)
        select new Amendment
        {
            NewValue = MeasuredValue.Of(number),
            Reason = "correction",
            By = "scorer",
            At = Base.AddSeconds(atOffsetSeconds),
        };

    [Fact]
    public void Amendment_resolution_is_last_write_wins()
    {
        (from originalValue in Gen.Int[0, 100_000].Select(i => i / 100m)
         from amendments in AmendmentGen.Array[0, 8]
         select (originalValue, amendments))
        .Sample(t =>
        {
            var measurement = new Measurement
            {
                Metric = "flightTime",
                Value = MeasuredValue.Of(t.originalValue),
                CapturedAt = Base,
                Amendments = [.. t.amendments],
            };
            var flight = new Flight { Sequence = 1, Measurements = [measurement] };

            var resolved = MeasurementDigest.Resolve(flight);

            // Independent oracle: order by At descending, then append index
            // descending, and take the first.
            var expected = t.amendments.Length == 0
                ? measurement.Value
                : t.amendments
                    .Select((a, i) => (Amendment: a, Index: i))
                    .OrderByDescending(x => x.Amendment.At)
                    .ThenByDescending(x => x.Index)
                    .First().Amendment.NewValue;

            resolved.Metrics["flightTime"].Should().Be(expected);
        });
    }
}
