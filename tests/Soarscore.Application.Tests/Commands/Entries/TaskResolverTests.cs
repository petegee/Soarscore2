// TaskResolver walks phase, round, task-round and task, and names every miss entry.taskRoundNotFound;
// a parameter nobody bound is entry.parameterUnbound.

using AwesomeAssertions;
using Soarscore.Application.Commands.Entries;
using Soarscore.Application.Tests.Common.CompetitionClasses;
using Soarscore.Domain.Competitions;
using Soarscore.Domain.PublishedClassDefinition;
using Xunit;

namespace Soarscore.Application.Tests.Commands.Entries;

public class TaskResolverTests
{
    private static readonly DateTimeOffset Now = new(2026, 9, 30, 9, 0, 0, TimeSpan.Zero);

    private static Competition DrawnCompetition(ClassDefinition definition, string taskRef)
    {
        var id = CompetitionId.New();
        var created = new CompetitionCreated(
            id, "Resolver Comp", "Auckland", new DateOnly(2026, 9, 12), new DateOnly(2026, 9, 13), "1",
            new AdoptedRules { Definition = definition, SourceClassId = "hash", SourceVersion = definition.Version, AdoptedAt = Now },
            Now);
        var round = new Round
        {
            Ordinal = 2,
            TaskRounds =
            [
                new TaskRound
                {
                    Ordinal = 3,
                    State = TaskRoundState.Drawn,
                    TaskRef = taskRef,
                    Groups = [new Group { Id = GroupId.New(), Ordinal = 1, CompetitorRefs = [CompetitorId.New(), CompetitorId.New()] }],
                },
            ],
        };
        var drawn = new PhaseDrawn(1, PhaseType.Preliminary, new Draw { CreatedAt = Now, Status = "drawn" }, [round], Now);
        return Competition.Apply(Competition.Apply(null, created), drawn);
    }

    private static ClassDefinition CappedByParameter()
    {
        var minimal = ClassDefinitionFixtures.Minimal();
        var task = minimal.Phases[0].Tasks[0] with
        {
            Score = [new RateTerm { MetricRef = "flightTime", Rate = 1, Cap = NumberOrParam.Param("cap") }],
        };
        return ClassDefinitionFixtures.WithSingleTask(minimal, task) with { Parameters = [new Parameter { Name = "cap", Unit = "s" }] };
    }

    [Fact]
    public void A_drawn_coordinate_resolves_its_task()
    {
        var result = TaskResolver.Resolve(DrawnCompetition(ClassDefinitionFixtures.Minimal(), "A"), 1, 2, 3);

        result.IsSuccess.Should().BeTrue();
        result.Value.Code.Should().Be("A");
    }

    [Theory]
    [InlineData(0, 2, 3)]
    [InlineData(1, 1, 3)]
    [InlineData(1, 2, 4)]
    public void A_coordinate_off_the_drawn_schedule_is_taskRoundNotFound(int phase, int round, int taskRound)
    {
        var result = TaskResolver.Resolve(DrawnCompetition(ClassDefinitionFixtures.Minimal(), "A"), phase, round, taskRound);

        result.IsFailure.Should().BeTrue();
        result.Code.Should().Be("entry.taskRoundNotFound");
    }

    [Fact]
    public void A_task_round_naming_a_task_the_class_does_not_declare_is_taskRoundNotFound()
    {
        var result = TaskResolver.Resolve(DrawnCompetition(ClassDefinitionFixtures.Minimal(), "Z"), 1, 2, 3);

        result.IsFailure.Should().BeTrue();
        result.Code.Should().Be("entry.taskRoundNotFound");
    }

    [Fact]
    public void A_parameter_nobody_bound_is_parameterUnbound()
    {
        var result = TaskResolver.Resolve(DrawnCompetition(CappedByParameter(), "A"), 1, 2, 3);

        result.IsFailure.Should().BeTrue();
        result.Code.Should().Be("entry.parameterUnbound");
    }
}
