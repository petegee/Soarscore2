using System.Collections.Immutable;
using AwesomeAssertions;
using Soarscore.Domain.PublishedClassDefinition;
using Soarscore.Domain.Scoring;
using Xunit;

namespace Soarscore.Domain.Tests;

/// <summary>A task reads every metric named in its score terms and predicates, and the recordedness
/// gates are exactly the metrics an IsRecorded predicate names.</summary>
public class FlightMetricReferenceCollectionTests
{
    private static RateTerm Rate(string metric) => new() { MetricRef = metric, Rate = 1m };

    private static IsRecorded Recorded(string metric) => new() { MetricRef = metric };

    private static ConditionalTerm When(Predicate when, ScoreTerm then, ScoreTerm? otherwise = null) =>
        new() { When = when, Then = then, Else = otherwise };

    private static AllOf All(params Predicate[] children) => new() { Children = [.. children] };

    [Fact]
    public void Referenced_metrics_come_from_every_term_and_predicate_position()
    {
        ImmutableArray<ScoreTerm> score =
        [
            Rate("rate"),
            When(Recorded("scoreWhen"), Rate("scoreThen"), Rate("scoreElse")),
        ];
        ImmutableArray<ScoreTerm> normalised = [When(new Comparison { LeftMetricRef = "left", Op = Comparator.GreaterThan, RightMetricRef = "right" }, Rate("normThen"))];
        var validWhen = All(Recorded("validA"), All(Recorded("validNested"), Recorded("validB")));
        var flightValidWhen = new Comparison { LeftMetricRef = "flightLeft", Op = Comparator.EqualTo, RightValue = MeasuredValue.Of(1m) };

        var refs = FlightMetricResolution.ReferencedMetrics(score, normalised, validWhen, flightValidWhen);

        refs.Should().BeEquivalentTo(
            "rate", "scoreWhen", "scoreThen", "scoreElse", "left", "right", "normThen",
            "validA", "validNested", "validB", "flightLeft");
    }

    [Fact]
    public void Referenced_metrics_read_a_conditionals_else_branch_even_when_the_then_branch_is_a_conditional()
    {
        ImmutableArray<ScoreTerm> score = [When(Recorded("g"), When(Recorded("h"), Rate("x")), When(Recorded("i"), Rate("y"), Rate("z")))];

        FlightMetricResolution.ReferencedMetrics(score, [], null, null)
            .Should().BeEquivalentTo("g", "h", "x", "i", "y", "z");
    }

    [Fact]
    public void Recorded_gates_are_the_metrics_named_by_IsRecorded_in_terms_and_predicates_and_no_others()
    {
        ImmutableArray<ScoreTerm> score =
        [
            Rate("plain"),
            When(Recorded("a"), When(Recorded("b"), Rate("c")), When(Recorded("d"), Rate("e"), When(Recorded("f"), Rate("g")))),
        ];
        ImmutableArray<ScoreTerm> normalised = [When(All(Recorded("h"), Recorded("i")), Rate("j"))];
        var validWhen = All(Recorded("k"), All(Recorded("l"), new Comparison { LeftMetricRef = "cmp", Op = Comparator.GreaterThan, RightValue = MeasuredValue.Of(0m) }));
        var flightValidWhen = Recorded("m");

        var gates = FlightMetricResolution.IsRecordedReferencedMetrics(score, normalised, validWhen, flightValidWhen);

        gates.Should().BeEquivalentTo("a", "b", "d", "f", "h", "i", "k", "l", "m");
    }
}
