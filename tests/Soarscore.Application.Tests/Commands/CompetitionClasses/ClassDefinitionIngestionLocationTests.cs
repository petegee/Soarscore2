// A limit breach names where it is (the path a client highlights), counts the score and
// normalised terms together, and is found in a normalised or conditional branch term too.

using System.Collections.Immutable;
using System.Text.Json;
using AwesomeAssertions;
using Soarscore.Application.Commands.CompetitionClasses;
using Soarscore.Domain.PublishedClassDefinition;
using Xunit;
using static Soarscore.Application.Tests.Commands.CompetitionClasses.ClassDefinitionIngestionFixtures;

namespace Soarscore.Application.Tests.Commands.CompetitionClasses;

public class ClassDefinitionIngestionLocationTests
{
    private static PiecewiseTerm TooManyBands() => new()
    {
        MetricRef = "m",
        Bands = [.. Enumerable.Range(0, ClassDefinitionIngestion.MaxBandsPerTerm + 1).Select(i => new Band(i, i + 1, 1))],
    };

    private static ClassDefinition WithTask(TaskDefinition task) => BaseDefinition(task);

    [Fact]
    public void Too_many_parameters_are_reported_at_the_parameters_path()
    {
        var defects = ClassDefinitionIngestion.CheckLimits(DefinitionWithParameters(ClassDefinitionIngestion.MaxParametersPerDefinition + 1));

        defects.Should().ContainSingle().Which.Path.Should().Be("$.parameters");
    }

    [Fact]
    public void Too_many_tasks_are_reported_at_the_phases_tasks_path()
    {
        var defects = ClassDefinitionIngestion.CheckLimits(DefinitionWithTasks(ClassDefinitionIngestion.MaxTasksPerPhase + 1));

        defects.Should().ContainSingle().Which.Path.Should().Be("$.phases[0].tasks");
    }

    [Fact]
    public void Score_and_normalised_terms_count_towards_one_ceiling()
    {
        const int half = ClassDefinitionIngestion.MaxScoreTermsPerTask / 2 + 1;
        ImmutableArray<ScoreTerm> terms = [.. Enumerable.Range(0, half).Select<int, ScoreTerm>(_ => new ConstantTerm { Value = 1 })];
        var task = MinimalTask("A") with { Score = terms, ScoreNormalised = terms };

        var defects = ClassDefinitionIngestion.CheckLimits(WithTask(task));

        defects.Should().ContainSingle().Which.Code.Should().Be("class-definition.ingestion.too-many-score-terms");
    }

    [Fact]
    public void Too_many_bands_in_a_normalised_term_are_rejected()
    {
        var task = MinimalTask("A") with { ScoreNormalised = [TooManyBands()] };

        var defects = ClassDefinitionIngestion.CheckLimits(WithTask(task));

        defects.Should().ContainSingle().Which.Code.Should().Be("class-definition.ingestion.too-many-bands");
    }

    [Fact]
    public void Too_many_bands_in_both_branches_of_a_conditional_term_are_reported_at_each_branch()
    {
        var conditional = new ConditionalTerm
        {
            When = new Comparison { LeftMetricRef = "m", Op = Comparator.EqualTo, RightValue = MeasuredValue.Of(0m) },
            Then = TooManyBands(),
            Else = TooManyBands(),
        };
        var task = MinimalTask("A") with { Score = [conditional] };

        var defects = ClassDefinitionIngestion.CheckLimits(WithTask(task));

        defects.Select(d => d.Path).Should().Equal("$.phases[0].tasks[0].then.bands", "$.phases[0].tasks[0].else.bands");
    }

    [Fact]
    public void A_conditional_term_without_an_else_branch_has_no_branch_defects()
    {
        var conditional = new ConditionalTerm
        {
            When = new Comparison { LeftMetricRef = "m", Op = Comparator.EqualTo, RightValue = MeasuredValue.Of(0m) },
            Then = TooManyBands(),
        };
        var task = MinimalTask("A") with { Score = [conditional] };

        var defects = ClassDefinitionIngestion.CheckLimits(WithTask(task));

        defects.Should().ContainSingle().Which.Path.Should().Be("$.phases[0].tasks[0].then.bands");
    }

    [Fact]
    public void A_polymorphic_discriminator_may_follow_the_other_properties()
    {
        var term = JsonSerializer.Deserialize<ScoreTerm>("""{"metricRef":"m","rate":2,"$kind":"rate"}""", ClassDefinitionIngestion.Options);

        term.Should().BeOfType<RateTerm>().Which.Rate.Should().Be(2m);
    }
}
