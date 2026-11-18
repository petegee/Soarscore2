using System.Text.Json;
using AwesomeAssertions;
using Soarscore.Application.Commands.CompetitionClasses;
using Soarscore.Domain;
using Soarscore.Domain.PublishedClassDefinition;
using Soarscore.SeedData;
using Xunit;
using static Soarscore.Application.Tests.Common.CompetitionClasses.ClassDefinitionFixtures;

namespace Soarscore.Application.Tests.Commands.CompetitionClasses;

/// <summary>
/// Adoption check 27 and the seed-JSON round trip for the ladder flight
/// selection. A test-only class stands in for a real one: nothing is added to
/// the seed catalogue.
/// </summary>
public class LadderAdoptionTests
{
    private static ClassDefinition LadderClass(
        decimal start = 30m, decimal step = 15m, int count = 7, System.Collections.Immutable.ImmutableArray<Soarscore.Domain.PublishedClassDefinition.ScoreTerm>? score = null)
    {
        var definition = Minimal();
        var task = definition.Phases[0].Tasks[0] with
        {
            Flights = new LadderFlights { StartTarget = start, Step = step, Count = count },
            Score = score ?? [new RateTerm { MetricRef = "flightTime", Rate = 1 }],
        };
        return WithSingleTask(definition, task);
    }

    [Fact]
    public void A_well_formed_ladder_validates_clean()
    {
        ClassDefinitionValidation.Validate(LadderClass()).Should().BeEmpty();
    }

    [Fact]
    public void A_ladder_class_round_trips_through_seed_json_and_still_adopts()
    {
        var original = LadderClass();

        var json = JsonSerializer.Serialize(original, SoarscoreJson.Canonical);
        var reread = JsonSerializer.Deserialize<ClassDefinition>(json, SoarscoreJson.Ingestion)!;

        json.Should().Contain("\"$kind\": \"ladder\"");
        reread.Phases[0].Tasks[0].Flights.Should().Be(new LadderFlights { StartTarget = 30m, Step = 15m, Count = 7 });
        JsonSerializer.Serialize(reread, SoarscoreJson.Canonical).Should().Be(json);
        ClassDefinitionValidation.Validate(reread).Should().BeEmpty();
    }

    [Theory]
    [InlineData(0, 15, 7, "ladder-start-target-not-positive", "startTarget")]
    [InlineData(-30, 15, 7, "ladder-start-target-not-positive", "startTarget")]
    [InlineData(30, 0, 7, "ladder-step-not-positive", "step")]
    [InlineData(30, -15, 7, "ladder-step-not-positive", "step")]
    [InlineData(30, 15, 0, "ladder-count-not-positive", "count")]
    [InlineData(30, 15, -7, "ladder-count-not-positive", "count")]
    public void Check27_a_non_positive_operand_is_refused(
        int start, int step, int count, string code, string field)
    {
        var defects = ClassDefinitionValidation.Validate(LadderClass(start, step, count));

        var defect = defects.Should().ContainSingle().Which;
        defect.Code.Should().Be($"class-definition.check-27.{code}");
        defect.Path.Should().Be($"$.phases[0].tasks[0].flights.{field}");
    }

    [Fact]
    public void Check27_a_ladder_task_with_no_metric_based_score_term_is_refused()
    {
        var defects = ClassDefinitionValidation.Validate(
            LadderClass(score: [new ConstantTerm { Value = 100 }]));

        var defect = defects.Should().ContainSingle().Which;
        defect.Code.Should().Be("class-definition.check-27.ladder-without-metric-score-term");
        defect.Path.Should().Be("$.phases[0].tasks[0].score");
    }
}
