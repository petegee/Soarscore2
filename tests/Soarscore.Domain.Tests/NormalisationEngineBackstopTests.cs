// Invariant 3 (CarrierFlightsMirrorSelection) at the LowerIsBetter raw-zero
// backstop: a row zeroed before any ScoreNormalised term is evaluated carries
// an empty per-flight carrier, while the negative winner is evaluated normally.

using System.Collections.Immutable;
using AwesomeAssertions;
using Soarscore.Domain.PublishedClassDefinition;
using Soarscore.Domain.Scoring;
using Xunit;

namespace Soarscore.Domain.Tests;

public class NormalisationEngineBackstopTests
{
    [Fact]
    public void CarrierFlightsMirrorSelection_LowerIsBetter_raw_zero_backstop_row_carries_no_normalised_terms()
    {
        var task = MakeLowerIsBetterTaskWithNormalisedTerm();
        var results = new Dictionary<string, TaskResult>
        {
            ["A"] = ValidResultWithFlight(-5m),
            ["B"] = ValidResultWithFlight(0m),
        };

        var group = NormalisationEngine.Normalise(
            "G1", results.ToImmutableDictionary(), task);

        group.WinnerRef.Should().Be("A");
        group.Results["B"].RawScore.Should().Be(0m);
        group.NormalisedTermScores["B"].Should().BeEmpty();
        group.NormalisedTermScores["A"].Should().NotBeEmpty();
    }

    // One valid result carrying a single selected flight with empty metrics —
    // enough for a ConstantTerm ScoreNormalised term to contribute once.
    private static TaskResult ValidResultWithFlight(decimal rawScore) => new(
        TaskResultState.Valid,
        new SelectedFlights(
            [new InterpretedFlight(
                new FlightResult(
                    FlightResultState.Valid,
                    new ResolvedMeasurements(new Dictionary<string, MeasuredValue>())),
                Score: 0m,
                TermContributions: new Dictionary<int, TermContribution>())],
            new Dictionary<int, decimal?>()),
        rawScore);

    private static ResolvedTask MakeLowerIsBetterTaskWithNormalisedTerm() => new(
        Code: "T", Name: "Test",
        Metrics: [],
        Flights: new AllFlights(),
        Timing: new ResolvedTiming(WorkingTimeKind.Fixed, null, null, null),
        Group: null,
        Normalise: new Normalisation
        {
            Direction = NormalisationDirection.LowerIsBetter,
            WinnerScore = 1000,
        },
        ValidWhen: null,
        FlightValidWhen: null,
        RawScore: null,
        Reflight: null,
        Score: [],
        ScoreNormalised: [new ConstantTerm { Value = 50m }]
    );
}
